# PetShopApp - Pet Love Care

PetShopApp is a pet products store built by the CSE499 team with Blazor Interactive
Server, ASP.NET Core Identity, Entity Framework Core and SQLite.

The course demonstration runs locally. The repository and video are the delivery
links; the GitHub Pages site contains documentation and the team workflow animation.

## Features

| Area | Implemented behavior |
| --- | --- |
| Catalog | Browse products by animal type and category, open product details and use Quick View. |
| Shopping bag | Select options, add products, change quantities and remove items within stock limits. |
| Customer accounts | Register with password confirmation, sign in, sign out, edit a profile and view owned orders. |
| Checkout | Review current prices, enter delivery details and save an order with purchase-time item snapshots. |
| Administration | Manage products, priced variants, stock and categories; review orders and update fulfillment status. |
| Additional functionality | Buy Again uses the selected historical option and quantity with current prices and stock checks. |

Order creation records a purchase request. Payment processing and email delivery
are outside this demonstration's implemented scope.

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
current checkout and preserve pending work before updating it.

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

Use these settings in the same terminal that will start the application:

```powershell
& {
    # Use development settings and an explicit database inside this checkout.
    $env:ASPNETCORE_ENVIRONMENT = "Development"
    $env:DOTNET_ENVIRONMENT = "Development"
    $demoDatabasePath = Join-Path (Get-Location).Path "petshop.dev.db"
    $env:ConnectionStrings__PetShopDatabase = "Data Source=$demoDatabasePath"

    # Apply all committed migrations using the Release build.
    dotnet tool run dotnet-ef database update --project .\PetShopApp.csproj --context ApplicationDbContext --connection "$env:ConnectionStrings__PetShopDatabase" --configuration Release --no-build
    if ($LASTEXITCODE -ne 0) { throw "Database initialization failed." }
}
```

This creates a new SQLite database when the file does not exist and upgrades an
existing one through the committed migrations. Normal application startup also
checks migrations, initializes Identity roles and seeds the initial catalog.

The default development database is `petshop.dev.db`; its database, WAL and SHM
files are excluded by `.gitignore`. The selected environment variables last only
for that terminal session. Repeat this section's assignments when opening a new
terminal or intentionally selecting a different database.

## 4. Start the application

After a successful build, start the application in the terminal configured above:

```powershell
# Use the compiled Release application and a predictable local address.
dotnet run --project .\PetShopApp.csproj --configuration Release --no-build --no-launch-profile --urls "http://localhost:5177"
```

Keep the terminal running and open **http://localhost:5177**. The expected result
is the Pet Love Care homepage. Stop the application with **Ctrl+C**.

The URL above is for local Development. The launch profile is disabled so that
its environment settings and ports do not replace the explicit demonstration
settings.

## 5. Create customer and administrator accounts

There are no shared default passwords. Register demonstration accounts at
**http://localhost:5177/register**.

Registration requires a name, a valid email address, matching passwords and a
password with at least eight characters, an uppercase letter, a digit and a visible
special character. Public registration always assigns the **Customer** role.

For customer checks, create two different accounts so that cart and order
ownership can be verified independently. Refresh preserves authentication;
use **End session** or **LOGOUT** to explicitly sign out.

To prepare a local administrator:

1. Start the application normally and register a dedicated account, such as
   `admin-local@example.test`, with a password you choose.
2. Stop the application with **Ctrl+C**.
3. Keep the same Development environment and SQLite connection, then run:

```powershell
# Grant Admin to the existing local account and exit without starting a server.
dotnet run --project .\PetShopApp.csproj --configuration Release --no-build --no-launch-profile -- --grant-development-admin "admin-local@example.test"
```

4. Start the application again using the command in section 4.
5. Sign in again with that account, then open **/admin**.

The grant command is performed once per chosen account/database, not on every
administrator login. It requires an already registered account, initialized
Identity roles and the **Development** environment.

Identity uses role memberships in `AspNetUserRoles`. Changing only `Users.Role`
does not grant access. Keep demonstration passwords in the private course
submission when needed for assessment; passwords and local databases do not
belong in commits.

## 6. Prepare products for the demonstration

A fresh database contains these initial products:

| Product | Animal | Category | Regular unit price | Image |
| --- | --- | --- | --- | --- |
| Cat Food | Cat | Food | 34.99 | `/images/cat-food.jpg` |
| Cat Collar | Cat | Accessories | 12.99 | `/images/cat-collar.jpg` |

Both images are included in the repository. The menu also includes Dog, Cat,
Horse, Rabbit, Bird, Sheep and Pig. A filter may correctly return no products
until products have been assigned to that animal/category.

Initial stock is **zero**. As the local administrator:

1. Open **/admin/products**.
2. Edit a sample product, enter a positive stock quantity and save.
3. Optionally add priced variants with distinct labels, prices and stock
   quantities to demonstrate option selection.
4. Create additional products or categories as needed for the presentation.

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

## Main routes

| Route | Purpose | Access |
| --- | --- | --- |
| `/` | Store homepage | Public |
| `/catalog` | Catalog and filters | Public |
| `/register`, `/login` | Create or access an account | Public |
| `/cart` | Shopping bag | Public; checkout requires authentication |
| `/checkout` | Review and place an order | Signed-in account |
| `/order-success/{id}` | Saved order confirmation | Order owner |
| `/profile` | Profile and customer order history | Signed-in account |
| `/admin`, `/admin/products`, `/admin/orders` | Administration | Admin |

Administrators can advance orders through **Processing**, **Shipped** and
**Delivered**. Customers see the saved status in their order history.

## Troubleshooting

| Symptom | Action |
| --- | --- |
| Required SDK is missing | Install SDK 10.0.402, reopen the terminal and run `dotnet --version` from the repository root. |
| Port 5177 is already in use | Stop your previous application instance or use another port in `--urls`, then open that same port in the browser. |
| Database is different from the one inspected | Check `ConnectionStrings__PetShopDatabase` in the terminal used to start the application. |
| Administrator grant reports a missing account | Start normally, register that account, stop the app and grant access against the same database. |
| Admin pages redirect away | Sign in again after granting the role; customer accounts do not have administrator access. |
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
