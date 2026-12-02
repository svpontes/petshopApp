using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using PetShopApp.Data;
using PetShopApp.Models;
using PetShopApp.Services;

namespace PetShopApp.Tests;

/// <summary>Exercises saved newsletter opt-ins against isolated, real SQLite databases.</summary>
public sealed class NewsletterSubscriptionTests
{
    [Fact]
    public async Task ValidAddress_IsNormalizedAndVisibleFromANewContext()
    {
        await using var database = await NewsletterDatabase.CreateAsync();
        var before = DateTime.Now;

        var result = await database.Service.SubscribeAsync("  New.Person+Pets@Example.COM  ");

        Assert.Equal(NewsletterSubscriptionStatus.Subscribed, result);
        await using var verification = database.CreateDbContext();
        var saved = Assert.Single(await verification.Subscribers.AsNoTracking().ToListAsync());
        Assert.Equal("new.person+pets@example.com", saved.Email);
        Assert.InRange(saved.SubscribedAt, before, DateTime.Now);
    }

    [Theory]
    [InlineData("reader@example.com")]
    [InlineData("READER@EXAMPLE.COM")]
    [InlineData("  Reader@Example.com  ")]
    [InlineData("\u00a0reader@example.com\u00a0")]
    public async Task EquivalentSubmissions_DoNotCreateAnotherSubscription(string duplicate)
    {
        await using var database = await NewsletterDatabase.CreateAsync();
        await database.Service.SubscribeAsync("reader@example.com");

        var result = await database.Service.SubscribeAsync(duplicate);

        Assert.Equal(NewsletterSubscriptionStatus.AlreadySubscribed, result);
        await using var verification = database.CreateDbContext();
        Assert.Equal(1, await verification.Subscribers.CountAsync());
    }

    [Fact]
    public async Task LegacyAddress_WithUnicodeCaseAndOuterSpaces_IsPreserved()
    {
        await using var database = await NewsletterDatabase.CreateAsync();
        var subscribedAt = new DateTime(2026, 1, 1, 10, 0, 0);
        int originalId;
        await using (var seed = database.CreateDbContext())
        {
            var subscriber = new NewsletterSubscriber
            {
                Email = " CAFÉ@EXAMPLE.COM ",
                SubscribedAt = subscribedAt
            };
            seed.Subscribers.Add(subscriber);
            await seed.SaveChangesAsync();
            originalId = subscriber.Id;
        }

        var result = await database.Service.SubscribeAsync("café@example.com");

        Assert.Equal(NewsletterSubscriptionStatus.AlreadySubscribed, result);
        await using var verification = database.CreateDbContext();
        var saved = Assert.Single(await verification.Subscribers.AsNoTracking().ToListAsync());
        Assert.Equal(originalId, saved.Id);
        Assert.Equal(" CAFÉ@EXAMPLE.COM ", saved.Email);
        Assert.Equal(subscribedAt, saved.SubscribedAt);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-an-email")]
    [InlineData("reader @example.com")]
    [InlineData("reader@exam ple.com")]
    [InlineData("reader@@example.com")]
    [InlineData("reader\n@example.com")]
    [InlineData("reader\0@example.com")]
    public async Task InvalidAddress_IsRejectedWithoutChangingTheMailingList(string? email)
    {
        await using var database = await NewsletterDatabase.CreateAsync();
        await database.Service.SubscribeAsync("existing@example.com");

        await Assert.ThrowsAsync<ArgumentException>(() => database.Service.SubscribeAsync(email));

        await using var verification = database.CreateDbContext();
        var saved = Assert.Single(await verification.Subscribers.AsNoTracking().ToListAsync());
        Assert.Equal("existing@example.com", saved.Email);
    }

    [Fact]
    public async Task OverlongAddress_IsRejectedWithoutSavingARow()
    {
        await using var database = await NewsletterDatabase.CreateAsync();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            database.Service.SubscribeAsync(new string('a', 250) + "@example.com"));

        await using var verification = database.CreateDbContext();
        Assert.Empty(await verification.Subscribers.ToListAsync());
    }

    [Fact]
    public async Task ConcurrentEquivalentRequests_SaveExactlyOneSubscription()
    {
        await using var database = await NewsletterDatabase.CreateAsync();
        var start = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var inputs = new[] { "reader@example.com", "READER@EXAMPLE.COM", " Reader@Example.com ", "reader@example.com" };

        // Different worker threads and contexts model submissions from separate Blazor circuits.
        var requests = inputs.Select(email => Task.Run(async () =>
        {
            await start.Task;
            return await database.Service.SubscribeAsync(email);
        })).ToArray();
        start.SetResult(true);
        var results = await Task.WhenAll(requests);

        Assert.Equal(1, results.Count(result => result == NewsletterSubscriptionStatus.Subscribed));
        Assert.Equal(3, results.Count(result => result == NewsletterSubscriptionStatus.AlreadySubscribed));
        await using var verification = database.CreateDbContext();
        var saved = Assert.Single(await verification.Subscribers.AsNoTracking().ToListAsync());
        Assert.Equal("reader@example.com", saved.Email);
    }

    /// <summary>Owns one disposable database and creates a new context for each service operation.</summary>
    private sealed class NewsletterDatabase : IDbContextFactory<ApplicationDbContext>, IAsyncDisposable
    {
        private readonly string directory;
        private readonly DbContextOptions<ApplicationDbContext> options;
        public NewsletterSubscriptionService Service { get; }

        private NewsletterDatabase(string directory)
        {
            this.directory = directory;
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = Path.Combine(directory, "newsletter.db"),
                Pooling = false,
                DefaultTimeout = 5
            }.ToString();
            options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlite(connectionString).Options;
            Service = new NewsletterSubscriptionService(this);
        }

        public static async Task<NewsletterDatabase> CreateAsync()
        {
            var directory = Path.Combine(Path.GetTempPath(), $"petshop-newsletter-{Guid.NewGuid():N}");
            Directory.CreateDirectory(directory);
            var database = new NewsletterDatabase(directory);
            await using var db = database.CreateDbContext();
            await db.Database.EnsureCreatedAsync();
            return database;
        }

        public ApplicationDbContext CreateDbContext() => new(options);

        public Task<ApplicationDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(CreateDbContext());
        }

        public ValueTask DisposeAsync()
        {
            // Only this fixture's randomly named temporary directory is removed.
            Directory.Delete(directory, recursive: true);
            return ValueTask.CompletedTask;
        }
    }
}
