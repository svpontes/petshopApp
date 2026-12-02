# Footer newsletter signup

The footer contains a compact Newsletter heading, an email field and a JOIN button.
It keeps the existing red background with white text, borders and placeholder text.
On desktop, the block is the column immediately after Community, aligned with
the other footer link headings. On narrow screens the grid wraps the columns
and gives Newsletter its own row so the controls remain usable.

Visitors can subscribe without creating an account. NewsletterSubscriptionService
uses the existing Subscribers table and a context per submission. It trims outer
whitespace, stores lowercase addresses and rejects empty, malformed, overlong or
internally spaced addresses. A SQLite serializable transaction keeps the duplicate
check and insert together, including simultaneous submissions. Existing equivalent
addresses are compared in .NET and retain their original row and subscription date.
Other database writers do not gain a new uniqueness constraint from this change.

The form uses the shared centered feedback host for success, duplicate information
and errors. It clears the address only after a new subscription is saved. Failed
submissions retain entered values, and JOIN is disabled while saving. The form
becomes available after the Blazor connection is interactive.

Saved subscriptions are visible in Admin Ledger -> Subscribers -> Manage List
(`/admin/subscribers`) after refreshing that page. This feature records opt-ins;
it does not send newsletters, verify address ownership or configure an email provider.
No database model change or migration is required.

## Manual verification

1. Open a storefront page and check the Newsletter block in the red footer on
   desktop and a narrow viewport. Confirm that Newsletter aligns with Community
   on desktop and that the email and JOIN controls fit together on smaller screens.
2. Subscribe with a valid test address as a signed-out visitor. Check the centered
   confirmation and cleared field, then confirm the saved address in the admin list.
3. Submit the same address using uppercase letters and surrounding spaces. Check
   the already-subscribed notice and that no additional row was saved.
4. Submit an empty address, malformed text and an address with an internal space.
   Check the centered validation message, retained input and unchanged admin list.
5. Press Enter in the email field and repeat a click while saving. Verify the form
   does not reload the page and the subscription is recorded only once.
6. Follow the normal footer links and verify that the account menu, product editor
   and previously completed administration layout continue to work.
