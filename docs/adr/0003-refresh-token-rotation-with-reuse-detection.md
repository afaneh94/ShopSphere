# 0003. Short-lived JWTs with rotating, hashed refresh tokens and reuse detection

- Status: Accepted
- Date: 2026-12-07

## Context

The original design issued a single long-lived JWT. A stolen token stayed valid until it expired, and the
API had no way to log a user out. The SPA stores tokens in `localStorage`, so the blast radius of a leaked token
matters.

## Decision

- Access tokens are JWTs valid for **15 minutes** (`Jwt:AccessTokenMinutes`) and are never stored server-side.
- Refresh tokens are 32 random bytes (base64url) valid for **7 days** (`Jwt:RefreshTokenDays`). Only their
  SHA-256 hash is stored (`RefreshTokens.TokenHash`, unique index), so a database leak does not yield usable tokens.
- Every refresh **rotates** the token. The old row is revoked with reason `rotated` and linked to its
  replacement. All tokens from one login share a `FamilyId`.
- **Reuse detection.** If an already-revoked token is presented, the whole family is revoked
  (`reuse-detected`) and the caller gets 401. Either the attacker or the legitimate user then has to sign in
  again, and the theft becomes visible.
- Revocation is a conditional `UPDATE ... WHERE RevokedAt IS NULL` via `ExecuteUpdateAsync`. Of two concurrent
  refreshes with the same token, exactly one wins.
- `POST /api/v1/auth/logout` revokes the family. It is anonymous and idempotent, so an expired access token
  does not prevent logging out.
- The Angular `authInterceptor` refreshes on 401 and replays the request. `AuthService.refresh()` is
  single-flight (`shareReplay`), so N parallel 401s cause one refresh. Without that, the second refresh would
  look like token reuse and end the session.

## Consequences

- Revoking a session takes effect within at most 15 minutes, the access-token lifetime. Immediate
  revocation would need a deny-list check on every request. That was not worth the cost here.
- Refresh tokens still live in `localStorage` and are therefore readable by XSS. An HttpOnly, SameSite cookie
  for the refresh token is the stronger option. It was not done because it needs CSRF handling and same-site
  deployment of SPA and API. It is listed in the README under production next steps.
- Expired and revoked rows accumulate. A retention job is a known follow-up.
