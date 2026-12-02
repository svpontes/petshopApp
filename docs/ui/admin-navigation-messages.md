# Administrator navigation and contact message layout

The account dropdown retains My Account and the existing protected End session
form. Accounts recognized as administrators by AuthService.IsAdmin also see
Admin Ledger (`/admin`) and Products (`/admin/products`). Customers and signed-out
visitors do not receive these administration shortcuts. The destination pages
retain their existing Identity authorization and fresh database role checks.

Contact message headings and cards now share a centered column with a maximum
width of 960 pixels. The cards use the available width on smaller screens and
wrap long email addresses, subjects and message text. Intentional line breaks
are preserved without adding indentation from the Razor markup. The existing
newest-first query and administrator access checks are retained.

No database migration, email notification or message-status feature is included.

## Manual verification

1. Sign in as an administrator and open the account dropdown. Follow Admin
   Ledger to `/admin` and Products to `/admin/products`.
2. Verify that My Account still opens `/profile` and End session signs out using
   the existing protected HTTP form.
3. Sign in as a customer. Verify that the administration shortcuts are absent
   and that direct access to either administration page remains denied.
4. Open `/admin/messages` as an administrator. On a wide screen, verify that the
   heading and message cards share a centered column instead of spanning the page.
5. Check a narrow viewport and a message with long text and line breaks. Verify
   that the email address, subject and message wrap without horizontal scrolling.
6. Submit a contact message from another window using the same application
   database, then refresh the administrator list. Verify its saved content and
   newest-first position.
7. Check the empty-message state with a separate development database if one is
   available; preserve the existing messages in the usual test database.
