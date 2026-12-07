# Architecture Decision Records

Short records of decisions that shaped ShopSphere, in the [Michael Nygard format](https://cognitect.com/blog/2011/11/15/documenting-architecture-decisions):
context, decision, consequences. Superseded decisions stay in place with an updated status.

| # | Decision | Status |
| --- | --- | --- |
| [0001](0001-layered-architecture-with-unit-of-work.md) | Layered architecture with Repository + Unit of Work | Accepted |
| [0002](0002-optimistic-concurrency-for-stock-and-edits.md) | Optimistic concurrency (rowversion) for stock and admin edits, exposed as ETag/If-Match | Accepted |
| [0003](0003-refresh-token-rotation-with-reuse-detection.md) | Short-lived JWTs with rotating, hashed refresh tokens and reuse detection | Accepted |
| [0004](0004-transactional-outbox-in-sql-server.md) | Transactional outbox in SQL Server instead of a message broker | Accepted |
| [0005](0005-idempotent-checkout.md) | Idempotent checkout with a client-generated Idempotency-Key | Accepted |
| [0006](0006-hybridcache-for-read-mostly-catalog-data.md) | HybridCache for categories and product details only | Accepted |
| [0007](0007-integration-tests-against-real-sql-server.md) | Integration tests against a real SQL Server, reset with Respawn | Accepted |
