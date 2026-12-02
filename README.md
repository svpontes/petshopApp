# PetShopApp - Pet Love Care

PetShopApp is a pet products store built by the CSE499 team with Blazor Interactive
Server, ASP.NET Core Identity, Entity Framework Core and SQLite.

The course demonstration runs locally. The repository and video are the delivery
links; the GitHub Pages site contains documentation and the team workflow animation.

The local address used in this guide is **http://localhost:5016**. The selected
SQLite file is **`petshop-identity-authorization-test.db`** inside your checkout
(for example, `E:\petshop-team\petshop-identity-authorization-test.db`). The port
selects the application address; the connection string selects the database.

For the shared demonstration version, local database setup and team recording
instructions, see the [Clone and video guide](docs/delivery/clone-and-video-guide.md).

## Features

| Area | Implemented behavior |
| --- | --- |
| Catalog | Search product names and descriptions, combine search with animal/category filters, open product details and use Quick View. |
| Shopping bag | Select options, add products, change quantities and remove items within stock limits. |
| Customer accounts | Register with password confirmation, sign in, sign out, edit a profile and view owned orders. |
| Checkout | Review current prices, enter delivery details and save an order with purchase-time item snapshots. |
| Administration | Create and edit products in a centered modal, manage priced variants, stock and categories, review orders and update fulfillment status. |
| Administrator navigation | Open Admin Ledger and Products from the account menu; access orders, contact messages and subscribers through the dashboard. |
| Contact and Newsletter | Save Contact Us messages and public Newsletter subscriptions; administrators can review the saved records. |
| Feedback | Display shared success and error notices in the center of the viewport. |
| Additional functionality | Buy Again uses the selected historical option and quantity with current prices and stock checks. |

Order creation records a purchase request. Payment processing, outgoing Newsletter
campaigns and password-reset email delivery are outside this demonstration's
implemented scope. Saving a Newsletter subscription does not send an email.

## Prerequisites

- Git.
- .NET **SDK 10.0.402**, selected by `global.json` with roll-forward disabled.
- A browser. VS Code with C# Dev Kit is optional for running the project.

Install the SDK from the [official .NET download page](https://dotnet.microsoft.com/en-us/download/dotnet/10.0).
Choose the installer matching your operating system and processor. The SDK includes
the runtime; installing only the runtime does not provide the build tools.

The commands below use PowerShell and must run from the repository root.
Use the shell equivalent of environment-variable assignments on macOS or Linux.

## 1. Clone the repository

Choose a parent folder that does not already contain a `petshop-team` directory:

```powershell
# Download the repository, then enter its root folder.
git clone https://github.com/svpontes/petshopApp.git petshop-team
if ($LASTEXITCODE -ne 0) { throw "Clone failed; choose a new destination folder." }
Set-Location .\petshop-team

# Confirm the SDK selected by global.json.
dotnet --version
```

The expected SDK version is `10.0.402`. Existing contributors should open their
current checkout rather than clone over it. Preserve pending source changes and
back up the database and product images before updating or reorganizing it.

## 2. Restore and build

```powershell
& {
    # Restore the application, test project and local EF Core tool.
    dotnet restore .\PetShopApp.slnx -m:1
    if ($LASTEXITCODE -ne 0) { throw "Dependency restore failed." }

    dotnet tool restore
    if ($LASTEXITCODE -ne 0) { throw "Tool restore failed." }

    # Compile both projects using the same configuration as CI.
    dotnet build .\PetShopApp.slnx --configuration Release --no-restore -m:1 -p:UseSharedCompilation=false
    if ($LASTEXITCODE -ne 0) { throw "Build failed." }
}
```

The local `dotnet-tools.json` manifest pins `dotnet-ef` to `10.0.14`.
No global EF Core tool installation is required.

## 3. Select and initialize the local database

The committed `appsettings.json` and `appsettings.Development.json` still contain
the fallback `Data Source=petshop.dev.db`. The environment variable below overrides
that fallback and explicitly selects `petshop-identity-authorization-test.db`.
These instructions do not rename, delete or replace another database.

### First setup only: initialize a new local database

Use this block for a fresh checkout. An existing database is preserved. If a
previously populated database has unexpectedly disappeared, locate its backup
instead of creating a replacement with an empty set of accounts and products.

```powershell
& {
    # Configure the explicitly selected local development database.
    $env:ASPNETCORE_ENVIRONMENT = "Development"
    $env:DOTNET_ENVIRONMENT = "Development"
    $localDatabasePath = Join-Path (Get-Location).Path "petshop-identity-authorization-test.db"

    if (Test-Path -LiteralPath $localDatabasePath -PathType Leaf) {
        Write-Host "Existing database preserved: $localDatabasePath"
    } else {
        # Permit creation only during this explicit first-time initialization.
        $initialConnection = "Data Source=$localDatabasePath;Mode=ReadWriteCreate"
        dotnet tool run dotnet-ef database update --project .\PetShopApp.csproj --context ApplicationDbContext --connection "$initialConnection" --configuration Release --no-build
        if ($LASTEXITCODE -ne 0) { throw "Database initialization failed." }
    }

    # Use the existing file for subsequent application and management commands.
    $env:ConnectionStrings__PetShopDatabase = "Data Source=$localDatabasePath;Mode=ReadWrite"
    Write-Host "Selected database: $localDatabasePath"
}
```

Migrations create the schema. The first normal application startup also initializes
Identity roles, adds the menu's animal types and seeds sample products when the
catalog is empty. It does **not** create customer accounts or an administrator.

### Every new terminal: select the existing database

Run this before starting the application or granting an administrator role in a
new terminal. It stops if the expected database is missing.

```powershell
& {
    # Select Development and the same database used by the local demonstration.
    $env:ASPNETCORE_ENVIRONMENT = "Development"
    $env:DOTNET_ENVIRONMENT = "Development"
    $localDatabasePath = Join-Path (Get-Location).Path "petshop-identity-authorization-test.db"

    if (!(Test-Path -LiteralPath $localDatabasePath -PathType Leaf)) {
        throw "The selected database is missing. Locate its backup before continuing."
    }

    $env:ConnectionStrings__PetShopDatabase = "Data Source=$localDatabasePath;Mode=ReadWrite"
    Write-Host "Selected database: $localDatabasePath"
}
```

These assignments apply to the current terminal and its child processes. Repeat
them in another terminal even if a Windows user environment variable was saved
previously; that saved value may refer to another checkout. The absolute path is
what identifies the account and product data, independently of the browser port.

The committed `.gitignore` covers the default `petshop.dev.db`, but not this
selected filename. Run the following once to keep this database and its SQLite
sidecar files out of ordinary staging in your local checkout:

```powershell
# Add a local exclusion without changing the team's tracked .gitignore file.
$localExcludePath = git rev-parse --git-path info/exclude
if ($LASTEXITCODE -ne 0) { throw "Could not locate the local Git exclude file." }
Add-Content -LiteralPath $localExcludePath -Value "`n/petshop-identity-authorization-test.db*"
```

An ignore rule is not a backup. Keep the private copies described in section 8.

## 4. Start the application

Start the application in the terminal configured above:

```powershell
# Build the checked-out sources and use the selected local address.
dotnet run --project .\PetShopApp.csproj --configuration Release --no-launch-profile --urls "http://localhost:5016"
```

Keep the terminal running and open **http://localhost:5016**. The expected result
is the Pet Love Care homepage. Stop the application with **Ctrl+C**.

The URL above is for local Development. The launch profile is disabled so that
its environment settings and ports do not replace the explicit demonstration
settings. The committed HTTP launch profile also uses port **5016**.

This command includes a build so new source changes and images can be discovered.
Use `--no-build` only after a successful build of the same checkout and the same
configuration. For example, a Release build does not refresh older Debug output.

## 5. Create customer and administrator accounts

There are no shared default passwords. Register demonstration accounts at
**http://localhost:5016/register**.

Registration requires a name, a valid email address, matching passwords and a
password with at least eight characters, an uppercase letter, a digit and a visible
special character. Public registration always assigns the **Customer** role.

For customer checks, create two different accounts so that cart and order
ownership can be verified independently. Refresh preserves authentication;
use **End session** or **LOGOUT** to explicitly sign out. A normal customer login
opens the homepage; an administrator login opens **Admin Ledger**. Logout returns
to the homepage. The header's greeting and account menu follow the current session.

To prepare a local administrator:

1. Start the application normally and register a dedicated account, such as
   `admin@email.com`, with a password you choose. This is an example address,
   not a preconfigured account.
2. Stop the application with **Ctrl+C**.
3. Keep the same Development environment and SQLite connection, then run:

```powershell
# Use the exact email registered in the selected database.
$localAdminEmail = Read-Host "Email of the local account you registered"
if ([string]::IsNullOrWhiteSpace($localAdminEmail)) {
    throw "A registered email address is required."
}

# Build and grant Admin, then exit without starting the web server.
dotnet run --project .\PetShopApp.csproj --configuration Release --no-launch-profile -- --grant-development-admin "$localAdminEmail"
if ($LASTEXITCODE -ne 0) { throw "Administrator setup failed." }
```

4. Start the application again using the command in section 4.
5. End any remaining session and sign in again with that exact account. Open
   **http://localhost:5016/admin**. The account menu should now include
   **My Account**, **Admin Ledger**, **Products** and **End session**.

The grant command is performed once per chosen account/database, not on every
administrator login. It requires an already registered account, initialized
Identity roles and the **Development** environment.

Identity uses role memberships in `AspNetUserRoles`. Changing only `Users.Role`
does not grant access: a row with `Users.Role = Admin` and only a `Customer`
membership is still a customer for authorization. Granting the role updates the
security stamp; signing in again loads the new permissions. The command does not
create an account or reset its password. Keep demonstration passwords in the private course
submission when needed for assessment; passwords and local databases do not
belong in commits.

## 6. Demonstrate the shared catalog

The first normal **Development** startup of an **empty product catalog** loads
`Data/DemoCatalog/catalog.json`. This versioned manifest contains the public
products, animal/category names, descriptions, regular prices, stock, CSV options,
priced variants and optional gallery paths prepared by the team.

The manifest can contain **any nonzero number of products**. Product and variant
counts follow the JSON; they are not hard-coded in C#. The earlier starter sample
had 70 products and 22 variants, but a team export may replace it with a different
catalog. Multiple products may legitimately use the same illustrative image.

Commit every referenced image under `wwwroot/images`, with the exact filename
case. A fresh clone needs no SQL import, DB Browser installation or separate
SQLite download. Startup applies migrations, loads the current manifest when the
catalog is empty, and prepares Identity roles. Running only a schema migration
does not insert the runtime sample.

| Demonstration | Verification |
| --- | --- |
| Animal/category navigation and search | Results match the exported product relationships and text. |
| Priced variants | Labels, regular prices and individual stock match the manifest. |
| Shared-stock options | CSV options share one parent stock pool and regular price. |
| Current promotion | A regular price of 15.99 becomes 14.39 after the existing 10% promotion. |
| Main images and gallery | Every referenced file is included in Git and loads after a fresh build. |
| Inventory administration | Register your own account, grant Admin as described above, and open `/admin/products`. |

Existing populated catalogs are **not augmented or reset**. Restarting preserves
edited products, prices, stock, deleted variants, accounts and order history.
If you already have products, keep your current database; test the fresh-clone
experience using a new, separately named database in a separate terminal.
There is no reset or automatic replacement of your local database.

The empty-catalog check runs on each Development startup: intentionally deleting
**every product** will cause the next Development start to seed the catalog again.
Deleting only some demo products does not restore them on restart.
Production/Staging do not opt into this dataset; their existing
initialization behavior is unchanged.

The seed creates no customer/admin passwords, customer orders, contact messages
or Newsletter signups. Register local test accounts, place an order, send a
contact message and join the Newsletter to populate those workflows normally.
Products, prices and stock are fictional; the photos are illustrative, sometimes
reused, and their credits/licenses must remain with the files.

To share products entered in the local database, stop the application and use
`--export-demo-catalog` as documented in the [catalog export guide](docs/data/demo-catalog.md#export-the-current-local-catalog).
The exporter opens the selected database read-only and writes only public catalog
fields. It verifies main/gallery files, corrects filename casing in the JSON,
backs up an existing manifest outside Git and leaves database records unchanged.
Rebuild after exporting so the assembly embeds the updated JSON. Review and commit
the manifest and its referenced images; do not commit a local `.db` file.

Products with priced variants use each variant's stock. Products without priced
variants, including same-price comma-separated options, share product stock.
Adding to the bag does not reserve stock; successful order creation deducts it
within the order transaction.

The active 10% promotion is applied by the application. Enter regular catalog
prices rather than manually discounting them again.

Each checkout saves its delivery phone separately from the account profile.
Changing that phone or a later catalog price does not rewrite a previous order.

Data entered on another developer's computer is not included in a fresh clone.
If you add images for the shared demonstration, commit the selected image files
and use matching URL paths, including exact letter case. Personal databases and
unrelated local uploads remain outside Git.

The product editor stores image **paths**, not image uploads. Copy an image into
`wwwroot/images` (or a subfolder), then enter its web path, such as
`/images/products/dog-food.png`. Add one gallery path per line. Restart with the
build-enabled command in section 4 after adding new static files.

To demonstrate the latest additions:

- Use the header's search icon or `/catalog#catalog-search` to search names and
  descriptions. Search can be combined with the animal and category filters.
- Submit a message through `/contact`, then review it under
  **Admin Ledger > Messages** (`/admin/messages`).
- Join the Newsletter from the red footer, aligned with the Community links, then
  review the saved email under **Admin Ledger > Subscribers** (`/admin/subscribers`).
- Use Buy Again in a customer's order history and check the centered feedback and
  shopping bag. Original order snapshots remain unchanged.

## 7. Run the automated tests

Run after the successful Release build in section 2:

```powershell
& {
    # Run the existing suite without rebuilding, and retain a TRX report.
    dotnet test .\PetShopApp.slnx --configuration Release --no-build --no-restore -m:1 --logger trx --results-directory TestResults
    if ($LASTEXITCODE -ne 0) { throw "Tests failed." }
}
```

Tests use isolated SQLite fixtures and do not require your demonstration account
or personal database. Generated test results are excluded from Git.

GitHub Actions runs the Release build and test suite for pull requests targeting
`main` and pushes to `main`. See [CI instructions](docs/testing/continuous-integration.md)
for required checks and TRX results.

The [customer workflow record](docs/testing/core-workflow-results.md) distinguishes
tester-reported manual checks from automated test evidence. Record the actual
tested commit and results when completing verification.

Historical verification documents may record other ports and isolated database
names. Use this README's **5016** address and explicit database selection for the
current local setup.

## 8. Preserve local data and product images

Successful form submissions save to SQLite immediately; a backup is not required
after every individual edit. Create one after a batch of product changes or at
the end of a work session, and before migrations or repository cleanup.

Back up both `petshop-identity-authorization-test.db` and `wwwroot/images`.
The database contains image paths, account records, role memberships and orders;
the actual image files are separate. GitHub stores committed code and images,
not your local database records.

Stop the application with **Ctrl+C**, close DB Browser, and run from the repository
root. The following Windows PowerShell block writes a new dated copy under
`$env:LOCALAPPDATA\PetShopAppBackups`, outside the checkout:

```powershell
& {
    $ErrorActionPreference = "Stop"

    # Identify the selected database, image directory and a new backup destination.
    $projectRoot = (Get-Location).Path
    $databasePath = Join-Path $projectRoot "petshop-identity-authorization-test.db"
    $imagesPath = Join-Path $projectRoot "wwwroot\images"
    $backupPath = Join-Path $env:LOCALAPPDATA (
        "PetShopAppBackups\" + (Get-Date -Format "yyyyMMdd-HHmmssfff")
    )
    $pendingPath = "$backupPath.partial"

    # Prevent writes and deletion while allowing the copy to read the database.
    $databaseLock = [IO.File]::Open($databasePath, "Open", "Read", "Read")

    try {
        $backupWebRoot = Join-Path $pendingPath "wwwroot"
        New-Item -ItemType Directory -Path $backupWebRoot | Out-Null

        # Keep any remaining write-ahead or rollback journal with its database.
        foreach ($suffix in @("", "-wal", "-journal")) {
            $sourceFile = "$databasePath$suffix"
            if (Test-Path -LiteralPath $sourceFile) {
                Copy-Item -LiteralPath $sourceFile -Destination $pendingPath
            }
        }

        # Preserve local images and nested product image directories.
        Copy-Item -LiteralPath $imagesPath -Destination $backupWebRoot -Recurse -Force

        # Verify the database bytes before marking the backup complete.
        $copiedDatabase = Join-Path $pendingPath "petshop-identity-authorization-test.db"
        if ((Get-FileHash -LiteralPath $databasePath).Hash -ne
            (Get-FileHash -LiteralPath $copiedDatabase).Hash) {
            throw "Database backup verification failed."
        }

        # A partial directory remains clearly marked if any previous step fails.
        Rename-Item -LiteralPath $pendingPath -NewName (Split-Path $backupPath -Leaf)
    }
    finally {
        $databaseLock.Dispose()
    }

    Write-Host "Backup completed: $backupPath"
}
```

For example, the backup contains the database at its root and image files under
`wwwroot/images`. A `.partial` folder is an incomplete attempt, not a confirmed
backup. If the read lock fails, stop other processes using the database before
retrying. The shared-memory `-shm` index can be recreated by SQLite and is not
needed in this offline backup.

Verify the first completed copy by opening that **copy** in DB Browser and checking
known products and accounts. Keep another private copy on separate storage, such
as an external drive. Backups contain account data and must not enter public PRs.
For a restore, first inspect a separate copy and confirm its records and integrity;
preserve the current files before replacing the selected database and image files.

## Main routes

| Route | Purpose | Access |
| --- | --- | --- |
| `/` | Store homepage | Public |
| `/catalog` | Product search, animal/category filters and Quick View | Public |
| `/product/{id}` | Product details | Public |
| `/register`, `/login` | Create or access an account | Public |
| `/cart` | Shopping bag | Public; checkout requires authentication |
| `/checkout` | Review and place an order | Signed-in account |
| `/order-success/{id}` | Saved order confirmation | Order owner |
| `/profile` | Profile and customer order history | Signed-in account |
| `/contact` | Contact Us message form | Public |
| `/admin`, `/admin/products`, `/admin/orders` | Administration | Admin |
| `/admin/messages`, `/admin/subscribers` | Saved contact messages and Newsletter subscribers | Admin |

Administrators can advance orders through **Processing**, **Shipped** and
**Delivered**. Customers see the saved status in their order history.

## Troubleshooting

| Symptom | Action |
| --- | --- |
| Required SDK is missing | Install SDK 10.0.402, reopen the terminal and run `dotnet --version` from the repository root. |
| Port 5016 is already in use | Stop the previous application instance before starting another one on `http://localhost:5016`. |
| Database is different from the one inspected | Repeat section 3's existing-database selection and check the absolute path in `ConnectionStrings__PetShopDatabase`. |
| Expected database file is missing | Stop and locate a backup. Use first-time initialization only for an intentionally new database. |
| Administrator grant reports a missing account | Use the exact registered email, such as `admin@email.com`, in the same database; a different spelling identifies a different account. |
| Admin pages redirect to `/?ReturnUrl=...` or menu shortcuts are missing | Confirm the account's Admin membership in Identity, then end the session and sign in again. Editing only `Users.Role` is insufficient. |
| Recently merged features are missing | Confirm the checkout contains the PR, then run section 4 without `--no-build`; keep Debug and Release outputs distinct. |
| Products show OUT OF STOCK | Enter positive product or variant stock in administration. |
| A copied image does not appear | Check its committed path and letter case; rebuild and restart after adding static assets. |
| Migration cannot acquire a lock | Stop other migration/application processes using that database and close pending DB Browser writes before investigating the migration error. |

## Architecture and documentation

| Folder | Responsibility |
| --- | --- |
| `Components/Layout`, `Components/Pages`, `Components/Shared` | Layout, routed pages and reusable UI components. |
| `Model` | Products, variants, accounts and purchase snapshots. |
| `Services` | Business rules, authorization checks and circuit-scoped application state. |
| `Data`, `Migrations` | EF Core configuration, initialization and schema changes. |
| `PetShopApp.Tests` | xUnit tests with isolated fixtures. |
| `wwwroot` | Published styles, JavaScript and images. |

- [Local Identity accounts and authorization](docs/security/identity-local-accounts.md)
- [Product administration](docs/security/product-administration.md)
- [Category administration](docs/security/category-administration.md)
- [Stock rules](docs/security/product-stock.md)
- [Order persistence](docs/data/order-persistence.md)
- [Order service tests](docs/testing/order-service.md)
- [Checkout verification](docs/testing/checkout-price-review.md)
- [Saved variant price editing](docs/security/product-variant-pricing.md)
- [Product search](docs/catalog/product-search.md)
- [Animal filters](docs/catalog/animal-filter.md)
- [Centered product editor](docs/ui/admin-product-editor.md)
- [Administrator menu and contact messages](docs/ui/admin-navigation-messages.md)
- [Footer Newsletter](docs/ui/footer-newsletter.md)
- [Shared feedback windows](docs/ui/standardized-notifications.md)

## Team workflow

Use feature branches, review the intended files, run the relevant checks and submit
a pull request for peer review before merging to `main`.

[Watch the team workflow animation](https://svpontes.github.io/petshopApp/docs/petshop-workflow-animation.html).
This is a static documentation page; it does not run the ASP.NET Core store.

## Team Favorite Quotes

Christian Peraza

> "... a mind needs books as a sword needs a whetstone, if it is to keep its edge."
> (George R. R. Martin, _A Game of Thrones_).

Rebecca's Sonderegger

> "... You'll just go home and be bored and neglected, same as always.."
> (Coraline)

Sergio Pontes

> "...Never let a problem to be solved become more important than a person to be loved."
>(Finding Joy in the Journey By President Thomas S. Monson)

Steven Kemendics

"... You call me a misanthrope, Because I avoid the company of others. You are mistaken, I love them. But in order not to hate people, I must refrain from their presents." (Casper David Friedrich)
