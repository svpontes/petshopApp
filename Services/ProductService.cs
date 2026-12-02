using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PetShopApp.Data;
using PetShopApp.Models;

namespace PetShopApp.Services;

/// <summary>
/// Provides read-only catalog queries with a fresh context per operation.
/// </summary>
public sealed class ProductService(
    IDbContextFactory<ApplicationDbContext> dbContextFactory)
{
    /// <summary>
    /// Lists products matching the optional category, animal and text filters.
    /// Empty filters include the complete catalog; text searches names and descriptions.
    /// </summary>
    public async Task<List<Product>> GetCatalogProductsAsync(
        int? categoryId = null, string? animalTypeName = null, string? searchTerm = null)
    {
        await using var db =
            await dbContextFactory.CreateDbContextAsync();

        // Load related data before disposing the database context.
        IQueryable<Product> query = db.Products
            .AsNoTracking()
            .Include(product => product.AnimalType)
            .Include(product => product.ProductCategory)
            .Include(product => product.Variants);

        // Filter using the category relationship.
        if (categoryId is int selectedCategoryId)
        {
            query = query.Where(product =>
                product.CategoryId == selectedCategoryId);
        }

        // Use the animal relationship, so misleading product names cannot affect classification.
        if (!string.IsNullOrWhiteSpace(animalTypeName))
        {
            var normalizedAnimal = animalTypeName.Trim().ToUpperInvariant();
            query = query.Where(product => product.AnimalType.Name.Trim().ToUpper() == normalizedAnimal);
        }

        // Keep the result order consistent, including duplicate names.
        var products = await query
            .OrderBy(product => product.Name)
            .ThenBy(product => product.Id)
            .ToListAsync();

        // Filter the current small catalog in .NET so case and accented characters follow
        // the same rules across names and descriptions, including non-ASCII text in SQLite.
        var terms = searchTerm?.Split((char[]?)null,
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];
        return terms.Length == 0 ? products : products.Where(product => terms.All(term =>
            ContainsSearchText(product.Name, term) || ContainsSearchText(product.Description, term)))
            .ToList();
    }

    /// <summary>Match literal partial words without treating input as SQL or a wildcard pattern.</summary>
    private static bool ContainsSearchText(string? value, string term) =>
        CultureInfo.InvariantCulture.CompareInfo.IndexOf(value ?? "", term,
            CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;

    /// <summary>Lists saved animal types for catalog filters on desktop and mobile.</summary>
    public async Task<List<AnimalType>> GetAnimalTypesAsync()
    {
        await using var db = await dbContextFactory.CreateDbContextAsync();
        return await db.AnimalTypes.AsNoTracking()
            .OrderBy(animal => animal.Name).ThenBy(animal => animal.Id)
            .ToListAsync();
    }

    /// <summary>
    /// Lists categories alphabetically for catalog filters.
    /// </summary>
    public async Task<List<Category>> GetCategoriesAsync()
    {
        await using var db =
            await dbContextFactory.CreateDbContextAsync();

        return await db.Categories
            .AsNoTracking()
            .OrderBy(category => category.Name)
            .ThenBy(category => category.Id)
            .ToListAsync();
    }

    /// <summary>
    /// Returns a product with its category and variants.
    /// Returns null when the requested product does not exist.
    /// </summary>
    public async Task<Product?> GetProductByIdAsync(int productId)
    {
        await using var db =
            await dbContextFactory.CreateDbContextAsync();

        return await db.Products
            .AsNoTracking()
            .Include(product => product.ProductCategory)
            .Include(product => product.Variants)
            .SingleOrDefaultAsync(product =>
                product.Id == productId);
    }
}
