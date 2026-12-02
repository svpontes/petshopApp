using Microsoft.EntityFrameworkCore;
using PetShopApp.Models;

namespace PetShopApp.Data;

/// <summary>Initializes an empty development catalog with versioned, fictional public sample data.</summary>
public static class DemoCatalogSeeder
{
    /// <summary>Inserts the complete dataset atomically, without augmenting or resetting an existing catalog.</summary>
    public static async Task SeedEmptyCatalogAsync(ApplicationDbContext context)
    {
        // Embed the public manifest so builds use the same sample data regardless of the working directory.
        await using var stream = typeof(DemoCatalogSeeder).Assembly
            .GetManifestResourceStream("PetShopApp.DemoCatalog.json")
            ?? throw new InvalidOperationException("The embedded demonstration catalog is missing.");
        var samples = await DemoCatalogDocument.ReadAsync(stream);
        await SeedEmptyCatalogAsync(context, samples);
    }

    /// <summary>Initializes a validated public dataset without imposing a fixed product count.</summary>
    public static async Task SeedEmptyCatalogAsync(
        ApplicationDbContext context, IReadOnlyCollection<DemoCatalogProduct> samples)
    {
        DemoCatalogDocument.Validate(samples);
        // Serialize the empty-catalog check with the insert so simultaneous starts cannot duplicate the sample.
        await using var transaction = await context.Database.BeginTransactionAsync();
        if (await context.Products.AnyAsync())
            return;

        // Match lookups by name instead of assuming the IDs generated on another contributor's computer.
        var animals = (await context.AnimalTypes.OrderBy(item => item.Id).ToListAsync())
            .GroupBy(item => item.Name.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);
        var categories = (await context.Categories.OrderBy(item => item.Id).ToListAsync())
            .GroupBy(item => item.Name.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);
        foreach (var name in samples.Select(item => item.Animal).Distinct())
        {
            if (animals.ContainsKey(name))
                continue;
            var animal = new AnimalType { Name = name };
            context.AnimalTypes.Add(animal);
            animals.Add(name, animal);
        }
        foreach (var name in samples.Select(item => item.Category).Distinct())
        {
            if (categories.ContainsKey(name))
                continue;
            var category = new Category { Name = name };
            context.Categories.Add(category);
            categories.Add(name, category);
        }
        await context.SaveChangesAsync();

        // Track the entire catalog as one batch; any database failure rolls back every new sample row.
        context.Products.AddRange(samples.Select(item => new Product
        {
            Name = item.Name, Description = item.Description, MoreInformation = item.MoreInformation,
            AnimalTypeId = animals[item.Animal].Id, CategoryId = categories[item.Category].Id,
            Category = item.Category, Price = item.Price, StockQuantity = item.StockQuantity,
            ImageUrl = item.ImageUrl, AvailableOptionsRaw = item.AvailableOptionsRaw,
            SecondaryImageUrlsRaw = item.SecondaryImageUrlsRaw ?? "",
            Variants = item.Variants.Select(variant => new ProductVariant
            {
                Label = variant.Label, Price = variant.Price, StockQuantity = variant.StockQuantity
            }).ToList()
        }));
        await context.SaveChangesAsync();
        await transaction.CommitAsync();
    }
}
