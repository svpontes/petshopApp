# Fresh-clone demonstration catalog

## What an evaluator receives

Git stores the application code, schema migrations, reviewed sample manifest and
public sample images. It does not need a developer's SQLite database. Each evaluator
creates an independent local database by following the root README and starting
the application in Development at `http://localhost:5016`.

An empty product catalog receives the current contents of
`Data/DemoCatalog/catalog.json`. Any nonempty catalog is supported, including
shared images, priced variants, CSV options and optional galleries. Prices are
regular prices, not values discounted in advance. Stock is the exported available
quantity, so a zero-stock entry remains unavailable until stock is updated.

The initializer does not invent purchases, private accounts or administrator
passwords. Register test accounts, use the existing development administrator
command, and place purchases through checkout. Contact and Newsletter data also
come from their public forms. This demonstrates the real account and order flows.

## Startup and preservation rules

`Program.cs` opts into the versioned public catalog only when the environment is
Development. `ProductSeeder` applies migrations and prepares existing lookup
initialization, then uses `DemoCatalogSeeder` only if no products exist. The demo
initializer rechecks emptiness inside a database transaction before insertion.

The versioned JSON manifest is an embedded resource, so loading the seed does not
depend on the current directory or a separately copied data file. One transaction covers all
sample products and variants. A failed insert rolls back the catalog insert; a
later corrected startup can retry without half of the sample catalog remaining.
No additional migration or persistent seed bookkeeping table is introduced.

- Any existing product prevents automatic sample insertion, including an older
  two-product catalog. Startup never merges or replaces that catalog.
- Restarting preserves existing quantities, changed prices, removed variants,
  local accounts, role memberships and purchase snapshots.
- Deleting only some samples does not bring them back on restart.
- Deleting every product makes the catalog empty, so the next Development start
  initializes the sample again. Do not clear the catalog as a reset procedure.
- Production/Staging do not opt into this dataset. Their prior initialization is
  retained; this change adds no production accounts or demonstration credentials.
- The existing Identity initializer still runs after catalog setup. This change
  does not alter its account validation or migration rules.

Keep your existing local database and backups. To verify a fresh clone, use a
different explicitly selected filename or a separate checkout; never delete or
replace a working database to obtain sample data. The root README uses
`petshop-identity-authorization-test.db` for the established local workflow.
An evaluator may choose a new local filename in their own checkout.

## Images and sample identity

Image URLs resolve beneath `/images/`. Every referenced main/gallery file must
be committed under `wwwroot/images`. The original starter sample used
`demo-catalog-v1`, with `credits.html` and `image-credits.csv` alongside its images.
Retain the public image attributions and individual licenses. Descriptions,
prices, stock and packaging are fictional demonstration data; some photographs
show comparable items or usage scenes. Photos are not supplier specifications.

The initial dataset was the reviewed 70-product starter catalog. The current
team export is authoritative; do not assume those old counts or names after
replacing the manifest. A normal startup initializes an empty local catalog.

The product editor stores image paths, not image bytes. New local product photos
must be copied into `wwwroot/images`, committed deliberately if intended for the
shared demo, and included in a new build. SQLite contains only their paths.

## Export the current local catalog

Stop the application and close pending DB Browser writes. Keep the existing
source database; do not delete, recreate or apply a reset to obtain this export.
Use Development and an explicit connection to the habitual database:

```powershell
& {
    # Open the repository and require the existing application database.
    Set-Location E:\petshop-team
    $sourceDatabase = Join-Path (Get-Location).Path "petshop-identity-authorization-test.db"
    if (!(Test-Path -LiteralPath $sourceDatabase -PathType Leaf)) {
        throw "The existing application database was not found."
    }

    # The export command enforces read-only database access itself.
    $env:ASPNETCORE_ENVIRONMENT = "Development"
    $env:DOTNET_ENVIRONMENT = "Development"
    $env:ConnectionStrings__PetShopDatabase = "Data Source=$sourceDatabase;Mode=ReadWrite"

    # Export public fields, verify image files and exit without starting a server.
    dotnet run --project .\PetShopApp.csproj --configuration Release --no-launch-profile -- --export-demo-catalog .\Data\DemoCatalog\catalog.json
    if ($LASTEXITCODE -ne 0) { throw "Catalog export failed." }

    # Rebuild after writing the JSON so the updated manifest is embedded.
    dotnet build .\PetShopApp.slnx --configuration Release --no-restore -m:1 -p:UseSharedCompilation=false
    if ($LASTEXITCODE -ne 0) { throw "Build failed." }

    dotnet test .\PetShopApp.slnx --configuration Release --no-build --no-restore -m:1
    if ($LASTEXITCODE -ne 0) { throw "Tests failed." }

    git --no-pager diff --check
    if ($LASTEXITCODE -ne 0) { throw "Fix whitespace errors before committing." }
}
```

The command reports the exact source database, exported product/variant counts,
and number of verified local image files. It does not call migrations, seed a
catalog, initialize accounts or start a web server. The database is opened with
SQLite ReadOnly mode even if the configured connection says ReadWriteCreate.
An absent source is rejected without creating an empty database.

The export includes products and their used animal/category names, regular
prices, available stock, CSV options, priced variants, descriptions and main/
gallery paths. It does not export product IDs, users, roles, password hashes,
orders, reviews, contact messages or subscribers. JSON field selection uses a
separate public record rather than serializing EF account/navigation graphs.

Main and gallery paths must resolve to nonempty local files below
`wwwroot/images`. External URLs, traversal paths and filesystem links are rejected
without replacing the existing JSON. Actual filesystem filename casing is used
in the manifest so a Windows export remains usable on a case-sensitive clone.
A changed manifest is replaced only after validation; its previous contents are
backed up under `%LOCALAPPDATA%\PetShopAppBackups\catalog-export`.
Repeating an unchanged export does not rewrite it or create another backup.

Review the exported JSON and include only the referenced image files in the PR.
Your local SQLite file stays private. Keep credits/licenses with any original
sample photographs still in use. Rebuild and verify a separately named empty
review database before merging; your habitual populated database is not reseeded.

## Manual verification

Record the commit, tester, browser, expected/actual result and Pass/Fail.

1. Follow the root README in a new checkout/database; start in Development on
   port 5016. Confirm that startup completes without DB Browser or a SQL import.
2. Visit the animal filters. Compare counts, product names and images against
   the exported manifest; an animal with no exported products has an empty list.
3. Filter by the exported categories and search for product text. Results should
   follow the manifest relationships; Clear retains the agreed animal/category
   selections.
4. Open a product with priced variants, if present. Check numeric option order,
   regular prices/stock and the existing promotion. Add available plain, priced
   and CSV selections to the bag; verify totals and stock limits.
5. Register your own customer, place a test purchase, and check its saved phone,
   owner, snapshots, stock deduction and order history. The seed contains no
   preconfigured customer credentials or fake purchases.
6. Prepare a local Admin using the root README. Edit a sample price/stock, remove
   a variant, restart normally, and verify that the changes and purchase remain.
7. Test a populated database copy with one existing product. Expect that product
   to remain unchanged, with no automatic addition of the exported samples.
8. Submit Contact Us and Newsletter forms, then verify the saved entries through
   the protected administration pages. No sample submissions are inserted.
9. Check desktop, narrow layout and keyboard access. Keep the seed images and
   credit pages accessible without downloading remote product photos at runtime.

## Automated coverage

`DemoCatalogSeederTests` uses isolated SQLite connections and the real migrations.
It checks sample counts and purchase availability, absence of seeded private data,
preservation on restart, existing catalogs, partial sample deletion, default
caller compatibility, transaction rollback and successful retry.

Run the Release build and complete suite using the root README commands. The
shared CI workflow will build and run these tests when the change is submitted.

## Export verification recorded on 2026-12-02

- Release build passed without warnings or errors; all 261 automated tests passed.
- The actual CLI exported an isolated two-product catalog with three priced
  variants and a gallery reference. The source database SHA-256 stayed unchanged.
- The application was rebuilt with that exported manifest and started against a
  separately named empty database. It created two products, the three variants
  and the gallery paths, with zero users and zero orders.
- Automated export fixtures verified public field selection, regular prices and
  stock, filename casing, shared photos, source preservation, manifest backup,
  repeat export, missing/remote/traversal image failures, absent/empty source
  handling and Development-only execution.
- The supplied source update deliberately excludes `catalog.json` and image
  files: each contributor runs the command against their selected local database
  before reviewing and committing their own public catalog.

## Original starter verification recorded on 2026-12-02

This historical record applies to the original 70-product starter manifest.

Source base: `b9199a8f57887ab174536015bb76cc33528ef6d2`, with the catalog-startup
changes under review. Validation used disposable local databases, SDK 10.0.402,
EF Core 10.0.14 and the Release configuration.

- Build passed with zero warnings and zero errors.
- All 251 automated tests passed, including six new catalog initialization tests.
- Normal Development startup created 70 products, 22 variants, seven animal
  types and three categories, with zero users and zero orders before registration.
- HTTP verification found ten products in each animal listing and delivered all
  70 local images with bytes matching the source files; the credit page loaded.
- A customer registered successfully through the real HTTP account form.
- Restart preserved that account and password hash, an edited product price and
  stock quantity, and a removed variant.
- A populated one-product database was not augmented or reset.
- Staging startup did not opt into the 70-product sample catalog.
- SQLite integrity and foreign-key checks passed for all three runtime fixtures.

These are automated and HTTP checks. Record the interactive browser results from
the manual checklist separately; this record does not assert new manual UI tests.
