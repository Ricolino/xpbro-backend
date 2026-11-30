# XPBRO API Contract

## Base Path

All controller routes are rooted at `/api`. The actual host and scheme are supplied by the deployment configuration; this repository does not define a production base URL.

## Authentication

Use the JWT returned in the `accessToken` response property as a Bearer token. Refresh tokens are not returned in JSON; they are stored in the `refreshToken` HttpOnly, Secure, SameSite=None cookie with a 30-day expiry.

JWT validation requires the configured issuer, audience, signature key, and lifetime. JWTs contain the user ID, email, and role claims.

# Auth Controller

Route: `/api/auth`

| Method | Route | Authentication | Behavior |
|---|---|---|---|
| POST | `/register` | Anonymous | Creates an active, email-unconfirmed password user and assigns `User`. Returns 200 or 400 when the email already exists. |
| POST | `/login` | Anonymous | Validates active, email-confirmed password credentials, creates a refresh token/session, sets the cookie, and returns `{ "accessToken": "..." }`. Returns 401 for invalid, inactive, unconfirmed, or passwordless users. |
| POST | `/refresh` | Cookie | Validates and rotates the refresh token and returns `{ "accessToken": "..." }`. Returns 401 when the cookie/token is missing, revoked, expired, or unknown. |
| POST | `/logout` | `[Authorize]` | Revokes the cookie token and its session, then removes the cookie. Returns 200. |
| POST | `/logout-all` | `[Authorize]` | Revokes all current-user refresh tokens and sessions, then removes the cookie. Returns 200. |
| GET | `/google/login` | Anonymous | Starts Google OAuth. |
| GET | `/google/callback` | External cookie | Creates a missing Google user, issues JWT/refresh/session credentials, and redirects to `{Frontend:Url}/auth/callback?token=...`. |

Email verification, forgot-password, and reset-password routes are not implemented.

# Account Controller

Route: `/api/account`; all routes require `[Authorize]`.

| Method | Route | Behavior |
|---|---|---|
| GET | `/me` | Returns the current user's ID, email, names, email-confirmed/active flags, and roles. |
| PUT | `/profile` | Updates the current user's first and last names. |
| PUT | `/change-password` | Verifies the current password and saves a new BCrypt hash. Returns 400 for Google-only accounts or an invalid current password. |
| GET | `/sessions` | Returns current-user sessions ordered by last-seen time, including IP, user agent, timestamps, and active status. |
| DELETE | `/sessions/{id}` | Revokes an owned session; returns 404 when missing and 403 when owned by another user. |

# Users Controller

Route: `/api/users`; all routes require `[Authorize(Roles = "Admin")]`.

| Method | Route | Behavior |
|---|---|---|
| GET | `/` | Lists users with roles. |
| GET | `/{id}` | Returns one user with roles. |
| PUT | `/{id}` | Updates email and first/last names; changing email marks it unconfirmed. |
| PUT | `/{id}/enable` | Enables a user. |
| PUT | `/{id}/disable` | Disables a non-admin user. |
| GET | `/{id}/roles` | Returns the user's role names. |
| POST | `/{id}/roles` | Assigns the role in the request body. |
| DELETE | `/{id}/roles/{role}` | Removes the named role. |
| PUT | `/{id}/reset-password` | Hashes and saves the supplied new password. |
| DELETE | `/{id}` | Deletes a user unless it is the current user or the last admin. |

# BGG Controller

Route: `/api/bgg`; all routes require `[Authorize]`.

| Method | Route | Behavior |
|---|---|---|
| GET | `/connection-test` | Reads the user's stored `bgg` username and calls BoardGameGeek's XML collection endpoint. Returns reachability, user existence, collection accessibility, collection count, imported item count, and success status. |
| PUT | `/username` | Saves the trimmed BGG username for the current user. An empty username returns 400. |
| GET | `/profile` | Returns the stored BGG username. |

The connection test does not import games into the database.

# Steam Controller

Route: `/api/steam`.

| Method | Route | Behavior |
|---|---|---|
| GET | `/profile` | `[Authorize]`; returns the verified Steam link state, Steam profile details when available, the current Steam library count, the total number of imported Steam games in XPBRO, and the nullable latest library update timestamp. |
| POST | `/connect` | `[Authorize]`; verifies the current active XPBRO user and returns `{ "authorizationUrl": "..." }`. Sets a short-lived HttpOnly nonce cookie. Returns 503 when `Steam:OpenIdReturnUrl` is missing or invalid. |
| GET | `/callback` | Anonymous provider callback; validates the protected state, nonce cookie, signed Steam OpenID assertion, and Steam response with Steam's `check_authentication` endpoint. Saves the verified SteamID64 and profile name to the current user's platform link, then redirects to `{Frontend:Url}/profile?steam=connected`. Declines, already-linked Steam accounts, and verification failures redirect with `steam=cancelled`, `steam=already-linked`, and `steam=error`. |
| GET | `/connection-test` | `[Authorize]`; calls Steam profile and owned-games APIs and returns API reachability, profile/user status, Steam library count, and the total imported Steam library count in XPBRO. Profile display fields may also be returned. |
| POST | `/sync` | `[Authorize]`; fetches the public Steam library, upserts catalog games into `xpbro.games`, associates the games with the current user in `xpbro.user_games`, and returns the Steam library count, total imported count, and sync timestamp. |

Steam profile responses include `steamId`, `configured`, `connected`, `gamesCount`, `importedGamesCount`, and nullable `lastSyncAt`. They may also include `personaName`, `avatarUrl`, `profileUrl`, and `visibility`.

`connected` means Steam ownership was verified and linked to this XPBRO user; it does not depend on Steam Web API availability. The SteamID64 is stored in `xpbro.user_platforms.external_user_id`; profile name is stored in `external_username`. `gamesCount` is the current count reported by Steam, while `importedGamesCount` is the total number of that user's Steam games currently present in XPBRO. It is not limited to games newly inserted by the latest synchronization.

Steam linking does not change XPBRO password or Google authentication and does not request or persist Steam access tokens. The callback URL is configured with `Steam:OpenIdReturnUrl`; use the exact backend URL ending in `/api/steam/callback` (HTTPS in production; HTTP localhost is permitted for development). The Steam Web API key remains server-side.

The `xpbro.user_platforms(platform_id, external_user_id)` pair is unique for non-empty external IDs, preventing one platform account from being linked to multiple XPBRO users.

# Xbox Controller

Route: `/api/xbox`.

| Method | Route | Authentication | Behavior |
|---|---|---|---|
| GET | `/profile` | XPBRO bearer token | Returns `{ "gamertag": string, "configured": boolean, "connected": boolean }` for the current user. |
| POST | `/connect` | XPBRO bearer token | Returns `{ "authorizationUrl": string }` and sets a short-lived HttpOnly nonce cookie. Returns 503 if Xbox OAuth configuration is missing. |
| GET | `/callback` | Protected OAuth state and nonce cookie | Completes Microsoft/Xbox authorization, verifies the signed-in Xbox profile, saves its Gamertag and XUID, then redirects to `{Frontend:Url}/profile?xbox=connected`. Authorization denial redirects with `xbox=cancelled`; an account linked to another XPBRO user redirects with `xbox=already-linked`; verification failures redirect with `xbox=error`. |

The OAuth flow uses `Xbox:ClientId`, `Xbox:ClientSecret`, and `Xbox:RedirectUri`, the `XboxLive.signin` delegated scope, PKCE, and a 10-minute protected state. The user must explicitly authorize their Xbox account; XPBRO password/Google authentication remains unchanged. Microsoft and Xbox access tokens are discarded after the profile lookup. The Xbox XUID is stored in `xpbro.user_platforms.external_user_id`, and the verified Gamertag is stored in `external_username`. Xbox game-library lookup and synchronization are not implemented.

# Games Controller

Route: `/api/games`; all routes require `[Authorize]`.

| Method | Route | Behavior |
|---|---|---|
| GET | `/collection` | Returns the authenticated user's owned games grouped by stable platform slug, including each platform's `platformType` (`board` or `digital`), together with aggregate total, board, and digital collection rankings. |

The collection response has the following shape:

```json
{
  "platforms": [
	{
	  "platformId": "steam",
	  "platformName": "Steam",
	  "platformType": "digital",
	  "games": [
		{
		  "id": "123456",
		  "name": "Example Game"
		}
	  ]
	}
  ],
  "rankings": {
	"total": { "rank": 18, "participantCount": 284 },
	"board": { "rank": 4, "participantCount": 61 },
	"digital": { "rank": 22, "participantCount": 239 }
  }
}
```

The endpoint derives the user from the bearer-token identity and does not accept a user ID. Empty collections return an empty `platforms` array. Ranking participant counts include only users with at least one entry in the relevant category; `rank` is `null` for a category in which the current user has no entries. Ranking values are aggregates and do not expose other users' identities or collections.

## News Controller

Route: `/api/news`.

| Method | Route | Authentication | Behavior |
|---|---|---|---|
| GET | `/` | Anonymous | Returns published news using cursor pagination ordered by publication time and ID descending. |
| GET | `/{slug}` | Anonymous | Returns one published news post by unique slug. |
| GET | `/unread-count` | `[Authorize]` | Returns `{ "count": number }`. A null `LastReadNewsId` deliberately returns zero. |
| POST | `/mark-all-read` | `[Authorize]` | Sets the current user's `LastReadNewsId` to the latest published news ID. |

The list response is `{ "items": [...], "nextCursor": "..." }`. The cursor is opaque to clients and avoids SQL `OFFSET` pagination.

## Admin News Controller

Route: `/api/admin/news`; all routes require `[Authorize(Roles = "Admin")]`.

| Method | Route | Behavior |
|---|---|---|
| POST | `/` | Creates an unpublished news post. |
| PUT | `/{id}` | Updates a news post. |
| DELETE | `/{id}` | Deletes a news post. |
| POST | `/{id}/publish` | Publishes a news post with the current UTC timestamp. |

## Common Status Codes

Controller code uses 200 OK, 201 Created, 204 No Content, 400 Bad Request, 401 Unauthorized, 403 Forbidden, and 404 Not Found as applicable. No controller currently documents or guarantees 409 Conflict or a custom 500 response.

## Database-Only Features

The database setup script contains tables for email verification, password reset, audit logging, game statistics, and platform synchronization logs. No API contract for those features exists in the current controllers.
