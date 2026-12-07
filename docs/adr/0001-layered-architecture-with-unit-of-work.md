# 0001. Layered architecture with Repository + Unit of Work

- Status: Accepted
- Date: 2026-12-07

## Context

ShopSphere is a small team-sized codebase: one API, one SQL Server database, one SPA. The interesting logic
(checkout, stock, status transitions) needs several aggregates to change in one transaction, and it needs to be
unit-testable without a database.

## Decision

Keep four projects with dependencies pointing inward: `Core` (entities, DTOs, interfaces, domain rules),
`Services` (use cases), `Data` (EF Core implementation) and `Api` (HTTP, composition root).

Services talk to `IUnitOfWork`, which exposes one repository per aggregate and owns `SaveChangesAsync` and
`BeginTransactionAsync`. The Unit of Work also translates provider exceptions (`DbUpdateConcurrencyException`,
SQL errors 2601/2627) into domain exceptions, so `Services` never references EF Core or SqlClient.

## Consequences

- Checkout, cancellation and the outbox write can be composed in one transaction without leaking `DbContext`.
- Services are unit-tested with EF InMemory or a mocked `IUnitOfWork`. The parts that depend on SQL Server
  behaviour (rowversion, locking hints, stored procedures) are covered by integration tests instead (ADR 0007).
- The repositories are a thin layer over `DbContext`, which is itself a unit of work. That costs some boilerplate.
  The payoff is the exception translation and a narrow, mockable surface. A larger system might move to vertical
  slices with `DbContext` used directly in handlers.
- Raw SQL is kept inside `Data`: the outbox claim query, the reporting stored procedures and the bulk revocation
  of refresh tokens via `ExecuteUpdateAsync`.
