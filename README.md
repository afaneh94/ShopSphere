# ShopSphere

A full-stack e-commerce demo: an online store with a server-side cart, transactional checkout,
order tracking, and an admin panel with a sales dashboard backed by SQL Server stored procedures.

![.NET](https://img.shields.io/badge/.NET-9.0-512BD4?logo=dotnet&logoColor=white)
![ASP.NET Core](https://img.shields.io/badge/ASP.NET%20Core-Web%20API-512BD4?logo=dotnet&logoColor=white)
![EF Core](https://img.shields.io/badge/EF%20Core-9-512BD4)
![SQL Server](https://img.shields.io/badge/SQL%20Server-2019%2B-CC2927?logo=microsoftsqlserver&logoColor=white)
![Angular](https://img.shields.io/badge/Angular-19-DD0031?logo=angular&logoColor=white)
![Angular Material](https://img.shields.io/badge/Angular%20Material-19-3F51B5?logo=angular&logoColor=white)
![xUnit](https://img.shields.io/badge/tests-xUnit-5E2CA5)
![License: MIT](https://img.shields.io/badge/license-MIT-green)

> **Demo project.** Checkout is simulated: no payment provider is integrated and no card data is
> collected. New orders start as `Pending`, and an admin moves them to `Paid`.

---

## Contents

- [Features](#features)
- [Tech stack](#tech-stack)
- [Architecture](#architecture)
- [Data model](#data-model)
- [API endpoints](#api-endpoints)
- [Running locally](#running-locally)
- [Demo credentials](#demo-credentials)
- [Tests](#tests)
- [Project structure](#project-structure)
- [Design notes](#design-notes)

## Features

**Customers**
- Register and sign in with JWT. Auth endpoints are rate-limited.
- Browse the catalog with server-side search, category filter, price range, sorting and pagination.
- A cart stored on the server per user, so it is the same on every device: add, change quantity, remove, clear.
- Checkout in one database transaction: stock is checked and decremented, unit prices are copied
  onto the order, and the cart is cleared. Two shoppers buying the last item at the same time are
  caught by a `rowversion` concurrency token, and the second one gets **HTTP 409**.
- Order history with line items and shipping details.

**Admins**
- Product CRUD with reactive-form validation. Products are soft-deleted so past orders keep
  their references. Updates use optimistic concurrency, so a stale edit returns 409.
- Category CRUD. A category that still has products cannot be deleted.
- Order management: filter by status, search, and move orders through
  `Pending → Paid → Shipped → Delivered` or `Cancelled`. Cancelling puts the stock back.
- Sales dashboard with revenue per day and top products, backed by **stored procedures called from
  EF Core** (`SqlQuery<T>` and `FromSqlRaw`), plus recent orders from a **SQL view**.

**Engineering**
- N-tier architecture with Repository and Unit of Work patterns.
- A global exception handler that returns RFC 7807 `ProblemDetails`.
- Swagger UI with JWT support, CORS limited to the Angular origin, and the built-in ASP.NET Core rate limiter.
- 32 xUnit test cases covering checkout and stock, cart rules, status transitions, auth and catalog queries.
- Angular 19 standalone components, signals for cart and auth state, functional interceptors and
  guards, and lazy-loaded routes. The admin area is its own lazy chunk and includes Chart.js.

## Tech stack

| Layer | Technology |
| --- | --- |
| API | ASP.NET Core 9 Web API, JWT bearer auth, Swashbuckle, built-in rate limiting, ProblemDetails |
| Data | EF Core 9, SQL Server (LocalDB for development), Fluent API, migrations, stored procedures and a view |
| Business logic | Plain C# services with manual mapping (no reflection-based mapper) |
| Tests | xUnit, Moq, EF Core InMemory provider |
| Frontend | Angular 19 (standalone, signals, new control flow), Angular Material 19, ng2-charts / Chart.js |
| Tooling | dotnet-ef as a local tool, Docker Compose (SQL Server 2022 + API) |

## Architecture

```mermaid
flowchart LR
    subgraph Browser
        UI["Angular 19 SPA<br/>Material · Signals<br/>Interceptors · Guards"]
    end

    subgraph API["ShopSphere.Api (ASP.NET Core 9)"]
        MW["Middleware<br/>CORS · Rate limiter · JWT auth<br/>Exception handler → ProblemDetails"]
        C["Controllers"]
    end

    subgraph SVC["ShopSphere.Services"]
        S["Auth · Catalog · Cart<br/>Order · Report services"]
    end

    subgraph CORE["ShopSphere.Core"]
        E["Entities · DTOs<br/>Interfaces · Domain rules"]
    end

    subgraph DATA["ShopSphere.Data"]
        U["UnitOfWork + Repositories"]
        DB["ShopSphereDbContext<br/>Fluent API · Migrations"]
    end

    SQL[("SQL Server<br/>tables · view · stored procs")]

    UI -- "HTTPS / JSON + JWT" --> MW --> C --> S
    S -- "IUnitOfWork" --> U --> DB --> SQL
    S -. depends on .-> E
    U -. implements .-> E
```

Dependencies point inward. `Core` references nothing. `Services` depends only on the `Core`
abstractions (`IUnitOfWork` and repository interfaces). `Data` implements them with EF Core.
`Api` is the composition root that wires everything together.

## Data model

```mermaid
erDiagram
    USERS ||--o| CARTS : owns
    USERS ||--o{ ORDERS : places
    CATEGORIES ||--o{ PRODUCTS : contains
    CARTS ||--o{ CART_ITEMS : has
    PRODUCTS ||--o{ CART_ITEMS : "added as"
    ORDERS ||--|{ ORDER_ITEMS : has
    PRODUCTS ||--o{ ORDER_ITEMS : "sold as"

    USERS {
        int Id PK
        nvarchar Email UK
        nvarchar FullName
        nvarchar PasswordHash
        nvarchar Role "Customer | Admin"
        datetime2 CreatedAt
    }
    CATEGORIES {
        int Id PK
        nvarchar Name
        nvarchar Slug UK
        nvarchar Description
    }
    PRODUCTS {
        int Id PK
        int CategoryId FK
        nvarchar Name
        nvarchar Slug UK
        decimal Price "decimal(18,2), > 0"
        int Stock ">= 0"
        nvarchar ImageUrl
        bit IsActive
        rowversion RowVersion "concurrency token"
    }
    CARTS {
        int Id PK
        int UserId FK, UK
        datetime2 UpdatedAt
    }
    CART_ITEMS {
        int Id PK
        int CartId FK
        int ProductId FK
        int Quantity "> 0"
    }
    ORDERS {
        int Id PK
        nvarchar OrderNumber UK
        int UserId FK
        nvarchar Status
        decimal TotalAmount
        nvarchar Shipping_fields
        datetime2 CreatedAt
    }
    ORDER_ITEMS {
        int Id PK
        int OrderId FK
        int ProductId FK
        nvarchar ProductName "snapshot"
        decimal UnitPrice "snapshot"
        int Quantity
        decimal LineTotal "persisted computed"
    }
```

Reporting objects: `vw_OrderSummary`, `usp_GetDailySales` and `usp_GetTopProducts`. See
[`database/README.md`](database/README.md) and [`database/reports.sql`](database/reports.sql).

## API endpoints

All routes start with `/api`. Errors are returned as `application/problem+json`.

| Method | Route | Auth | Description |
| --- | --- | --- | --- |
| POST | `/auth/register` | Anonymous (rate-limited) | Create a customer account and return a JWT |
| POST | `/auth/login` | Anonymous (rate-limited) | Sign in and return a JWT |
| GET | `/auth/me` | User | Current user |
| GET | `/categories` | Anonymous | Categories with active product counts |
| GET | `/categories/{id}` | Anonymous | Category by id |
| POST / PUT / DELETE | `/categories[/{id}]` | Admin | Create, update or delete a category (delete returns 409 if it still has products) |
| GET | `/products` | Anonymous | Search: `search`, `categoryId`, `minPrice`, `maxPrice`, `sortBy=Newest\|Name\|Price`, `descending`, `page`, `pageSize`. Returns `PagedResult<ProductDto>` |
| GET | `/products/{id}` | Anonymous | Product details |
| POST | `/products` | Admin | Create a product |
| PUT | `/products/{id}` | Admin | Update a product. Send `rowVersion` to get a 409 if someone else changed it first |
| DELETE | `/products/{id}` | Admin | Soft delete (deactivate) |
| GET | `/cart` | User | Current user's cart |
| POST | `/cart/items` | User | Add `{ productId, quantity }`. Quantities are merged and checked against stock |
| PUT | `/cart/items/{productId}` | User | Set the quantity |
| DELETE | `/cart/items/{productId}` | User | Remove a line |
| DELETE | `/cart` | User | Clear the cart |
| POST | `/orders/checkout` | User | Place an order from the cart (201). Returns 400 for an empty cart or not enough stock, 409 on a concurrency conflict |
| GET | `/orders` | User | Own order history (paged) |
| GET | `/orders/{id}` | User | Own order (admins can see any order) |
| GET | `/admin/orders` | Admin | All orders: `status`, `search`, `page`, `pageSize` |
| PATCH | `/admin/orders/{id}/status` | Admin | `{ "status": "Paid" }`. Invalid transitions return 400. Cancelling restores stock |
| GET | `/admin/reports/sales` | Admin | `from`, `to` (yyyy-MM-dd), `top`. KPIs, daily sales, top products, recent orders |

Interactive documentation is at **http://localhost:5102/swagger** in Development.

## Running locally

### Prerequisites
- [.NET SDK 9](https://dotnet.microsoft.com/download)
- SQL Server LocalDB (installed with Visual Studio), or any SQL Server 2019+ instance
- Node.js 18.19+ or 20+, and npm

### 1. API

```bash
cd backend
dotnet tool restore                                   # installs the local dotnet-ef tool
dotnet ef database update -p src/ShopSphere.Data      # optional: the API also migrates on startup in Development
dotnet run --project src/ShopSphere.Api               # http://localhost:5102/swagger
```

In Development the API applies migrations and seeds demo data on startup
(`Database:MigrateAndSeedOnStartup`). The default connection string uses
`(localdb)\MSSQLLocalDB`. To use another server, override `ConnectionStrings:DefaultConnection`.

### 2. Frontend

```bash
cd frontend
npm install
npm start                                             # http://localhost:4202
```

The API URL is set in `src/environments/environment*.ts` (`http://localhost:5102/api`).

### 3. Tests

```bash
cd backend
dotnet test
```

### Docker (optional)

`docker compose up --build` starts SQL Server 2022 and the API on http://localhost:5102. Then run
the frontend with `npm start` as above. The compose file is a convenience for demos. It was
written for this project but has not been part of the automated verification.

### Configuration and secrets

`appsettings.Development.json` contains a **development-only placeholder** JWT signing key so the
project runs straight after cloning. Never deploy with it. In real environments, provide secrets
through [user-secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets) or environment variables:

```bash
dotnet user-secrets --project src/ShopSphere.Api set "Jwt:SigningKey" "<a random 32+ byte secret>"
# or
export Jwt__SigningKey="<secret>"
export ConnectionStrings__DefaultConnection="<connection string>"
```

The API refuses to start if `Jwt:SigningKey` is missing or shorter than 32 bytes.

## Demo credentials

| Role | Email | Password |
| --- | --- | --- |
| Admin | `admin@shopsphere.dev` | `Admin123!` |
| Customer | `customer@shopsphere.dev` | `Customer123!` |

The seed data contains 5 categories, 30 products with placeholder images from picsum.photos,
a second sample customer, and 18 historical orders spread over the last four weeks so the
dashboard has data. All seed data is fictional.

## Tests

`backend/tests/ShopSphere.Tests` has 22 test methods (32 cases including theory rows):

| Area | What is covered |
| --- | --- |
| Checkout | Creates the order, decrements stock and clears the cart. Unit price is copied onto the order. Empty cart is rejected. Insufficient stock fails without changing any stock. A concurrency conflict triggers a rollback and a `ConflictException` (mocked `IUnitOfWork`) |
| Order lifecycle | Valid and invalid status transitions. Cancelling restores stock. Customers cannot see other customers' orders. Order history is scoped per user |
| Cart | Cart is created on first add. Adding the same product twice merges into one line. Stock limit is enforced. Inactive products are rejected. Update, remove and clear work. Carts are isolated per user |
| Auth and catalog | Register, then log in. Duplicate emails conflict (case-insensitive). Wrong password returns 401. Price-range filter and paging. Invalid price range is rejected |

## Project structure

```
ShopSphere/
├── backend/
│   ├── ShopSphere.sln
│   ├── .config/dotnet-tools.json        # local dotnet-ef
│   ├── Dockerfile
│   ├── src/
│   │   ├── ShopSphere.Core/             # Entities, DTOs, interfaces, domain rules, exceptions
│   │   ├── ShopSphere.Data/             # DbContext, Fluent configs, repositories, UnitOfWork, migrations, seed
│   │   ├── ShopSphere.Services/         # Auth/JWT, catalog, cart, orders, reports
│   │   └── ShopSphere.Api/              # Controllers, exception handler, DI/auth/CORS/rate-limit setup
│   └── tests/ShopSphere.Tests/          # xUnit + Moq + EF InMemory
├── frontend/                            # Angular 19 + Material
│   └── src/app/
│       ├── core/                        # models, services (signals), interceptors, guards
│       ├── shared/                      # reusable UI bits
│       └── features/
│           ├── auth/ catalog/ cart/ checkout/ orders/
│           └── admin/                   # lazy-loaded: dashboard, products, categories, orders
├── database/
│   ├── schema.sql                       # idempotent EF migration script
│   ├── reports.sql                      # view + stored procedures + analytical queries
│   └── README.md
├── docker-compose.yml
└── README.md
```

## Design notes

- **Concurrency.** `Product.RowVersion` is a SQL Server `rowversion`. Checkout runs in a
  transaction. If another request changes a product between read and write, EF Core raises
  `DbUpdateConcurrencyException`. The Unit of Work turns that into a domain `ConcurrencyException`,
  so `Services` never references EF Core, and the API returns **409 Conflict**. Admin product
  edits use the same mechanism with the `rowVersion` the client last saw.
- **Price snapshots.** `OrderItem` stores `ProductName` and `UnitPrice` at purchase time, so later
  catalog changes never change past orders.
- **Status rules** live in one place, `Core/Domain/OrderStatusTransitions`. The API also returns
  `allowedNextStatuses`, so the admin UI only offers valid actions.
- **Errors.** Services throw typed exceptions (`NotFound`, `BusinessRule`, `Conflict`, ...). A single
  `IExceptionHandler` maps them to status codes and `ProblemDetails`. Exception details for 500
  errors are only included in Development.
- **Security.** Passwords are hashed with ASP.NET Core Identity's PBKDF2 hasher. Login uses the
  same error message for an unknown email and a wrong password. Registration can only create
  customers. Another user's order returns 404 rather than 403 so ids cannot be probed. The JWT is
  only attached to requests sent to the API origin.
- **Why manual mapping?** The DTOs are small. Explicit mapping is easy to read, easy to debug, and
  avoids a runtime dependency.

## License

[MIT](LICENSE) © Hussein Afaneh
