using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using PetShopApp.Data;
using PetShopApp.Models;

namespace PetShopApp.Tests;

/// <summary>Verifies the fresh-clone catalog using the real migrations and isolated SQLite databases.</summary>
public sealed class DemoCatalogSeederTests
{
    [Fact]
    public async Task EmptyDatabase_AcceptsACustomCountSharedImagesAndGallery()
    {
        await using var connection = await OpenDatabaseAsync();
        await using var context = CreateContext(connection);

        await context.Database.MigrateAsync();
        await DemoCatalogSeeder.SeedEmptyCatalogAsync(context, TestCatalog());

        var products = await context.Products.AsNoTracking()
            .Include(product => product.AnimalType).Include(product => product.ProductCategory)
            .Include(product => product.Variants).ToListAsync();
        Assert.Equal(3, products.Count);
        Assert.Equal(4, products.Sum(product => product.Variants.Count));
        Assert.Equal(3, products.Select(product => product.AnimalType.Name).Distinct().Count());
        Assert.Equal(2, products.Count(product => product.ImageUrl == "/images/shared.jpg"));
        Assert.Equal("/images/gallery.jpg", products.Single(product => product.Name == "Variant sample").SecondaryImageUrlsRaw);
        Assert.All(products, product =>
        {
            Assert.NotNull(product.ProductCategory);
            Assert.NotEmpty(product.Name);
            Assert.NotEmpty(product.Description);
            Assert.NotEmpty(product.MoreInformation);
            Assert.True(product.Price > 0);
            Assert.True(product.Variants.Count > 0
                ? product.Variants.Any(variant => variant.StockQuantity > 0 && variant.Price > 0)
                : product.StockQuantity > 0);
        });
        Assert.Empty(await context.Users.ToListAsync());
        Assert.Empty(await context.Orders.ToListAsync());
        Assert.Empty(await context.ContactMessages.ToListAsync());
        Assert.Empty(await context.Subscribers.ToListAsync());
    }

    [Fact]
    public async Task CurrentEmbeddedManifest_InitializesWithoutACompiledProductCount()
    {
        await using var stream = typeof(DemoCatalogSeeder).Assembly.GetManifestResourceStream("PetShopApp.DemoCatalog.json")!;
        var catalog = await DemoCatalogDocument.ReadAsync(stream);
        await using var connection = await OpenDatabaseAsync();
        await using var context = CreateContext(connection);
        await ProductSeeder.SeedAsync(context, includeDemonstrationCatalog: true);
        Assert.Equal(catalog.Count, await context.Products.CountAsync());
        Assert.Equal(catalog.Sum(product => product.Variants.Count), await context.ProductVariants.CountAsync());
        Assert.Empty(await context.Users.ToListAsync());
        Assert.Empty(await context.Orders.ToListAsync());
    }

    [Fact]
    public async Task RepeatStartup_PreservesEditedPricesStockVariantsAndPrivateRecords()
    {
        await using var connection = await OpenDatabaseAsync();
        await using var context = CreateContext(connection);
        await context.Database.MigrateAsync();
        await DemoCatalogSeeder.SeedEmptyCatalogAsync(context, TestCatalog());
        var product = await context.Products.Include(item => item.Variants)
            .SingleAsync(item => item.Name == "Variant sample");
        product.Name = "Edited locally";
        product.Price = 20m;
        var variant = product.Variants.First();
        variant.Price = 21m;
        variant.StockQuantity = 3;
        context.ProductVariants.Remove(product.Variants.Last());
        var user = new User
        {
            Name = "Existing local account", Email = "local@example.test",
            UserName = "local@example.test", NormalizedEmail = "LOCAL@EXAMPLE.TEST",
            NormalizedUserName = "LOCAL@EXAMPLE.TEST", PasswordHash = "unchanged-local-hash"
        };
        context.Users.Add(user);
        await context.SaveChangesAsync();
        var order = new Order
        {
            UserId = user.Id, CustomerName = user.Name, CustomerEmail = user.Email,
            CustomerPhone = "+351123456789", ShippingAddress = "Local test address",
            TotalAmount = 12.34m, SerializedItems = "[]"
        };
        context.Orders.Add(order);
        await context.SaveChangesAsync();

        // Use another context so verification observes persisted rows rather than tracked objects.
        await using var restart = CreateContext(connection);
        await ProductSeeder.SeedAsync(restart, includeDemonstrationCatalog: true);
        var savedProduct = await restart.Products.Include(item => item.Variants)
            .SingleAsync(item => item.Id == product.Id);
        Assert.Equal("Edited locally", savedProduct.Name);
        Assert.Equal(20m, savedProduct.Price);
        Assert.Equal(3, savedProduct.Variants.Count);
        var savedVariant = Assert.Single(savedProduct.Variants, item => item.Id == variant.Id);
        Assert.Equal(21m, savedVariant.Price);
        Assert.Equal(3, savedVariant.StockQuantity);
        Assert.Equal(3, await restart.Products.CountAsync());
        Assert.Equal(3, await restart.ProductVariants.CountAsync());
        var savedUser = Assert.Single(await restart.Users.ToListAsync());
        Assert.Equal(user.Id, savedUser.Id);
        Assert.Equal("unchanged-local-hash", savedUser.PasswordHash);
        var savedOrder = Assert.Single(await restart.Orders.ToListAsync());
        Assert.Equal(order.Id, savedOrder.Id);
        Assert.Equal(user.Id, savedOrder.UserId);
        Assert.Equal("+351123456789", savedOrder.CustomerPhone);
        Assert.Equal(12.34m, savedOrder.TotalAmount);
        Assert.Equal("[]", savedOrder.SerializedItems);
    }

    [Fact]
    public async Task ExistingCatalog_IsNotAugmentedEvenWhenItContainsOnlyOneProduct()
    {
        await using var connection = await OpenDatabaseAsync();
        await using var context = CreateContext(connection);
        await context.Database.MigrateAsync();
        context.Products.Add(new Product
        {
            Name = "Private local catalog", Description = "Keep this record",
            AnimalTypeId = 1, CategoryId = 1, Category = "Food",
            ImageUrl = "/images/private-local.jpg", Price = 8.5m, StockQuantity = 7
        });
        await context.SaveChangesAsync();

        await ProductSeeder.SeedAsync(context, includeDemonstrationCatalog: true);

        var product = Assert.Single(await context.Products.AsNoTracking().ToListAsync());
        Assert.Equal("Private local catalog", product.Name);
        Assert.Equal(8.5m, product.Price);
        Assert.Equal(7, product.StockQuantity);
        Assert.Empty(await context.ProductVariants.ToListAsync());
    }

    [Fact]
    public async Task DeletedSample_IsNotRestoredWhileOtherCatalogProductsRemain()
    {
        await using var connection = await OpenDatabaseAsync();
        await using var context = CreateContext(connection);
        await context.Database.MigrateAsync();
        await DemoCatalogSeeder.SeedEmptyCatalogAsync(context, TestCatalog());
        var deleted = await context.Products.SingleAsync(item => item.Name == "Variant sample");
        context.Products.Remove(deleted);
        await context.SaveChangesAsync();

        await ProductSeeder.SeedAsync(context, includeDemonstrationCatalog: true);

        Assert.Equal(2, await context.Products.CountAsync());
        Assert.False(await context.Products.AnyAsync(item => item.Id == deleted.Id));
        Assert.Empty(await context.ProductVariants.ToListAsync());
    }

    [Fact]
    public async Task DefaultCaller_DoesNotOptIntoTheDevelopmentDataset()
    {
        await using var connection = await OpenDatabaseAsync();
        await using var context = CreateContext(connection);

        await ProductSeeder.SeedAsync(context);

        Assert.Equal(2, await context.Products.CountAsync());
        Assert.False(await context.Products.AnyAsync(item => item.ImageUrl.StartsWith("/images/demo-catalog-v1/")));
        Assert.Empty(await context.Users.ToListAsync());
    }

    [Fact]
    public async Task FailedVariantInsert_RollsBackTheEntireDemoAndAllowsRetry()
    {
        await using var connection = await OpenDatabaseAsync();
        await using var context = CreateContext(connection);
        await context.Database.MigrateAsync();
        await context.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER RejectDemoVariant BEFORE INSERT ON ProductVariants
            BEGIN SELECT RAISE(ABORT, 'Simulated variant write failure'); END;
            """);
        Assert.Equal(0, await context.Products.CountAsync());
        await using (var probe = connection.CreateCommand())
        {
            probe.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'trigger' AND name = 'RejectDemoVariant';";
            Assert.Equal(1L, await probe.ExecuteScalarAsync());
        }

        await Assert.ThrowsAsync<DbUpdateException>(() =>
            DemoCatalogSeeder.SeedEmptyCatalogAsync(context, TestCatalog()));

        Assert.Empty(await context.Products.AsNoTracking().ToListAsync());
        Assert.Empty(await context.ProductVariants.AsNoTracking().ToListAsync());
        await context.Database.ExecuteSqlRawAsync("DROP TRIGGER RejectDemoVariant;");
        // A later application start creates a fresh context after the failed initialization was disposed.
        await using var retry = CreateContext(connection);
        await DemoCatalogSeeder.SeedEmptyCatalogAsync(retry, TestCatalog());
        Assert.Equal(3, await retry.Products.CountAsync());
        Assert.Equal(4, await retry.ProductVariants.CountAsync());
    }

    /// <summary>Keeps preservation tests independent of the catalog edited by the project team.</summary>
    private static List<DemoCatalogProduct> TestCatalog() =>
    [
        new("Dog", "Food", "Variant sample", "Variant description", "Variant information", 15.99m, 0,
            "/images/shared.jpg", "",
            [new("2.2 lb", 15.99m, 20), new("11 lb", 49.99m, 16),
             new("22 lb", 89.99m, 12), new("44 lb", 139.99m, 8)], "/images/gallery.jpg"),
        new("Cat", "Food", "Plain sample", "Plain description", "Plain information", 12.5m, 8,
            "/images/shared.jpg", "", []),
        new("Horse", "Accessories", "Option sample", "Option description", "Option information", 10m, 4,
            "/images/options.jpg", "Small, Large", [])
    ];

    /// <summary>Keeps one private in-memory database alive for each test.</summary>
    private static async Task<SqliteConnection> OpenDatabaseAsync()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        return connection;
    }

    private static ApplicationDbContext CreateContext(SqliteConnection connection) =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);
}
