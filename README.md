# ShopSphere

[![CI](https://github.com/afaneh94/ShopSphere/actions/workflows/ci.yml/badge.svg)](https://github.com/afaneh94/ShopSphere/actions/workflows/ci.yml)
![.NET](https://img.shields.io/badge/.NET-9.0-512BD4?logo=dotnet&logoColor=white)
![SQL Server](https://img.shields.io/badge/SQL%20Server-2019%2B-CC2927?logo=microsoftsqlserver&logoColor=white)
![Angular](https://img.shields.io/badge/Angular-19-DD0031?logo=angular&logoColor=white)
![License: MIT](https://img.shields.io/badge/license-MIT-green)

A full-stack e-commerce application: catalog, server-side cart, transactional and idempotent checkout,
order lifecycle with automatic expiry of unpaid orders, and an admin area with a sales dashboard backed by SQL
Server stored procedures. ASP.NET Core 9 (N-tier, Repository + Unit of Work), EF Core 9, SQL Server and Angular 19.

> **Demo scope.** Payment is simulated: no payment provider is integrated and no card data is collected.
> Orders start as `Pending`, and an admin marks them `Paid`. Emails are logged, not sent.

## Contents

- [Engineering highlights](#engineering-highlights)
- [Architecture](#architecture)
- [Design decisions & trade-offs](#design-decisions--trade-offs)
- [Testing strategy](#testing-strategy)
- [Observability](#observability)
- [Security](#security)
- [API](#api)
- [Running locally](#running-locally)
- [Data model](#data-model)
- [Project structure](#project-structure)
- [What I'd do next for production](#what-id-do-next-for-production)

## Engineering highlights

- **Correct checkout under concurrency.** Stock is decremented in one transaction guarded by a `rowversion`.
  Two shoppers racing for the last unit get exactly one `201` and one `409`. An integration test reproduces the
  race deterministically.
- **Idempotent checkout.** The `Idempotency-Key` header is required. A retry with the same key returns the
  original order, the same key with a different payload returns `422`, and concurrent duplicates produce
  exactly one order.
- **Transactional outbox.** Order events are written in the same transaction as the order. A background
  dispatcher claims them with `UPDLOCK, READPAST`, which is safe with several instances, and retries with
  exponential backoff. It records the last error and parks a message after N attempts. Handlers are idempotent.
- **Refresh-token rotation with reuse detection.** Tokens are stored as SHA-256 hashes, and reusing a token
  revokes the whole family. The Angular interceptor refreshes on `401` and queues concurrent requests behind
  a single refresh.
- **HTTP done properly.** `/api/v1` URL versioning, RFC 7807 `ProblemDetails` with `traceId` and
  `correlationId`, `ETag`/`If-Match` (`428`/`412`) on product updates, and cancellation tokens all the way to
  the database.
- **Operability.**
  - Serilog: JSON logs in production, readable logs in development.
  - Request logging and an `X-Correlation-ID` header.
  - OpenTelemetry traces and metrics; the OTLP exporter is enabled only when configured.
  - Business metrics, `/health/live` and `/health/ready`.
- **Caching with explicit invalidation.** `HybridCache` caches categories and product details, with Redis as an
  optional L2. Paged search is deliberately not cached (ADR 0006).
- **Unpaid-order expiry.** A background job cancels stale `Pending` orders through the same code path as an
  admin cancellation, so stock restoration and events behave identically.
- **Build hygiene.**
  - Backend: Central Package Management, .NET analyzers (`latest-recommended`), and `TreatWarningsAsErrors`.
  - Frontend: typed ESLint (angular-eslint) and strict TypeScript, including `noUncheckedIndexedAccess`.
- **Tests at every layer.** 44 backend unit tests, 48 API integration tests against real SQL Server,
  32 Angular unit tests and a Playwright end-to-end test.
- **Delivery.**
  - GitHub Actions CI: integration tests against a SQL Server service container, coverage, and image builds.
  - CodeQL and Dependabot.
  - Non-root Docker images and a compose stack with health-gated startup.

## Architecture

```mermaid
flowchart LR
    subgraph Browser
        UI["Angular 19 SPA<br/>signals · guards<br/>auth interceptor (refresh + queue)<br/>error interceptor"]
    end

    subgraph API["ShopSphere.Api (ASP.NET Core 9)"]
        MW["Correlation ID · security headers · request logging<br/>ProblemDetails · CORS · rate limiter · JWT"]
        C["/api/v1 controllers<br/>ETag/If-Match · Idempotency-Key"]
        H["/health/live · /health/ready"]
    end

    subgraph SVC["ShopSphere.Services"]
        S["Auth (refresh rotation) · Catalog · Cart<br/>Orders · Reports · Notifications"]
        BG["Background services<br/>OutboxProcessor · UnpaidOrderExpiryJob"]
        HC["HybridCache<br/>categories · product details"]
    end

    subgraph DATA["ShopSphere.Data"]
        U["UnitOfWork + Repositories<br/>EF Core 9 · migrations"]
    end

    SQL[("SQL Server<br/>tables · outbox · view · stored procs")]
    REDIS[("Redis (optional L2)")]
    OTEL["OTLP collector (optional)"]

    UI -- "HTTPS / JSON + Bearer" --> MW --> C --> S
    S --> HC -.-> REDIS
    S -- IUnitOfWork --> U --> SQL
    BG -- claims outbox / expires orders --> U
    API -. traces · metrics .-> OTEL
```

The layers are `Core` (entities, DTOs, interfaces, domain rules; no dependencies), `Services` (use cases, depends
on `Core` abstractions only), `Data` (EF Core implementations) and `Api` (HTTP and composition root).

**Checkout flow**

```mermaid
sequenceDiagram
    participant SPA as Angular checkout
    participant API as OrdersController
    participant OS as OrderService
    participant DB as SQL Server
    participant OP as OutboxProcessor

    SPA->>API: POST /api/v1/orders/checkout (Idempotency-Key: uuid)
    API->>OS: CheckoutAsync(user, key, address)
    OS->>DB: lookup (UserId, Key) → found? replay stored order
    OS->>DB: BEGIN TRAN
    OS->>DB: INSERT IdempotencyRecord (unique UserId+Key)
    OS->>DB: INSERT Order + items, UPDATE Products (rowversion check)
    OS->>DB: DELETE cart items, INSERT OutboxMessage(order.placed.v1)
    OS->>DB: COMMIT
    API-->>SPA: 201 Created (or 409 stock conflict / 422 key reuse)
    OP->>DB: claim batch (UPDLOCK, READPAST) → handlers → ProcessedAt
```

## Design decisions & trade-offs

The decisions are recorded as ADRs in [`docs/adr`](docs/adr/README.md):

| ADR | Decision | Main trade-off |
| --- | --- | --- |
| [0001](docs/adr/0001-layered-architecture-with-unit-of-work.md) | N-tier with Repository + Unit of Work | Some boilerplate over `DbContext`, in exchange for mockable services and exception translation |
| [0002](docs/adr/0002-optimistic-concurrency-for-stock-and-edits.md) | Optimistic concurrency, ETag/If-Match | No locks are held; under heavy contention on one product it causes many `409`s |
| [0003](docs/adr/0003-refresh-token-rotation-with-reuse-detection.md) | 15-min JWT + rotating refresh tokens | Revocation takes effect within 15 min; tokens are still in `localStorage` |
| [0004](docs/adr/0004-transactional-outbox-in-sql-server.md) | Outbox in SQL Server, polled | No new infrastructure; side-effect latency is bounded by the poll interval |
| [0005](docs/adr/0005-idempotent-checkout.md) | Required `Idempotency-Key` | Clients must send a key; records need a retention job |
| [0006](docs/adr/0006-hybridcache-for-read-mostly-catalog-data.md) | Cache categories and product details, not search | Up to 30 s cross-instance staleness on catalog pages |
| [0007](docs/adr/0007-integration-tests-against-real-sql-server.md) | Integration tests on real SQL Server + Respawn | Needs LocalDB or a SQL Server; no Testcontainers locally |

Smaller decisions:

- **Price snapshots.** Order lines copy the product name and unit price, so catalog edits never rewrite history.
- **One status-change path.** Admin actions and automatic expiry both go through `OrderService`. That method
  validates the transition (`OrderStatusTransitions`), restores stock on cancellation and writes the outbox event.
  The API returns `allowedNextStatuses`, so the UI only offers valid actions.
- **404 instead of 403 for other users' orders**, so order ids cannot be probed.
- **Manual mapping.** The DTOs are small. Explicit mapping is easy to read and avoids a reflection-based mapper.
- **No `EnableRetryOnFailure`.** Checkout and the outbox use explicit transactions. Automatic retries would
  need an execution strategy around each of them. Transient-fault handling is listed under next steps.

## Testing strategy

| Layer | Project / tool | Count | What it covers |
| --- | --- | --- | --- |
| Unit (backend) | `backend/tests/ShopSphere.Tests`: xUnit, Moq, EF InMemory | 44 | Checkout rules, stock, price snapshots, status transitions, idempotency replay/mismatch, outbox writes, expiry, cart rules, auth, refresh-token generator, cache keys |
| Integration (backend) | `backend/tests/ShopSphere.IntegrationTests`: `WebApplicationFactory`, real SQL Server, Respawn | 48 | Auth (register/login/refresh rotation/reuse/logout), role authorization, catalog filtering and paging, cart → checkout → stock, **concurrent checkout of the last unit**, idempotency (replay, 422, concurrent duplicates, per-user scope), status transitions and expiry, outbox claim/retry/parking/idempotent handlers, sales report stored procedure, health, versioning, ProblemDetails, ETag/If-Match, security headers |
| Unit (frontend) | Karma + Jasmine, ChromeHeadless | 32 | `AuthService` (single-flight refresh), cart signal store, guards, auth interceptor (refresh + queued retries), error interceptor, `Idempotency-Key` header, `ProductCard`, `Checkout` (key reuse vs renewal) and `Login` components |
| End-to-end | Playwright (`frontend/e2e`) | 1 | Register (API) → sign in → add to cart → checkout → order visible in "My orders" |

How the integration tests stay reliable:

- Each run creates a uniquely named database (`ShopSphere_IT_<guid>`), applies the real migrations, and
  drops the database afterwards.
- Respawn resets the data between tests.
- Background loops are disabled, and tests drive the outbox dispatcher and the expiry sweep explicitly.
- The race test uses an EF `SaveChanges` barrier, so both checkouts read before either writes. The race
  happens every time, independent of timing.

```bash
# Backend: all tests (integration tests use LocalDB by default)
cd backend
dotnet test
# Against another SQL Server:
TEST_SQL_CONNECTION="Server=localhost,1433;User Id=sa;Password=...;TrustServerCertificate=True" dotnet test

# Frontend
cd frontend
npm run lint
npm test -- --watch=false --browsers=ChromeHeadless
npm run test:ci            # same, with --no-sandbox and coverage (used by CI)
```

### End-to-end test

The Playwright spec uses the locally installed Google Chrome (`channel: 'chrome'`), so no browser download is
needed. It needs the API running against a seeded database. It starts the Angular dev server on port 4202
itself, or reuses one that is already running.

```bash
cd backend && dotnet run --project src/ShopSphere.Api      # terminal 1: API on :5102 (migrates + seeds in Development)
cd frontend && npm run e2e                                 # terminal 2
npx playwright show-report                                 # HTML report after a run
```

`E2E_BASE_URL` and `E2E_API_URL` override the default URLs. The test registers a fresh customer on each run, so
it can be repeated against the same database. Playwright is not part of CI yet; see next steps.

## Observability

- **Logs.** Serilog writes human-readable console output in Development and compact JSON
  (`RenderedCompactJsonFormatter`) elsewhere. Each request produces one summary line (method, path, status,
  elapsed time, user id, client IP). Levels are configured under `Serilog:MinimumLevel`.
- **Correlation.**
  - `CorrelationIdMiddleware` accepts a sanitized `X-Correlation-ID` or falls back to the trace id.
  - The id is echoed in the response, pushed into every log event, set as a span tag, and included in every
    `ProblemDetails` body next to `traceId`.
  - Outbox messages carry the W3C `traceparent`, so asynchronous processing joins the original trace.
- **Traces and metrics.**
  - OpenTelemetry covers ASP.NET Core, HttpClient and EF Core traces, plus runtime metrics and the `ShopSphere`
    meter/activity source.
  - OTLP export is enabled only when `OpenTelemetry:OtlpEndpoint` or `OTEL_EXPORTER_OTLP_ENDPOINT` is set;
    otherwise nothing is exported.
- **Business metrics** (meter `ShopSphere`):

  | Instrument | Type | Tags |
  | --- | --- | --- |
  | `shopsphere.orders.placed` | counter | |
  | `shopsphere.orders.value` | histogram (USD) | |
  | `shopsphere.checkout.duration` | histogram (s) | `outcome` = placed / rejected / conflict / replayed |
  | `shopsphere.outbox.dispatched` | counter | `event_type`, `outcome` = processed / failed / dead-lettered |
  | `shopsphere.orders.expired` | counter | |

- **Health.**
  - `/health/live` runs no checks: is the process up?
  - `/health/ready` checks the database through the EF Core `DbContext` and returns a JSON summary.
  - Both are excluded from rate limiting. Docker uses liveness for the API image `HEALTHCHECK` and
    readiness for compose `depends_on`.

## Security

- **Authentication.**
  - Access tokens are JWTs valid for 15 minutes.
  - Refresh tokens are random 256-bit values, valid for 7 days and stored as SHA-256 hashes.
  - Each refresh rotates the token; reusing an old one revokes the whole token family.
  - `POST /auth/logout` revokes the session server-side.
  - Settings are bound through the Options pattern with `ValidateDataAnnotations` + `ValidateOnStart`. The API
    refuses to start without a signing key of at least 32 bytes.
- **Authorization.** Role-based (`Admin`, `Customer`). Registration only creates customers. Other users'
  orders return 404.
- **Passwords.** Hashed with ASP.NET Core Identity's PBKDF2 hasher. Login gives the same error for an unknown
  email and a wrong password.
- **Abuse protection.** A fixed-window rate limiter on auth endpoints, configured under `RateLimiting`.
- **Headers.**
  - `SecurityHeadersMiddleware` sets `X-Content-Type-Options`, `X-Frame-Options: DENY`,
    `Referrer-Policy: no-referrer`, `Permissions-Policy` and `Cross-Origin-Opener-Policy`.
  - It also sets a locked-down CSP for API responses; Swagger UI is exempt.
  - HSTS outside Development; no `Server` header.
- **CORS.** Limited to the configured SPA origin.
- **Error details.** 500 responses do not include exception details outside Development.
- **Secrets.** None in the repository.
  - `appsettings.json` has an empty signing key.
  - `appsettings.Development.json` holds a clearly labelled development-only key so the project runs after
    cloning.
  - The compose and CI passwords are throwaway values for local and CI containers.
  - Real environments use user-secrets or environment variables (`Jwt__SigningKey`,
    `ConnectionStrings__DefaultConnection`).
- **Supply chain.** Dependabot covers NuGet, npm, GitHub Actions and Docker base images. CodeQL runs the
  `security-extended` queries for C# and TypeScript. NuGet audit warnings fail the build, because warnings are
  treated as errors.
- **Containers.** The API runs as the .NET images' non-root `app` user and the web image runs as nginx's
  unprivileged user.

## API

All routes are versioned under `/api/v1`, and unknown versions return 404. Errors use `application/problem+json`
and include `traceId` and `correlationId`. Swagger UI is at http://localhost:5102/swagger in Development.

| Method | Route | Auth | Notes |
| --- | --- | --- | --- |
| POST | `/auth/register`, `/auth/login` | Anonymous, rate-limited | Returns access token, refresh token and expiry times |
| POST | `/auth/refresh` | Anonymous, rate-limited | `{ refreshToken }` → new pair (rotation). Reusing an old token revokes the session |
| POST | `/auth/logout` | Anonymous, rate-limited | `{ refreshToken }` → 204, revokes the token family |
| GET | `/auth/me` | User | Current user |
| GET | `/categories`, `/categories/{id}` | Anonymous | Cached (HybridCache) |
| POST / PUT / DELETE | `/categories[/{id}]` | Admin | Delete returns 409 while the category has products |
| GET | `/products` | Anonymous | `search`, `categoryId`, `minPrice`, `maxPrice`, `sortBy=Newest\|Name\|Price`, `descending`, `page`, `pageSize` (not cached) |
| GET | `/products/{id}` | Anonymous | Cached; returns an `ETag` |
| POST | `/products` | Admin | Create |
| PUT | `/products/{id}` | Admin | Requires `If-Match: <ETag>`: 428 if missing, 412 if stale |
| DELETE | `/products/{id}` | Admin | Soft delete |
| GET / DELETE | `/cart` | User | Get or clear the cart |
| POST / PUT / DELETE | `/cart/items[/{productId}]` | User | Add (merged, stock-checked), set quantity, remove |
| POST | `/orders/checkout` | User | Requires `Idempotency-Key`. 201, replay with `Idempotent-Replayed: true`, 400 (empty cart / stock), 409 (concurrent stock change), 422 (key reused with a different payload) |
| GET | `/orders`, `/orders/{id}` | User | Own orders (admins can open any order) |
| GET | `/notifications` | User | Latest in-app notifications (written by outbox handlers) |
| GET | `/admin/orders` | Admin | Filter by `status`, `search`, paging |
| PATCH | `/admin/orders/{id}/status` | Admin | Validated transitions; cancelling restores stock |
| GET | `/admin/reports/sales` | Admin | `from`, `to`, `top`: KPIs, daily sales and top products (stored procedures), recent orders (view) |
| GET | `/health/live`, `/health/ready` | Anonymous | Not versioned |

## Running locally

**Prerequisites:**

- .NET SDK 9;
- SQL Server LocalDB, or any SQL Server 2019+;
- Node.js 18.19+ or 20+;
- Google Chrome (for headless tests and Playwright).

```bash
# API: http://localhost:5102/swagger (migrates and seeds demo data on startup in Development)
cd backend
dotnet run --project src/ShopSphere.Api

# Frontend: http://localhost:4202
cd frontend
npm ci
npm start
```

The default connection string targets `(localdb)\MSSQLLocalDB`. Override it with
`ConnectionStrings__DefaultConnection`. The Angular API URL is set in `src/environments/environment*.ts`
(`http://localhost:5102/api/v1`).

**Demo accounts:**

| Role | Email | Password |
| --- | --- | --- |
| Admin | `admin@shopsphere.dev` | `Admin123!` |
| Customer | `customer@shopsphere.dev` | `Customer123!` |

The seed data has 5 categories, 30 products and 18 historical orders, so the dashboard has data. All seed
data is fictional.

**Docker.** `docker compose up --build` starts SQL Server 2022, Redis (HybridCache L2), the API on :5102 and the
SPA on :4202. Startup is gated on health checks. SQL Server needs about 2 GB of memory for its container. Both
images are built in CI and were built locally. The full compose stack has not been run end to end as part of
this repository's verification.

**Configuration.** Key sections in `appsettings.json`:

- `Jwt`: lifetimes;
- `Outbox`: poll interval, batch size, max attempts, lease;
- `OrderExpiry`: pending timeout of 24 h, sweep interval;
- `RateLimiting`, `Cors`, `Serilog`;
- `OpenTelemetry:OtlpEndpoint` (optional);
- `ConnectionStrings:Redis` (optional).

## Data model

```mermaid
erDiagram
    USERS ||--o| CARTS : owns
    USERS ||--o{ ORDERS : places
    USERS ||--o{ REFRESH_TOKENS : "signs in with"
    USERS ||--o{ NOTIFICATIONS : receives
    USERS ||--o{ IDEMPOTENCY_RECORDS : "checks out with"
    CATEGORIES ||--o{ PRODUCTS : contains
    CARTS ||--o{ CART_ITEMS : has
    PRODUCTS ||--o{ CART_ITEMS : "added as"
    ORDERS ||--|{ ORDER_ITEMS : has
    PRODUCTS ||--o{ ORDER_ITEMS : "sold as"
    OUTBOX_MESSAGES ||--o{ NOTIFICATIONS : "produces"

    PRODUCTS {
        int Id PK
        decimal Price "> 0"
        int Stock ">= 0"
        bit IsActive
        rowversion RowVersion "concurrency token / ETag"
    }
    ORDERS {
        int Id PK
        nvarchar OrderNumber UK
        nvarchar Status
        decimal TotalAmount
    }
    ORDER_ITEMS {
        nvarchar ProductName "snapshot"
        decimal UnitPrice "snapshot"
        decimal LineTotal "persisted computed"
    }
    REFRESH_TOKENS {
        char64 TokenHash UK "SHA-256"
        uniqueidentifier FamilyId
        datetime2 RevokedAt
        nvarchar RevokedReason
    }
    OUTBOX_MESSAGES {
        uniqueidentifier Id PK
        nvarchar Type
        nvarchar Payload
        int AttemptCount
        datetime2 NextAttemptAt
        datetime2 ProcessedAt
        nvarchar LastError
    }
    IDEMPOTENCY_RECORDS {
        int UserId "UK with Key"
        nvarchar Key
        char64 RequestHash
        nvarchar ResponseBody
    }
```

Reporting objects: `vw_OrderSummary`, `usp_GetDailySales` and `usp_GetTopProducts`. See
[`database/README.md`](database/README.md). [`database/schema.sql`](database/schema.sql) is generated from the
EF Core migrations.

## Project structure

```
ShopSphere/
├── .github/                       # CI, CodeQL, Dependabot
├── backend/
│   ├── Directory.Build.props      # shared build settings, analyzers, warnings as errors
│   ├── Directory.Packages.props   # central package versions
│   ├── Dockerfile                 # build context: repository root
│   ├── src/
│   │   ├── ShopSphere.Core/       # entities, DTOs, events, interfaces, domain rules, exceptions
│   │   ├── ShopSphere.Data/       # DbContext, configurations, repositories, UnitOfWork, migrations, seed
│   │   ├── ShopSphere.Services/   # auth, catalog (+cache), cart, orders (+expiry), outbox, notifications, telemetry
│   │   └── ShopSphere.Api/        # controllers, middleware, observability, composition root
│   └── tests/
│       ├── ShopSphere.Tests/              # unit tests
│       └── ShopSphere.IntegrationTests/   # API + SQL Server tests
├── frontend/
│   ├── src/app/{core,shared,features}
│   ├── src/testing/               # spec fixtures
│   ├── e2e/                       # Playwright
│   ├── Dockerfile, nginx.conf
├── database/                      # generated schema.sql, reports.sql
├── docs/adr/                      # architecture decision records
└── docker-compose.yml
```

## What I'd do next for production

Each of these is a known gap, not a hidden one:

1. **Real payments.** Integrate a payment provider with webhooks. `Paid` would be set from the provider
   event, which also arrives through an idempotent handler, instead of by an admin.
2. **Refresh token in an HttpOnly cookie.** Same-site deployment and CSRF protection would take the refresh
   token out of `localStorage`.
3. **Data retention jobs.** Purge processed outbox messages, expired or revoked refresh tokens and old
   idempotency records. All three tables currently grow without bound.
4. **Transient-fault handling.** Add an EF Core execution strategy that wraps the explicit transactions, plus
   Polly for outgoing HTTP calls once there are any.
5. **Stock reservations.** Under real contention, reserve stock at checkout start, or use an atomic conditional
   `UPDATE`, instead of failing late with `409`.
6. **A broker behind the outbox.** Forward events to Service Bus or RabbitMQ once a second consumer exists,
   and add a dead-letter dashboard and replay tooling for parked messages.
7. **CI hardening.**
   - Run the Playwright test in CI against the compose stack.
   - Publish signed images with an SBOM to a registry.
   - Add a deployment stage with migrations as a separate, reviewed step instead of migrate-on-start.
8. **Dashboards and alerts.** Build them on the existing metrics: checkout conflict rate, outbox
   dead-letters, readiness failures, p95 checkout latency.
9. **Secrets management.** Use a vault (Azure Key Vault or similar) with key rotation for the JWT signing key
   (`kid`-based, supporting two active keys).

## License

[MIT](LICENSE) © Hussein Afaneh
