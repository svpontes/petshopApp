# Core workflow verification (#30)

## Purpose and scope

Verify the integrated customer journey and the administrative operations that affect
orders, categories and stock. This is a focused regression pass over critical flows,
not a requirement to retest every cosmetic detail or every implementation method.

The existing automated suite covers detailed service boundaries, authorization,
stock races, rollback and persistence. The manual pass below checks the integrated
user experience, browser behavior and responsive layouts.

## Candidate and existing evidence

Prepared on 2026-11-30. The following pull requests are still under review:

| Source | Reviewed reference | Scope |
| --- | --- | --- |
| main | `68132934872303cd9fc10a6fa56dbda6845999bd` | Baseline through merged PR #96 |
| PR #97 | `29b3e969f281a1863dc0b9ff43a14823081671be` | Checkout, price review, phone, confirmation and order administration |
| PR #98 | `03d22d5710b1a5b89512487310d502cc04f18b6b` | Product detail states, breadcrumbs and image fallback |

The two PR heads merge without conflicts. The combined candidate tree is
`9ee0403439c23e6f7a500c9a13bcf7f0fcf020a9`.
This identifies the checked source tree, not a merged release on GitHub.

Independent automated verification on this combined source: build succeeded with
0 warnings and 0 errors; 184 tests passed, 0 failed and 0 skipped. This evidence does
not claim that the manual regression pass below has already been executed.

Earlier component-level evidence is recorded in:

- `docs/testing/order-workflow.md`
- `docs/testing/checkout-price-review.md`
- `docs/testing/product-detail.md`
- `docs/testing/order-service.md`

Do not copy their earlier pass results into this final regression table without
running the corresponding integrated workflow on the candidate recorded below.

## Execution record

Fill these fields before starting. Record the actual values returned by Git and
the installed environment; do not place passwords, cookies or customer data here.

| Field | Actual value |
| --- | --- |
| Tester | Pending |
| Execution date and time zone | Pending |
| Tested code commit (`git rev-parse HEAD`) | Pending |
| Tested source tree (`git rev-parse HEAD^{tree}`) | Pending |
| PR #97 head | Pending |
| PR #98 head | Pending |
| .NET SDK (`dotnet --version`) | Pending |
| Browser and version | Pending |
| Desktop viewport | Pending |
| Narrow viewport | Pending |
| Database | `E:\petshop-team\petshop-identity-authorization-test.db` |
| Application URL | `http://localhost:5177` |
| Build result | Pending |
| Automated test result and actual count | Pending |
| Overall manual result | Pending |

Use `Pending`, `Pass`, `Fail` or `Blocked` for each scenario. Record what actually
happened and an evidence reference, such as the saved test order ID or a defect issue.
Avoid screenshots that contain credentials or real personal details.

## Prepare the local candidate

Stop running applications before switching branches. Existing source changes must
already be committed. Untracked test databases and unrelated images remain outside
the commit and must not be added with a blanket `git add .` command.

This branch is for local integrated verification. Merging the PR references locally
does not approve or merge either PR on GitHub.

```powershell
Set-Location E:\petshop-team

# Require committed tracked work before creating the verification branch.
$pending = @(git status --porcelain --untracked-files=no)
if ($pending.Count -gt 0) { throw "Commit pending source changes before continuing." }

# Download the actual source commits to be tested together.
git fetch origin main refs/pull/97/head:refs/remotes/origin/pr-97 refs/pull/98/head:refs/remotes/origin/pr-98
if ($LASTEXITCODE -ne 0) { throw "Fetch failed." }

git switch --no-track -c test/core-workflow-verification origin/main
if ($LASTEXITCODE -ne 0) { throw "Could not create the verification branch." }

# Integrate the candidate locally while preserving both PR histories.
git merge --no-edit origin/pr-97
if ($LASTEXITCODE -ne 0) { throw "Review the PR 97 merge before continuing." }
git merge --no-edit origin/pr-98
if ($LASTEXITCODE -ne 0) { throw "Review the PR 98 merge before continuing." }

# Record the exact source and SDK in the execution table.
git rev-parse HEAD
git rev-parse 'HEAD^{tree}'
git rev-parse origin/pr-97
git rev-parse origin/pr-98
dotnet --version

# Build and test both projects before the manual pass.
dotnet build .\PetShopApp.slnx
if ($LASTEXITCODE -ne 0) { throw "Build failed." }
dotnet test .\PetShopApp.slnx --no-build --no-restore
if ($LASTEXITCODE -ne 0) { throw "Tests failed." }

# Start with the existing isolated database used for earlier feature verification.
$env:ASPNETCORE_ENVIRONMENT = "Development"
$env:DOTNET_ENVIRONMENT = "Development"
$env:ConnectionStrings__PetShopDatabase = "Data Source=E:\petshop-team\petshop-identity-authorization-test.db"
dotnet run --project .\PetShopApp.csproj --no-build --no-launch-profile --urls "http://localhost:5177"
```

If the branch already exists, inspect it before reusing it; do not delete or reset
earlier test work. If PR heads change during review, record and retest the updated
candidate rather than claiming the original evidence covers unseen changes.

## Test data

Use two disposable customer accounts, A and B, plus an existing development admin.
Use separate browser profiles or a normal/private window for the customer and admin.
Both sessions must connect to the same local application and test database.

Prepare disposable products with known prices and stock:

- One plain product with no options.
- One product with two priced variants, including 2.2 lb and 11 lb.
- One product with same-price CSV options that share a stock pool.
- One sold-out or removable product for unavailable/reorder cases.

Record starting prices and quantities as needed. Keep an order with a known saved
ID for confirmation, history and status cases. Use test addresses and phones only.

## Critical regression scenarios

| ID | Steps | Expected result | Status | Actual result / evidence |
| --- | --- | --- | --- | --- |
| WF-01 | Register customer A with a valid email, strong matching passwords and required fields. | One customer account is created; the agreed automatic sign-in flow and greeting work. | Pending | Pending |
| WF-02 | Attempt the same email with different casing and outer spaces; try an internal email space and mismatched passwords. | No duplicate account; invalid input is rejected with clear feedback and correct fields retained. | Pending | Pending |
| WF-03 | Sign in, refresh the page, navigate directly to Profile, then sign out from the account menu. | Valid session survives refresh/navigation; logout ends it and returns to Home. | Pending | Pending |
| WF-04 | Add a selection as A, sign out, and sign in as B. | A's shopping selections and private account/order information are not exposed to B. | Pending | Pending |
| WF-05 | Browse the catalog, select a category and open one matching product. | Filtering follows the category relationship and the opened product matches the selected card. | Pending | Pending |
| WF-06 | Check a product's details/gallery and an invalid product URL; use a disposable broken image path. | Correct details and breadcrumbs; helpful missing-product state; local image fallback; keyboard gallery works. | Pending | Pending |
| WF-07 | Open Quick Add for the weighted product and select different variants. | Numerical weight order starts with 2.2 lb; selected prices, promotion and availability are correct. | Pending | Pending |
| WF-08 | Add plain, variant and CSV selections; add an identical option again; change quantities and remove a line. | Same selections combine correctly; stock limits hold, CSV options share their pool, totals update and removal works. | Pending | Pending |
| WF-09 | Open checkout signed out with a visitor bag, then sign in. | Login is required; permitted guest selections follow the agreed adoption policy without adopting another customer's bag. | Pending | Pending |
| WF-10 | Submit a valid order with a phone different from the saved profile phone. | One order is saved with correct owner, option quantities, discounted total and submitted phone; stock decreases once; purchased quantities leave the bag. | Pending | Pending |
| WF-11 | With checkout open, change a selected price in the admin browser; submit, review and confirm again. | First attempt creates no order or stock change; updated summary requires a second click; entered data and cart remain available. | Pending | Pending |
| WF-12 | Reduce a selected product's available stock after opening checkout, then submit. | Insufficient stock blocks the order without partial writes; selections and entered form fields are retained. | Pending | Pending |
| WF-13 | Refresh a saved confirmation, then request its URL as B and request a missing ID. | Refresh creates no duplicate; confirmation uses saved values; inaccessible orders expose no private details. | Pending | Pending |
| WF-14 | Update A's profile contact/address fields, refresh and sign in again. | Updated permitted fields persist; email remains read-only and another account is unaffected. | Pending | Pending |
| WF-15 | View A's order history and change a purchased product's current price/name in admin. | History shows A's orders and keeps purchase-time item names, prices and quantities. | Pending | Pending |
| WF-16 | Buy Again for an available historical option, then repeat with a removed/sold-out selection. | Correct option/quantity uses current price/promotion; unavailable selections show feedback without false success. | Pending | Pending |
| WF-17 | Open product and order administration as a normal customer and signed out. | Administrative data and operations remain protected; no role can be granted through public registration or profile forms. | Pending | Pending |
| WF-18 | Create/edit a disposable product and category; cancel product deletion; attempt deletion of an in-use category. | Authorized edits persist, Cancel preserves the product, in-use category deletion is blocked and notices are readable. | Pending | Pending |
| WF-19 | As admin, mark a test order Shipped and then Delivered; refresh it and customer history. | Status persists and appears to the customer; original items, total, owner and phone remain unchanged; status feedback is centered. | Pending | Pending |
| WF-20 | Use a narrow viewport and keyboard on navigation, product gallery, account forms, checkout and ledger. | Controls remain labeled, reachable and usable without horizontal overflow; dismissible notices close correctly. | Pending | Pending |

## Failure handling and retesting

For every Fail, create a separate defect issue containing the tested commit, browser,
case ID, minimal reproduction steps, expected/actual result and safe evidence.
Link the defect below and to the affected feature issue. Mark dependent scenarios
Blocked only when the defect actually prevents executing them.

| Defect issue | Scenario ID | Severity / impact | Fix PR or commit | Retest result |
| --- | --- | --- | --- | --- |
| None recorded yet | — | — | — | — |

A passing service test does not replace a failed browser workflow. After a code fix,
rerun the affected scenario and directly related workflows; update their evidence
instead of silently replacing the earlier failure record.

## Completion and documentation PR

Close #30 only after all agreed scenarios have actual recorded results, blocking
defects are resolved/retested, and the final candidate is identified. Verify that
the tested #97/#98 versions match the versions ultimately integrated into main.

Keep this document local while #97 and #98 are awaiting integration. Once both are
merged, incorporate current main into this verification branch before preparing a
documentation PR. Check `git diff origin/main...HEAD --stat`; it should contain only
the intended verification document and any explicitly reviewed test documentation,
not duplicate feature changes already delivered by the earlier PRs.

Record any changed source and rerun relevant verification if main includes additional
code beyond the tested candidate. Stage only this document for the results commit;
databases, uploaded images, logs and credentials remain outside the PR.

After workflow verification, continue with #31 (CI), #32 (deployment and smoke tests)
and #33 (final worksheet and team demonstration). Issues #8, #10, #24 and #25 also need
their remaining review/status evidence reconciled with the already merged work.
