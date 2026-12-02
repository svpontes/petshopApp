using Microsoft.EntityFrameworkCore;
using PetShopApp.Models;

namespace PetShopApp.Data
{
    public static class ProductSeeder
    {
        // Keep legacy callers unchanged; application startup opts into the demo only in Development.
        public static async Task SeedAsync(
            ApplicationDbContext context, bool includeDemonstrationCatalog = false)
        {
            await context.Database.MigrateAsync();

            // Migrations already seed Dog and Cat; add only missing menu animals on existing databases.
            var existingAnimals = (await context.AnimalTypes.Select(animal => animal.Name).ToListAsync())
                .Select(name => name.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var missingAnimals = new[] { "Dog", "Cat", "Horse", "Rabbit", "Bird", "Sheep", "Pig" }
                .Where(name => !existingAnimals.Contains(name))
                .Select(name => new AnimalType { Name = name }).ToArray();

            if (missingAnimals.Length > 0)
            {
                context.AnimalTypes.AddRange(missingAnimals);
                await context.SaveChangesAsync();
            }

            if (!await context.Categories.AnyAsync())
            {
                context.Categories.AddRange(
                    new Category { Name = "Food" },
                    new Category { Name = "Accessories" },
                    new Category { Name = "Toys" }
                );

                await context.SaveChangesAsync();
            }

            if (!await context.Products.AnyAsync())
            {
                // A new local checkout receives the shared catalog, while populated databases are preserved.
                if (includeDemonstrationCatalog)
                {
                    await DemoCatalogSeeder.SeedEmptyCatalogAsync(context);
                    return;
                }

                var dog = await context.AnimalTypes
                    .FirstAsync(a => a.Name.Trim().ToUpper() == "DOG");

                var cat = await context.AnimalTypes
                    .FirstAsync(a => a.Name.Trim().ToUpper() == "CAT");

                var food = await context.Categories
                    .FirstAsync(c => c.Name == "Food");

                var accessories = await context.Categories
                    .FirstAsync(c => c.Name == "Accessories");

                context.Products.AddRange(
                    new Product
                    {
                        Name = "Cat Food",
                        Description = "Food for adult cats.",
                        AnimalTypeId = cat.Id,
                        CategoryId = food.Id,
                        Category = "Food",
                        Price = 34.99m,
                        ImageUrl = "/images/cat-food.jpg"
                    },
                    new Product
                    {
                        Name = "Cat Collar",
                        Description = "A cool collar for your cat!",
                        AnimalTypeId = cat.Id,
                        CategoryId = accessories.Id,
                        Category = "Accessories",
                        Price = 12.99m,
                        ImageUrl = "/images/cat-collar.jpg"
                    }
                );

                await context.SaveChangesAsync();
            }
        }
    }
}
