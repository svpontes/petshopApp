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
    /// Lists products matching both the optional category and animal filters.
    /// An empty animal filter and null category include the complete catalog.
    /// </summary>
    public async Task<List<Product>> GetCatalogProductsAsync(
        int? categoryId = null, string? animalTypeName = null)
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
        return await query
            .OrderBy(product => product.Name)
            .ThenBy(product => product.Id)
            .ToListAsync();
    }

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
