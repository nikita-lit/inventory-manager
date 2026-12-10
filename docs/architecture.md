# Architecture

```
Avalonia client (desktop, browser, Android)
        │  HTTPS/JSON + JWT, WebSocket for live stock
        ▼
IM.Api (ASP.NET Core minimal API) ──► PostgreSQL (EF Core)
        ▲
        │  signs in as the service account every night
IM.Worker (background service)
```

## Projects

| Project | Role |
| --- | --- |
| `IM.Core` | Entities: products, categories, suppliers, orders, stock movements, users, low stock reports |
| `IM.Data` | `InventoryDbContext` and EF Core migrations |
| `IM.Api` | Endpoints grouped by feature (`Auth`, `Products`, `Stock`, `Orders`, `Reports`, ...), each with an `*Endpoints` and a `*Service` class |
| `IM.Worker` | Creates the low stock report once a night at `Worker:RunAt` in the shop time zone |
| `IM.Client` | Shared UI: one folder per feature under `Features/`, each with a view and a view model (CommunityToolkit.Mvvm) |
| `IM.Client.Desktop`, `.Browser`, `.Android` | Thin hosts for the shared client |

## Main flows

- **Sign-in.** `POST /api/auth/login` returns a JWT valid for 8 hours. Changing a user's role or password bumps their token version, which signs them out everywhere.
- **Stock.** Stock only changes through stock movements: a delivery or removal, an order, or the undo of an earlier movement. Each change is pushed to connected clients over `/ws/stock`, so open pages update without reloading.
- **Orders.** An order removes the stock of all its lines in one transaction and fails as a whole if any product has too little.
- **Reports.** Sales reports are computed on request. The nightly low stock report is stored, so the history of shortages stays available.
- **Days.** Report days and "today" follow `Shop:TimeZone`, not the server clock.
