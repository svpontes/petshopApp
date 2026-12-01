using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Logging;
using PetShopApp.Components.Pages;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PetShopApp.Data;
using PetShopApp.Models;
using PetShopApp.Services;

namespace PetShopApp.Tests;

/// <summary>
/// Verifies order creation through the public service using real SQLite and Identity.
/// Every test owns its database; application connection strings are never read.
/// StockTests separately covers concurrent purchases and transaction rollback.
/// </summary>
public sealed class OrderServiceTests
{
    /// <summary>One mixed request must produce one complete, owned purchase snapshot.</summary>
    [Fact]
    public async Task CreateOrder_SavesActualIdOwnerContactsAndPromotionalSnapshots()
    {
        await using var setup = await OrderDatabase.CreateAsync();
        await using var scope = await setup.CustomerScopeAsync();
        var request = Request(
            new() { ProductId = setup.CollarId, Quantity = 2 },
            new() { ProductId = setup.FoodId, Size = "2.2 lb", Quantity = 2 },
            new() { ProductId = setup.ShirtId, Size = "M", Quantity = 2 },
            new() { ProductId = setup.TreatId, Quantity = 3 });
        var before = DateTime.UtcNow;

        var id = await Service(scope).CreateOrderAsync(request);

        await using var db = setup.NewContext();
        var saved = Assert.Single(await db.Orders.AsNoTracking().ToListAsync());
        Assert.True(id > 0);
        Assert.Equal(id, saved.Id);
        Assert.Equal(setup.CustomerId, saved.UserId);
        Assert.Equal("Delivery recipient", saved.CustomerName);
        Assert.Equal("recipient@example.invalid", saved.CustomerEmail);
        Assert.Equal("Test street 1", saved.ShippingAddress);
        Assert.Equal("Processing", saved.Status);
        Assert.InRange(saved.OrderDate, before, DateTime.UtcNow);
        Assert.Equal(106.48m, saved.TotalAmount);

        // Expected amounts are explicit, so reusing a broken pricing helper cannot mask a defect.
        var items = saved.OrderItems;
        Assert.Equal(4, items.Count);
        AssertSnapshot(items[0], setup.CollarId, "Collar", "/images/test-collar.png", "", 2, 17.99m);
        AssertSnapshot(items[1], setup.FoodId, "Food", "/images/test-food.png", "2.2 lb", 2, 22.95m);
        AssertSnapshot(items[2], setup.ShirtId, "Shirt", "/images/test-shirt.png", "M", 2, 10.80m);
        AssertSnapshot(items[3], setup.TreatId, "Treat", "/images/test-treat.png", "", 3, 1.00m);
        Assert.Equal(saved.TotalAmount, items.Sum(item => item.Price * item.Quantity));
        Assert.False(string.IsNullOrWhiteSpace(saved.SerializedItems));
    }

    /// <summary>Checkout must use database prices even after an earlier catalog view becomes stale.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CreateOrder_ReadsUpdatedProductOrVariantPriceFromDatabase(bool variant)
    {
        await using var setup = await OrderDatabase.CreateAsync();
        await using var scope = await setup.CustomerScopeAsync();
        var request = Request(new CreateOrderLine
        {
            ProductId = variant ? setup.FoodId : setup.CollarId,
            Size = variant ? "2.2 lb" : "",
            Quantity = 2
        });

        // Simulate an administrator changing the catalog after the request was prepared.
        await using (var db = setup.NewContext())
        {
            if (variant)
                await db.ProductVariants.Where(item => item.ProductId == setup.FoodId && item.Label == "2.2 lb")
                    .ExecuteUpdateAsync(update => update.SetProperty(item => item.Price, 29.95m));
            else
                await db.Products.Where(item => item.Id == setup.CollarId)
                    .ExecuteUpdateAsync(update => update.SetProperty(item => item.Price, 21.11m));
        }

        var id = await Service(scope).CreateOrderAsync(request);
        await using var verify = setup.NewContext();
        var saved = await verify.Orders.AsNoTracking().SingleAsync(order => order.Id == id);
        Assert.Equal(variant ? 26.96m : 19.00m, Assert.Single(saved.OrderItems).Price);
        Assert.Equal(variant ? 53.92m : 38.00m, saved.TotalAmount);
    }

    /// <summary>Invalid checkout fields must fail before saving any order or deducting stock.</summary>
    [Theory]
    [InlineData("null-request")]
    [InlineData("missing-name")]
    [InlineData("missing-email")]
    [InlineData("invalid-email")]
    [InlineData("missing-phone")]
    [InlineData("missing-address")]
    [InlineData("null-items")]
    [InlineData("empty-items")]
    [InlineData("null-line")]
    [InlineData("invalid-product-id")]
    [InlineData("zero-quantity")]
    [InlineData("negative-quantity")]
    public async Task CreateOrder_RejectsInvalidRequestWithoutWrites(string scenario)
    {
        await using var setup = await OrderDatabase.CreateAsync();
        await using var scope = await setup.CustomerScopeAsync();
        CreateOrderRequest? request = Request(new CreateOrderLine { ProductId = setup.CollarId, Quantity = 2 });
        switch (scenario)
        {
            case "null-request": request = null; break;
            case "missing-name": request.CustomerName = "  "; break;
            case "missing-email": request.CustomerEmail = ""; break;
            case "invalid-email": request.CustomerEmail = "not-an-email"; break;
            case "missing-phone": request.CustomerPhone = "  "; break;
            case "missing-address": request.ShippingAddress = "  "; break;
            case "null-items": request.Items = null!; break;
            case "empty-items": request.Items.Clear(); break;
            case "null-line": request.Items.Add(null!); break;
            case "invalid-product-id": request.Items[0].ProductId = 0; break;
            case "zero-quantity": request.Items[0].Quantity = 0; break;
            case "negative-quantity": request.Items[0].Quantity = -1; break;
            default: throw new ArgumentOutOfRangeException(nameof(scenario));
        }

        var error = await Assert.ThrowsAsync<ArgumentException>(() => Service(scope).CreateOrderAsync(request!));
        Assert.False(string.IsNullOrWhiteSpace(error.Message));
        await setup.AssertNoOrderOrStockChangesAsync();
    }

    /// <summary>A valid first line must not allow an invalid later selection into the order.</summary>
    [Theory]
    [InlineData("missing-product")]
    [InlineData("missing-variant")]
    [InlineData("wrong-csv-option")]
    [InlineData("option-on-plain-product")]
    public async Task CreateOrder_RejectsMissingProductsAndInvalidOptionsWithoutWrites(string scenario)
    {
        await using var setup = await OrderDatabase.CreateAsync();
        await using var scope = await setup.CustomerScopeAsync();
        var invalidLine = scenario switch
        {
            "missing-product" => new CreateOrderLine { ProductId = int.MaxValue, Quantity = 1 },
            "missing-variant" => new CreateOrderLine { ProductId = setup.FoodId, Size = "44 lb", Quantity = 1 },
            "wrong-csv-option" => new CreateOrderLine { ProductId = setup.ShirtId, Size = "XL", Quantity = 1 },
            "option-on-plain-product" => new CreateOrderLine { ProductId = setup.TreatId, Size = "M", Quantity = 1 },
            _ => throw new ArgumentOutOfRangeException(nameof(scenario))
        };
        var request = Request(new() { ProductId = setup.CollarId, Quantity = 2 }, invalidLine);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Service(scope).CreateOrderAsync(request));
        Assert.False(string.IsNullOrWhiteSpace(error.Message));
        await setup.AssertNoOrderOrStockChangesAsync();
    }

    /// <summary>Invalid persisted prices must never create a negative purchase total.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CreateOrder_RejectsNegativeCatalogPricesWithoutWrites(bool variant)
    {
        await using var setup = await OrderDatabase.CreateAsync();
        await using var scope = await setup.CustomerScopeAsync();
        await using (var db = setup.NewContext())
        {
            if (variant)
                await db.ProductVariants.Where(item => item.ProductId == setup.FoodId && item.Label == "2.2 lb")
                    .ExecuteUpdateAsync(update => update.SetProperty(item => item.Price, -1m));
            else
                await db.Products.Where(item => item.Id == setup.CollarId)
                    .ExecuteUpdateAsync(update => update.SetProperty(item => item.Price, -1m));
        }
        var request = Request(new CreateOrderLine
        {
            ProductId = variant ? setup.FoodId : setup.CollarId,
            Size = variant ? "2.2 lb" : "",
            Quantity = 1
        });

        await Assert.ThrowsAsync<InvalidOperationException>(() => Service(scope).CreateOrderAsync(request));
        await setup.AssertNoOrderOrStockChangesAsync();
    }

    /// <summary>Identical recipient data must not assign purchases to the wrong signed-in customer.</summary>
    [Fact]
    public async Task CreateOrder_AssociatesEachPurchaseWithItsAuthenticatedCustomer()
    {
        await using var setup = await OrderDatabase.CreateAsync();
        await using var firstScope = await setup.CustomerScopeAsync();
        await using var secondScope = await setup.CustomerScopeAsync(secondCustomer: true);
        var firstId = await Service(firstScope).CreateOrderAsync(
            Request(new CreateOrderLine { ProductId = setup.CollarId, Quantity = 1 }));
        var secondId = await Service(secondScope).CreateOrderAsync(
            Request(new CreateOrderLine { ProductId = setup.CollarId, Quantity = 1 }));

        Assert.NotEqual(firstId, secondId);
        await using var db = setup.NewContext();
        var orders = await db.Orders.AsNoTracking().OrderBy(order => order.Id).ToListAsync();
        Assert.Equal(2, orders.Count);
        Assert.Equal(setup.CustomerId, orders.Single(order => order.Id == firstId).UserId);
        Assert.Equal(setup.SecondCustomerId, orders.Single(order => order.Id == secondId).UserId);
    }

    /// <summary>Legacy callers may omit an option for a product that has no options.</summary>
    [Fact]
    public async Task CreateOrder_NormalizesNullPlainProductOptionToAnEmptySnapshot()
    {
        await using var setup = await OrderDatabase.CreateAsync();
        await using var scope = await setup.CustomerScopeAsync();
        var id = await Service(scope).CreateOrderAsync(Request(new CreateOrderLine
        {
            ProductId = setup.CollarId, Size = null!, Quantity = 1
        }));

        await using var db = setup.NewContext();
        var order = await db.Orders.AsNoTracking().SingleAsync(item => item.Id == id);
        Assert.Equal("", Assert.Single(order.OrderItems).Size);
    }

    /// <summary>Repeated confirmation reads return only the signed-in owner’s order without creating another purchase.</summary>
    [Fact]
    public async Task CustomerConfirmation_ReturnsOnlyOwnedOrderAndDoesNotCreateAnotherOrder()
    {
        await using var setup = await OrderDatabase.CreateAsync();
        await using var buyer = await setup.CustomerScopeAsync();
        await using var other = await setup.CustomerScopeAsync(secondCustomer: true);
        var service = Service(buyer);
        var id = await service.CreateOrderAsync(Request(new CreateOrderLine
        {
            ProductId = setup.CollarId, Quantity = 2
        }));

        var first = await service.GetCustomerOrderAsync(id);
        var refreshed = await service.GetCustomerOrderAsync(id);
        Assert.NotNull(first);
        Assert.NotNull(refreshed);
        Assert.Equal(id, first.Id);
        Assert.Equal(first.SerializedItems, refreshed.SerializedItems);
        Assert.Equal(35.98m, refreshed.TotalAmount);
        Assert.Null(await Service(other).GetCustomerOrderAsync(id));
        Assert.Null(await service.GetCustomerOrderAsync(int.MaxValue));
        await using var db = setup.NewContext();
        Assert.Equal(1, await db.Orders.CountAsync());
    }

    /// <summary>Signing out revokes direct access to the customer confirmation service.</summary>
    [Fact]
    public async Task SignedOutCustomer_CannotReadConfirmation()
    {
        await using var setup = await OrderDatabase.CreateAsync();
        await using var buyer = await setup.CustomerScopeAsync();
        var service = Service(buyer);
        var id = await service.CreateOrderAsync(Request(new CreateOrderLine
        {
            ProductId = setup.CollarId, Quantity = 1
        }));
        buyer.ServiceProvider.GetRequiredService<AuthService>().ClearSession();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetCustomerOrderAsync(id));
    }

    /// <summary>Allowed fulfillment changes preserve the original contact and purchased-item snapshots.</summary>
    [Fact]
    public async Task AdminOrders_ListsNewestFirstAndPreservesPurchaseDetailsDuringStatusUpdates()
    {
        await using var setup = await OrderDatabase.CreateAsync();
        await using var buyer = await setup.CustomerScopeAsync();
        await using var admin = await setup.AdminScopeAsync();
        var customerService = Service(buyer);
        var adminService = Service(admin);
        var firstId = await customerService.CreateOrderAsync(Request(new CreateOrderLine
        {
            ProductId = setup.CollarId, Quantity = 1
        }));
        var secondId = await customerService.CreateOrderAsync(Request(new CreateOrderLine
        {
            ProductId = setup.CollarId, Quantity = 2
        }));
        var orders = await adminService.GetAdminOrdersAsync();
        Assert.Equal(new[] { secondId, firstId }, orders.Select(o => o.Id).ToArray());
        var before = orders[0];

        await adminService.UpdateOrderStatusAsync(secondId, "Shipped");
        Assert.Equal("Shipped", (await customerService.GetCustomerOrderAsync(secondId))!.Status);
        await adminService.UpdateOrderStatusAsync(secondId, "Delivered");

        // Read through a new context, just as a customer would after refreshing.
        var after = (await customerService.GetCustomerOrderAsync(secondId))!;
        Assert.Equal("Delivered", after.Status);
        Assert.Equal(before.SerializedItems, after.SerializedItems);
        Assert.Equal(before.TotalAmount, after.TotalAmount);
        Assert.Equal(before.UserId, after.UserId);
        Assert.Equal(before.ShippingAddress, after.ShippingAddress);
        Assert.Equal(before.CustomerPhone, after.CustomerPhone);
        Assert.Equal("Processing", (await customerService.GetCustomerOrderAsync(firstId))!.Status);
    }

    /// <summary>Unsupported transitions fail without changing the saved fulfillment status.</summary>
    [Theory]
    [InlineData("Delivered")]
    [InlineData("Cancelled")]
    [InlineData("Processing")]
    [InlineData("Unknown")]
    public async Task AdminOrders_RejectsInvalidStatusChanges(string status)
    {
        await using var setup = await OrderDatabase.CreateAsync();
        await using var buyer = await setup.CustomerScopeAsync();
        await using var admin = await setup.AdminScopeAsync();
        var id = await Service(buyer).CreateOrderAsync(Request(new CreateOrderLine
        {
            ProductId = setup.CollarId, Quantity = 1
        }));

        await Assert.ThrowsAsync<InvalidOperationException>(() => Service(admin).UpdateOrderStatusAsync(id, status));
        Assert.Equal("Processing", (await Service(buyer).GetCustomerOrderAsync(id))!.Status);
    }

    /// <summary>Repeated, backward and missing-order updates cannot overwrite the fulfillment workflow.</summary>
    [Fact]
    public async Task AdminOrders_RejectsRepeatedAndBackwardUpdates()
    {
        await using var setup = await OrderDatabase.CreateAsync();
        await using var buyer = await setup.CustomerScopeAsync();
        await using var admin = await setup.AdminScopeAsync();
        var id = await Service(buyer).CreateOrderAsync(Request(new CreateOrderLine
        {
            ProductId = setup.CollarId, Quantity = 1
        }));
        var service = Service(admin);
        await service.UpdateOrderStatusAsync(id, "Shipped");
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.UpdateOrderStatusAsync(id, "Shipped"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.UpdateOrderStatusAsync(id, "Processing"));
        await service.UpdateOrderStatusAsync(id, "Delivered");
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.UpdateOrderStatusAsync(id, "Shipped"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.UpdateOrderStatusAsync(int.MaxValue, "Shipped"));
        Assert.Equal("Delivered", (await Service(buyer).GetCustomerOrderAsync(id))!.Status);
    }

    /// <summary>Non-administrators cannot use direct ledger reads or status mutations.</summary>
    [Fact]
    public async Task AdminOrders_CustomerAndSignedOutUserCannotReadOrUpdateOrders()
    {
        await using var setup = await OrderDatabase.CreateAsync();
        await using var buyer = await setup.CustomerScopeAsync();
        var service = Service(buyer);
        var id = await service.CreateOrderAsync(Request(new CreateOrderLine
        {
            ProductId = setup.CollarId, Quantity = 1
        }));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetAdminOrdersAsync());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.UpdateOrderStatusAsync(id, "Shipped"));
        buyer.ServiceProvider.GetRequiredService<AuthService>().ClearSession();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetAdminOrdersAsync());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.UpdateOrderStatusAsync(id, "Shipped"));
        await using var db = setup.NewContext();
        Assert.Equal("Processing", (await db.Orders.AsNoTracking().SingleAsync()).Status);
    }

    /// <summary>Removing administrator membership takes effect in an already initialized session.</summary>
    [Fact]
    public async Task AdminOrders_RevokedRoleCannotUseExistingSession()
    {
        await using var setup = await OrderDatabase.CreateAsync();
        await using var admin = await setup.AdminScopeAsync();
        var service = Service(admin);
        Assert.Empty(await service.GetAdminOrdersAsync());
        var users = admin.ServiceProvider.GetRequiredService<UserManager<User>>();
        var account = await users.FindByEmailAsync("admin@example.invalid");
        Assert.NotNull(account);
        Assert.True((await users.RemoveFromRoleAsync(account, "Admin")).Succeeded);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetAdminOrdersAsync());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.UpdateOrderStatusAsync(1, "Shipped"));
    }

    /// <summary>The ledger must show saved contact and purchase-time names and prices.</summary>
    [Fact]
    public async Task AdminOrders_RenderingShowsHistoricalPhoneAndPurchasedItemFields()
    {
        await using var setup = await OrderDatabase.CreateAsync();
        await using var buyer = await setup.CustomerScopeAsync();
        await using var admin = await setup.AdminScopeAsync();
        await Service(buyer).CreateOrderAsync(Request(new CreateOrderLine
        {
            ProductId = setup.CollarId, Quantity = 1
        }));
        await using var renderer = new HtmlRenderer(admin.ServiceProvider,
            admin.ServiceProvider.GetRequiredService<ILoggerFactory>());
        var html = await renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync<AdminOrders>()).ToHtmlString());
        Assert.Contains("Phone: 123456789", html);
        Assert.Contains("Collar", html);
        Assert.Contains("17.99", html);
        Assert.Contains("Mark as Shipped", html);
    }

    // Resolve the real service in the same scope as its authenticated customer.
    private static OrderService Service(AsyncServiceScope scope) =>
        scope.ServiceProvider.GetRequiredService<OrderService>();

    // Recipient details deliberately differ from the account used to establish ownership.
    private static CreateOrderRequest Request(params CreateOrderLine[] items) => new()
    {
        CustomerName = "  Delivery recipient  ",
        CustomerEmail = "recipient@example.invalid",
        CustomerPhone = "123456789",
        ShippingAddress = "  Test street 1  ",
        Items = items.ToList()
    };

    /// <summary>Checks every customer-visible field in a purchase-time line.</summary>
    private static void AssertSnapshot(OrderItem item, int id, string name, string image,
        string option, int quantity, decimal price)
    {
        Assert.Equal(id, item.ProductId);
        Assert.Equal(name, item.ProductName);
        Assert.Equal(image, item.ImageUrl);
        Assert.Equal(option, item.Size);
        Assert.Equal(quantity, item.Quantity);
        Assert.Equal(price, item.Price);
    }

    /// <summary>Keeps an isolated relational database alive while service contexts open and close.</summary>
    private sealed class OrderDatabase : IAsyncDisposable
    {
        private readonly SqliteConnection connection = new("Data Source=:memory:");
        private readonly DbContextOptions<ApplicationDbContext> options;
        private readonly ServiceProvider provider;
        public int CustomerId { get; private set; }
        public int SecondCustomerId { get; private set; }
        public int CollarId { get; private set; }
        public int FoodId { get; private set; }
        public int ShirtId { get; private set; }
        public int TreatId { get; private set; }

        private OrderDatabase()
        {
            options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options;
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddDbContextFactory<ApplicationDbContext>(builder => builder.UseSqlite(connection));
            services.AddIdentityCore<User>().AddRoles<IdentityRole<int>>()
                .AddEntityFrameworkStores<ApplicationDbContext>();
            services.AddScoped<AuthService>();
            services.AddScoped<OrderService>();
            services.AddScoped<AppFeedbackService>();
            provider = services.BuildServiceProvider();
        }

        public ApplicationDbContext NewContext() => new(options);

        /// <summary>Creates only ephemeral accounts and catalog records needed by this test.</summary>
        public static async Task<OrderDatabase> CreateAsync()
        {
            var setup = new OrderDatabase();
            try
            {
                await setup.connection.OpenAsync();
                await using var db = setup.NewContext();
                await db.Database.EnsureCreatedAsync();
                await using var scope = setup.provider.CreateAsyncScope();
                var users = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
                foreach (var email in new[] { "buyer@example.invalid", "other@example.invalid" })
                {
                    var user = new User { Name = "Order test customer", UserName = email, Email = email };
                    // This credential exists only inside this disposable in-memory database.
                    var result = await users.CreateAsync(user, "Order#2026Tests");
                    Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(error => error.Code)));
                    if (setup.CustomerId == 0) setup.CustomerId = user.Id;
                    else setup.SecondCustomerId = user.Id;
                }
                var collar = new Product { Name = "Collar", AnimalTypeId = 2, Price = 19.99m,
                    ImageUrl = "/images/test-collar.png", StockQuantity = 8 };
                var food = new Product { Name = "Food", AnimalTypeId = 2, Price = 777m,
                    ImageUrl = "/images/test-food.png", Variants =
                    [new() { Label = "2.2 lb", Price = 25.50m, StockQuantity = 6 },
                     new() { Label = "11 lb", Price = 50m, StockQuantity = 2 }] };
                var shirt = new Product { Name = "Shirt", AnimalTypeId = 1, Price = 12m,
                    ImageUrl = "/images/test-shirt.png", StockQuantity = 7, AvailableOptionsRaw = "S, M" };
                var treat = new Product { Name = "Treat", AnimalTypeId = 1, Price = 1.11m,
                    ImageUrl = "/images/test-treat.png", StockQuantity = 10 };
                db.Products.AddRange(collar, food, shirt, treat);
                await db.SaveChangesAsync();
                setup.CollarId = collar.Id;
                setup.FoodId = food.Id;
                setup.ShirtId = shirt.Id;
                setup.TreatId = treat.Id;
                return setup;
            }
            catch
            {
                await setup.DisposeAsync();
                throw;
            }
        }

        /// <summary>Initializes the same Identity-backed AuthService used by customer pages.</summary>
        public async Task<AsyncServiceScope> CustomerScopeAsync(bool secondCustomer = false)
        {
            var scope = provider.CreateAsyncScope();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
            var user = await users.FindByIdAsync((secondCustomer ? SecondCustomerId : CustomerId).ToString());
            Assert.NotNull(user);
            var claims = scope.ServiceProvider.GetRequiredService<IUserClaimsPrincipalFactory<User>>();
            await scope.ServiceProvider.GetRequiredService<AuthService>().InitializeAsync(await claims.CreateAsync(user));
            return scope;
        }

        /// <summary>Creates an isolated administrator with real Identity membership for service authorization tests.</summary>
        public async Task<AsyncServiceScope> AdminScopeAsync()
        {
            var scope = provider.CreateAsyncScope();
            try
            {
                var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<int>>>();
                if (!await roles.RoleExistsAsync("Admin"))
                    Assert.True((await roles.CreateAsync(new IdentityRole<int>("Admin"))).Succeeded);
                var users = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
                var admin = new User
                {
                    Name = "Order test admin", UserName = "admin@example.invalid",
                    Email = "admin@example.invalid"
                };
                Assert.True((await users.CreateAsync(admin, "Order#2026Tests")).Succeeded);
                Assert.True((await users.AddToRoleAsync(admin, "Admin")).Succeeded);
                var claims = scope.ServiceProvider.GetRequiredService<IUserClaimsPrincipalFactory<User>>();
                await scope.ServiceProvider.GetRequiredService<AuthService>().InitializeAsync(await claims.CreateAsync(admin));
                return scope;
            }
            catch
            {
                await scope.DisposeAsync();
                throw;
            }
        }

        /// <summary>Inspects a fresh context to detect partial writes hidden by tracked entities.</summary>
        public async Task AssertNoOrderOrStockChangesAsync()
        {
            await using var db = NewContext();
            Assert.Empty(await db.Orders.AsNoTracking().ToListAsync());
            Assert.Equal(new[] { 8, 0, 7, 10 }, await db.Products.AsNoTracking()
                .OrderBy(product => product.Id).Select(product => product.StockQuantity).ToArrayAsync());
            Assert.Equal(new[] { 6, 2 }, await db.ProductVariants.AsNoTracking()
                .OrderBy(variant => variant.Id).Select(variant => variant.StockQuantity).ToArrayAsync());
        }

        // Dispose services before releasing the external connection that owns the database lifetime.
        public async ValueTask DisposeAsync()
        {
            await provider.DisposeAsync();
            await connection.DisposeAsync();
        }
    }
}
