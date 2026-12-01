using Microsoft.AspNetCore.Components;
using PetShopApp.Services;

namespace PetShopApp.Tests;

/// <summary>Protects notice ownership when pages, asynchronous actions and close events overlap.</summary>
public sealed class AppFeedbackServiceTests
{
    /// <summary>A component removed by navigation cannot erase another component's newer result.</summary>
    [Fact]
    public void ClearOwner_PreservesANewerNoticeFromAnotherSource()
    {
        var feedback = new AppFeedbackService();
        var oldOwner = Guid.NewGuid();
        var currentOwner = Guid.NewGuid();
        feedback.Publish(oldOwner, "Previous action");
        var currentId = feedback.Publish(currentOwner, "Product added");

        feedback.ClearOwner(oldOwner);

        Assert.Equal(currentId, feedback.Current?.Id);
        feedback.ClearOwner(currentOwner);
        Assert.Null(feedback.Current);
    }

    /// <summary>A queued click on an obsolete window must not dismiss its replacement.</summary>
    [Fact]
    public async Task DismissAsync_RejectsAnOldCloseToken()
    {
        var feedback = new AppFeedbackService();
        var owner = Guid.NewGuid();
        var oldId = feedback.Publish(owner, "Product added");
        var currentId = feedback.Publish(owner, "Product added");

        await feedback.DismissAsync(oldId);

        Assert.NotEqual(oldId, currentId);
        Assert.Equal(currentId, feedback.Current?.Id);
    }

    /// <summary>Repeated close events invoke the source callback only once.</summary>
    [Fact]
    public async Task DismissAsync_ClearsTheNoticeAndInvokesItsCallbackOnce()
    {
        var feedback = new AppFeedbackService();
        var calls = 0;
        var callback = EventCallback.Factory.Create(new object(), () => calls++);
        var id = feedback.Publish(Guid.NewGuid(), "Profile updated", onDismiss: callback);

        await feedback.DismissAsync(id);
        await feedback.DismissAsync(id);

        Assert.Null(feedback.Current);
        Assert.Equal(1, calls);
    }

    /// <summary>A follow-up notice created by a close callback remains visible.</summary>
    [Fact]
    public async Task DismissAsync_PreservesAReplacementCreatedByTheCallback()
    {
        var feedback = new AppFeedbackService();
        var callback = EventCallback.Factory.Create(new object(), feedback.ShowBagAdded);
        var id = feedback.Publish(Guid.NewGuid(), "Previous action", onDismiss: callback);

        await feedback.DismissAsync(id);

        Assert.Equal("/cart", feedback.Current?.ActionHref);
        Assert.Equal("View Bag", feedback.Current?.ActionText);
        Assert.NotEqual(id, feedback.Current?.Id);
    }
}
