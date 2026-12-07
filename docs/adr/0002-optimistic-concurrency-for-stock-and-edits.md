# 0002. Optimistic concurrency (rowversion) for stock and admin edits, exposed as ETag/If-Match

- Status: Accepted
- Date: 2026-12-07

## Context

Two customers can try to buy the last unit of a product at the same time, and two admins can edit the same
product. Pessimistic locks (`SELECT ... WITH (UPDLOCK)`) would serialize checkouts per product and hold locks
while the request does other work. Conflicts are rare in practice.

## Decision

- `Products.RowVersion` is a SQL Server `rowversion` configured as an EF Core concurrency token.
- Checkout reads stock, validates every line, decrements, and saves inside one transaction. If another
  transaction changed the product in between, the `UPDATE ... WHERE RowVersion = @original` affects 0 rows. EF
  raises `DbUpdateConcurrencyException`, the Unit of Work maps it to `ConcurrencyException`, the transaction rolls
  back and the API answers **409 Conflict**.
- For admin edits the rowversion is exposed over HTTP as a strong ETag on `GET /api/v1/products/{id}`.
  `PUT` requires `If-Match`: **428** if it is missing, **412** if it is stale. The body no longer carries
  `rowVersion`, so the HTTP semantics are the standard ones and proxies and clients understand them.

## Consequences

- No lock is held between read and write, and the loser of a race gets a definitive, retryable answer.
- The concurrent "last unit" scenario is covered by an integration test that makes both checkouts read before
  either writes (an EF `SaveChanges` barrier interceptor), so the race is exercised deterministically instead of
  by timing.
- The client must handle 409 by reloading the cart, which the Angular checkout does. Under heavy contention on
  one hot product, optimistic concurrency would produce many 409s. A reservation model or an atomic
  `UPDATE ... SET Stock = Stock - @q WHERE Stock >= @q` would then be the next step.
- Admin reads bypass the product cache (ADR 0006), so the ETag an editor receives is never stale because of
  caching.
