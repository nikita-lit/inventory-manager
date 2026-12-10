# Inventory Manager

Products, stock movements, orders and reports for a small warehouse.
An ASP.NET Core API with PostgreSQL, a nightly worker for low stock reports, and an Avalonia client for desktop, browser and Android.

| Project | What it is |
| --- | --- |
| `src/IM.Api` | REST API with JWT sign-in and live stock updates over WebSocket |
| `src/IM.Worker` | Creates the nightly low stock report |
| `src/IM.Core`, `src/IM.Data` | Entities and the EF Core database |
| `src/IM.Client` | Shared Avalonia UI |
| `src/IM.Client.Desktop`, `.Browser`, `.Android` | Client hosts |

More in [docs](docs): [architecture](docs/architecture.md), [API](docs/api.md), [client](docs/client.md), [configuration](docs/configuration.md).

## Requirements

- .NET 10 SDK, with the `wasm-tools` workload for the browser client
- Docker with Compose

## Run

1. Copy `.env.example` to `.env` and fill in the passwords and `JWT_KEY` (`openssl rand -hex 32`).
2. Start the API, database and worker:

   ```bash
   docker compose up -d --build
   ```

   The API listens on `http://localhost:5156` and applies migrations on start. Swagger UI is at `http://localhost:5156/swagger`.
3. Start a client and sign in as `admin` with `ADMIN_PASSWORD`:

   ```bash
   dotnet run --project src/IM.Client.Desktop
   ```

   For the browser, use the AOT build: it is much faster than `dotnet run`. Publish it with the `Web` profile (a few minutes),
   then start the `Web (AOT)` launch profile in the IDE, or serve it yourself on `http://localhost:5235`, the address the API allows:

   ```bash
   dotnet publish src/IM.Client.Browser -p:PublishProfile=Web
   python3 -m http.server 5235 --bind localhost --directory artifacts/web/wwwroot
   ```

Optional demo data (a catalogue with a month of orders) for a local database:

```bash
docker compose exec -T im.db psql -U inventory -d inventory < scripts/demo-data.sql
```

`scripts/demo-data-remove.sql` removes it again.

## Roles

- **Administrator**: everything, including the catalogue, reports and accounts.
- **Warehouse worker**: products, stock movements, orders and history.
- **Service**: the account the worker uses for the nightly report.

## Tests

```bash
dotnet test tests/IM.Api.Tests      # needs Docker (Testcontainers PostgreSQL)
dotnet test tests/IM.Client.Tests   # headless UI tests
```
