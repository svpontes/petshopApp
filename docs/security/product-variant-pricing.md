# Saved variant unit price editing

## Problem and behavior

The saved-variant editor previously displayed a fixed unit price and allowed only
stock updates. Administrators can now edit each saved variant's regular unit
price through its **Unit price** field and **Update price** button. The existing
**Update stock** action saves only the quantity.

The saved price remains visible beside the variant label until a price update
succeeds. The price and quantity inputs retain their independent drafts when
either action succeeds or fails. Cancelling an unsaved edit does not alter the
inventory list's saved values. A manual inventory refresh reloads saved values
and discards outstanding variant drafts.

## Authorization and data integrity

- `ProductAdministrationService.UpdateVariantPriceAsync` checks current Identity
  administrator authorization before validating and updating the selected row.
- Unit prices must be greater than zero, matching new-variant validation.
- An atomic update compares the price originally loaded by the administrator
  with the current database price. A changed price or missing variant rejects
  the update and asks the administrator to refresh and reopen the product.
- The database update writes only `ProductVariants.Price`. It does not write
  stock, labels, parent product prices, other variants or previous order data.
- Stock updates continue to compare the original quantity with the saved
  quantity. A price update cannot restore stock changed by another operation.
- Existing catalog, cart and order services read the saved variant price and
  apply the existing 10% promotion. Previous orders retain their purchase-time
  item snapshots and totals.
- Centered inventory feedback displays validation failures and success messages.
  The editor remains disabled during a pending mutation.

No database model change, migration or new service registration is required.

## Manual verification

Use the isolated development database and an Identity administrator account.
Keep the workflow test results document already being filled in; do not replace
it with this implementation note.

1. Open `/admin/products`, edit a product with at least two saved variants and
   record both unit prices and stock counts. For one option, enter `15.99` and
   click **Update price**. Expect the centered success message and the new saved
   price beside that option. Stock, other options and the base product price
   must remain unchanged.
2. Reload the page and reopen the product. Expect the updated price to persist.
   With stock available, reload the catalog and reopen Quick Add. Select this
   option and expect regular price `15.99` and promoted unit price `14.39`.
   Confirm the same current unit price when adding a fresh cart line.
3. Enter zero, a negative price or invalid numeric text, then click **Update
   price**. Expect an error and no database price change. Clear the price input
   and repeat. Correct the input and confirm that a valid price can be saved.
4. Change both inputs without saving. Click **Update price**: the stock draft
   must remain on screen but must not be written. Then click **Update stock**:
   the price must not change. Repeat in the reverse order to check that an
   unsaved price draft also survives a stock update.
5. Change a price without saving, click **Cancel**, then edit the same product
   again. Expect its last saved price, not the cancelled draft.
6. Open the product in two independent administrator sessions. Save a price in
   the first session and try a different price from the older second form.
   Expect a stale-price error; the first saved price must remain. Refresh and
   reopen in the second session before retrying.
7. Leave an administrator price editor open while another operation changes
   the same variant's stock. Save a new price. Expect that price to update
   without restoring the previous stock quantity.
8. Inspect an order purchased before the price change. Its item prices, contact
   details and total must remain unchanged.
9. With the PR #97 checkout implementation included, repeat WF-11 using this
   variant. Change its price from a separate administrator session after the
   customer has opened checkout. The first submit must update the quote and
   require review, without saving an order or reducing stock. A subsequent
   confirmation uses the revised quote.
10. Check the saved-variant row at a narrow viewport and with keyboard navigation.
    Inputs and buttons must wrap, retain visible labels, and identify the option
    in their accessible names. Customers must still be denied administration.

## Automated coverage

`ProductAdministrationServiceTests` covers authorized price persistence,
unauthorized and revoked callers, invalid prices and missing options, stale
prices, repeated decimal-price edits in SQLite, independent stock updates,
unchanged sibling and parent product data, catalog promotion amounts and
preservation of historical order snapshots.

Validation on 2026-11-30 used .NET SDK 10.0.402 and isolated SQLite databases:

- Main baseline `6813293` plus this change: 147 tests passed. The existing
  Breadcrumbs warning is still present on that baseline.
- Combined PR #97 and PR #98 candidate, original tree
  `9ee0403439c23e6f7a500c9a13bcf7f0fcf020a9`, plus this change: 192 tests passed;
  the application and tests build without warnings or errors.
- The eight new test cases exercise the price operation and the existing
  unauthorized-caller theory also checks that operation.
- Browser verification of the new controls remains a manual step.

Run the application and test projects together:

```powershell
# Build both projects before running tests against the updated source.
dotnet build .\PetShopApp.slnx
if ($LASTEXITCODE -ne 0) { throw "Build failed." }

# Execute the complete suite without rebuilding it.
dotnet test .\PetShopApp.slnx --no-build --no-restore
if ($LASTEXITCODE -ne 0) { throw "Tests failed." }

# Check source changes for whitespace errors.
git --no-pager diff --check
```
