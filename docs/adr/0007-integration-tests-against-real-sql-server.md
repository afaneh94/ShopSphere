# 0007. Integration tests against a real SQL Server, reset with Respawn

- Status: Accepted
- Date: 2026-12-07

## Context

The behaviours that matter most depend on SQL Server specifics that EF InMemory does not emulate:
`rowversion` conflicts, unique-index violations, `UPDLOCK/READPAST` in the outbox claim, transactions, and the
reporting view and stored procedures. Testcontainers would give each run a disposable server, but it needs a
container runtime with enough memory for SQL Server (about 2 GB), which was not available on the development
machine.

## Decision

- `ShopSphere.IntegrationTests` hosts the real API in memory with `WebApplicationFactory<Program>` and talks to
  it over HTTP, including authentication.
- The SQL Server is taken from `TEST_SQL_CONNECTION`, defaulting to `(localdb)\MSSQLLocalDB`. Each test run creates
  a **uniquely named database** (`ShopSphere_IT_<guid>`), applies the real migrations (including the view and
  stored procedures) and **drops the database** at the end.
- **Respawn** empties all tables before each test, and a small, explicit data set is seeded. Tests are
  independent, and parallelization is off within the collection.
- In CI the same tests run against an `mcr.microsoft.com/mssql/server:2022-latest` service container, with only
  `TEST_SQL_CONNECTION` changed.
- Background loops (outbox polling, order expiry) are disabled in tests. Tests drive them explicitly
  (`DispatchPendingAsync`, `RunOnceAsync`), so timing never makes a test flaky.

## Consequences

- The integration suite covers what the unit tests cannot:
  - auth and role checks through the real pipeline;
  - the concurrent last-unit checkout (one 201, one 409);
  - the outbox claim and retry semantics;
  - idempotency races;
  - the sales report stored procedure.
- Developers need LocalDB or another reachable SQL Server. There is no zero-dependency `dotnet test` for this
  project; the unit-test project still runs anywhere.
- Moving to Testcontainers later only changes how the connection string is obtained.
