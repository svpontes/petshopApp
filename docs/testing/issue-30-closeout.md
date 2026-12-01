# Customer workflow verification closeout (#30)

## Keep the existing execution record

Continue using `docs/testing/core-workflow-results.md` and the existing local
test notes. Do not overwrite that file with an earlier template: it may contain
results, test order IDs and retest evidence that are not committed yet.

Earlier user-reported checks covered registration, authentication, cart behavior,
checkout price review, stock protection, variant price editing and centered
notifications. Those reports help focus the remaining work, but they do not prove
that every scenario passed on the final integrated commit. Record the actual
execution evidence and tested version rather than inventing missing results.

The repository review on 2026-11-30 found main at
`68132934872303cd9fc10a6fa56dbda6845999bd` and PRs #97 and #98 still open. Recheck
their real merge state when preparing the final results PR. Locally integrated
feature changes are not evidence that the same version was merged into main.

## Identify the code being verified

Run the following in the application checkout, not in an unrelated CI worktree:

```powershell
# Identify the current source, SDK and any source edits outside the recorded commit.
Set-Location E:\petshop-team
git status --short --branch
git rev-parse HEAD
git rev-parse 'HEAD^{tree}'
dotnet --version
```

Record tester, execution date/time zone, browser/version, desktop/mobile viewport,
the isolated database, exact tested commit and actual automated test count. A HEAD
SHA alone does not identify uncommitted source edits. Save the relevant feature
changes in their own reviewed commits before recording final release evidence.
Do not stage unrelated databases, generated logs or uploads with `git add .`.

## Finish or confirm the critical scenarios

Reconcile WF-01 through WF-12 with the existing results. If a later change affects
one of them, retest that scenario and its directly related workflow. For WF-13
through WF-20, use the table below to confirm actual results rather than assuming
that a general report of passing tests covered every case.

| ID | Action | Required observation | Actual result / evidence |
| --- | --- | --- | --- |
| WF-13 | Refresh A's saved confirmation; open it as B; try a missing order ID. | No duplicate order. A sees saved values. B and missing IDs expose no private data. | Pending confirmation |
| WF-14 | Update A's permitted profile fields, refresh and sign in again. | Fields persist, email is read-only, and B is unaffected. | Pending confirmation |
| WF-15 | Open A's history after an admin changes the current product name and price. | Purchase-time names, prices, quantities and totals remain historical snapshots. | Pending confirmation |
| WF-16 | Buy Again for an available option; repeat for an unavailable or removed option. | Correct option and quantity use current prices and promotion. Unavailable selections give clear feedback without false success. | Pending confirmation |
| WF-17 | Visit product/order administration as a normal customer and signed out. | Administrative data and changes remain protected. Public forms cannot grant the Admin role. | Pending confirmation |
| WF-18 | Create/edit a disposable product/category, cancel product deletion and try deleting an in-use category. | Authorized changes persist. Cancel preserves the product. In-use category deletion is blocked. | Pending confirmation |
| WF-19 | As admin, mark an order Shipped and then Delivered; refresh customer history. | Status persists and reaches the customer. Saved owner, phone, items and total remain unchanged. | Pending confirmation |
| WF-20 | Use desktop and a narrow viewport, then navigate the critical controls by keyboard. | Navigation, forms, gallery, checkout and history remain usable, labeled and free of horizontal overflow. | Pending confirmation |

Recent additions also need focused regression evidence:

| ID | Action | Required observation | Actual result / evidence |
| --- | --- | --- | --- |
| WF-21 | Scroll down in history, click Buy Again, dismiss the notice and follow View Bag. Repeat an error notice and the login notice. | Notifications stay centered in the current viewport, actions work, and the login backdrop keeps the text readable. | Pending final commit |
| WF-22 | Select each animal icon, combine the animal and product-category filters, switch animals on the same catalog page, and test an empty combination. | Correct animal/category intersection, no stale cards, readable empty state, and working Quick Add for the matching product. | Pending final commit |

The 70-product demo seed can supply isolated catalog data. It does not replace
testing sold-out cases, account isolation, historical snapshots or a failed
checkout. Create a disposable zero-stock selection when needed. Use synthetic
addresses, emails and phone numbers; avoid recording credentials or cookies.

## Defects and retesting

For each failure, create a separate defect issue containing the scenario ID,
tested commit, reproducible steps, expected and actual behavior, impact and safe
evidence. Link it to #30 and the affected feature issue. Record the fix PR/commit
and the actual retest result. Mark a dependent case Blocked only if the defect
prevents that case from being executed.

Do not replace an earlier failure silently with Pass. Keep the failure, fix and
retest references. A passing service test does not override a failing integrated
browser workflow.

## Completion

Close #30 when all agreed critical scenarios have documented actual results,
blocking defects are resolved and retested, desktop/mobile checks are recorded,
and the final tested version matches the integrated application. Keep #30 open
while these records or required feature integrations are still missing.

Prepare the results as a documentation PR after reconciling current main with the
tested candidate. Its diff should contain the intended execution evidence rather
than duplicate feature commits. CI from #31 provides repeatable automated checks;
the recorded browser results remain the evidence for the integrated journey.
