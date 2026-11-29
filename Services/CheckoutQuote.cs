using Microsoft.EntityFrameworkCore;
using PetShopApp.Models;

namespace PetShopApp.Services;

/// <summary>Immutable server-calculated values displayed before a customer places an order.</summary>
public sealed record CheckoutQuote(IReadOnlyList<CheckoutQuoteLine> Items)
{
    public decimal Total => Items.Sum(item => item.Subtotal);
}

/// <summary>A selected option and quantity priced from the current database catalog.</summary>
public sealed record CheckoutQuoteLine(
    int ProductId, string ProductName, string ImageUrl, string Size, int Quantity, decimal UnitPrice)
{
    public decimal Subtotal => checked(UnitPrice * Quantity);
}

/// <summary>Returns updated amounts without placing an order or reserving inventory.</summary>
public sealed class OrderPriceChangedException(CheckoutQuote currentQuote)
    : InvalidOperationException("Prices changed. Review the updated summary before placing your order.")
{
    public CheckoutQuote CurrentQuote { get; } = currentQuote;
}

public partial class OrderService
{
    /// <summary>Prices the selected lines without requiring completed contact fields or writing data.</summary>
    public async Task<CheckoutQuote> GetCheckoutQuoteAsync(IReadOnlyCollection<CreateOrderLine>? items)
    {
        if (!await _authService.IsAuthorizedAsync())
            throw new UnauthorizedAccessException("Please sign in again.");
        var customer = _authService.CurrentUser;
        var errors = ValidateOrderLines(items);
        if (errors.Count > 0)
            throw new ArgumentException(string.Join(" ", errors), nameof(items));

        // Copy selections before awaiting the database so later UI edits cannot change this request.
        var lines = items!.Select(item => new CreateOrderLine
        {
            ProductId = item.ProductId, Size = item.Size ?? "", Quantity = item.Quantity
        }).ToArray();
        var ids = lines.Select(line => line.ProductId).Distinct().ToArray();
        await using var db = await _dbFactory.CreateDbContextAsync();
        var products = await db.Products.AsNoTracking().Include(product => product.Variants)
            .Where(product => ids.Contains(product.Id)).ToListAsync();
        var quote = BuildCheckoutQuote(lines, products);
        if (!ReferenceEquals(_authService.CurrentUser, customer))
            throw new UnauthorizedAccessException("Your login session has changed.");
        return quote;
    }

    /// <summary>Uses the same option validation and unit-price rules as order creation.</summary>
    private static CheckoutQuote BuildCheckoutQuote(
        IEnumerable<CreateOrderLine> selectedItems, IEnumerable<Product> products)
    {
        var lines = selectedItems.ToArray();
        var byId = products.ToDictionary(product => product.Id);
        var quoted = lines.Select(line =>
        {
            var regularPrice = ResolveRegularUnitPrice(line, byId);
            var product = byId[line.ProductId];
            return new CheckoutQuoteLine(product.Id, product.Name, product.ImageUrl,
                line.Size ?? "", line.Quantity, StorePromotion.GetSaleUnitPrice(regularPrice));
        }).ToArray();

        // Distinct CSV labels share stock; priced variants have separate physical pools.
        foreach (var productLines in lines.GroupBy(line => line.ProductId))
        {
            var product = byId[productLines.Key];
            foreach (var pool in productLines.GroupBy(line => product.Variants.Count > 0 ? line.Size : ""))
            {
                if (pool.Sum(line => (long)line.Quantity) > ProductStock.Quantity(product, pool.First().Size))
                    throw new StockUnavailableException(
                        $"Not enough stock for {product.Name}. Please review your bag.");
            }
        }
        return new CheckoutQuote(Array.AsReadOnly(quoted));
    }

    /// <summary>Validates selection structure before any catalog query or transaction writes.</summary>
    private static List<string> ValidateOrderLines(IReadOnlyCollection<CreateOrderLine>? items)
    {
        var errors = new List<string>();
        if (items is null || items.Count == 0)
        {
            errors.Add("The order must contain at least one item.");
            return errors;
        }
        foreach (var item in items)
        {
            if (item is null || item.ProductId <= 0)
                errors.Add("Invalid product.");
            else if (item.Quantity <= 0)
                errors.Add("Product quantity must be greater than zero.");
        }
        return errors;
    }

    /// <summary>Resolves the selected option from trusted catalog data, never from submitted prices.</summary>
    private static decimal ResolveRegularUnitPrice(CreateOrderLine item, IReadOnlyDictionary<int, Product> products)
    {
        if (!products.TryGetValue(item.ProductId, out var product))
            throw new InvalidOperationException($"Product {item.ProductId} does not exist.");

        decimal price;
        if (product.Variants.Count > 0)
        {
            var variant = product.Variants.FirstOrDefault(variant =>
                variant.ProductId == product.Id && variant.Label == item.Size);
            if (variant is null)
                throw new InvalidOperationException($"Invalid variant for product {product.Id}.");
            price = variant.Price;
        }
        else
        {
            if (product.AvailableSizes.Count > 0 && !product.AvailableSizes.Contains(item.Size))
                throw new InvalidOperationException($"Invalid option for product {product.Id}.");
            if (product.AvailableSizes.Count == 0 && !string.IsNullOrWhiteSpace(item.Size))
                throw new InvalidOperationException($"Product {product.Id} has no options.");
            price = product.Price;
        }
        if (price < 0)
            throw new InvalidOperationException($"Product {product.Id} has an invalid price.");
        return price;
    }
}
