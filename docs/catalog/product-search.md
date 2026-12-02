# Customer product search

The main header includes a search icon linking to `/catalog#catalog-search`.
The catalog contains a labeled text field, a Search button and a Clear action
when a search is applied. Enter submits the form. Search uses the existing
animal and category selections; clearing text preserves those selections.
All products removes every criterion.

The applied term is stored in the `q` query parameter alongside `animal` and
`category`. Reloading, bookmarking and browser navigation restore the criteria.
For example, `/catalog?animal=dog&category=1&q=food` searches the selected animal
and category for food. A blank or whitespace-only term removes text filtering.

ProductService accepts an optional search term without changing existing callers.
Each search word must occur in the name or description, as a literal substring.
Matching ignores case and diacritics. Database category and animal filters are
applied first; the current small catalog is then searched in .NET for consistent
Unicode behavior instead of SQLite's default ASCII-only case conversion.
Existing ordering, variant data, prices and stock information are preserved.

The search icon shares the bag icon's white styling and keyboard focus outline.
The header retains its reserved height; logo and control widths adapt on narrow
phones. The administrator menu, account greeting, logout and newsletter remain.

## Manual verification

1. Use the header search icon from the home page and another page. Verify that
   the catalog opens at the search field.
2. Submit part of a product name using Search and then Enter. Verify results
   and that the input and applied term remain after a reload.
3. Search for text found only in a product description. Check different letter
   case and accented words where the test catalog contains them.
4. Combine text with an animal and category. Verify the intersection of all
   three criteria and use Back/Forward to restore a previous selection.
5. Clear the search and confirm that the animal and category remain selected.
   Use All products to restore the complete catalog.
6. Submit a term with no matches and a whitespace-only term. Verify the empty
   message and restored filtered listing, respectively.
7. Check 320px and 375px widths: search, bag and user controls should fit within
   the header, and the search form should remain usable without page overflow.
8. Recheck product details, Quick Add, the bag, administrator menu and Newsletter
   after performing a search.
