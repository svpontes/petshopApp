# Catalog animal filters

## Behavior

Each SHOP BY image is a catalog link: Dog uses `/catalog?animal=dog`, Cat uses
`/catalog?animal=cat`, and the other images follow the same convention. The pup
image maps to Dog and the bunny image maps to Rabbit. Header navigation starts
with all categories for the chosen animal.

The catalog also provides an Animal dropdown for small screens where the header
images are hidden. Changing either dropdown preserves the other selection.
Both filters are stored in the URL, for example
`/catalog?animal=dog&category=1`. Reloading, bookmarking and browser navigation
restore those selections. All products returns to `/catalog` and clears both.

ProductService filters through the saved AnimalType relationship and category
ID. Letter case and outer spaces in animal names are normalized. Product names
do not determine classification. An unknown animal or empty animal/category
intersection produces an empty result rather than another animal's products.
The existing variants, stock controls, promotion and Quick Add remain available.

## Data initialization

ProductSeeder adds only missing Dog, Cat, Horse, Rabbit, Bird, Sheep and Pig
lookup records. Migrations had already inserted Dog and Cat, so the former
`AnyAsync` guard could prevent the other five types from being created.
Existing IDs, custom animal types, products, prices, variants and order data are
preserved. Repeated startup does not duplicate these lookup names.

No new migration is needed. Starting the updated application performs this
lookup completion against the selected database. Product administration already
loads its animal choices from the saved lookup table.

## Manual verification

Use the isolated development database. Ensure at least one product is assigned
to Dog and one to Cat in product administration before comparing populated lists.
Products must have the intended Animal Type saved on their record.

1. Click the dog image. Expect Dog products and `animal=dog` in the URL.
2. Click the cat image without refreshing first. Expect Cat products and no
   remaining dog cards or open Quick Add panel from the previous selection.
3. With Dog selected, choose Food. Expect only Dog/Food products; clearing
   Category preserves Dog. Check the same combination with Cat.
4. Press F5 and use browser Back/Forward. Expect the URL selections to be restored.
5. Click All products. Expect both filters to clear and all animals to appear.
6. Click an animal with no assigned products. Expect the empty-result message.
7. On a narrow viewport, use the Animal dropdown and keyboard focus controls.
8. Check `/catalog?animal=unicorn`. Expect no unrelated products and no exception.
9. Open Quick Add from a filtered result, choose a priced option and add it.
   Expect the correct current price, promotion, stock limit and centered notice.
10. Restart the app and check animal choices in administration. All seven menu
    animals should remain available with no duplicate names or changed IDs.

## Validation

Validation on 2026-11-30 used .NET SDK 10.0.402 with the current 197-test baseline.

- Application and test projects build without warnings or errors.
- 211 automated tests pass, including fourteen new animal-query and seeding cases.
- An isolated HTTP probe verified all seven header links and eight public catalog
  URLs, including positive Dog and Cat results, combined filters and empty matches.
- Browser click, keyboard and responsive checks remain manual verification steps.

Before creating `feat/catalog-animal-filter`, commit the already approved
notification work on its existing branch. Keep local test databases and unrelated
images out of both commits. Copy the complete seven-file package only after
switching to the animal filter branch.

```powershell
# Build before testing to avoid running assemblies from an older catalog version.
dotnet build .\PetShopApp.slnx
if ($LASTEXITCODE -ne 0) { throw "Build failed." }

dotnet test .\PetShopApp.slnx --no-build --no-restore
if ($LASTEXITCODE -ne 0) { throw "Tests failed." }
```
