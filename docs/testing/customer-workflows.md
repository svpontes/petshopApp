# Customer Workflow Verification

<!-- Record observed results; do not mark unexecuted scenarios as passed. -->

Related issue: #30

## Execution details

- Tested commit:
- Test date:
- Tester: Sergio Vieira Pontes
- Browser and viewport:
- Database: petshop-workflows-test.db

## Test scenarios

| ID | Scenario | Expected result | Result |
|---|---|---|---|
| REG-01 | Register a customer with valid information. | One customer account is created successfully. | Not run |
| REG-02 | Register the same email using different capitalization. | Registration is rejected without creating another account. | Not run |
| REG-03 | Register an email containing an internal space. | Validation rejects the email. | Not run |
| AUTH-01 | Sign in with an incorrect password. | Access is denied and a generic error message appears. | Not run |
| AUTH-02 | Sign in, open the profile, log out, and attempt to open the profile again. | Login works; logout removes access to the protected profile. | Not run |
| PRO-01 | Update profile information, log out, and sign in again. | Saved profile information remains available. | Not run |
| CART-01 | Add a product without options. | The product appears with the correct quantity and promotional price. | Not run |
| CART-02 | Add the same product and option twice. | One cart line remains and its quantity increases correctly. | Not run |
| CART-03 | Change quantities and remove every cart item. | Totals update correctly and the empty-cart state appears. | Not run |

## Results and defects

<!-- Use Passed, Failed, or Blocked for executed scenarios. -->
<!-- For failures, record reproduction steps, expected behavior, actual behavior, and the related issue. -->

## Remaining verification

<!-- Complete these scenarios as their dependent features are integrated. -->

- Variant selection through the customer interface.
- Checkout success and failure.
- Saved order confirmation.
- Customer order ownership and history.
- Product images and Buy Again.
- Administrator order-status updates.
- Mobile layouts and keyboard accessibility.