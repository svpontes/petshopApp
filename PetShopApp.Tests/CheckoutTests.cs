using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PetShopApp.Components.Pages;
using PetShopApp.Data;
using PetShopApp.Models;
using PetShopApp.Services;

namespace PetShopApp.Tests;

/// <summary>Verifies authoritative checkout summaries, explicit repricing and historical phone storage.</summary>
public sealed class CheckoutTests
{
    /// <summary>Loading a summary uses current prices without creating orders or reserving stock.</summary>
    [Theory]
    [InlineData("plain", 1800, 3600)]
    [InlineData("variant", 2696, 5392)]
    [InlineData("csv", 1080, 2160)]
    public async Task Quote_UsesCatalogOptionPricesWithoutWrites(string kind, int unitCents, int totalCents)
    {
        await using var setup = await CheckoutDatabase.CreateAsync();
        await using var scope = await setup.CustomerScopeAsync();
        var line = setup.Line(kind, 2);
        var quote = await Service(scope).GetCheckoutQuoteAsync([line]);
        var item = Assert.Single(quote.Items);
        Assert.Equal(line.ProductId, item.ProductId);
        Assert.Equal(line.Size, item.Size);
        Assert.Equal(2, item.Quantity);
        Assert.Equal(unitCents / 100m, item.UnitPrice);
        Assert.Equal(totalCents / 100m, quote.Total);
        await setup.AssertNoOrderOrStockChangesAsync();
    }

    /// <summary>Quotes cannot bypass the same account boundary used by order creation.</summary>
    [Fact]
    public async Task Quote_RejectsAnonymousCallsWithoutWrites()
    {
        await using var setup = await CheckoutDatabase.CreateAsync();
        await using var scope = setup.Provider.CreateAsyncScope();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            Service(scope).GetCheckoutQuoteAsync([setup.Line("plain", 1)]));
        await setup.AssertNoOrderOrStockChangesAsync();
    }

    /// <summary>Unavailable selections cannot produce a purchasable summary.</summary>
    [Theory]
    [InlineData("empty")]
    [InlineData("null-list")]
    [InlineData("null-line")]
    [InlineData("zero")]
    [InlineData("missing-product")]
    [InlineData("missing-option")]
    [InlineData("shared-stock")]
    public async Task Quote_RejectsInvalidSelectionsWithoutWrites(string scenario)
    {
        await using var setup = await CheckoutDatabase.CreateAsync();
        await using var scope = await setup.CustomerScopeAsync();
        IReadOnlyCollection<CreateOrderLine>? lines = scenario switch
        {
            "empty" => [],
            "null-list" => null,
            "null-line" => [null!],
            "zero" => [setup.Line("plain", 0)],
            "missing-product" => [new() { ProductId = int.MaxValue, Quantity = 1 }],
            "missing-option" => [new() { ProductId = setup.FoodId, Size = "unknown", Quantity = 1 }],
            "shared-stock" => [new() { ProductId = setup.ShirtId, Size = "S", Quantity = 4 },
                               new() { ProductId = setup.ShirtId, Size = "M", Quantity = 4 }],
            _ => throw new ArgumentOutOfRangeException(nameof(scenario))
        };
        var error = await Record.ExceptionAsync(() => Service(scope).GetCheckoutQuoteAsync(lines));
        Assert.NotNull(error);
        if (scenario is "empty" or "null-list" or "null-line" or "zero")
            Assert.IsType<ArgumentException>(error);
        else if (scenario == "shared-stock") Assert.IsType<StockUnavailableException>(error);
        else Assert.IsType<InvalidOperationException>(error);
        await setup.AssertNoOrderOrStockChangesAsync();
    }

    /// <summary>Both increases and decreases require another explicit confirmation before saving.</summary>
    [Theory]
    [InlineData(false, 24.00, 21.60)]
    [InlineData(false, 15.00, 13.50)]
    [InlineData(true, 40.00, 36.00)]
    [InlineData(true, 25.00, 22.50)]
    public async Task Submission_PriceChangeReturnsNewQuoteAndOnlyAConfirmedRetryCreatesOrder(
        bool variant, double newPrice, double expectedUnit)
    {
        await using var setup = await CheckoutDatabase.CreateAsync();
        await using var scope = await setup.CustomerScopeAsync();
        var service = Service(scope);
        var displayed = await service.GetCheckoutQuoteAsync([setup.Line(variant ? "variant" : "plain", 2)]);
        await setup.ChangePriceAsync(variant, (decimal)newPrice);

        var error = await Assert.ThrowsAsync<OrderPriceChangedException>(() =>
            service.CreateOrderAsync(Request(displayed)));
        Assert.Equal((decimal)expectedUnit, Assert.Single(error.CurrentQuote.Items).UnitPrice);
        Assert.Equal((decimal)expectedUnit * 2, error.CurrentQuote.Total);
        await setup.AssertNoOrderOrStockChangesAsync();

        // A separate request represents the customer's second click after reviewing the new amount.
        var id = await service.CreateOrderAsync(Request(error.CurrentQuote));
        await using var db = setup.NewContext();
        var saved = Assert.Single(await db.Orders.AsNoTracking().ToListAsync());
        Assert.Equal(id, saved.Id);
        Assert.Equal(error.CurrentQuote.Total, saved.TotalAmount);
        Assert.Equal((decimal)expectedUnit, Assert.Single(saved.OrderItems).Price);
    }

    /// <summary>Equal totals cannot hide a higher price on one line and a lower price on another.</summary>
    [Fact]
    public async Task Submission_RequiresReconfirmationWhenLinePricesChangeButTotalStaysEqual()
    {
        await using var setup = await CheckoutDatabase.CreateAsync();
        await using var scope = await setup.CustomerScopeAsync();
        var service = Service(scope);
        var quote = await service.GetCheckoutQuoteAsync([setup.Line("plain", 1), setup.Line("other", 1)]);
        Assert.Equal(27m, quote.Total);
        await using (var db = setup.NewContext())
            await db.Products.Where(item => item.Id == setup.PlainId || item.Id == setup.OtherId)
                .ExecuteUpdateAsync(update => update.SetProperty(item => item.Price, 15m));

        var error = await Assert.ThrowsAsync<OrderPriceChangedException>(() => service.CreateOrderAsync(Request(quote)));
        Assert.Equal(27m, error.CurrentQuote.Total);
        Assert.All(error.CurrentQuote.Items, line => Assert.Equal(13.50m, line.UnitPrice));
        await setup.AssertNoOrderOrStockChangesAsync();
    }

    /// <summary>Comparison values can reject stale requests but cannot invent a charge amount.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Submission_RejectsForgedTotalOrUnitPrice(bool forgeUnit)
    {
        await using var setup = await CheckoutDatabase.CreateAsync();
        await using var scope = await setup.CustomerScopeAsync();
        var service = Service(scope);
        var request = Request(await service.GetCheckoutQuoteAsync([setup.Line("plain", 1)]));
        if (forgeUnit) request.Items[0].ExpectedUnitPrice = 0.01m;
        else request.ExpectedTotal = 0.01m;

        var error = await Assert.ThrowsAsync<OrderPriceChangedException>(() => service.CreateOrderAsync(request));
        Assert.Equal(18m, error.CurrentQuote.Total);
        await setup.AssertNoOrderOrStockChangesAsync();
    }

    /// <summary>Repeated catalog changes must not be accepted by reusing a previously updated summary.</summary>
    [Fact]
    public async Task Submission_RechecksPricesAgainOnEveryRetry()
    {
        await using var setup = await CheckoutDatabase.CreateAsync();
        await using var scope = await setup.CustomerScopeAsync();
        var service = Service(scope);
        var original = await service.GetCheckoutQuoteAsync([setup.Line("plain", 1)]);
        await setup.ChangePriceAsync(false, 30m);
        var first = await Assert.ThrowsAsync<OrderPriceChangedException>(() => service.CreateOrderAsync(Request(original)));
        await setup.ChangePriceAsync(false, 40m);
        var second = await Assert.ThrowsAsync<OrderPriceChangedException>(() => service.CreateOrderAsync(Request(first.CurrentQuote)));
        Assert.Equal(36m, second.CurrentQuote.Total);
        await setup.AssertNoOrderOrStockChangesAsync();
    }

    /// <summary>A valid quote does not reserve inventory or guarantee a later stock check will pass.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Submission_RejectsStockThatDisappearedAfterTheQuote(bool variant)
    {
        await using var setup = await CheckoutDatabase.CreateAsync();
        await using var scope = await setup.CustomerScopeAsync();
        var service = Service(scope);
        var quote = await service.GetCheckoutQuoteAsync([setup.Line(variant ? "variant" : "plain", 2)]);
        await using (var db = setup.NewContext())
        {
            if (variant)
                await db.ProductVariants.Where(item => item.ProductId == setup.FoodId)
                    .ExecuteUpdateAsync(update => update.SetProperty(item => item.StockQuantity, 0));
            else
                await db.Products.Where(item => item.Id == setup.PlainId)
                    .ExecuteUpdateAsync(update => update.SetProperty(item => item.StockQuantity, 0));
        }
        await Assert.ThrowsAsync<StockUnavailableException>(() => service.CreateOrderAsync(Request(quote)));
        await using var verify = setup.NewContext();
        Assert.Empty(await verify.Orders.ToListAsync());
        Assert.Equal(7, (await verify.Products.FindAsync(setup.ShirtId))!.StockQuantity);
    }

    /// <summary>Save the submitted delivery phone, not a later version of the account profile.</summary>
    [Fact]
    public async Task Submission_PersistsTrimmedPhoneIndependentlyOfProfileChanges()
    {
        await using var setup = await CheckoutDatabase.CreateAsync();
        await using var scope = await setup.CustomerScopeAsync();
        var service = Service(scope);
        var id = await service.CreateOrderAsync(Request(await service.GetCheckoutQuoteAsync([setup.Line("plain", 1)])));
        await using (var db = setup.NewContext())
            await db.Users.ExecuteUpdateAsync(update => update.SetProperty(item => item.PhoneNumber, "999999999"));
        await using var verify = setup.NewContext();
        var saved = await verify.Orders.AsNoTracking().SingleAsync(item => item.Id == id);
        Assert.Equal("+351 912345678", saved.CustomerPhone);
        Assert.Equal(setup.CustomerId, saved.UserId);
    }

    /// <summary>Rendering the checkout must not display a stale total kept in the shopping cart.</summary>
    [Fact]
    public async Task CheckoutRendering_UsesAuthoritativeSummaryAndPrefillsContactFields()
    {
        await using var setup = await CheckoutDatabase.CreateAsync();
        await using var scope = await setup.CustomerScopeAsync();
        var cart = scope.ServiceProvider.GetRequiredService<CartService>();
        Assert.True(cart.AddToCart(new Product
        {
            Id = setup.PlainId, Name = "Old cart name", ImageUrl = "old.png", Price = 1m, StockQuantity = 8
        }, "", 2));
        await using var renderer = new HtmlRenderer(scope.ServiceProvider,
            scope.ServiceProvider.GetRequiredService<ILoggerFactory>());
        var html = await renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync<Checkout>()).ToHtmlString());
        Assert.Contains("Current collar", html);
        Assert.Contains("36.00", html);
        Assert.DoesNotContain("Old cart name", html);
        Assert.Contains("checkout-phone", html);
        Assert.Contains("value=\"111222333\"", html);
        Assert.Equal(1.80m, cart.TotalPrice);
        await setup.AssertNoOrderOrStockChangesAsync();
    }

    /// <summary>An empty shopping cart cannot render an order submission button.</summary>
    [Fact]
    public async Task CheckoutRendering_EmptyCartShowsCatalogLinkInsteadOfSubmission()
    {
        await using var setup = await CheckoutDatabase.CreateAsync();
        await using var scope = await setup.CustomerScopeAsync();
        await using var renderer = new HtmlRenderer(scope.ServiceProvider,
            scope.ServiceProvider.GetRequiredService<ILoggerFactory>());
        var html = await renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync<Checkout>()).ToHtmlString());
        Assert.Contains("No items to checkout.", html);
        Assert.DoesNotContain("Place Order", html);
        await setup.AssertNoOrderOrStockChangesAsync();
    }

    /// <summary>Adding the contact column preserves old totals and raw purchase snapshots.</summary>
    [Fact]
    public async Task PhoneMigration_PreservesLegacyOrdersAndLeavesUnknownPhoneEmpty()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options;
        await using var db = new ApplicationDbContext(options);
        await db.GetService<IMigrator>().MigrateAsync("20261128125842_ConfigureOrderPersistence");
        const string snapshot = "[ {\"productid\":17,\"price\":12.345,\"quantity\":2,\"legacy\":true} ]";
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO Orders (OrderDate, TotalAmount, Status, CustomerName, CustomerEmail, ShippingAddress, SerializedItems)
            VALUES ('2026-11-28', '24.69', 'Shipped', 'Legacy buyer', 'legacy@example.invalid', 'Old address', {snapshot});
            """);
        await db.Database.MigrateAsync();
        await db.Database.MigrateAsync();
        var legacy = Assert.Single(await db.Orders.AsNoTracking().ToListAsync());
        Assert.Equal("", legacy.CustomerPhone);
        Assert.Equal(24.69m, legacy.TotalAmount);
        Assert.Equal(snapshot, legacy.SerializedItems);
        Assert.Equal("Old address", legacy.ShippingAddress);
        Assert.Equal("Shipped", legacy.Status);
        Assert.False(db.Database.HasPendingModelChanges());
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
    }

    // Copy the displayed quote into comparison fields; the service still computes the saved amounts.
    private static CreateOrderRequest Request(CheckoutQuote quote) => new()
    {
        CustomerName = "Test buyer", CustomerEmail = "buyer@example.invalid",
        CustomerPhone = "  +351 912345678  ", ShippingAddress = "Test street 1",
        ExpectedTotal = quote.Total,
        Items = quote.Items.Select(item => new CreateOrderLine
        {
            ProductId = item.ProductId, Size = item.Size, Quantity = item.Quantity,
            ExpectedUnitPrice = item.UnitPrice
        }).ToList()
    };

    private static OrderService Service(AsyncServiceScope scope) => scope.ServiceProvider.GetRequiredService<OrderService>();

    /// <summary>Creates isolated SQLite and Identity dependencies without touching a developer database.</summary>
    private sealed class CheckoutDatabase : IAsyncDisposable
    {
        private readonly SqliteConnection connection = new("Data Source=:memory:");
        private readonly DbContextOptions<ApplicationDbContext> options;
        public ServiceProvider Provider { get; }
        public int CustomerId { get; private set; }
        public int PlainId { get; private set; }
        public int FoodId { get; private set; }
        public int ShirtId { get; private set; }
        public int OtherId { get; private set; }

        private CheckoutDatabase()
        {
            options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options;
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddDbContextFactory<ApplicationDbContext>(builder => builder.UseSqlite(connection));
            services.AddIdentityCore<User>().AddRoles<IdentityRole<int>>().AddEntityFrameworkStores<ApplicationDbContext>();
            services.AddScoped<AuthService>();
            services.AddScoped<OrderService>();
            services.AddScoped<CartService>();
            services.AddScoped<NavigationManager, TestNavigation>();
            Provider = services.BuildServiceProvider();
        }

        public ApplicationDbContext NewContext() => new(options);

        public CreateOrderLine Line(string kind, int quantity) => kind switch
        {
            "plain" => new() { ProductId = PlainId, Quantity = quantity },
            "variant" => new() { ProductId = FoodId, Size = "2.2 lb", Quantity = quantity },
            "csv" => new() { ProductId = ShirtId, Size = "M", Quantity = quantity },
            "other" => new() { ProductId = OtherId, Quantity = quantity },
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };

        public static async Task<CheckoutDatabase> CreateAsync()
        {
            var setup = new CheckoutDatabase();
            await setup.connection.OpenAsync();
            await using var db = setup.NewContext();
            await db.Database.EnsureCreatedAsync();
            await using var scope = setup.Provider.CreateAsyncScope();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
            var user = new User { Name = "Test buyer", Email = "buyer@example.invalid", UserName = "buyer@example.invalid", PhoneNumber = "111222333" };
            // This credential belongs only to the disposable test database.
            var result = await users.CreateAsync(user, "Checkout#2026Test");
            Assert.True(result.Succeeded);
            setup.CustomerId = user.Id;
            var plain = new Product { Name = "Current collar", ImageUrl = "collar.png", Price = 20m, StockQuantity = 8, AnimalTypeId = 2 };
            var food = new Product { Name = "Food", Price = 999m, AnimalTypeId = 2,
                Variants = [new() { Label = "2.2 lb", Price = 29.95m, StockQuantity = 6 }] };
            var shirt = new Product { Name = "Shirt", Price = 12m, StockQuantity = 7, AnimalTypeId = 1, AvailableOptionsRaw = "S, M" };
            var other = new Product { Name = "Other", Price = 10m, StockQuantity = 4, AnimalTypeId = 1 };
            db.Products.AddRange(plain, food, shirt, other);
            await db.SaveChangesAsync();
            setup.PlainId = plain.Id;
            setup.FoodId = food.Id;
            setup.ShirtId = shirt.Id;
            setup.OtherId = other.Id;
            return setup;
        }

        public async Task<AsyncServiceScope> CustomerScopeAsync()
        {
            var scope = Provider.CreateAsyncScope();
            var user = await scope.ServiceProvider.GetRequiredService<UserManager<User>>().FindByIdAsync(CustomerId.ToString());
            Assert.NotNull(user);
            var claims = scope.ServiceProvider.GetRequiredService<IUserClaimsPrincipalFactory<User>>();
            await scope.ServiceProvider.GetRequiredService<AuthService>().InitializeAsync(await claims.CreateAsync(user));
            return scope;
        }

        public async Task ChangePriceAsync(bool variant, decimal price)
        {
            await using var db = NewContext();
            if (variant)
                await db.ProductVariants.Where(item => item.ProductId == FoodId)
                    .ExecuteUpdateAsync(update => update.SetProperty(item => item.Price, price));
            else
                await db.Products.Where(item => item.Id == PlainId)
                    .ExecuteUpdateAsync(update => update.SetProperty(item => item.Price, price));
        }

        public async Task AssertNoOrderOrStockChangesAsync()
        {
            await using var db = NewContext();
            Assert.Empty(await db.Orders.AsNoTracking().ToListAsync());
            Assert.Equal(8, (await db.Products.FindAsync(PlainId))!.StockQuantity);
            Assert.Equal(7, (await db.Products.FindAsync(ShirtId))!.StockQuantity);
            Assert.Equal(4, (await db.Products.FindAsync(OtherId))!.StockQuantity);
            Assert.Equal(6, (await db.ProductVariants.SingleAsync()).StockQuantity);
        }

        public async ValueTask DisposeAsync()
        {
            await Provider.DisposeAsync();
            await connection.DisposeAsync();
        }
    }

    // Supplies an origin for rendering links; no browser or external navigation is started.
    private sealed class TestNavigation : NavigationManager
    {
        public TestNavigation() => Initialize("http://localhost/", "http://localhost/checkout");
        protected override void NavigateToCore(string uri, bool forceLoad) { }
    }
}
