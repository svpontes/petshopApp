# Order workflow verification (#21, #22, #23)

## Scope

The checkout uses the existing signed-in customer flow. The confirmation page
reads the saved order through OrderService. Administrators can view purchases
and change the fulfillment status from Processing to Shipped to Delivered.
No payment, cancellation, refund or shipping integration is added.

Status changes update only the status column, not the original purchase snapshot.
No new migrations are needed for these changes.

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
