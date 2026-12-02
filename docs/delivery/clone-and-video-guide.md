# PetShopApp: cloning and team video guide

Prepared for the CSE499 team on December 2, 2026.

## The shared starting point

Everyone should use the same source commit and initialize a new local database
inside a separate recording checkout. The application loads the shared public
catalog automatically. Each person keeps independent local accounts and orders.
No developer database needs to be downloaded or exchanged.

| Setting | Agreed recording baseline |
| --- | --- |
| Repository | https://github.com/svpontes/petshopApp |
| Source commit | `889c08e4d87826761c4a35003130338abf0a4bba` |
| Source branch when published | `feat/demo-catalog-initialization` |
| .NET SDK | `10.0.402`, as specified by `global.json` |
| Configuration and environment | Release / Development |
| Application address | `http://localhost:5016` |
| Recording checkout | A new folder named `petshop-video` |
| Local database | `petshop-identity-authorization-test.db` inside that checkout |
| Public source data | `Data/DemoCatalog/catalog.json` |
| Initial products | 23: 12 Dog and 11 Cat |
| Priced variants | 20, across five products |
| Unique local product/gallery images | 36 |
| Product categories | Food, Accessories, Care and Toys |

At preparation time, this catalog commit was published on the feature branch
and had not entered `main`. The instructions below select the exact commit, so
everyone can prepare the same demonstration before or after the merge. Once the
team agrees to use a newer integrated commit, update the baseline together.
Do not mix recordings from individually updated versions.

The seven animal icons are available, but this particular dataset contains only
Dog and Cat products. Horse, Rabbit, Bird, Sheep and Pig filters correctly have
no matching products. It is not the earlier 70-product sample.

## 1. Prepare a separate checkout

Install Git and the .NET **SDK 10.0.402**. A runtime-only installation cannot
build the project. VS Code is optional. No database server, SQL import or
DB Browser installation is required.

The main instructions use Windows PowerShell, including version 5.1. Open a
terminal in a parent folder of your choice. Do not select an existing working
checkout or a parent folder that already contains `petshop-video`.

```powershell
& {
    # Clone into a new recording folder without touching an existing checkout.
    git clone https://github.com/svpontes/petshopApp.git petshop-video
    if ($LASTEXITCODE -ne 0) { throw "Clone failed; choose a new destination folder." }

    Set-Location .\petshop-video -ErrorAction Stop

    # Freeze the source used by every team member.
    $demoCommit = "889c08e4d87826761c4a35003130338abf0a4bba"
    git fetch origin $demoCommit
    if ($LASTEXITCODE -ne 0) { throw "Could not fetch the agreed demonstration commit." }

    git switch --detach $demoCommit
    if ($LASTEXITCODE -ne 0) { throw "Could not select the demonstration commit." }

    git rev-parse HEAD

    # Verify the SDK selected by global.json.
    $selectedSdk = dotnet --version
    if ($LASTEXITCODE -ne 0 -or $selectedSdk -ne "10.0.402") {
        throw "Install .NET SDK 10.0.402 before continuing."
    }

    # Restore the application, tests and local migration tool.
    dotnet restore .\PetShopApp.slnx -m:1
    if ($LASTEXITCODE -ne 0) { throw "Dependency restore failed." }

    dotnet tool restore
    if ($LASTEXITCODE -ne 0) { throw "Tool restore failed." }

    # Build the exact checked-out sources and local images.
    dotnet build .\PetShopApp.slnx --configuration Release --no-restore -m:1 -p:UseSharedCompilation=false
    if ($LASTEXITCODE -ne 0) { throw "Build failed." }

    # Verify the complete suite before recording.
    dotnet test .\PetShopApp.slnx --configuration Release --no-build --no-restore -m:1 --logger trx --results-directory TestResults
    if ($LASTEXITCODE -ne 0) { throw "Tests failed." }
}
```

Expected: commit `889c08e4d87826761c4a35003130338abf0a4bba`, SDK `10.0.402`,
successful Release build and **261 passed tests**. A detached HEAD is expected:
this folder is for recording a fixed version. Continue development in normal
feature branches in your usual checkout.

## 2. Initialize the recording database and start the application

Run this in the same terminal, from the `petshop-video` repository root. Stop
another local PetShopApp instance with Ctrl+C if it already occupies port 5016.

```powershell
& {
    # Select Development explicitly instead of inheriting another checkout's settings.
    $env:ASPNETCORE_ENVIRONMENT = "Development"
    $env:DOTNET_ENVIRONMENT = "Development"
    $videoDatabasePath = Join-Path (Get-Location).Path "petshop-identity-authorization-test.db"

    # First-time initialization must not replace a previous recording database.
    if (Test-Path -LiteralPath $videoDatabasePath) {
        throw "This database already exists. Use the restart instructions to preserve it, or choose a separate new recording folder."
    }

    $initialConnection = "Data Source=$videoDatabasePath;Mode=ReadWriteCreate"
    $env:ConnectionStrings__PetShopDatabase = $initialConnection

    # Create the schema using the committed migrations.
    dotnet tool run dotnet-ef database update --project .\PetShopApp.csproj --context ApplicationDbContext --connection "$initialConnection" --configuration Release --no-build
    if ($LASTEXITCODE -ne 0) { throw "Database initialization failed." }

    # Exclude this local database and its SQLite sidecar files from ordinary staging.
    $excludePath = git rev-parse --git-path info/exclude
    if ($LASTEXITCODE -ne 0) { throw "Could not locate the local Git exclude file." }
    Add-Content -LiteralPath $excludePath -Value "`n/petshop-identity-authorization-test.db*"

    # Require the selected file on subsequent application operations.
    $env:ConnectionStrings__PetShopDatabase = "Data Source=$videoDatabasePath;Mode=ReadWrite"
    Write-Host "Recording database: $videoDatabasePath"

    # Normal startup loads the shared catalog and initializes Identity roles.
    dotnet run --project .\PetShopApp.csproj --configuration Release --no-build --no-launch-profile --urls "http://localhost:5016"
}
```

Keep the terminal running and open **http://localhost:5016**. Schema migrations
alone do not insert the catalog: the first normal Development startup does so
when the product catalog is empty.

The database path is absolute and points inside this recording checkout. This
overrides any connection string saved for another folder on the same computer.
The port chooses the web address; the connection string chooses the data.

## 3. Check the initial catalog before rehearsing

| Check | Expected result |
| --- | --- |
| All products, with search cleared and filters reset | 23 products |
| Dog animal filter | 12 products |
| Cat animal filter | 11 products |
| Other animal filters | No matching products in this dataset |
| Food / Accessories / Care / Toys across all animals | 6 / 6 / 5 / 6 products |
| Primal Dog Dry Food | 2.2lb, 11lb, 22lb and 44lb priced variants; main image and gallery |
| Dog brush soft | Available plain product with a main image and gallery |
| Cat Food and the original Cat Collar | Zero stock; unavailable for purchase |
| Fresh local accounts and orders | None until you create them |

Products with priced variants use the selected variant's price and stock; a
zero parent stock value does not make an available variant unavailable. The
application applies the existing 10% promotion to regular catalog prices.

The manifest supplies matching initial names, descriptions, prices, quantities,
options and image paths. Product and order IDs are local implementation details
and do not need to be coordinated between people.

Images are already committed under `wwwroot/images`. Do not replace images,
re-export the catalog or manually import SQL to prepare this recording version.

## 4. Create local customer and administrator accounts

There are no shared default passwords and no preconfigured administrator.
Register through **http://localhost:5016/register**. Each person creates their
own accounts; the same example email on two computers still represents two
independent local records.

- Customer example: `video-customer@example.test`.
- Administrator account example: `video-admin@example.test`.
- Choose your own passwords: at least eight characters, an uppercase letter,
  a number and a visible special character. Confirm the password exactly.
- Public registration initially grants Customer access.

To prepare the administrator, first register that exact account in the running
application, then stop the server with Ctrl+C. In the **same configured terminal**:

```powershell
& {
    # Grant Admin to the exact account already registered in this local database.
    $videoAdminEmail = Read-Host "Email of the registered local administrator account"
    if ([string]::IsNullOrWhiteSpace($videoAdminEmail)) {
        throw "A registered email address is required."
    }

    dotnet run --project .\PetShopApp.csproj --configuration Release --no-build --no-launch-profile -- --grant-development-admin "$videoAdminEmail"
    if ($LASTEXITCODE -ne 0) { throw "Administrator setup failed." }

    # Restart using the same database and source version.
    dotnet run --project .\PetShopApp.csproj --configuration Release --no-build --no-launch-profile --urls "http://localhost:5016"
}
```

End the previous browser session and sign in again with that account. The menu
should include **My Account**, **Admin Ledger**, **Products** and **End session**.
Open **http://localhost:5016/admin** and **http://localhost:5016/admin/products**.
The grant command is needed once per chosen local account/database, not at every
administrator login. Editing only `Users.Role` is insufficient for Identity.

Use the customer account when demonstrating customer flows. Use End session to
switch accounts explicitly. Accounts, passwords, purchases, messages and
Newsletter signups are local; Git does not synchronize them between computers.

## 5. Restart later without losing recording data

Open PowerShell in the same `petshop-video` folder. This block selects the
existing file and stops if it is missing, instead of creating an empty replacement.

```powershell
& {
    # Restore the intended environment and existing recording database.
    $env:ASPNETCORE_ENVIRONMENT = "Development"
    $env:DOTNET_ENVIRONMENT = "Development"
    $videoDatabasePath = Join-Path (Get-Location).Path "petshop-identity-authorization-test.db"

    if (!(Test-Path -LiteralPath $videoDatabasePath -PathType Leaf)) {
        throw "The recording database is missing. Locate the existing file or backup."
    }

    $env:ConnectionStrings__PetShopDatabase = "Data Source=$videoDatabasePath;Mode=ReadWrite"
    Write-Host "Recording database: $videoDatabasePath"

    dotnet run --project .\PetShopApp.csproj --configuration Release --no-build --no-launch-profile --urls "http://localhost:5016"
}
```

Normal restarts preserve registrations, roles, stock changes, purchases and
history. Successful orders reduce stock. Adding to the bag does not reserve
stock. Admin edits affect only the database selected on that computer.

For a clean new recording take, use a separately named new checkout and repeat
first-time setup there. Keep earlier working folders and databases intact. Do
not delete every product to reset the demonstration: a populated catalog is not
automatically replaced, and deleting all products triggers catalog seeding on
the next Development startup.

## 6. Prepare evidence for the video

Before recording, record your commit, name, browser and operating system. Reset
the search and filters, choose a readable browser zoom, and verify images load.
Have your face and name visible during your segment.

Record catalog browsing before making inventory changes. For checkout, use an
available product and quantity 1; several samples have only two units. Prepare
one local purchase if you need existing order history, then demonstrate Buy
Again without repeatedly completing purchases during rehearsals.

Someone showing Admin Orders, Contact Logs or Subscribers must first create
the corresponding order, Contact Us message or Newsletter signup in **their own
local instance**. An order placed on another teammate's computer will not appear
in that administrator's database. Do not present these as shared remote data.

The implementation saves purchase requests; payment processing is not integrated.
Contact and Newsletter forms save records; this demonstration does not deliver
outgoing Newsletter campaigns or password-reset email.

The course requires a requirements list, a running-product walkthrough showing
how requirements are met, and an explanation of the major code features. Every
team member must present, with their name and face appearing. The complete video
should be roughly **5-8 minutes**, not 5-8 minutes per person.

### Suggested seven-minute team sequence

This is a proposed recording allocation. Each presenter should explain a relevant
code file briefly during their own segment rather than leaving code until the end.

| Time | Presenter | Running-product demonstration and code |
| --- | --- | --- |
| 0:00-1:00 | Sergio Vieira Pontes | Introduce the project requirements and the shared version; demonstrate registration/login and explain `Services/AccountEndPoints.cs`. |
| 1:00-2:30 | Christian Peraza | Dog/Cat filters, product search, detail/gallery, variant selection and centered bag feedback; explain `Services/ProductService.cs` and a catalog component. |
| 2:30-4:15 | Steven Kemendics | Bag quantities, checkout, saved delivery phone, confirmation, owned history and Buy Again; explain `Services/OrderService.cs` and order persistence. |
| 4:15-6:15 | Rebecca Sonderegger | Admin menu, centered product editor, variant prices/stock, categories and order status; briefly show local messages/subscribers; explain an administration service and EF mappings. |
| 6:15-7:00 | Sergio Vieira Pontes | Show the automated test result/CI, explain the clone instructions and summarize how the demonstrated requirements are covered. |

Use product names consistently across segments. Make clear which changes are
local demonstration actions, especially when recordings come from different
computers. The initial catalog matches; later account/order/stock state naturally
differs as each person demonstrates the application.

After editing the segments, check that every member appears, all required
features are covered, code explanations remain readable and the final link is
accessible to the evaluator. Put the video URL and any needed assessment account
credentials in the course submission worksheet, not in public Git commits.

## 7. macOS and Linux contributors

The same commit, SDK, Release build and local dataset apply. Either use PowerShell
with the corresponding path separators, or use these shell equivalents from a
new recording folder. Install the SDK appropriate to your OS and architecture.

```bash
git clone https://github.com/svpontes/petshopApp.git petshop-video || exit 1
cd petshop-video || exit 1
git fetch origin 889c08e4d87826761c4a35003130338abf0a4bba || exit 1
git switch --detach 889c08e4d87826761c4a35003130338abf0a4bba || exit 1
dotnet --version || exit 1
dotnet restore PetShopApp.slnx -m:1 || exit 1
dotnet tool restore || exit 1
dotnet build PetShopApp.slnx --configuration Release --no-restore -m:1 -p:UseSharedCompilation=false || exit 1
dotnet test PetShopApp.slnx --configuration Release --no-build --no-restore -m:1 || exit 1

export ASPNETCORE_ENVIRONMENT=Development
export DOTNET_ENVIRONMENT=Development
video_database_path="$PWD/petshop-identity-authorization-test.db"
if [ -e "$video_database_path" ]; then
    echo "Existing recording database found; use the restart instructions."
    exit 1
fi
export ConnectionStrings__PetShopDatabase="Data Source=$video_database_path;Mode=ReadWriteCreate"
dotnet tool run dotnet-ef database update --project PetShopApp.csproj --context ApplicationDbContext --connection "$ConnectionStrings__PetShopDatabase" --configuration Release --no-build || exit 1
exclude_path=$(git rev-parse --git-path info/exclude) || exit 1
printf '\n/petshop-identity-authorization-test.db*\n' >> "$exclude_path"
export ConnectionStrings__PetShopDatabase="Data Source=$video_database_path;Mode=ReadWrite"
dotnet run --project PetShopApp.csproj --configuration Release --no-build --no-launch-profile --urls "http://localhost:5016"
```

For the one-time administrator grant, stop the server, keep the same exports and
replace `video-admin@example.test` below with the email you actually registered:

```bash
dotnet run --project PetShopApp.csproj --configuration Release --no-build --no-launch-profile -- --grant-development-admin "video-admin@example.test"
```

For later restarts, select the existing file explicitly before `dotnet run`:

```bash
export ASPNETCORE_ENVIRONMENT=Development
export DOTNET_ENVIRONMENT=Development
video_database_path="$PWD/petshop-identity-authorization-test.db"
test -f "$video_database_path" || exit 1
export ConnectionStrings__PetShopDatabase="Data Source=$video_database_path;Mode=ReadWrite"
dotnet run --project PetShopApp.csproj --configuration Release --no-build --no-launch-profile --urls "http://localhost:5016"
```

## Troubleshooting

| Symptom | Action |
| --- | --- |
| The checkout shows an older layout or only two products | Check `git rev-parse HEAD`, select the agreed commit, rebuild Release, and verify the database path. An existing populated database is deliberately preserved. |
| Existing developer credentials do not work | Register a local recording account. Accounts from another file or computer are not included in the catalog. |
| Admin redirects to the homepage | Grant Admin to the exact registered email in the selected database, then end the session and sign in again. |
| The address is already in use | Stop the other PetShopApp instance using Ctrl+C in its terminal before restarting this checkout on 5016. |
| An image is missing | Confirm the fixed commit and that the file exists under `wwwroot/images`; rebuild and refresh. Do not rename files locally for recording. |
| Buying becomes unavailable after rehearsal | Check local stock. Purchases consume inventory; use an intact new recording checkout for a fresh baseline. |
| A teammate cannot see your orders or messages | Each checkout uses a separate local SQLite database. Create the required demonstration records in the instance being recorded. |

## Verification and references

The published commit was checked in an isolated source checkout and a new local
database on December 2, 2026. Restore and Release build passed with zero warnings
and errors. All **261 tests passed**. First normal startup created **23 products,
20 variants, seven animal types, four categories and two Identity roles**, with
no users or orders. All **36** local catalog/gallery images were delivered over
HTTP with bytes matching their committed files. Registration, one-time Admin
setup, administrator navigation and catalog preservation on restart were checked.

These are CLI, SQLite and real HTTP checks. Each presenter still needs to rehearse
the interactive browser flows and review their own recording.

- [README at the shared recording commit](https://github.com/svpontes/petshopApp/blob/889c08e4d87826761c4a35003130338abf0a4bba/README.md)
- [Public catalog at the shared recording commit](https://github.com/svpontes/petshopApp/blob/889c08e4d87826761c4a35003130338abf0a4bba/Data/DemoCatalog/catalog.json)
- [CSE499 W07 Project Submission requirements](https://byui-cse.github.io/cse499-ww-course/week07/project-submission.html)
