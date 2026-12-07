# 0005. Idempotent checkout with a client-generated Idempotency-Key

- Status: Accepted
- Date: 2026-12-07

## Context

`POST /orders/checkout` is not naturally idempotent. A double click, a client retry after a timeout, or a proxy
retry could place two orders and decrement stock twice. The client cannot tell "the request never arrived"
from "the response was lost".

## Decision

- The endpoint **requires** an `Idempotency-Key` header (1-100 characters), following the IETF
  `Idempotency-Key` draft. A missing key returns 400.
- Inside the checkout transaction, the first write is an `IdempotencyRecords` row with a unique
  `(UserId, Key)` index and a SHA-256 hash of the normalized request body. A concurrent duplicate blocks on
  that insert and fails with a duplicate-key error before any stock is touched. The second request then loads
  the committed record and replays it.
- The serialized `OrderDto` is stored with the record. Retrying with the same key and the same payload returns
  the original order (201, header `Idempotent-Replayed: true`). Reusing the key with a different payload
  returns **422**.
- Keys are scoped per user, so one user's key can never reveal another user's order.
- The Angular checkout creates one key per attempt (`crypto.randomUUID()`). It keeps the key after a network
  error (status 0), when the outcome is unknown, and renews it after any definitive server answer.

## Consequences

- Retries are safe end to end. The checkout tests cover the success, replay, 422 and missing-key paths.
- Failed attempts leave no record, because the insert rolls back with the transaction. The same key can
  therefore be retried after a 409 or 400. The Angular client nonetheless renews its key after a definitive
  answer.
- Known gap: the replay lookup happens before the cart is read. If a same-key duplicate arrives exactly between
  the first request's commit and its own cart read, the cart is already empty. That case falls back to a second
  lookup of the record (see `OrderService.CheckoutAsync`).
- Records are kept indefinitely. Production would expire them after a retention window (for example 24-72 h).
