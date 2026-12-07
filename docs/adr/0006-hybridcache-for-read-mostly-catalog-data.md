# 0006. HybridCache for categories and product details only

- Status: Accepted
- Date: 2026-12-07

## Context

The catalog is read far more often than it is written. Categories (with product counts) and product detail
pages are fetched on almost every page view. Paged search takes arbitrary combinations of search text,
category, price range, sort order and page.

## Decision

- Use `Microsoft.Extensions.Caching.Hybrid` (`HybridCache`): an in-process L1 plus an optional distributed L2.
  The L2 is Redis when `ConnectionStrings:Redis` is configured; docker-compose does this, local development and
  tests do not. HybridCache also protects against stampedes, because concurrent misses for one key run the
  factory once.
- Cache only:
  - the category list (tag `categories`),
  - single product details (`catalog:product:{id}`).
- Entries live 5 minutes in L2 and **30 seconds in L1**, which bounds staleness across instances.
- Writes invalidate explicitly:
  - product create, update and delete evict the product key and the `categories` tag (counts change);
  - checkout and cancellation evict the products whose stock changed.
- Admin reads (`includeInactive`) bypass the cache, so editors always see the current rowversion/ETag
  (ADR 0002).
- **Paged search is not cached.** The key space is effectively unbounded, so the hit rate would be low and
  the memory use high. Every product write would have to invalidate an unknown set of pages, and stock shown in
  results would drift. The query is served by indexes and is cheap.

## Consequences

- The busiest read paths skip the database. Correctness-sensitive data (stock during checkout, admin edits)
  is always read from SQL Server.
- Invalidation is best-effort and runs after commit. A failed eviction is bounded by the TTLs, not by a
  transaction.
- With several instances, another instance's L1 can serve a stale entry for up to 30 seconds after a write.
  That is acceptable for catalog browsing, and checkout re-validates stock against the database anyway.
