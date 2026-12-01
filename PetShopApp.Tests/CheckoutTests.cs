using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.JSInterop;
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

    /// <summary>International names and places must pass the same validation used by the form.</summary>
    [Theory]
    [InlineData("Sérgio", "São Paulo")]
    [InlineData("Anne-Marie", "Saint-Étienne")]
    [InlineData("D’Ávila", "L’Haÿ-les-Roses")]
    public void CheckoutValidation_AcceptsAccentsApostrophesAndHyphens(string name, string city)
    {
        var model = new Checkout.CheckoutModel
        {
            FirstName = name, LastName = "Pontes", Email = "buyer@example.invalid",
            Phone = "912345678", Address = "Test street 1", City = city,
            PostalCode = "1234-567", Country = "Côte d’Ivoire"
        };
        var errors = new List<ValidationResult>();
        Assert.True(Validator.TryValidateObject(model, new ValidationContext(model), errors, true),
            string.Join("; ", errors.Select(error => error.ErrorMessage)));
    }

    /// <summary>Completing a purchase must remove only its quantities and persist later selections.</summary>
    [Fact]
    public async Task CartCompletion_PreservesAdditionalItemsAndPersistsTheRemainingBag()
    {
        await using var setup = await CheckoutDatabase.CreateAsync();
        await using var scope = await setup.CustomerScopeAsync();
        var store = scope.ServiceProvider.GetRequiredService<CartSessionStore>();
        var cart = scope.ServiceProvider.GetRequiredService<CartService>();
        var customer = scope.ServiceProvider.GetRequiredService<AuthService>().CurrentUser!;
        await store.RestoreAsync();
        await using var db = setup.NewContext();
        var plain = await db.Products.SingleAsync(item => item.Id == setup.PlainId);
        var shirt = await db.Products.SingleAsync(item => item.Id == setup.ShirtId);
        Assert.True(cart.AddToCart(plain, "", 2));
        var quote = await Service(scope).GetCheckoutQuoteAsync([setup.Line("plain", 2)]);
        var id = await Service(scope).CreateOrderAsync(Request(quote));

        // These additions happened after the customer submitted the displayed two-unit order.
        Assert.True(cart.AddToCart(plain, "", 1));
        Assert.True(cart.AddToCart(shirt, "M", 1));
        Assert.True(await store.CompletePurchaseAsync(customer, quote.Items));
        Assert.Equal(1, cart.CartItems.Single(item => item.Product.Id == setup.PlainId).Quantity);
        Assert.Equal(1, cart.CartItems.Single(item => item.Product.Id == setup.ShirtId).Quantity);
        var saved = await ReadStoredCartAsync(scope);
        Assert.Equal(customer.Id, saved.OwnerId);
        Assert.Equal(2, saved.Lines.Count);
        Assert.All(saved.Lines, line => Assert.Equal(1, line.Quantity));
        Assert.Equal(id, (await db.Orders.AsNoTracking().SingleAsync()).Id);
    }

    /// <summary>A failure of browser storage after commit must not undo the saved order.</summary>
    [Fact]
    public async Task CartCompletion_StorageFailureLeavesTheCommittedOrderAndClearedMemoryIntact()
    {
        await using var setup = await CheckoutDatabase.CreateAsync();
        await using var scope = await setup.CustomerScopeAsync();
        var store = scope.ServiceProvider.GetRequiredService<CartSessionStore>();
        var cart = scope.ServiceProvider.GetRequiredService<CartService>();
        var browser = scope.ServiceProvider.GetRequiredService<TestBrowserStorage>();
        var customer = scope.ServiceProvider.GetRequiredService<AuthService>().CurrentUser!;
        await store.RestoreAsync();
        await using var db = setup.NewContext();
        Assert.True(cart.AddToCart(await db.Products.SingleAsync(item => item.Id == setup.PlainId), "", 2));
        var quote = await Service(scope).GetCheckoutQuoteAsync([setup.Line("plain", 2)]);
        var id = await Service(scope).CreateOrderAsync(Request(quote));
        browser.ThrowOnWrite = true;

        await Assert.ThrowsAsync<JSException>(() => store.CompletePurchaseAsync(customer, quote.Items));
        Assert.Empty(cart.CartItems);
        var order = Assert.Single(await db.Orders.AsNoTracking().ToListAsync());
        Assert.Equal(id, order.Id);
        Assert.Equal(36m, order.TotalAmount);
        Assert.Equal(6, (await db.Products.AsNoTracking().SingleAsync(item => item.Id == setup.PlainId)).StockQuantity);
    }

    /// <summary>Changing accounts or signing in again must not let an earlier checkout clear the new bag.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CartCompletion_ChangedSessionCannotModifyTheCurrentBag(bool sameAccount)
    {
        await using var setup = await CheckoutDatabase.CreateAsync();
        await using var scope = await setup.CustomerScopeAsync();
        var store = scope.ServiceProvider.GetRequiredService<CartSessionStore>();
        var cart = scope.ServiceProvider.GetRequiredService<CartService>();
        var auth = scope.ServiceProvider.GetRequiredService<AuthService>();
        var previousCustomer = auth.CurrentUser!;
        var quote = await Service(scope).GetCheckoutQuoteAsync([setup.Line("plain", 1)]);
        await store.RestoreAsync();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
        var current = await users.FindByIdAsync(previousCustomer.Id.ToString());
        if (!sameAccount)
        {
            current = new User { Name = "Other buyer", Email = "other@example.invalid", UserName = "other@example.invalid" };
            Assert.True((await users.CreateAsync(current, "Checkout#2026Test")).Succeeded);
        }
        var claims = scope.ServiceProvider.GetRequiredService<IUserClaimsPrincipalFactory<User>>();
        await auth.InitializeAsync(await claims.CreateAsync(current!));
        Assert.NotSame(previousCustomer, auth.CurrentUser);
        await store.RestoreAsync();
        await using var db = setup.NewContext();
        Assert.True(cart.AddToCart(await db.Products.SingleAsync(item => item.Id == setup.PlainId), "", 3));
        await store.SaveAsync();
        var browser = scope.ServiceProvider.GetRequiredService<TestBrowserStorage>();
        var writes = browser.WriteCount;

        Assert.False(await store.CompletePurchaseAsync(previousCustomer, quote.Items));
        Assert.Equal(3, Assert.Single(cart.CartItems).Quantity);
        Assert.Equal(writes, browser.WriteCount);
        Assert.Equal(auth.CurrentUser!.Id, (await ReadStoredCartAsync(scope)).OwnerId);
    }

    /// <summary>Queued persistence operations must not restore quantities already purchased.</summary>
    [Fact]
    public async Task CartCompletion_QueuedSaveCannotResurrectPurchasedItems()
    {
        await using var setup = await CheckoutDatabase.CreateAsync();
        await using var scope = await setup.CustomerScopeAsync();
        var store = scope.ServiceProvider.GetRequiredService<CartSessionStore>();
        var cart = scope.ServiceProvider.GetRequiredService<CartService>();
        var browser = scope.ServiceProvider.GetRequiredService<TestBrowserStorage>();
        var customer = scope.ServiceProvider.GetRequiredService<AuthService>().CurrentUser!;
        await store.RestoreAsync();
        await using var db = setup.NewContext();
        Assert.True(cart.AddToCart(await db.Products.SingleAsync(item => item.Id == setup.PlainId), "", 2));
        await store.SaveAsync();
        var quote = await Service(scope).GetCheckoutQuoteAsync([setup.Line("plain", 2)]);
        browser.PauseNextWrite = true;
        var completion = store.CompletePurchaseAsync(customer, quote.Items);
        await browser.WriteStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var queuedSave = store.SaveAsync();
        browser.ResumeWrite.TrySetResult();
        Assert.True(await completion);
        await queuedSave;
        Assert.Empty((await ReadStoredCartAsync(scope)).Lines);
        Assert.Empty(cart.CartItems);
    }

    /// <summary>Reject malformed completion input before any visible cart quantity can be changed.</summary>
    [Fact]
    public async Task CartCompletion_RejectsNonpositivePurchasedQuantitiesWithoutChangingTheBag()
    {
        await using var setup = await CheckoutDatabase.CreateAsync();
        await using var scope = await setup.CustomerScopeAsync();
        var store = scope.ServiceProvider.GetRequiredService<CartSessionStore>();
        var cart = scope.ServiceProvider.GetRequiredService<CartService>();
        var customer = scope.ServiceProvider.GetRequiredService<AuthService>().CurrentUser!;
        await store.RestoreAsync();
        await using var db = setup.NewContext();
        Assert.True(cart.AddToCart(await db.Products.SingleAsync(item => item.Id == setup.PlainId), "", 2));
        await Assert.ThrowsAsync<ArgumentException>(() => store.CompletePurchaseAsync(customer,
            [new CheckoutQuoteLine(setup.PlainId, "Collar", "", "", -1, 18m)]));
        Assert.Equal(2, Assert.Single(cart.CartItems).Quantity);
    }

    // Decrypt through the real protected-storage implementation, not through a test-only cart format.
    private static async Task<CartSessionStore.StoredCart> ReadStoredCartAsync(AsyncServiceScope scope)
    {
        var stored = await scope.ServiceProvider.GetRequiredService<ProtectedSessionStorage>()
            .GetAsync<CartSessionStore.StoredCart>("PetShopApp.Cart.v2");
        Assert.True(stored.Success);
        Assert.NotNull(stored.Value);
        return stored.Value;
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
            services.AddScoped<AppFeedbackService>();
            services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
            services.AddScoped<TestBrowserStorage>();
            services.AddScoped<IJSRuntime>(provider => provider.GetRequiredService<TestBrowserStorage>());
            services.AddScoped<ProtectedSessionStorage>();
            services.AddScoped<CartSessionStore>();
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

    /// <summary>Simulates only sessionStorage while exercising real encryption and cart ownership logic.</summary>
    private sealed class TestBrowserStorage : IJSRuntime
    {
        private readonly Dictionary<string, string> values = new();
        public bool ThrowOnWrite { get; set; }
        public bool PauseNextWrite { get; set; }
        public int WriteCount { get; private set; }
        public TaskCompletionSource WriteStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource ResumeWrite { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TestBrowserStorage() { }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
            InvokeAsync<TValue>(identifier, CancellationToken.None, args);

        public async ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var key = (string)args![0]!;
            object? result = null;
            switch (identifier)
            {
                case "sessionStorage.getItem": values.TryGetValue(key, out var value); result = value; break;
                case "sessionStorage.removeItem": values.Remove(key); break;
                case "sessionStorage.setItem":
                    WriteCount++;
                    if (ThrowOnWrite) throw new JSException("Browser storage unavailable.");
                    if (PauseNextWrite)
                    {
                        PauseNextWrite = false;
                        WriteStarted.TrySetResult();
                        await ResumeWrite.Task.WaitAsync(cancellationToken);
                    }
                    values[key] = (string)args[1]!;
                    break;
                default: throw new NotSupportedException(identifier);
            }
            return result is null ? default! : (TValue)result;
        }
    }

    // Supplies an origin for rendering links; no browser or external navigation is started.
    private sealed class TestNavigation : NavigationManager
    {
        public TestNavigation() => Initialize("http://localhost/", "http://localhost/checkout");
        protected override void NavigateToCore(string uri, bool forceLoad) { }
    }
}
