# Core workflow verification (#30)

## Purpose and scope

Verify the integrated customer journey and the administrative operations that affect
orders, categories and stock. This is a focused regression pass over critical flows,
not a requirement to retest every cosmetic detail or every implementation method.

The existing automated suite covers detailed service boundaries, authorization,
stock races, rollback and persistence. The manual pass below checks the integrated
user experience, browser behavior and responsive layouts.

## Candidate and existing evidence

Updated on 2026-12-01 using the supplied PowerShell output and the tester's
explicit confirmation that all twenty manual scenarios were executed and passed.

| Source | Reviewed reference | Scope / status |
| --- | --- | --- |
| Current main | `2d7d2e2c53db524e69f8c3a384494f3d844b73dc` | Includes merged PRs #98 and #99 |
| Local variant-price checkpoint | `3f774b4163319b6491c2442f5c79eb849dcad36e` | Saved variant price editing |
| Local feedback and animal-filter checkpoint | `c20186d9b282a860ab952ac6b16d6592d73a25d9` | Standardized notices and animal filtering; 211 automated tests passed |
| Current local candidate | `88e4c86b5cb418ac51c0d8f2ce24244a5ae27a7e` | Main merged without conflicts; 211 automated tests passed again |
| PR #97 version originally integrated locally | `29b3e969f281a1863dc0b9ff43a14823081671be` | Checkout, confirmation and order administration |
| PR #97 remote head at this review | `ab0fde1b700787fb3721c8e635ad226c358562ad` | Still open; do not assume the local history contains this exact head |

The local candidate includes application changes beyond current main. It is an
integration candidate, not a claim that those changes are already released.
The last merge reported only the CI workflow and its two supporting documents:
`.github/workflows/ci.yml`, `docs/testing/continuous-integration.md` and
`docs/testing/issue-30-closeout.md`.

### Automated evidence

The supplied 2026-12-01 PowerShell output confirms a successful Release restore
and build, followed by **211 tests passed, 0 failed and 0 skipped** on the current
local candidate. No build warnings or errors were reported. The test run took
12.0 seconds and generated a local TRX report in `TestResults` (13:57 run).

CI for current main also passed after PR #98 was merged:
<https://github.com/svpontes/petshopApp/actions/runs/46648281060>.
That hosted run checks main; it is not the 211-test run of the local candidate.

### Manual evidence and provenance

Tester: **Sergio Vieira Pontes**. On 2026-12-01 the tester explicitly confirmed
that all manual scenarios WF-01 through WF-20 were executed and passed, but the
results had not yet been entered in this document. The table below records that
confirmation retrospectively.

Per-scenario summaries paraphrase the expected conditions covered by that overall
Pass confirmation. They are tester-reported results, not an independent browser
execution by the assistant. Individual execution dates, exact manual source
commits, browser versions, viewport sizes, order IDs and screenshot references
were not retained in the supplied record. They are not invented here. The exact
current commit above is confirmed by the automated run and Git output; it does
not establish that every manual scenario was freshly rerun after the final merge.

The reported WF-20 pass covers desktop/narrow-layout and keyboard checks; exact
viewport dimensions are not recorded. Reconcile this candidate with the final
integrated application and retest affected workflows if application code changes.

Earlier component-level evidence remains in:

- `docs/testing/order-workflow.md`
- `docs/testing/checkout-price-review.md`
- `docs/testing/product-detail.md`
- `docs/testing/order-service.md`

## Execution record

| Field | Actual value |
| --- | --- |
| Tester | Sergio Vieira Pontes |
| Record consolidation date | 2026-12-01, Europe/Lisbon |
| Manual execution dates | Not recorded individually; all twenty passes confirmed on 2026-12-01 |
| Current locally validated code commit | `88e4c86b5cb418ac51c0d8f2ce24244a5ae27a7e` |
| Current application branch | `fix/order-history-centered-feedback` |
| Tested source tree (`git rev-parse HEAD^{tree}`) | Not supplied |
| PR #97 locally integrated version | `29b3e969f281a1863dc0b9ff43a14823081671be` |
| PR #97 current remote head | `ab0fde1b700787fb3721c8e635ad226c358562ad` (open at review) |
| PR #98 | Merged into main; included in the local main merge |
| PR #99 | Merged; GitHub Actions CI and required merge check configured |
| .NET SDK (`dotnet --version`) | Direct output not supplied in this execution record; global.json requires 10.0.402 |
| Test host runtime | .NET 10.0.13, from supplied xUnit output |
| Browser and version | Not recorded |
| Desktop viewport | WF-20 reported Pass; exact dimensions not recorded |
| Narrow viewport | WF-20 reported Pass; exact dimensions not recorded |
| Manual test database | `E:\petshop-team\petshop-identity-authorization-test.db` (selected workflow test database) |
| Application URL | `http://localhost:5177` |
| Build result | Pass — Release build succeeded |
| Automated test result and actual count | Pass — 211 passed, 0 failed, 0 skipped |
| Automated evidence | Supplied PowerShell output and local TRX report under `TestResults` |
| Overall manual result | Pass — WF-01 through WF-20, retrospectively recorded from tester confirmation |
| Manual evidence type | Tester attestation; individual artifact references not recorded |

Do not place passwords, cookies or real customer details in the execution record.

## Use the validated local candidate

The existing branch is already prepared and committed. Do not rerun an earlier
branch-creation or old PR-reference merge recipe from a previous template.

The current build is **Release**. Use `--configuration Release --no-build` when
starting it so the browser does not accidentally use an older Debug build.
The following commands inspect metadata and start the existing isolated manual
test session; the passing automated suite does not need another run solely for
this documentation update.

```powershell
& {
    Set-Location E:\petshop-team

    # Confirm the existing application checkout before starting the manual session.
    if ((git branch --show-current) -ne "fix/order-history-centered-feedback") {
        throw "Expected branch: fix/order-history-centered-feedback."
    }

    git rev-parse HEAD
    git rev-parse 'HEAD^{tree}'
    dotnet --version

    # Select the isolated development database used for workflow verification.
    $env:ASPNETCORE_ENVIRONMENT = "Development"
    $env:DOTNET_ENVIRONMENT = "Development"
    $env:ConnectionStrings__PetShopDatabase = "Data Source=E:\petshop-team\petshop-identity-authorization-test.db"

    # Start the already validated Release build on the agreed local URL.
    dotnet run --project .\PetShopApp.csproj --configuration Release --no-build --no-launch-profile --urls "http://localhost:5177"
}
```

If a later application commit is tested, record its actual hash and relevant
retest evidence. Untracked test databases and unrelated images remain local.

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
| WF-01 | Register customer A with a valid email, strong matching passwords and required fields. | One customer account is created; the agreed automatic sign-in flow and greeting work. | Pass | Tester-reported: Account creation, automatic sign-in and the customer greeting passed. Recorded 2026-12-01; individual artifact reference not retained. |
| WF-02 | Attempt the same email with different casing and outer spaces; try an internal email space and mismatched passwords. | No duplicate account; invalid input is rejected with clear feedback and correct fields retained. | Pass | Tester-reported: Duplicate email normalization, invalid internal spaces and password mismatch rejection passed. Recorded 2026-12-01; individual artifact reference not retained. |
| WF-03 | Sign in, refresh the page, navigate directly to Profile, then sign out from the account menu. | Valid session survives refresh/navigation; logout ends it and returns to Home. | Pass | Tester-reported: Refresh/navigation retained authentication; account-menu logout returned to Home. Recorded 2026-12-01; individual artifact reference not retained. |
| WF-04 | Add a selection as A, sign out, and sign in as B. | A's shopping selections and private account/order information are not exposed to B. | Pass | Tester-reported: Customer shopping selections and private account/order information remained isolated. Recorded 2026-12-01; individual artifact reference not retained. |
| WF-05 | Browse the catalog, select a category and open one matching product. | Filtering follows the category relationship and the opened product matches the selected card. | Pass | Tester-reported: Catalog browsing, category filtering and opening the matching product passed. Recorded 2026-12-01; individual artifact reference not retained. |
| WF-06 | Check a product's details/gallery and an invalid product URL; use a disposable broken image path. | Correct details and breadcrumbs; helpful missing-product state; local image fallback; keyboard gallery works. | Pass | Tester-reported: Product details, gallery, missing-product state, image fallback and keyboard gallery checks passed. Recorded 2026-12-01; individual artifact reference not retained. |
| WF-07 | Open Quick Add for the weighted product and select different variants. | Numerical weight order starts with 2.2 lb; selected prices, promotion and availability are correct. | Pass | Tester-reported: The 2.2 lb option preceded larger weights; variant prices, promotion and availability passed. Recorded 2026-12-01; individual artifact reference not retained. |
| WF-08 | Add plain, variant and CSV selections; add an identical option again; change quantities and remove a line. | Same selections combine correctly; stock limits hold, CSV options share their pool, totals update and removal works. | Pass | Tester-reported: Adding, combining, updating and removing cart selections respected stock pools and totals. Recorded 2026-12-01; individual artifact reference not retained. |
| WF-09 | Open checkout signed out with a visitor bag, then sign in. | Login is required; permitted guest selections follow the agreed adoption policy without adopting another customer's bag. | Pass | Tester-reported: Checkout required sign-in and applied the agreed guest-cart ownership/adoption behavior. Recorded 2026-12-01; individual artifact reference not retained. |
| WF-10 | Submit a valid order with a phone different from the saved profile phone. | One order is saved with correct owner, option quantities, discounted total and submitted phone; stock decreases once; purchased quantities leave the bag. | Pass | Tester-reported: Order owner, items, quantities, discounted total, submitted phone, stock deduction and cart clearing passed. Recorded 2026-12-01; individual artifact reference not retained. |
| WF-11 | With checkout open, change a selected price in the admin browser; submit, review and confirm again. | First attempt creates no order or stock change; updated summary requires a second click; entered data and cart remain available. | Pass | Tester-reported: A changed catalog price required review and a second confirmation without premature order or stock writes. Recorded 2026-12-01; individual artifact reference not retained. |
| WF-12 | Reduce a selected product's available stock after opening checkout, then submit. | Insufficient stock blocks the order without partial writes; selections and entered form fields are retained. | Pass | Tester-reported: Insufficient stock blocked checkout without partial orders or loss of entered data and selections. Recorded 2026-12-01; individual artifact reference not retained. |
| WF-13 | Refresh a saved confirmation, then request its URL as B and request a missing ID. | Refresh creates no duplicate; confirmation uses saved values; inaccessible orders expose no private details. | Pass | Tester-reported: Confirmation refresh avoided duplicates; other-customer and missing-order access exposed no private details. Recorded 2026-12-01; individual artifact reference not retained. |
| WF-14 | Update A's profile contact/address fields, refresh and sign in again. | Updated permitted fields persist; email remains read-only and another account is unaffected. | Pass | Tester-reported: Permitted profile fields persisted; email stayed read-only and the other account was unaffected. Recorded 2026-12-01; individual artifact reference not retained. |
| WF-15 | View A's order history and change a purchased product's current price/name in admin. | History shows A's orders and keeps purchase-time item names, prices and quantities. | Pass | Tester-reported: Order history retained purchase-time names, prices, quantities and totals after catalog changes. Recorded 2026-12-01; individual artifact reference not retained. |
| WF-16 | Buy Again for an available historical option, then repeat with a removed/sold-out selection. | Correct option/quantity uses current price/promotion; unavailable selections show feedback without false success. | Pass | Tester-reported: Buy Again used the correct option/quantity and current prices; unavailable selections gave feedback. Recorded 2026-12-01; individual artifact reference not retained. |
| WF-17 | Open product and order administration as a normal customer and signed out. | Administrative data and operations remain protected; no role can be granted through public registration or profile forms. | Pass | Tester-reported: Administrative pages and operations remained protected; public forms did not grant administrator privileges. Recorded 2026-12-01; individual artifact reference not retained. |
| WF-18 | Create/edit a disposable product and category; cancel product deletion; attempt deletion of an in-use category. | Authorized edits persist, Cancel preserves the product, in-use category deletion is blocked and notices are readable. | Pass | Tester-reported: Authorized product/category edits persisted, deletion cancellation preserved the product and in-use category deletion was blocked. Recorded 2026-12-01; individual artifact reference not retained. |
| WF-19 | As admin, mark a test order Shipped and then Delivered; refresh it and customer history. | Status persists and appears to the customer; original items, total, owner and phone remain unchanged; status feedback is centered. | Pass | Tester-reported: Shipped/Delivered status updates persisted in customer history while saved order values stayed unchanged. Recorded 2026-12-01; individual artifact reference not retained. |
| WF-20 | Use a narrow viewport and keyboard on navigation, product gallery, account forms, checkout and ledger. | Controls remain labeled, reachable and usable without horizontal overflow; dismissible notices close correctly. | Pass | Tester-reported: Desktop/narrow-layout and keyboard usability checks passed; exact viewport dimensions were not recorded. Recorded 2026-12-01; individual artifact reference not retained. |

## Failure handling and retesting

For every Fail, create a separate defect issue containing the tested commit, browser,
case ID, minimal reproduction steps, expected/actual result and safe evidence.
Link the defect below and to the affected feature issue. Mark dependent scenarios
Blocked only when the defect actually prevents executing them.

| Defect issue | Scenario ID | Severity / impact | Fix PR or commit | Retest result |
| --- | --- | --- | --- | --- |
| No unresolved blocking defect reported in the final tester confirmation | WF-01–WF-20 | No current blocker reported | Historical fixes discussed during development; issue links not consolidated here | Pass reported by tester |

A passing service test does not replace a failed browser workflow. After a code fix,
rerun the affected scenario and directly related workflows; update their evidence
instead of silently replacing the earlier failure record.

## Completion and documentation PR

The twenty agreed manual scenarios now have documented tester-reported Pass
results, and the current local candidate has a confirmed 211-test automated pass.
The remaining closeout work is source publication and final version reconciliation,
not fabricating missing screenshots or repeating unchanged tests solely to fill
this document.

Publish the committed application changes and this execution record for review.
PR #97 was still open at this review, and the current local branch includes its
older integrated version plus later variant-price, feedback and catalog changes.
Review the intended PR base and diff so the results PR does not unintentionally
replace or duplicate another collaborator's pending feature PR.

Before closing #30, reconcile the tested candidate with the final integrated
application. If application code changes during integration, retest affected
scenarios and record the actual results. Documentation-only commits can reference
the validated application commit without claiming a new browser test execution.

Stage this results document explicitly when committing it. Keep databases, generated
TRX reports, unrelated uploads and credentials outside the documentation commit.
Record the final PR/commit and relevant CI run as the published evidence.

Issue #31 CI is integrated and its main push run has passed. Deployment and smoke
tests (#32), final submission/demo (#33), and any remaining feature review/status
reconciliation are separate follow-up work.
