# Product detail verification (#12)

## Scope

Complete the missing loading, not-found, failure and image fallback behavior on
`/product/{id:int}` while preserving existing prices, stock rules, options and reviews.
This independent change is based on main commit `6813293`; PR #97 remains a separate
checkout/confirmation/order-administration integration awaiting review.

## Files

| File | Change |
| --- | --- |
| `Components/Pages/ProductDetail.razor` | Separate loading, missing and failed states; retry/catalog actions; reload by route parameters; category display; accessible gallery controls and local image fallback. |
| `Components/Layout/Breadcrumbs.razor` | Implement the previously referenced component using the existing BreadcrumbItem model. |
| `wwwroot/images/product-placeholder.svg` | Add a tracked local image fallback, independent of external image services. |
| `docs/testing/product-detail.md` | Document evidence and browser verification. |

No model, service API, database migration or Program.cs change is required.

## Behavior

- Product lookup continues through ProductService using a fresh context per query.
- A missing record shows Product not found and a working catalog link, rather than
  an endless Loading message.
- Query failures show a safe message with Try Again and Back to Catalog controls.
  Technical exceptions are logged and are not displayed to the customer.
- Parameter changes reset the previous product, selections, quantity, images and
  reviews. Request versions reject results from earlier URLs and disposed pages.
- Primary and thumbnail images use the local SVG when their URL is blank or fails.
- Thumbnail selection is available using keyboard-focusable buttons, with labels
  and pressed state. Quantity controls also have accessible labels.
- Product name uses a primary heading, category is visible, and breadcrumbs link
  to Home and Catalog with the product identified as the current page.
- Review reads and writes now use separate short-lived factory contexts. Existing
  review behavior is retained with current account authorization and error feedback.
- Purchase attempts still reload stock before adding; navigation cannot let an
  older result replace the product currently displayed.

## Verification evidence - 2026-11-30

- Build: successful, 0 warnings and 0 errors. The missing Breadcrumbs warning is resolved.
- Existing main test suite: 139 passed, 0 failed, 0 skipped.
- Real application HTTP checks against an isolated temporary database passed for:
  missing product, valid product/gallery/breadcrumb markup, local SVG delivery,
  temporary product-query failure, and successful recovery after restoring the query.
- Existing ProductService tests continue checking missing product lookups.
- HTTP checks verify server output. Browser image-error execution, interactive
  navigation, focus behavior and responsive presentation still require manual review.

The 184-test suite belongs to the pending #97 integration, not to this independent
main-based branch. Test counts can increase after other pull requests are merged.

## Local commands

Run from the repository root after copying the four files.

```powershell
# Build application and tests.
dotnet build .\PetShopApp.slnx
if ($LASTEXITCODE -ne 0) { throw "Build failed." }

# Run the existing suite without rebuilding.
dotnet test .\PetShopApp.slnx --no-build --no-restore
if ($LASTEXITCODE -ne 0) { throw "Tests failed." }

# Use the same isolated development database for manual verification.
$env:ASPNETCORE_ENVIRONMENT = "Development"
$env:DOTNET_ENVIRONMENT = "Development"
$env:ConnectionStrings__PetShopDatabase = "Data Source=E:\petshop-team\petshop-identity-authorization-test.db"
dotnet run --project .\PetShopApp.csproj --no-build --no-launch-profile --urls "http://localhost:5177"
```

## Manual checklist

Use disposable products in the isolated test database. Restore their original image
paths after checking the fallback. No manual schema change or new migration is needed.

| Scenario | Expected | Result |
| --- | --- | --- |
| Open an existing product | Correct name, category, description, promotion, stock and available options | Pending |
| Open `/product/2147483647` | Product not found and Back to Catalog; loading does not remain indefinitely | Pending |
| Product with a blank primary image URL | Image unavailable placeholder appears in the main image and thumbnail | Pending |
| Invalid primary and secondary image paths | Placeholder replaces broken images without repeated fallback requests | Pending |
| Product with additional images | Mouse and Tab/Enter thumbnail selection update the main image | Pending |
| Product without additional images | One main image/thumbnail remains usable | Pending |
| Navigate between product URLs | Product data, images, quantity and option selection belong to the current URL | Pending |
| Add plain, priced-variant and CSV-option products | Existing selection and stock limits still apply; valid additions succeed | Pending |
| Submit a review with a test customer, if reviews are used | The existing review feature still saves and reloads the correct product's comment | Pending |
| Desktop, narrow screen and keyboard | Gallery, headings, breadcrumbs, quantity controls and catalog links remain usable | Pending |

Record the actual reviewer, date and results before requesting the peer review
required to close #12. Shared layout issue #8 separately still requires its final review.
