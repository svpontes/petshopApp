// Keep editor lifetime state separate from product data and Blazor's rendered fields.
const sessions = new WeakMap();
let activeSession = null;

function release(session, restorePosition) {
    if (!session || sessions.get(session.dialog) !== session) return;
    sessions.delete(session.dialog);
    if (activeSession === session) activeSession = null;

    session.observer.disconnect();
    session.dialog.removeEventListener("cancel", session.onCancel);
    session.dialog.removeEventListener("close", session.onClose);
    document.documentElement.style.overflow = session.rootOverflow;
    document.body.style.overflow = session.bodyOverflow;
    document.body.style.paddingRight = session.bodyPadding;

    // A navigation removes the old dialog; do not move or focus its replacement page.
    if (restorePosition) {
        if (session.opener?.isConnected && !session.opener.disabled) {
            session.opener.focus({ preventScroll: true });
        }
        window.scrollTo({ left: session.scrollX, top: session.scrollY, behavior: "instant" });
    }
}

export function show(dialog) {
    if (!(dialog instanceof HTMLDialogElement)) {
        throw new Error("The product editor dialog is unavailable.");
    }
    if (sessions.has(dialog) && dialog.open) return;
    if (activeSession) close(activeSession.dialog);

    const root = document.documentElement;
    const session = {
        dialog,
        opener: document.activeElement,
        scrollX: window.scrollX,
        scrollY: window.scrollY,
        rootOverflow: root.style.overflow,
        bodyOverflow: document.body.style.overflow,
        bodyPadding: document.body.style.paddingRight,
        onCancel: event => event.preventDefault(),
        onClose: null,
        observer: null
    };
    session.onClose = () => release(session, dialog.isConnected);
    session.observer = new MutationObserver(() => {
        if (!dialog.isConnected) release(session, false);
    });
    sessions.set(dialog, session);
    activeSession = session;

    // Blazor decides whether Escape dismisses a notice or cancels an idle editor.
    dialog.addEventListener("cancel", session.onCancel);
    dialog.addEventListener("close", session.onClose);
    session.observer.observe(document.body, { childList: true, subtree: true });

    try {
        const previousWidth = root.clientWidth;
        const padding = Number.parseFloat(getComputedStyle(document.body).paddingRight) || 0;
        root.style.overflow = "hidden";
        document.body.style.overflow = "hidden";

        // Compensate only for an actually removed scrollbar, including stable-gutter layouts.
        const regainedWidth = root.clientWidth - previousWidth;
        if (regainedWidth > 0) document.body.style.paddingRight = `${padding + regainedWidth}px`;

        dialog.showModal();
        dialog.querySelector(".product-editor-body")?.scrollTo({ top: 0 });
        dialog.querySelector("#admin-product-name")?.focus({ preventScroll: true });
        window.scrollTo({ left: session.scrollX, top: session.scrollY, behavior: "instant" });
    } catch (error) {
        release(session, true);
        throw error;
    }
}

export function close(dialog) {
    if (!(dialog instanceof HTMLDialogElement)) return;
    const session = sessions.get(dialog);
    try {
        if (dialog.open) dialog.close();
    } finally {
        release(session, dialog.isConnected);
    }
}
