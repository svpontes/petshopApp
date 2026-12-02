using System.ComponentModel.DataAnnotations;
using System.Data;
using Microsoft.EntityFrameworkCore;
using PetShopApp.Data;
using PetShopApp.Models;

namespace PetShopApp.Services;

/// <summary>Distinguishes a new saved opt-in from an address already on the mailing list.</summary>
public enum NewsletterSubscriptionStatus
{
    Subscribed,
    AlreadySubscribed
}

/// <summary>Stores newsletter opt-ins without requiring an account or changing existing subscribers.</summary>
public sealed class NewsletterSubscriptionService(IDbContextFactory<ApplicationDbContext> dbFactory)
{
    /// <summary>Validate and normalize the address, then add it at most once through this service.</summary>
    public async Task<NewsletterSubscriptionStatus> SubscribeAsync(
        string? email, CancellationToken cancellationToken = default)
    {
        var normalizedEmail = (email ?? "").Trim().ToLowerInvariant();
        if (normalizedEmail.Length == 0)
            throw new ArgumentException("Please enter your email address.");

        if (normalizedEmail.Length > 254 ||
            normalizedEmail.Any(character => char.IsWhiteSpace(character) || char.IsControl(character)) ||
            !new EmailAddressAttribute().IsValid(normalizedEmail))
        {
            throw new ArgumentException("Please enter a valid email address without spaces.");
        }

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        // SQLite's non-deferred serializable transaction serializes the check and insert.
        // A second submission must observe a completed first submission before deciding to add.
        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);

        // Compare the small existing list in .NET so legacy Unicode casing and whitespace
        // follow the same rules as new input; SQLite lower() is ASCII-only by default.
        var existingEmails = await db.Subscribers.AsNoTracking()
            .Select(subscriber => subscriber.Email)
            .ToListAsync(cancellationToken);

        if (existingEmails.Any(existing => string.Equals(
                existing.Trim(), normalizedEmail, StringComparison.OrdinalIgnoreCase)))
        {
            await transaction.CommitAsync(cancellationToken);
            return NewsletterSubscriptionStatus.AlreadySubscribed;
        }

        db.Subscribers.Add(new NewsletterSubscriber
        {
            Email = normalizedEmail,
            SubscribedAt = DateTime.Now
        });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return NewsletterSubscriptionStatus.Subscribed;
    }
}
