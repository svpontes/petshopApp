# Order workflow verification (#21, #22, #23)

## Scope

The checkout uses the existing signed-in customer flow. The confirmation page
reads the saved order through OrderService. Administrators can view purchases
and change the fulfillment status from Processing to Shipped to Delivered.
No payment, cancellation, refund or shipping integration is added.

Status changes update only the status column, not the original purchase snapshot.
The original PR #97 requires no migration. Its integration with #21 retains
`20261128225715_AddOrderCustomerPhone`, which must already be applied to the selected
local test database. No additional migration is introduced by this integration.

## Automated checks

Run from the repository root:

```bash
dotnet build PetShopApp.slnx
dotnet test PetShopApp.slnx --no-build
```

OrderServiceTests now includes confirmation ownership, repeated reads, missing
orders, signed-out access, admin listing, valid and invalid status changes,
purchase snapshot preservation and revoked admin access. Each test uses an
isolated SQLite database. The existing order creation, pricing and inventory
tests remain in place.

## Browser checks (record actual results before requesting review)

Use a local test database and test customer/admin accounts. See
`docs/security/identity-local-accounts.md` for account setup. Do not use live data.

| Check | Expected | Result |
| --- | --- | --- |
| Open checkout signed out | Redirect to login | Not individually recorded |
| Sign in with a populated bag, refresh checkout | Account and bag are restored | Not individually recorded |
| Submit empty or invalid delivery fields | Validation; no order created | Not individually recorded |
| Submit a valid order (including a variant) | One saved order; correct total; empty bag; correct confirmation | Not individually recorded |
| Quickly click Place Order twice | Only one order for this submission | Not individually recorded |
| Request more items than are in stock | Helpful error; cart preserved; no partial order | Not individually recorded |
| Refresh confirmation | Same reference and items; no duplicate order | Not individually recorded |
| Change URL to a different customer's order or missing ID | No private order information | Not individually recorded |
| Sign in as an admin and open /admin/orders | Orders newest first, correct item names and historical prices | Not individually recorded |
| Mark an order Shipped, then Delivered | Changes persist after refresh; prices and items unchanged | Not individually recorded |
| Refresh the customer's order history | New status is displayed | Not individually recorded |
| Open /admin/orders as a normal customer | Access denied | Not individually recorded |
| Check checkout, confirmation, and admin pages on a narrow screen and with keyboard | Fields, buttons and totals remain usable | Not individually recorded |

A second team member should review the changes after the build, tests and
browser checks pass. The status transitions are a proposed minimal workflow;
confirm them with the team if a different fulfillment process was agreed.

## Verification results - 2026-11-29

- Tester: Steven Kemendics
- Build successful.
- Automated tests: 149 passed, 0 failed, 0 skipped.
- Manual checkout, order confirmation and admin order
  management checklist passed according to the tester.
- Testing was performed using a separate local database.
- Individual browser test results were not recorded separately.
- Peer review is pending.


## Integrated checkout and order workflow - 2026-11-30

This version combines Steven's original #97 confirmation/admin operations with
Sergio's tested #21 price-review and historical phone changes. Original commits
should remain in the merge history; do not replace the existing PR with copied
commits that lose its authorship.

### Preserved and adopted behavior

- Current server-calculated checkout quotes, per-line price comparison and explicit
  reconfirmation after any price change remain enabled.
- The saved delivery phone appears in confirmation and the administrator ledger.
- Customer confirmation reads use `GetCustomerOrderAsync`, with ownership and fresh
  session checks before returning information.
- Administrator listing and status mutation use service authorization, not direct
  component database access. Only Processing → Shipped → Delivered is supported.
- Status-only updates preserve historical contacts, totals and raw item JSON.
- Checkout accepts accented names and places, apostrophes and hyphens.
- Purchased quantities are removed only from the session that submitted the order.
  Later additions remain in the bag. `CartSessionStore.CompletePurchaseAsync` shares
  the existing persistence lock, so queued saves cannot restore purchased quantities.
- Browser storage failure after order commit is logged separately and does not
  present the saved order as a failed purchase or offer an automatic resubmission.
- Administrator success/error messages reuse centered `InventoryFeedback` notices
  and can be dismissed using the close button or Escape.

### Local integration steps

First commit the tested #21 source files on `fix/checkout-price-review` if they are
still pending. The previously created WIP checkpoint is sufficient; do not stage
databases, downloaded backups, unrelated documentation or images.

From a clean checkout work branch:

```powershell
Set-Location E:\petshop-team

# Preserve the tested checkout as the base of the integration branch.
if ((git branch --show-current) -ne "fix/checkout-price-review") {
    throw "Expected branch: fix/checkout-price-review."
}
$pendingTracked = @(git status --porcelain --untracked-files=no)
if ($pendingTracked.Count -gt 0) {
    throw "Commit the tested checkout source changes before integrating PR 97."
}

# Ensure the phone migration and quote implementation are included in the checkpoint.
git ls-files --error-unmatch -- Services/CheckoutQuote.cs PetShopApp.Tests/CheckoutTests.cs Migrations/20261128225715_AddOrderCustomerPhone.cs Migrations/20261128225715_AddOrderCustomerPhone.Designer.cs docs/testing/checkout-price-review.md
if ($LASTEXITCODE -ne 0) { throw "The checkout checkpoint is incomplete." }

git fetch origin main refs/pull/97/head:refs/remotes/origin/pr-97
if ($LASTEXITCODE -ne 0) { throw "Fetch failed." }
git merge --no-edit origin/main
if ($LASTEXITCODE -ne 0) { throw "Resolve the main update before continuing." }
git switch -c fix/pr97-checkout-integration
if ($LASTEXITCODE -ne 0) { throw "Could not create the integration branch." }

# Start the real merge so the PR author's commits remain in the final history.
git merge --no-commit --no-ff origin/pr-97
```

The reviewed PR head is `ae04e0423b19717b9e36318570f9fe7a195b67df`.
A conflict in `Components/Pages/Checkout.razor` is expected for this version.
If other files conflict or the PR head has changed, review that output before copying.

Copy only these eight prepared files, preserving their relative paths:

1. `Components/Pages/AdminOrders.razor`
2. `Components/Pages/Checkout.razor`
3. `Components/Pages/OrderSuccess.razor`
4. `Services/OrderService.cs`
5. `Services/CartSessionStore.cs`
6. `PetShopApp.Tests/OrderServiceTests.cs`
7. `PetShopApp.Tests/CheckoutTests.cs`
8. `docs/testing/order-workflow.md`

Then resolve the index and verify:

```powershell
# Stage the combined versions without adding unrelated files.
git add -- Components/Pages/AdminOrders.razor Components/Pages/Checkout.razor Components/Pages/OrderSuccess.razor
git add -- Services/OrderService.cs Services/CartSessionStore.cs
git add -- PetShopApp.Tests/OrderServiceTests.cs PetShopApp.Tests/CheckoutTests.cs docs/testing/order-workflow.md
if ($LASTEXITCODE -ne 0) { throw "Staging failed." }

$unresolved = @(git diff --name-only --diff-filter=U)
if ($unresolved.Count -gt 0) { throw "Unresolved merge conflicts remain." }
git diff --cached --check
if ($LASTEXITCODE -ne 0) { throw "Fix staged whitespace errors." }

dotnet build .\PetShopApp.slnx
if ($LASTEXITCODE -ne 0) { throw "Build failed." }
dotnet test .\PetShopApp.slnx --no-build --no-restore
if ($LASTEXITCODE -ne 0) { throw "Tests failed." }
git --no-pager diff --cached --stat
```

Do not complete or publish the merge until the integration browser checks below pass.
Use the same isolated development database already migrated for #21. No additional
migration is generated or applied in this integration step.

### Integration browser checks

| Scenario | Expected | Current evidence |
| --- | --- | --- |
| Complete a normal order and refresh confirmation | One saved order, correct quote total and saved delivery phone | Browser integration retest pending |
| Change a price in a separate administrator browser session | First submission requests review; second confirmed submission creates one order at the reviewed price | #21 previously reported passed; integration retest pending |
| Refresh or revisit checkout after a completed order | Purchased quantities do not return from browser storage | Browser integration retest pending |
| Enter accented names or places | Valid names such as Sérgio, D’Ávila and São Paulo pass validation | Automated validation passes; browser retest pending |
| Open another customer's confirmation URL | No private order details are returned | Automated service tests pass; browser retest pending |
| Open /admin/orders with an administrator | Correct snapshot names, prices, totals, saved phone and next status are displayed | Automated service/rendering tests pass; browser retest pending |
| Mark an order Shipped and then Delivered | Stored status changes; totals, phone and raw item JSON are unchanged | Automated service tests pass; browser retest pending |
| Update status after scrolling down the ledger | Result notice appears at the viewport center and dismisses without scrolling | Browser integration retest pending |
| Open the ledger with a customer account | Administrative data and mutations remain unavailable | Automated service tests pass; browser retest pending |
| Narrow screen and keyboard navigation | Confirmation, ledger and checkout controls remain usable | Browser integration retest pending |

Tests also simulate storage failure after order commit, additions during submission,
queued saves and switching to a different or freshly initialized session. These
use real protected-storage encryption with an in-memory sessionStorage substitute.
No test accesses developer credentials, browser storage or databases.


### Automated integration result

- Date: 2026-11-30.
- Build: successful; the pre-existing Breadcrumbs warning remains.
- Complete suite: 184 passed, 0 failed, 0 skipped.
- Includes the original #97 service scenarios, #21 quote/phone scenarios and added
  Unicode validation, cart persistence, session ownership and ledger rendering checks.
- Interactive browser integration checks remain pending; the original #21 manual
  test result does not replace the combined confirmation/admin retest.
