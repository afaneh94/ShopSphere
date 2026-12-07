# ShopSphere web (Angular 19)

The storefront and admin panel for ShopSphere. See the [root README](../README.md) for the full project overview.

```bash
npm ci
npm start                                         # http://localhost:4202 (expects the API on http://localhost:5102)
npm run lint                                      # angular-eslint with type-aware rules
npm test -- --watch=false --browsers=ChromeHeadless
npm run test:ci                                   # headless, --no-sandbox, with coverage (CI)
npm run e2e                                       # Playwright; needs the API running (see root README)
npm run build                                     # production build into dist/shopsphere
```

- Standalone components, signals (`CartService`, `AuthService`) and the new control flow syntax.
- `authInterceptor` attaches the access token to API calls only. On a 401 it refreshes once and replays the
  request; concurrent 401s wait for the same refresh.
- `errorInterceptor` turns ProblemDetails into snackbars and ends the session when the refresh fails.
- Checkout sends a per-attempt `Idempotency-Key`. The key is kept after a network error and renewed after a
  definitive answer.
- Product edits send `If-Match` with the ETag from the last read, so a stale edit returns 412.
- Functional guards: `authGuard`, `roleGuard('Admin')`, `guestGuard`.
- Lazy-loaded feature routes. The admin area is its own chunk and registers Chart.js.
