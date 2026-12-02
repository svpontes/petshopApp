using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using PetShopApp.Data;
using PetShopApp.Models;

namespace PetShopApp.Tests;

/// <summary>Checks public-only export, source preservation and clone initialization using disposable files.</summary>
public sealed class DemoCatalogExportTests
{
    [Fact]
    public async Task Export_RoundTripsPublicFieldsAndGalleryWithoutExposingPrivateRecords()
    {
        await using var fixture = await ExportFixture.CreateAsync();
        var before = SHA256.HashData(await File.ReadAllBytesAsync(fixture.DatabasePath));

        var result = await fixture.ExportAsync();

        Assert.Equal(2, result.ProductCount);
        Assert.Equal(2, result.VariantCount);
        Assert.Equal(new[] { "wwwroot/images/Gallery.PNG", "wwwroot/images/Product.JPG" }, result.ImageFiles);
        var json = await File.ReadAllTextAsync(fixture.OutputPath);
        Assert.DoesNotContain("private-customer@example.test", json);
        Assert.DoesNotContain("private-password-hash", json);
        Assert.DoesNotContain("private shipping address", json);
        Assert.Equal(before, SHA256.HashData(await File.ReadAllBytesAsync(fixture.DatabasePath)));
        await using var stream = File.OpenRead(fixture.OutputPath);
        var manifest = await DemoCatalogDocument.ReadAsync(stream);
        Assert.Equal("/images/Product.JPG", manifest[0].ImageUrl);
        Assert.Equal("/images/Gallery.PNG", manifest[0].SecondaryImageUrlsRaw);
        Assert.Equal(34.99m, manifest[0].Price);
        Assert.Equal(9, manifest[0].StockQuantity);
        Assert.Equal(15.99m, manifest[1].Variants[0].Price);
        Assert.Equal(20, manifest[1].Variants[0].StockQuantity);

        // A new evaluator database receives only public data, independently of the source account IDs.
        // Disable pooling so disposing the clone context releases its file before Windows cleanup.
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite("Data Source=" + Path.Combine(fixture.Root, "clone.db") + ";Pooling=False").Options;
        await using var clone = new ApplicationDbContext(options);
        await clone.Database.MigrateAsync();
        await DemoCatalogSeeder.SeedEmptyCatalogAsync(clone, manifest);
        var products = await clone.Products.Include(product => product.Variants).OrderBy(product => product.Id).ToListAsync();
        Assert.Equal(2, products.Count);
        Assert.Equal("/images/Gallery.PNG", products[0].SecondaryImageUrlsRaw);
        Assert.Equal("Small, Large", products[0].AvailableOptionsRaw);
        Assert.Equal(2, products[1].Variants.Count);
        Assert.Empty(await clone.Users.ToListAsync());
        Assert.Empty(await clone.Orders.ToListAsync());
    }

    [Fact]
    public async Task ChangedExport_BacksUpThePreviousManifestAndUnchangedRepeatDoesNotRewriteIt()
    {
        await using var fixture = await ExportFixture.CreateAsync();
        await File.WriteAllTextAsync(fixture.OutputPath, "previous public catalog");

        var result = await fixture.ExportAsync();

        Assert.NotNull(result.BackupPath);
        Assert.Equal("previous public catalog", await File.ReadAllTextAsync(result.BackupPath));
        var json = await File.ReadAllTextAsync(fixture.OutputPath);
        var repeated = await fixture.ExportAsync();
        Assert.Null(repeated.BackupPath);
        Assert.Equal(json, await File.ReadAllTextAsync(fixture.OutputPath));
        Assert.Single(Directory.GetFiles(fixture.Backups));
    }

    [Theory]
    [InlineData("/images/missing.jpg")]
    [InlineData("/images/../outside.jpg")]
    [InlineData("https://example.test/remote.jpg")]
    public async Task InvalidImage_LeavesTheExistingManifestAndDatabaseUnchanged(string image)
    {
        await using var fixture = await ExportFixture.CreateAsync();
        await using (var context = fixture.Context())
        {
            var product = await context.Products.FirstAsync();
            product.ImageUrl = image;
            await context.SaveChangesAsync();
        }
        await File.WriteAllTextAsync(fixture.OutputPath, "keep this manifest");
        var before = SHA256.HashData(await File.ReadAllBytesAsync(fixture.DatabasePath));

        await Assert.ThrowsAnyAsync<Exception>(() => fixture.ExportAsync());

        Assert.Equal("keep this manifest", await File.ReadAllTextAsync(fixture.OutputPath));
        Assert.Equal(before, SHA256.HashData(await File.ReadAllBytesAsync(fixture.DatabasePath)));
        Assert.False(Directory.Exists(fixture.Backups));
    }

    [Fact]
    public async Task MissingSource_IsRejectedWithoutCreatingAnEmptyDatabase()
    {
        await using var fixture = await ExportFixture.CreateAsync();
        var missing = Path.Combine(fixture.Root, "missing.db");

        await Assert.ThrowsAsync<FileNotFoundException>(() => DemoCatalogExporter.ExportAsync(
            "Data Source=" + missing, fixture.Environment, fixture.OutputPath, fixture.Backups));

        Assert.False(File.Exists(missing));
        Assert.False(File.Exists(fixture.OutputPath));
    }

    [Fact]
    public async Task EmptySource_DoesNotReplaceTheExistingPublicCatalog()
    {
        await using var fixture = await ExportFixture.CreateAsync();
        await using (var context = fixture.Context())
            await context.Products.ExecuteDeleteAsync();
        await File.WriteAllTextAsync(fixture.OutputPath, "keep the existing sample");

        await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.ExportAsync());

        Assert.Equal("keep the existing sample", await File.ReadAllTextAsync(fixture.OutputPath));
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public async Task NonDevelopment_IsRejectedBeforeWritingAnyExport(string environment)
    {
        await using var fixture = await ExportFixture.CreateAsync();
        fixture.Environment.EnvironmentName = environment;

        await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.ExportAsync());

        Assert.False(File.Exists(fixture.OutputPath));
        Assert.False(Directory.Exists(fixture.Backups));
    }

    /// <summary>Owns isolated source, image, output and backup files; no developer data is accessed.</summary>
    private sealed class ExportFixture : IAsyncDisposable
    {
        public string Root { get; } = Path.Combine(Path.GetTempPath(), "petshop-export-" + Guid.NewGuid().ToString("N"));
        public string DatabasePath => Path.Combine(Root, "source.db");
        public string OutputPath => Path.Combine(Root, "catalog.json");
        public string Backups => Path.Combine(Root, "backups");
        public TestEnvironment Environment { get; private set; } = null!;

        public static async Task<ExportFixture> CreateAsync()
        {
            var fixture = new ExportFixture();
            Directory.CreateDirectory(Path.Combine(fixture.Root, "wwwroot", "images"));
            fixture.Environment = new TestEnvironment(fixture.Root);
            await File.WriteAllTextAsync(Path.Combine(fixture.Environment.WebRootPath, "images", "Product.JPG"), "sample image bytes");
            await File.WriteAllTextAsync(Path.Combine(fixture.Environment.WebRootPath, "images", "Gallery.PNG"), "gallery image bytes");
            await using var context = fixture.Context();
            await context.Database.EnsureCreatedAsync();
            // A rollback journal makes byte-for-byte source preservation straightforward to verify.
            await context.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=DELETE;");
            context.Products.AddRange(
                new Product
                {
                    Name = "Plain product", Description = "Public description", MoreInformation = "Public details",
                    AnimalTypeId = 1, CategoryId = 1, Category = "Food", Price = 34.99m, StockQuantity = 9,
                    ImageUrl = "/images/product.jpg", SecondaryImageUrlsRaw = "/images/gallery.png",
                    AvailableOptionsRaw = "Small, Large"
                },
                new Product
                {
                    Name = "Variant product", Description = "Public variant description",
                    AnimalTypeId = 2, CategoryId = 1, Category = "Food", Price = 15.99m,
                    ImageUrl = "/images/Product.JPG", Variants =
                    [new() { Label = "2.2 lb", Price = 15.99m, StockQuantity = 20 },
                     new() { Label = "11 lb", Price = 49.99m, StockQuantity = 0 }]
                });
            var user = new User
            {
                Name = "Private customer", Email = "private-customer@example.test",
                PasswordHash = "private-password-hash"
            };
            context.Users.Add(user);
            await context.SaveChangesAsync();
            context.Orders.Add(new Order
            {
                UserId = user.Id, CustomerEmail = user.Email, CustomerName = user.Name,
                ShippingAddress = "private shipping address", SerializedItems = "[]"
            });
            await context.SaveChangesAsync();
            return fixture;
        }

        public ApplicationDbContext Context() => new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite($"Data Source={DatabasePath};Pooling=False").Options);

        public Task<DemoCatalogExportResult> ExportAsync() => DemoCatalogExporter.ExportAsync(
            "Data Source=" + DatabasePath, Environment, OutputPath, Backups);

        public ValueTask DisposeAsync()
        {
            Directory.Delete(Root, recursive: true);
            return ValueTask.CompletedTask;
        }
    }

    private sealed class TestEnvironment(string root) : IWebHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "PetShopApp.Tests";
        public string ContentRootPath { get; set; } = root;
        public string WebRootPath { get; set; } = Path.Combine(root, "wwwroot");
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    }
}
