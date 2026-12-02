# Centered product editor

The product inventory opens its existing create/edit form in a white native dialog
with a dimmed background. The sticky Add New Product action remains available while
browsing a long inventory. Search and inventory position are retained.

The body scrolls independently; the title, close button and Create/Update actions
stay visible. Native dialog behavior contains keyboard focus. Cancel, the close
button and Escape discard unsaved product fields and pending new-product variants.
Escape dismisses an active notice first. Backdrop clicks do not discard the draft.

Successful product saves close the editor after the inventory refresh and publish
the existing centered success notice. Validation and service errors keep entered
values in the editor. Its notices render inside the native top layer, preventing
the backdrop from covering them. Product deletion retains its existing confirmation.

Saved-variant Update price, Update stock and Add Variant retain their independent
save behavior and keep the editor open. Cancel does not undo those committed changes.
No service, authorization rule, database model, migration or package is changed.

## Manual verification

Use the isolated development database and an administrator account. Check desktop
and a narrow viewport using the application, not only a static rendering.

1. Scroll near the end of the list and edit a product. Check its fields, a white
   centered panel, dimmed background and unchanged inventory scroll position.
2. Use Add New Product while below the top of the list. Check a blank form and
   the optional variant fields before saving.
3. Scroll inside a long form. Confirm the page behind it stays still and that
   the header, close button and footer actions remain available.
4. Cancel, close with X and use Escape. Confirm unsaved product changes are not
   persisted, the search filter remains and focus returns to the opening control.
5. Trigger invalid fields, an incomplete variant and a duplicate option. Confirm
   that the dialog stays open, values remain and feedback is above the editor.
6. Save a valid new product and update an existing product. Confirm closure,
   centered success feedback and persistence after reloading the inventory.
7. Change a saved variant price and stock, then add a variant. Confirm the editor
   stays open, each explicit update persists and other unsaved product fields remain.
8. Use Tab and Shift+Tab, dismiss notices and test narrow-layout controls. Confirm
   focus stays in the dialog and no horizontal page overflow is introduced.
9. Recheck category management and cancel/confirm product deletion. Confirm those
   controls and their existing notices continue to work after closing the editor.
10. Leave a search active while creating a product. The search stays unchanged;
    clear it if the new product does not match the filter.

This changes application UI. Retest the affected WF-18 and WF-20 interactions and
record the actual result before declaring this revision verified for final delivery.
