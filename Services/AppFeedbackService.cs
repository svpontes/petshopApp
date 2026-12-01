using Microsoft.AspNetCore.Components;

namespace PetShopApp.Services;

/// <summary>Describes one circuit-local notice and the component that owns it.</summary>
public sealed record AppFeedbackNotice(
    Guid Id, Guid Owner, string Message, string Title, bool IsError,
    string? ActionHref, string? ActionText, RenderFragment? ChildContent, EventCallback OnDismiss);

/// <summary>
/// Presents one notice at a time outside page panels and offcanvas transforms.
/// The service is scoped to the current Blazor circuit, never shared between customers.
/// </summary>
public sealed class AppFeedbackService
{
    public AppFeedbackNotice? Current { get; private set; }
    public event Action? Changed;

    /// <summary>Publishes a component-owned notice; every publication has a distinct close token.</summary>
    public Guid Publish(Guid owner, string message, string? title = null, bool isError = false,
        string? actionHref = null, string? actionText = null,
        RenderFragment? childContent = null, EventCallback onDismiss = default)
    {
        var id = Guid.NewGuid();
        Current = new(id, owner, message,
            title ?? (isError ? "Please review" : "Success"), isError,
            actionHref, actionText, childContent, onDismiss);
        Changed?.Invoke();
        return id;
    }

    /// <summary>A completed Quick Add can leave a notice visible after its panel is removed.</summary>
    public void ShowBagAdded() => Publish(Guid.Empty,
        "Product added to the bag successfully!", "Added to your bag!",
        actionHref: "/cart", actionText: "View Bag");

    /// <summary>Only the currently displayed notice can be dismissed by its close button.</summary>
    public async Task DismissAsync(Guid id)
    {
        if (Current is not { } notice || notice.Id != id) return;
        Clear();
        if (notice.OnDismiss.HasDelegate) await notice.OnDismiss.InvokeAsync();
    }

    /// <summary>Disposing an older page must not hide a newer component's notice.</summary>
    public void ClearOwner(Guid owner)
    {
        if (Current?.Owner == owner) Clear();
    }

    /// <summary>Navigation clears notices from the previous page without invoking its actions.</summary>
    public void Clear()
    {
        if (Current is null) return;
        Current = null;
        Changed?.Invoke();
    }
}
