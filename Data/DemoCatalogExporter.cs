using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace PetShopApp.Data;

/// <summary>Reports the public files prepared for review without exposing customer data.</summary>
public sealed record DemoCatalogExportResult(string OutputPath, int ProductCount, int VariantCount,
    IReadOnlyList<string> ImageFiles, string? BackupPath);

/// <summary>Reads an existing development catalog and prepares the versioned public manifest.</summary>
public static class DemoCatalogExporter
{
    public static async Task<DemoCatalogExportResult> ExportAsync(string connectionString,
        IWebHostEnvironment environment, string outputPath, string backupDirectory)
    {
        // Refuse the command before opening a database outside Development.
        if (!environment.IsDevelopment())
            throw new InvalidOperationException("Catalog export is available only in Development.");

        var source = new SqliteConnectionStringBuilder(connectionString);
        if (string.IsNullOrWhiteSpace(source.DataSource) || source.DataSource == ":memory:")
            throw new InvalidOperationException("Select an existing SQLite file before exporting.");
        source.DataSource = Path.GetFullPath(source.DataSource, environment.ContentRootPath);
        if (!File.Exists(source.DataSource))
            throw new FileNotFoundException("The selected catalog database does not exist.", source.DataSource);

        outputPath = Path.GetFullPath(outputPath, environment.ContentRootPath);
        if (!string.Equals(Path.GetExtension(outputPath), ".json", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(outputPath, source.DataSource, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Choose a separate .json destination for the public catalog.");

        // Opening in ReadOnly mode prevents database creation, migrations and accidental source writes.
        source.Mode = SqliteOpenMode.ReadOnly;
        source.Pooling = false;
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(source.ToString()).Options;
        await using var context = new ApplicationDbContext(options);
        var products = await context.Products.AsNoTracking().Include(item => item.AnimalType)
            .Include(item => item.ProductCategory).Include(item => item.Variants)
            .OrderBy(item => item.Id).ToListAsync();
        var webRoot = environment.WebRootPath ?? Path.Combine(environment.ContentRootPath, "wwwroot");
        var images = new SortedSet<string>(StringComparer.Ordinal);
        var manifest = new List<DemoCatalogProduct>();

        foreach (var product in products)
        {
            // Validate main and gallery files locally; no remote image requests or downloads are performed.
            var image = ResolveImage(product.ImageUrl, webRoot, images);
            var gallery = product.SecondaryImageUrls.Select(path => ResolveImage(path, webRoot, images));
            manifest.Add(new DemoCatalogProduct(
                product.AnimalType?.Name.Trim() ?? "",
                (product.ProductCategory?.Name ?? product.Category).Trim(), product.Name,
                product.Description ?? "", product.MoreInformation ?? "", product.Price,
                product.StockQuantity, image, product.AvailableOptionsRaw ?? "",
                product.Variants.OrderBy(variant => variant.Id)
                    .Select(variant => new DemoCatalogVariant(variant.Label, variant.Price, variant.StockQuantity)).ToList(),
                string.Join("\n", gallery)));
        }
        DemoCatalogDocument.Validate(manifest);
        var json = JsonSerializer.Serialize(manifest, DemoCatalogDocument.JsonOptions) + "\n";
        string? backupPath = null;

        // Validate the entire dataset before replacing anything; preserve an existing public manifest separately.
        if (!File.Exists(outputPath) || await File.ReadAllTextAsync(outputPath) != json)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
            var temporary = Path.Combine(Path.GetDirectoryName(outputPath)!, $".catalog-{Guid.NewGuid():N}.tmp");
            try
            {
                await File.WriteAllTextAsync(temporary, json, new UTF8Encoding(false));
                if (File.Exists(outputPath))
                {
                    Directory.CreateDirectory(backupDirectory);
                    backupPath = Path.Combine(backupDirectory,
                        $"catalog-{DateTime.UtcNow:yyyyMMdd-HHmmssfff}-{Guid.NewGuid():N}.json");
                    File.Copy(outputPath, backupPath);
                }
                File.Move(temporary, outputPath, overwrite: true);
            }
            finally
            {
                if (File.Exists(temporary))
                    File.Delete(temporary);
            }
        }

        return new(outputPath, manifest.Count, manifest.Sum(item => item.Variants.Count), images.ToArray(), backupPath);
    }

    /// <summary>Resolves actual filename casing and permits only existing files beneath wwwroot/images.</summary>
    private static string ResolveImage(string url, string webRoot, ISet<string> images)
    {
        var path = Uri.UnescapeDataString(url.Trim());
        if (!path.StartsWith('/'))
            path = "/" + path;
        if (!path.StartsWith("/images/", StringComparison.OrdinalIgnoreCase) || path.Contains('\\') ||
            path.IndexOfAny(['?', '#', '\0', ':', '*', '"', '<', '>', '|']) >= 0)
            throw new InvalidOperationException($"Use an existing local /images/... path: {url}");

        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Any(segment => segment is "." or ".."))
            throw new InvalidOperationException($"Image paths must stay inside wwwroot/images: {url}");
        var actualNames = new List<string>();
        var current = Path.GetFullPath(webRoot);
        foreach (var segment in segments)
        {
            var matches = Directory.EnumerateFileSystemEntries(current)
                .Where(entry => string.Equals(Path.GetFileName(entry), segment, StringComparison.OrdinalIgnoreCase)).ToArray();
            var match = matches.FirstOrDefault(entry => Path.GetFileName(entry) == segment)
                ?? (matches.Length == 1 ? matches[0] : null)
                ?? throw new FileNotFoundException($"The catalog image path does not resolve uniquely: {url}");
            if ((File.GetAttributes(match) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidOperationException($"Copy image files into the repository instead of using links: {url}");
            actualNames.Add(Path.GetFileName(match));
            current = match;
        }
        if (!File.Exists(current) || new FileInfo(current).Length == 0)
            throw new FileNotFoundException($"The catalog image is missing or empty: {url}");
        var relative = string.Join('/', actualNames);
        images.Add("wwwroot/" + relative);
        return "/" + relative;
    }
}
