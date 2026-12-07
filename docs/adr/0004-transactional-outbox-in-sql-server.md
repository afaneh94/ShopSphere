# 0004. Transactional outbox in SQL Server instead of a message broker

- Status: Accepted
- Date: 2026-12-07

## Context

Placing an order and changing its status must trigger side effects: a confirmation email and an in-app
notification today, and possibly fulfilment or analytics later. Doing them inline in the request couples
checkout latency and availability to those systems. Publishing to a broker after `COMMIT` loses events when
the process dies between the two steps. A distributed transaction is not an option.

## Decision

- `OrderService` writes an `OutboxMessages` row (`order.placed.v1`, `order.status-changed.v1`) **in the same
  transaction** as the order change. The event is stored if and only if the business change commits.
- `OutboxProcessor` (a `BackgroundService` with a `PeriodicTimer`) claims due messages with one statement:
  `UPDATE TOP (n) ... WITH (UPDLOCK, READPAST, ROWLOCK)` in a CTE with `OUTPUT inserted.Id`. The claim
  increments `AttemptCount` and moves `NextAttemptAt` forward by a lease. Several API instances can poll
  concurrently without taking the same message, and a crashed worker's messages become due again when the
  lease expires.
- Each message is handled in its own DI scope. The handlers' database writes and `ProcessedAt` are saved
  together. On failure, `LastError` is recorded, and the retry is scheduled with exponential backoff (2 s, 4 s,
  8 s, ... capped at 5 min) from a fresh scope. After `Outbox:MaxAttempts` the message is parked. Parking is
  logged as an error and counted in the `shopsphere.outbox.dispatched{outcome="dead-lettered"}` metric.
- Delivery is **at-least-once**, so handlers are idempotent. In-app notifications have a unique index on
  `(SourceMessageId, UserId)`.
- The W3C `traceparent` of the originating request is stored with the message, so the processing span links
  back to the checkout trace.

## Consequences

- No new infrastructure. SQL Server is already the system of record, and the outbox is testable in the
  integration suite (claiming, retries, parking, handler idempotency).
- Latency of side effects is bounded by the polling interval (5 s by default). Polling costs one indexed query
  per interval; a filtered index covers pending rows.
- Email sending is simulated (`LoggingEmailSender`). Integrating a real provider means implementing
  `IEmailSender`, not changing the pipeline.
- When other services need these events, the dispatcher can forward to a broker (Service Bus, RabbitMQ) and keep
  the outbox as the reliable hand-off. The table would then also need a retention policy for processed rows.
