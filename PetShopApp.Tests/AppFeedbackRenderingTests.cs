using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PetShopApp.Components.Shared;
using PetShopApp.Services;

namespace PetShopApp.Tests;

/// <summary>Checks live host updates rather than assuming a layout rerenders unchanged child parameters.</summary>
public sealed class AppFeedbackRenderingTests
{
    [Fact]
    public async Task Host_UpdatesAfterPublishAndDismissWithoutRecreatingThePage()
    {
        var feedback = new AppFeedbackService();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(feedback);
        services.AddSingleton<NavigationManager>(new TestNavigation());
        await using var provider = services.BuildServiceProvider();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());
        var root = await renderer.Dispatcher.InvokeAsync(() => renderer.RenderComponentAsync<AppFeedbackHost>());

        Assert.DoesNotContain("inventory-feedback-layer", await renderer.Dispatcher.InvokeAsync(root.ToHtmlString));

        // A completed action must become visible even though the page itself has not rerendered.
        await renderer.Dispatcher.InvokeAsync(feedback.ShowBagAdded);
        var shown = await renderer.Dispatcher.InvokeAsync(root.ToHtmlString);
        Assert.Contains("inventory-feedback-layer", shown);
        Assert.Contains("Product added to the bag successfully!", shown);
        Assert.Contains("href=\"/cart\"", shown);
        Assert.Contains("View Bag", shown);

        await renderer.Dispatcher.InvokeAsync(() => feedback.DismissAsync(feedback.Current!.Id));
        Assert.DoesNotContain("inventory-feedback-layer", await renderer.Dispatcher.InvokeAsync(root.ToHtmlString));
    }

    /// <summary>Supplies a local base URI without using a browser or external account.</summary>
    private sealed class TestNavigation : NavigationManager
    {
        public TestNavigation() => Initialize("http://localhost/", "http://localhost/profile");
        protected override void NavigateToCore(string uri, bool forceLoad) { }
    }
}
