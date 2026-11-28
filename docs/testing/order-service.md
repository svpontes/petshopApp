# Order creation service verification

Issue: #20 — Implement order creation service.

The order service already creates orders from database product prices and signed-in
customer identity. This change adds focused service tests without changing checkout
presentation, application services, database mappings or migrations.

## New automated coverage

`PetShopApp.Tests/OrderServiceTests.cs` invokes the public `CreateOrderAsync` operation
with real SQLite transactions and Identity-backed authentication. Each test creates
its own in-memory database; no application connection string or developer account
is read or modified. Fixed expected amounts verify the current 10% promotion.

| Requirement | Evidence |
| --- | --- |
| Save one complete order and return its actual ID | A mixed request checks the single stored order, positive returned ID, owner, trimmed delivery fields, status and timestamp. |
| Preserve purchase-time line information | The saved JSON is read back and every product ID, name, image, selected option, quantity and discounted unit price is checked. |
| Calculate totals using trusted product data | Product, priced variant and CSV option lines use explicit expected unit prices and total; the variant product's base price deliberately differs from its variant price. |
| Apply current prices and currency rounding | Product and variant prices change after request preparation; assertions check the new stored prices, midpoint rounding and totals. |
| Validate contact and delivery fields | Missing name, email, phone or address and malformed email fail without creating orders or changing stock. |
| Reject invalid order contents | Null or empty requests, null collections, null lines, invalid IDs and nonpositive quantities fail without writes. |
| Reject invalid catalog selections | Missing products, missing priced variants, invalid CSV options and options on a plain product fail even after a valid first line. |
| Reject negative catalog prices | Invalid product and variant prices fail without order or stock changes. |
| Associate orders with authenticated customers | Two customers submit identical recipient information; each stored order belongs to the correct signed-in account. |
| Accept an omitted option for plain products | A null plain-product option is stored as an empty string. |

## Existing coverage retained

- `IdentityAuthorizationTests.ProtectedServices_RejectDirectAnonymousCalls` verifies
  direct anonymous calls cannot bypass page authorization.
- `StockTests.Checkout_RollsBackStockWhenOrderSavingFails` forces an order insert
  failure and verifies inventory rollback and the absence of a partial order.
- The remaining checkout tests in `StockTests` cover stock availability, rollback
  across mixed stock pools and concurrent attempts to buy the last unit.
- PR #94 separately verifies historical persistence, mappings and migrations.
  Its tests remain part of that PR until it is merged into `main`.

## Run locally

Run these commands from the repository root in PowerShell. All code comments and
test documentation are in English.

```powershell
# Restore both projects before compiling.
dotnet restore .\PetShopApp.slnx
if ($LASTEXITCODE -ne 0) { throw "Restore failed." }

# Build application and test assemblies.
dotnet build .\PetShopApp.slnx --no-restore
if ($LASTEXITCODE -ne 0) { throw "Build failed." }

# Run the complete suite, including existing stock and authorization tests.
dotnet test .\PetShopApp.slnx --no-build --no-restore
if ($LASTEXITCODE -ne 0) { throw "Tests failed." }
```

For a focused rerun:

```powershell
# Run only the new order service scenarios.
dotnet test .\PetShopApp.Tests\PetShopApp.Tests.csproj --no-build --no-restore `
    --filter "FullyQualifiedName~OrderServiceTests"
```

## Review boundaries

- Customer phone is validated by the existing service but is not yet stored on
  `Order`. Persisting it remains a separate #21 change.
- Recalculating an order using current catalog prices does not resolve how the
  checkout page communicates a price change before final confirmation; that UI
  decision also belongs to #21.
- These tests do not implement payments, order status management, CI or deployment.
- Another team member must review the PR before #20 is considered complete.
