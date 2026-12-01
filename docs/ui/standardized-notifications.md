# Standardized centered notifications

## Presentation

All operational feedback uses one centered viewport host in the active layout.
Notifications use the supplied red design, white centered text, rounded corners,
a top-right close button, and a white outlined action when one is appropriate.
A slightly deeper brand red (`#e51b2b`) keeps normal white text readable.
The current scroll position stays unchanged and messages remain visible until
closed, replaced by another operation, or cleared by navigation.

Adding a product uses the title **Added to your bag!** and the **View Bag** action.
This wording describes an addition to the cart; the purchase is completed later
at checkout. Product, category, profile, authentication and checkout notices
use titles and actions appropriate to their operation.

## Implementation

`AppFeedbackService` is scoped to the Blazor circuit. `AppFeedbackHost` renders
one `InventoryFeedback` view outside panel transforms and forms. Page instances
of `InventoryFeedback` publish their message and optional action to that host.
This also keeps Quick Add results visible after its offcanvas is removed.

Every publication has a unique close token and a source owner. Closing an older
window cannot dismiss a newer notice; disposing an older page cannot clear a
newer source's feedback. Navigation clears the previous page's notice. Closing
feedback changes presentation only and does not add products, place an order,
confirm a changed quote or alter stock.

The native product and category confirmation dialogs retain their modal focus
behavior, safe Cancel default, authorization and deletion rules. Their colors,
corners and buttons follow the same design. Framework errors and reconnect
windows are centered and use the same palette. Field hints, validation summaries,
loading indicators, empty states and stock badges remain contextual page content.

## Scope

The package includes the shared host and view, affected shopping and account
pages, administration confirmations, layout styling and test dependency setup.
It preserves the previously tested variant-price editor and checkout features.
No database migration or database replacement is required.

## Validation

Validation on 2026-11-30 used .NET SDK 10.0.402 against the combined PR #97 and
PR #98 candidate plus the previously tested variant-price correction.

- Application and test projects build with zero warnings and zero errors.
- 197 automated tests pass, including four notice ownership/close tests and a
  live host-rendering test covering publication and dismissal without page reload.
- Existing cart, stock, price-review, authorization and order tests remain passing.
- Manual browser verification remains required before recording the UI fix as Pass.

## Copy and retest

Use the existing notification branch and keep a saved checkpoint of unrelated
work. Extract this ZIP into a separate directory. `FILES-TO-COPY.txt` lists only
the project files to copy, including new files. Preserve their relative paths
under `E:\petshop-team`; merge folders and replace the named files only.
Do not replace an entire repository folder or copy any database.

The ZIP's root instruction files are delivery notes, not application source.
Keep the existing workflow results document; it is deliberately not included.

```powershell
# Build both projects after copying the complete notification package.
dotnet build .\PetShopApp.slnx
if ($LASTEXITCODE -ne 0) { throw "Build failed." }

# Verify the application and existing business rules together.
dotnet test .\PetShopApp.slnx --no-build --no-restore
if ($LASTEXITCODE -ne 0) { throw "Tests failed." }

git --no-pager diff --check
```

Manual checks:

1. Scroll near the bottom of a long order history. Click BUY AGAIN. The red
   notice stays centered and includes View Bag. Closing it retains the scroll
   position and the actual cart contents. Repeat the same action after closing.
2. Repeat with zero stock or a removed product. A centered error appears;
   unavailable products are not added and no success bag action is shown.
3. Add through Quick Add. Its panel closes and the success window remains
   centered in the full viewport. Add through Product Detail as well.
4. Check profile update success, repeated validation failures in registration,
   login errors and a cart stock warning. Correct input fields remain available.
5. Repeat the changed-price checkout case. The notice appears centrally;
   closing it does not place an order. The existing second confirmation is
   still required before an order is created.
6. Create/edit products and categories, cancel deletion using Cancel and the
   new close button, then confirm deletion of a disposable test record. Check
   order status success and failure notices.
7. Check keyboard access to close/actions, a narrow mobile viewport, and long
   product names. The notice wraps and scrolls inside the viewport if necessary.
8. Check the reconnect window if deliberately interrupting the test connection.
   Restore the connection before continuing other workflow tests.
