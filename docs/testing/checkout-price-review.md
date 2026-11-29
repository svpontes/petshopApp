# Checkout price review and delivery phone

Issue: #21. This change is based on PR #94 (`fix/order-persistence`).
PR #96 adds independent order service tests and can be merged separately.

## Customer behavior

- Opening checkout requests an authorized, read-only summary from `OrderService`.
  It shows current database prices, selected options, quantities, the existing 10%
  promotion and the server-calculated total. Loading a summary never reserves stock.
- A summary is required before Place Order becomes available. Failed loads provide
  Retry Summary and Review your bag actions without clearing selections or form fields.
- Submission includes the displayed total and each displayed unit price as comparison
  values. The service recomputes every amount inside the order transaction.
- A changed unit price or total interrupts submission before order or stock writes.
  The returned summary is displayed with a warning. A second click is required after
  review; further catalog changes trigger the same check again.
- Even if two line-price changes cancel out in the total, the customer must review
  them. Submitted comparison prices never become trusted purchase prices.
- The page prevents repeated submissions while processing. A successful submission
  removes the purchased cart quantities and navigates using the actual saved order ID.
  Additional selections made through another cart control are preserved.
- Required form fields retain their existing field-level validation. Form values and
  bag contents remain available after a price, availability or submission failure.
- The submitted phone is trimmed and saved as `Orders.CustomerPhone`. Confirmation
  displays this saved delivery contact, rather than a later account profile value.

## Migration

`20261128225715_AddOrderCustomerPhone` adds one required TEXT column with an empty
default for old orders. Unknown historical phone numbers are not copied from current
profiles. Existing totals, dates, status, owners and raw item snapshots remain intact.
The earlier order-index migration from #94 is unchanged.

The existing order persistence migration test now inserts historical orders using
the columns available at its target version. It continues checking the original
index migration's upgrade, rerun and rollback without depending on newer columns.

## Local setup

Stop the application and close database editors before applying migrations.
Use only the dedicated local test database for this verification.

```powershell
Set-Location E:\petshop-team

# Explicitly select the isolated development database.
$env:ASPNETCORE_ENVIRONMENT = "Development"
$env:DOTNET_ENVIRONMENT = "Development"
$checkoutTestConnection = "Data Source=E:\petshop-team\petshop-identity-authorization-test.db"
$env:ConnectionStrings__PetShopDatabase = $checkoutTestConnection

# Restore and build both projects before applying the supplied migration.
dotnet restore .\PetShopApp.slnx
if ($LASTEXITCODE -ne 0) { throw "Restore failed." }
dotnet build .\PetShopApp.slnx --no-restore
if ($LASTEXITCODE -ne 0) { throw "Build failed." }

# Restore the existing local EF tool and update the selected test database.
dotnet tool restore
if ($LASTEXITCODE -ne 0) { throw "Tool restore failed." }
dotnet tool run dotnet-ef database update 20261128225715_AddOrderCustomerPhone `
    --project .\PetShopApp.csproj --context ApplicationDbContext `
    --connection "$checkoutTestConnection" --no-build
if ($LASTEXITCODE -ne 0) { throw "Migration failed." }

# Run all tests; their own isolated databases do not use the connection above.
dotnet test .\PetShopApp.slnx --no-build --no-restore
if ($LASTEXITCODE -ne 0) { throw "Tests failed." }

# Start the application only after successful migration and tests.
dotnet run --project .\PetShopApp.csproj --no-build --no-launch-profile --urls "http://localhost:5177"
```

Do not generate a second migration with the same purpose or edit old applied migrations.

## Manual verification

Use test products and accounts. For price changes, keep the customer's checkout tab
open and use a separate browser profile or private window for the administrator.
Both browser sessions must connect to the same running application and test database.
Changing accounts in the same browser session would also change the checkout identity.

| Scenario | Expected result |
| --- | --- |
| Anonymous visit to `/checkout` | Login is required before ordering. |
| Empty bag | No Place Order submission is available. |
| Signed-in customer | Available profile fields are prefilled. |
| Plain product, priced variant and CSV option | Correct options and quantities appear with current discounted unit prices and totals. |
| Change a price before opening checkout | The summary uses the new database price, even if the bag still holds an older price. |
| Change a product or selected variant price after loading checkout | First submission shows a price-change warning and updated summary; no order is saved and no stock is deducted. |
| Submit again after reviewing the new summary | Exactly one order is saved at the newly confirmed amount, the purchased selections are removed, and confirmation opens. |
| Change the price a second time before confirming | Submission is blocked again and the latest summary is displayed. |
| Increase one line and decrease another by the same discounted amount | A warning still requires review despite an unchanged total. |
| Stock becomes insufficient after loading checkout | Submission fails clearly; the bag and entered contact fields remain available. |
| Missing or invalid form fields | Field-level feedback appears without clearing other correct values. |
| Rapid repeated clicks while processing | The page does not send repeated order creation requests. |
| Enter a different valid delivery phone | Confirmation shows the entered phone; DB Browser → Browse Data → Orders → CustomerPhone contains that phone. |
| Change profile phone after an order | The previous order's saved phone remains unchanged. |
| Existing order created before this migration | Its phone remains empty; its original snapshot and total remain intact. |
| Narrow screen and keyboard navigation | Labels, inputs, summary, validation, retry and submission controls remain usable. |

## Automated evidence

`CheckoutTests` covers quote authorization, all three product option types, invalid
selections, shared CSV stock, increases and decreases, equal-total line changes,
forged comparison amounts, repeated repricing, disappearing stock, phone persistence,
server-rendered summaries and empty carts, plus legacy migration preservation.
Existing authorization, stock concurrency, rollback and order persistence tests remain enabled.

Static server rendering tests verify the generated summary and contact values. They
do not substitute for the interactive browser checks above.

## Scope boundaries

- No card information is requested and no payment integration is claimed.
- Confirmation still uses its existing authorized owner check; moving that read
  into a service is the separate #22 task.
- Product administration notifications from #95 are independent of this change.
- CI and deployment remain deferred to the final project stage.
