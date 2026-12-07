# ShopSphere database

SQL Server schema and reporting SQL for ShopSphere. The source of truth is the EF Core
migrations in `backend/src/ShopSphere.Data/Migrations`; the files here are generated from
them or mirror them so they can be read and reviewed without opening C#.

| File | What it is |
| --- | --- |
| `schema.sql` | Full schema generated with `dotnet ef migrations script --idempotent`. Safe to run more than once. |
| `reports.sql` | The reporting view and stored procedures, written to be read on their own, plus example analytical queries and the reasons for each index. |

## Objects

| Object | Type | Used by |
| --- | --- | --- |
| `dbo.vw_OrderSummary` | View | Admin dashboard "Recent orders" (keyless EF Core entity mapped with `ToView`) |
| `dbo.usp_GetDailySales` | Stored procedure | Revenue-per-day chart (`Database.SqlQuery<T>`) |
| `dbo.usp_GetTopProducts` | Stored procedure | Top products chart (`DbSet<T>.FromSqlRaw`) |

Other database-level features: a `rowversion` concurrency token on `Products`, a persisted
computed column `OrderItems.LineTotal`, check constraints on price, stock and quantity, and
unique indexes for business keys (email, slugs, order number, one cart per user).

Operational tables added by later migrations: `RefreshTokens` (hashed, rotated refresh tokens),
`OutboxMessages` (transactional outbox, with a filtered index on pending rows), `Notifications` (unique on
source message + user, so outbox handlers are idempotent) and `IdempotencyRecords` (unique per user + key).
See `docs/adr` for the reasoning.

## Running the scripts

```bash
# Create or upgrade the schema (the API does this automatically in Development)
sqlcmd -S "(localdb)\MSSQLLocalDB" -d ShopSphereDb -I -i database/schema.sql

# Re-create the reporting objects and run the sample queries
sqlcmd -S "(localdb)\MSSQLLocalDB" -d ShopSphereDb -I -i database/reports.sql
```

> `-I` turns on `QUOTED_IDENTIFIER`. sqlcmd turns it off by default, but SQL Server requires
> it for tables that have persisted computed columns.

## Regenerating `schema.sql`

```bash
cd backend
dotnet tool restore
dotnet ef migrations script --idempotent -p src/ShopSphere.Data -o ../database/schema.sql
```
