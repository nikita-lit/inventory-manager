# Configuration

With Docker Compose everything is set in `.env` (see `.env.example`).

| `.env` | Setting | Used by | Meaning |
| --- | --- | --- | --- |
| `POSTGRES_PASSWORD` | `ConnectionStrings:Inventory` | API | Database password |
| `POSTGRES_PORT` | | Database | Host port of PostgreSQL, default 5433 |
| `IM_API_PORT` | | API | Host port of the API, default 5156 |
| `JWT_KEY` | `Jwt:Key` | API | Token signing key, at least 32 bytes |
| `ADMIN_PASSWORD` | `SeedUsers:Admin` | API | Password of `admin`, set when the account is first created |
| `SERVICE_PASSWORD` | `SeedUsers:Service`, `Api:Password` | API, worker | Password of the `service` account |
| `SHOP_TIME_ZONE` | `Shop:TimeZone` | API, worker | IANA time zone for report days, default `Europe/Tallinn` |
| `WORKER_RUN_AT` | `Worker:RunAt` | Worker | Time of the nightly report, default `02:00` |

Other API settings:

- `Database:ApplyMigrations`: apply migrations and create the seed accounts on start (on in Compose).
- `Cors:Origins`: browser origins allowed to call the API; development allows `http://localhost:5235` and `https://localhost:7169`.

## Outside Docker

Use user secrets instead of `.env`; the commands are at the end of `.env.example`. Apply migrations with:

```bash
dotnet ef database update --project src/IM.Data --startup-project src/IM.Api
```

New migrations need a JWT key at design time:

```bash
Jwt__Key=design-time-key-design-time-key-0123456789 dotnet ef migrations add <Name> --project src/IM.Data --startup-project src/IM.Api
```
