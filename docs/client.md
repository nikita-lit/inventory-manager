# Client

One Avalonia UI (`src/IM.Client`) runs on desktop, in the browser and on Android. It talks to the API at `http://localhost:5156` (`http://10.0.2.2:5156` from the Android emulator).

## Pages

| Group | Pages | Who sees it |
| --- | --- | --- |
| Overview | Sales chart, top products, products that need attention, recent orders | Staff |
| Catalog | Products, Categories, Suppliers, with detail pages | Everyone; editing is for admins |
| Operations | Stock movement, New order, History (movements and orders, with undo) | Staff |
| Reports | Sales by period, nightly low stock reports | Admin |
| Accounts | Accounts with roles and permissions | Admin |

Products, categories, suppliers and the history export to PDF. The status bar at the bottom shows today's movements and the units received and removed.

## Code layout

- `Features/<Name>/`: a view (`*.axaml`) and its view model for each page.
- `Api/`: `ApiClient`, the shared models, live stock updates and toasts.
- `Controls/`: shared controls (icons, empty states, pickers, responsive grid).
- `Styles/`: theme colours (light and dark) and shared styles.
- `Navigation/ViewLocator.cs`: maps each view model to its view.

## Languages

The UI is in English and Estonian. English text in the code is the key; `Assets/Estonian.json` holds the translations. In XAML a text is used as `{DynamicResource L_<key>}`, where every character other than a letter or digit in the key becomes `_`.

## Browser build

`dotnet run` runs .NET in the browser through an interpreter, which is slow. For real use, publish with the `Web` profile (AOT) and serve `artifacts/web/wwwroot` on `http://localhost:5235`, the origin the API allows. See the README.

## UI tests

`tests/IM.Client.Tests` renders the views headlessly at several window sizes. Set `IM_UI_SNAPSHOTS=<folder>` to save screenshots.
