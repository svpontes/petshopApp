using System.Text.Json;

namespace PetShopApp.Data;

/// <summary>Contains only public catalog fields; account and order models are never serialized.</summary>
public sealed record DemoCatalogProduct(string Animal, string Category, string Name, string Description,
    string MoreInformation, decimal Price, int StockQuantity, string ImageUrl,
    string AvailableOptionsRaw, List<DemoCatalogVariant> Variants, string SecondaryImageUrlsRaw = "");

/// <summary>Preserves the regular price and available stock of one product option.</summary>
public sealed record DemoCatalogVariant(string Label, decimal Price, int StockQuantity);

/// <summary>Shares the manifest contract between catalog export and first-start initialization.</summary>
public static class DemoCatalogDocument
{
    internal static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static async Task<List<DemoCatalogProduct>> ReadAsync(Stream stream)
    {
        var products = await JsonSerializer.DeserializeAsync<List<DemoCatalogProduct>>(stream)
            ?? throw new InvalidOperationException("The demonstration catalog cannot be read.");
        Validate(products);
        return products;
    }

    /// <summary>Accepts any nonempty catalog, including products that share an illustrative image.</summary>
    public static void Validate(IReadOnlyCollection<DemoCatalogProduct> products)
    {
        if (products.Count == 0)
            throw new InvalidOperationException("The demonstration catalog must contain at least one product.");

        foreach (var product in products)
        {
            if (product is null || string.IsNullOrWhiteSpace(product.Name) ||
                string.IsNullOrWhiteSpace(product.Animal) || string.IsNullOrWhiteSpace(product.Category) ||
                string.IsNullOrWhiteSpace(product.ImageUrl) || product.Price < 0 || product.StockQuantity < 0 ||
                product.Variants is null || product.Variants.Any(variant => variant is null ||
                    string.IsNullOrWhiteSpace(variant.Label) || variant.Price < 0 || variant.StockQuantity < 0))
                throw new InvalidOperationException("A demonstration product has incomplete or invalid public fields.");

            if (product.Variants.Select(variant => variant.Label.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase).Count() != product.Variants.Count)
                throw new InvalidOperationException($"Product '{product.Name}' has duplicate variant labels.");
        }
    }
}
