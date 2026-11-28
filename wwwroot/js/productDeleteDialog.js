// Native dialogs contain keyboard focus and restore it to the opener after closing.
const configuredDialogs = new WeakSet();

export function show(dialog) {
    if (!configuredDialogs.has(dialog)) {
        // Blazor handles Escape so a request in progress cannot be dismissed early.
        dialog.addEventListener("cancel", event => event.preventDefault());
        configuredDialogs.add(dialog);
    }
    if (!dialog.open) dialog.showModal();
}

export function close(dialog) {
    if (dialog.open) dialog.close();
}
