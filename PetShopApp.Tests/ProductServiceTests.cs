using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using PetShopApp.Data;
using PetShopApp.Models;
using PetShopApp.Services;

namespace PetShopApp.Tests;

/// <summary>
/// Exercises real SQLite queries in a separate in-memory database for every test.
/// These tests do not open application databases or run the application seeder.
/// </summary>
public sealed class ProductServiceTests
{
    /// <summary>Search supports partial words, outer whitespace and different letter case.</summary>
    [Theory]
    [InlineData("ALPHA", "Alpha Food")]
    [InlineData("food", "Alpha Food|Gamma Food")]
    [InlineData("  COLL  ", "Beta Collar")]
    [InlineData("delta unass", "Delta Unassigned")]
    public async Task GetCatalogProductsAsync_SearchesProductNames(string text, string expected)
    {
        await using var database = await TestDatabase.CreateAsync();
        var products = await database.Service.GetCatalogProductsAsync(searchTerm: text);
        Assert.Equal(expected.Split('|'), products.Select(product => product.Name));
    }

    /// <summary>Different words can match a name and a description without broadening the results.</summary>
    [Fact]
    public async Task GetCatalogProductsAsync_SearchesDescriptionsAndCombinesWords()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using (var db = database.Factory.CreateDbContext())
        {
            var collar = await db.Products.SingleAsync(product => product.Name == "Beta Collar");
            collar.Description = "Soft adjustable collar for cats.";
            await db.SaveChangesAsync();
        }

        var products = await database.Service.GetCatalogProductsAsync(searchTerm: "beta SOFT");
        Assert.Equal("Beta Collar", Assert.Single(products).Name);
        Assert.Equal("Beta Collar", Assert.Single(await database.Service
            .GetCatalogProductsAsync(searchTerm: "adjust")).Name);
    }

    /// <summary>Text must narrow the relationship-based filters instead of replacing either one.</summary>
    [Theory]
    [InlineData(1, "dog", "food", "Alpha Food")]
    [InlineData(1, "cat", "food", "Gamma Food")]
    [InlineData(2, "cat", "collar", "Beta Collar")]
    [InlineData(2, "dog", "collar", "")]
    public async Task GetCatalogProductsAsync_CombinesSearchAnimalAndCategory(
        int category, string animal, string text, string expected)
    {
        await using var database = await TestDatabase.CreateAsync();
        var products = await database.Service.GetCatalogProductsAsync(category, animal, text);
        Assert.Equal(expected.Split('|', StringSplitOptions.RemoveEmptyEntries),
            products.Select(product => product.Name));
    }

    /// <summary>Accented names and descriptions remain discoverable without typing diacritics.</summary>
    [Fact]
    public async Task GetCatalogProductsAsync_SearchesAccentedCatalogText()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using (var db = database.Factory.CreateDbContext())
        {
            var product = await db.Products.SingleAsync(product => product.Name == "Alpha Food");
            product.Name = "Ração Premium";
            product.Description = "Nutrição diária";
            await db.SaveChangesAsync();
        }

        var products = await database.Service.GetCatalogProductsAsync(searchTerm: "RACAO diaria");
        Assert.Equal("Ração Premium", Assert.Single(products).Name);
    }

    /// <summary>Clearing text restores the selected animal/category intersection.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t \n ")]
    public async Task GetCatalogProductsAsync_BlankSearchKeepsOtherFilters(string? text)
    {
        await using var database = await TestDatabase.CreateAsync();
        var products = await database.Service.GetCatalogProductsAsync(1, "cat", text);
        Assert.Equal("Gamma Food", Assert.Single(products).Name);
    }

    /// <summary>Wildcards and SQL-shaped input are ordinary search text, not query syntax.</summary>
    [Theory]
    [InlineData("%")]
    [InlineData("_")]
    [InlineData("' OR 1=1 --")]
    public async Task GetCatalogProductsAsync_TreatsSearchAsLiteralText(string text)
    {
        await using var database = await TestDatabase.CreateAsync();
        Assert.Empty(await database.Service.GetCatalogProductsAsync(searchTerm: text));
        Assert.Equal(4, (await database.Service.GetCatalogProductsAsync()).Count);
    }

    /// <summary>Search results retain ordered product and variant data needed by cards and Quick Add.</summary>
    [Fact]
    public async Task GetCatalogProductsAsync_SearchPreservesOrderingRelationsPricesAndVariants()
    {
        await using var database = await TestDatabase.CreateAsync();
        var products = await database.Service.GetCatalogProductsAsync(searchTerm: "food");
        Assert.Equal(new[] { "Alpha Food", "Gamma Food" }, products.Select(product => product.Name));
        var alpha = products[0];
        Assert.Equal("Dog", alpha.AnimalType.Name);
        Assert.Equal("Food", alpha.ProductCategory!.Name);
        Assert.Equal(10m, alpha.Price);
        Assert.Equal(0, alpha.StockQuantity);
        Assert.Equal(new[] { 12m, 30m }, alpha.Variants.OrderBy(variant => variant.Price).Select(variant => variant.Price));
    }

    /// <summary>Animal lookup options are available even when no product is assigned to them.</summary>
    [Fact]
    public async Task GetAnimalTypesAsync_ReturnsSavedTypesAlphabetically()
    {
        await using var database = await TestDatabase.CreateAsync(seedProducts: false);
        Assert.Equal(new[] { "Cat", "Dog" },
            (await database.Service.GetAnimalTypesAsync()).Select(animal => animal.Name));
    }

    /// <summary>Header slugs match the saved animal relationship across letter case and outer spaces.</summary>
    [Theory]
    [InlineData("dog", 1, "Alpha Food|Delta Unassigned")]
    [InlineData("cat", 2, "Beta Collar|Gamma Food")]
    [InlineData(" DOG ", 1, "Alpha Food|Delta Unassigned")]
    [InlineData("cAt", 2, "Beta Collar|Gamma Food")]
    public async Task GetCatalogProductsAsync_FiltersByAnimal(string animal, int animalId, string names)
    {
        await using var database = await TestDatabase.CreateAsync();
        var products = await database.Service.GetCatalogProductsAsync(animalTypeName: animal);
        Assert.Equal(names.Split('|'), products.Select(product => product.Name));
        Assert.All(products, product =>
        {
            Assert.Equal(animalId, product.AnimalTypeId);
            Assert.Equal(animalId, product.AnimalType.Id);
        });
    }

    /// <summary>Category selection narrows the chosen animal; an empty intersection stays empty.</summary>
    [Theory]
    [InlineData("dog", 1, "Alpha Food")]
    [InlineData("cat", 1, "Gamma Food")]
    [InlineData("cat", 2, "Beta Collar")]
    [InlineData("dog", 2, "")]
    public async Task GetCatalogProductsAsync_CombinesAnimalAndCategory(string animal, int category, string expected)
    {
        await using var database = await TestDatabase.CreateAsync();
        var products = await database.Service.GetCatalogProductsAsync(category, animal);
        Assert.Equal(expected.Split('|', StringSplitOptions.RemoveEmptyEntries), products.Select(product => product.Name));
    }

    /// <summary>An unknown animal must not silently display products for other animals.</summary>
    [Fact]
    public async Task GetCatalogProductsAsync_UnknownAnimalReturnsNoProducts()
    {
        await using var database = await TestDatabase.CreateAsync();
        Assert.Empty(await database.Service.GetCatalogProductsAsync(animalTypeName: "unicorn"));
    }

    /// <summary>Clearing the animal dropdown restores the complete catalog.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task GetCatalogProductsAsync_EmptyAnimalIncludesAllTypes(string animal)
    {
        await using var database = await TestDatabase.CreateAsync();
        Assert.Equal(4, (await database.Service.GetCatalogProductsAsync(animalTypeName: animal)).Count);
    }

    /// <summary>Product titles cannot reclassify an item that belongs to a different animal.</summary>
    [Fact]
    public async Task GetCatalogProductsAsync_UsesAnimalRelationshipInsteadOfProductName()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using (var db = database.Factory.CreateDbContext())
        {
            var collar = await db.Products.SingleAsync(product => product.Name == "Beta Collar");
            collar.Name = "Dog branded collar";
            await db.SaveChangesAsync();
        }
        Assert.DoesNotContain(await database.Service.GetCatalogProductsAsync(animalTypeName: "dog"),
            product => product.Name == "Dog branded collar");
        Assert.Contains(await database.Service.GetCatalogProductsAsync(animalTypeName: "cat"),
            product => product.Name == "Dog branded collar");
    }

    /// <summary>Completing menu lookups is repeatable and preserves existing IDs and catalog rows.</summary>
    [Fact]
    public async Task ProductSeeder_CompletesMissingAnimalsWithoutReplacingExistingData()
    {
        await using var database = await TestDatabase.CreateAsync(useMigrations: true);
        await using var db = database.Factory.CreateDbContext();
        db.AnimalTypes.AddRange(new AnimalType { Id = 30, Name = "Horse" },
            new AnimalType { Id = 50, Name = "Ferret" });
        await db.SaveChangesAsync();

        await ProductSeeder.SeedAsync(db);
        await ProductSeeder.SeedAsync(db);

        var animals = await db.AnimalTypes.AsNoTracking().ToListAsync();
        Assert.Equal(8, animals.Count);
        Assert.Equal(1, animals.Single(animal => animal.Name == "Dog").Id);
        Assert.Equal(2, animals.Single(animal => animal.Name == "Cat").Id);
        Assert.Equal(30, animals.Single(animal => animal.Name == "Horse").Id);
        Assert.Equal(50, animals.Single(animal => animal.Name == "Ferret").Id);
        Assert.Equal(new[] { "Bird", "Cat", "Dog", "Ferret", "Horse", "Pig", "Rabbit", "Sheep" },
            animals.Select(animal => animal.Name).OrderBy(name => name));
        Assert.Equal(new[] { "Alpha Food", "Beta Collar", "Delta Unassigned", "Gamma Food" },
            (await database.Service.GetCatalogProductsAsync()).Select(product => product.Name));
        Assert.Equal(10m, (await db.Products.SingleAsync(product => product.Name == "Alpha Food")).Price);
        Assert.Equal(2, await db.ProductVariants.CountAsync());
    }

    [Fact]
    public async Task GetCategoriesAsync_ReturnsAlphabeticalCategories()
    {
        await using var database = await TestDatabase.CreateAsync();

        // The context model supplies these three lookup categories.
        var categories = await database.Service.GetCategoriesAsync();

        Assert.Equal(
            new[] { "Accessories", "Food", "Toys" },
            categories.Select(category => category.Name));
    }

    [Fact]
    public async Task GetCatalogProductsAsync_IncludesUncategorizedProductsWhenUnfiltered()
    {
        await using var database = await TestDatabase.CreateAsync();

        var products = await database.Service.GetCatalogProductsAsync();

        Assert.Equal(
            new[] { "Alpha Food", "Beta Collar", "Delta Unassigned", "Gamma Food" },
            products.Select(product => product.Name));
        Assert.Contains(products, product => product.CategoryId is null);

        // Catalog reads return regular prices; the promotion is calculated elsewhere.
        Assert.Equal(10m, products[0].Price);
    }

    [Fact]
    public async Task GetCatalogProductsAsync_FiltersByRelationshipInsteadOfLegacyText()
    {
        await using var database = await TestDatabase.CreateAsync();

        var products = await database.Service.GetCatalogProductsAsync(categoryId: 1);

        Assert.Equal(new[] { "Alpha Food", "Gamma Food" },
            products.Select(product => product.Name));
        Assert.All(products, product => Assert.Equal(1, product.CategoryId));

        // The collar deliberately has legacy text "Food", but belongs to Accessories.
        Assert.DoesNotContain(products, product => product.Name == "Beta Collar");
        Assert.All(products, product => Assert.Equal("Food", product.ProductCategory?.Name));
    }

    [Fact]
    public async Task GetCatalogProductsAsync_ReturnsEmptyWhenNoProductsMatch()
    {
        await using var database = await TestDatabase.CreateAsync();

        // Toys exists but has no products; the second category does not exist.
        Assert.Empty(await database.Service.GetCatalogProductsAsync(categoryId: 3));
        Assert.Empty(await database.Service.GetCatalogProductsAsync(categoryId: int.MaxValue));
    }

    [Fact]
    public async Task GetProductByIdAsync_LoadsCategoryAndVariants()
    {
        await using var database = await TestDatabase.CreateAsync();
        var catalog = await database.Service.GetCatalogProductsAsync(categoryId: 1);
        var productId = catalog.Single(product => product.Name == "Alpha Food").Id;

        // The related entities must remain available after the service context is disposed.
        var product = await database.Service.GetProductByIdAsync(productId);

        Assert.NotNull(product);
        Assert.Equal("Food", product.ProductCategory?.Name);
        Assert.Equal(2, product.Variants.Count);
        Assert.Contains(product.Variants,
            variant => variant.Label == "2.2 lb" && variant.Price == 12m);
    }

    [Fact]
    public async Task GetProductByIdAsync_ReturnsNullForAMissingProduct()
    {
        await using var database = await TestDatabase.CreateAsync();

        Assert.Null(await database.Service.GetProductByIdAsync(int.MaxValue));
    }

    [Fact]
    public async Task EmptyCatalog_ReturnsEmptyCollectionsAndNoProduct()
    {
        await using var database = await TestDatabase.CreateAsync(seedProducts: false);

        // Remove lookup categories to exercise a catalog with no category records either.
        await using (var db = database.Factory.CreateDbContext())
        {
            db.Categories.RemoveRange(await db.Categories.ToListAsync());
            await db.SaveChangesAsync();
        }

        Assert.Empty(await database.Service.GetCategoriesAsync());
        Assert.Empty(await database.Service.GetCatalogProductsAsync());
        Assert.Null(await database.Service.GetProductByIdAsync(1));
    }

    /// <summary>
    /// Keeps SQLite alive while allowing the service to create independent contexts.
    /// </summary>
    private sealed class TestDatabase : IAsyncDisposable
    {
        private readonly SqliteConnection connection;
        public TestContextFactory Factory { get; }
        public ProductService Service { get; }

        private TestDatabase(SqliteConnection connection)
        {
            this.connection = connection;
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlite(connection)
                .Options;
            Factory = new TestContextFactory(options);
            Service = new ProductService(Factory);
        }

        public static async Task<TestDatabase> CreateAsync(bool seedProducts = true, bool useMigrations = false)
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync();
            var database = new TestDatabase(connection);

            await using var db = database.Factory.CreateDbContext();
            if (useMigrations) await db.Database.MigrateAsync();
            else await db.Database.EnsureCreatedAsync();

            if (seedProducts)
            {
                // Animal types and categories are supplied by the context's model seed.
                db.Products.AddRange(
                    new Product
                    {
                        Name = "Alpha Food", AnimalTypeId = 1, CategoryId = 1,
                        Category = "Food", Price = 10m,
                        Variants =
                        [
                            new ProductVariant { Label = "2.2 lb", Price = 12m },
                            new ProductVariant { Label = "11 lb", Price = 30m }
                        ]
                    },
                    new Product
                    {
                        Name = "Beta Collar", AnimalTypeId = 2, CategoryId = 2,
                        Category = "Food", Price = 20m
                    },
                    new Product
                    {
                        Name = "Delta Unassigned", AnimalTypeId = 1,
                        CategoryId = null, Price = 25m
                    },
                    new Product
                    {
                        Name = "Gamma Food", AnimalTypeId = 2, CategoryId = 1,
                        Category = "Food", Price = 30m
                    });
                await db.SaveChangesAsync();
            }

            return database;
        }

        public ValueTask DisposeAsync() => connection.DisposeAsync();
    }

    /// <summary>
    /// Creates a new context for each service operation using the isolated connection.
    /// </summary>
    private sealed class TestContextFactory(
        DbContextOptions<ApplicationDbContext> options)
        : IDbContextFactory<ApplicationDbContext>
    {
        public ApplicationDbContext CreateDbContext() => new(options);

        public Task<ApplicationDbContext> CreateDbContextAsync(
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(CreateDbContext());
        }
    }
}
