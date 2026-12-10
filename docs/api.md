# API

Base address in development: `http://localhost:5156`. In development there is Swagger UI at `/swagger` and the OpenAPI document at `/openapi/v1.json`.
To try protected routes in Swagger, sign in with `POST /api/auth/login`, then paste the token under **Authorize**.

Every request except sign-in needs `Authorization: Bearer <token>`. Errors come back as problem details with a readable message in `detail`.

Roles: **Admin**, **Staff** (admins and warehouse workers), **Service** (the nightly worker). "Any" means any signed-in user.

## Auth and accounts

| Method | Path | Who |
| --- | --- | --- |
| POST | `/api/auth/login` | Anyone (5 attempts per minute per IP) |
| GET, POST | `/api/users` | Admin |
| PUT | `/api/users/me/password` | Staff |
| PUT | `/api/users/{id}/role` | Admin |
| PUT | `/api/users/{id}/password` | Admin |
| DELETE | `/api/users/{id}` | Admin |

New usernames use lowercase letters, digits, dots, dashes or underscores.

## Catalogue

| Method | Path | Who |
| --- | --- | --- |
| GET | `/api/products?category=&search=` | Any |
| GET | `/api/products/low-stock`, `/api/products/{id}` | Any |
| POST, PUT, DELETE | `/api/products`, `/api/products/{id}` | Admin |
| GET | `/api/categories`, `/api/suppliers` | Any |
| POST, PUT, DELETE | `/api/categories/...`, `/api/suppliers/...` | Admin |

A product with stock movements or orders cannot be deleted.

## Stock and orders

| Method | Path | Who |
| --- | --- | --- |
| POST | `/api/stock-movements` | Staff |
| POST | `/api/stock-movements/{id}/reversal` | Staff |
| GET | `/api/stock-movements?productId=&from=&to=&take=` | Staff |
| POST | `/api/orders` | Staff |
| GET | `/api/orders?from=&to=&take=` | Staff |

History lists are newest first. `take` defaults to 100 and is at most 500; `from` is inclusive and `to` exclusive. Sales reports take whole days (`yyyy-MM-dd`), both included.

## Reports

| Method | Path | Who |
| --- | --- | --- |
| GET | `/api/reports/sales?from=&to=&category=` | Admin |
| GET | `/api/reports/sales/daily?days=` | Admin |
| GET | `/api/reports/low-stock`, `/api/reports/low-stock/{id}` | Admin |
| POST | `/api/reports/low-stock` | Service |

## Live stock

`/ws/stock` is a WebSocket for signed-in users. After every movement or order it sends the new stock of each changed product.
