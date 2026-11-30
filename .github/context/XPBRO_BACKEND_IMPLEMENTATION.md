# XPBRO Backend Implementation

## Scope

This document records the implementation currently present in the .NET 10 solution. It intentionally excludes frontend features and database-only plans.

## Technology and Project Structure

- ASP.NET Core Web API in `XpBro.Api`.
- PostgreSQL/Supabase accessed through Npgsql and parameterized ADO.NET SQL.
- News uses the same Npgsql repository pattern; no ORM is used.
- JWT bearer authentication and Google OAuth.
- BCrypt.Net-Next password hashing.
- Serilog console request logging.
- Swagger in Development.
- No Entity Framework, Dapper, ASP.NET Identity, or Supabase Auth.

Project references are `Api -> RepoInterfaces and SupabaseRepo`, `SupabaseRepo -> RepoInterfaces`, and `RepoInterfaces -> Models`.

## Models

`XpBro.Models` contains:

- `User`: ID, email, optional password hash, optional Google ID, names, email-confirmed flag, and active flag.
- `RefreshToken`: ID, user ID, token value, expiry, revocation time, and replacement token.
- `UserSession`: ID, user ID, refresh-token ID, IP address, user agent, creation/last-seen timestamps, and revocation time.
- `Platform`: ID, name, slug, platform type (`board` or `digital`), authentication type, active flag, and creation time.
- `Game`: ID, platform ID, external game ID, name, image URL, JSON metadata, Steam playtime in minutes, and timestamps.
- `OwnedGame`: Projection containing a platform slug/name/type, external game ID, and game name for collection responses.
- `CollectionRanking`: Aggregate rank and eligible participant count for one collection category.

## Dependency Injection and Startup

`Program.cs` registers controllers, Swagger, HTTP clients, `IHttpContextAccessor`, data protection, CORS, JWT bearer authentication, a temporary external cookie, Google authentication, authorization, Serilog, application services, repositories, and `AdminSeederService`. Hosting lifecycle logs are restricted to warnings so OAuth callback query parameters are not written; Serilog request logs continue to record the path without its query string. The application applies CORS, authentication, authorization, and controller routing before running the startup admin seed.

The DI configuration registers `IUserRepository` twice with the same `UserRepository` implementation; the effective resolution is still `UserRepository`.

## Services

- `PasswordService` hashes and verifies passwords with BCrypt work factor 12.
- `JwtService` creates 15-minute HMAC-SHA256 JWTs with subject, email, and role claims.
- `RefreshTokenService` generates a 64-byte cryptographically secure random value encoded as Base64.
- `CurrentUserService` reads the current user ID and email from claims and reports authentication state.
- `AdminSeederService` creates an admin from `SeedAdmin` configuration only when no admin exists.
- `XboxOAuthService` creates a protected, PKCE-backed Microsoft authorization URL and exchanges the short-lived Microsoft/Xbox tokens to resolve the connected Xbox profile. Xbox Live request bodies preserve the API's PascalCase field names, and requests include the required contract-version header. Failed Xbox HTTP responses log the endpoint and status, and include only the numeric Xbox `XErr` code when the response provides one; raw response bodies and tokens are not logged.

## Repository Layer

All repositories open Npgsql connections using `ConnectionStrings:Db` and issue SQL against the `xpbro` schema.

### UserRepository

Implements lookup by ID/email, listing, creation, profile/status/email/password updates, email confirmation, deletion, and admin-existence checks using `xpbro.users`, `xpbro.user_roles`, and `xpbro.roles`.

### RoleRepository

Reads and assigns roles, removes roles, checks role membership, returns all roles, loads roles for multiple users in one query, and counts users in a role using `xpbro.roles` and `xpbro.user_roles`.

### TokenRepository

Stores, retrieves, revokes, replaces, bulk-revokes, and deletes expired refresh tokens in `xpbro.refresh_tokens`.

### SessionRepository

Creates, reads, updates, revokes, bulk-revokes, removes old revoked sessions, and revokes sessions by refresh-token ID in `xpbro.user_sessions`.

### PlatformsRepository

Lists platforms, finds a platform or ID by slug, reads a user's active external username and external ID, looks up the user associated with an external ID, and upserts external usernames or linked external accounts in `xpbro.platforms` and `xpbro.user_platforms`.

### GamesRepository

Inserts a game into `xpbro.games` with JSONB metadata. `SyncUserGames` transactionally upserts platform games, associates them with a user in `xpbro.user_games`, updates playtime, and returns newly associated and total counts. `GetUserGamesStats` returns the total imported count and the latest `user_games.updated_at` value for the user/platform pair. `GetOwnedGames` returns the authenticated user's owned-game projection with platform classification. `GetCollectionRankings` calculates aggregate total, board, and digital competition ranks and eligible participant counts using collection-entry counts. The direct `Insert` method still throws `NotImplementedException` after a successful insert.

## Controller Flows

### Authentication

`POST /api/auth/register` rejects an existing email, hashes the password, creates an unconfirmed active user, and assigns `User`.

`POST /api/auth/login` requires an active, email-confirmed password user. It validates BCrypt credentials, loads roles, returns a JWT, stores a 30-day refresh token, creates a session containing IP/user-agent data, and sets the refresh cookie.

`POST /api/auth/refresh` reads the cookie, rejects missing/revoked/expired tokens, creates a replacement token and session, revokes the old token/session, and returns a new JWT.

Logout revokes the current token/session and deletes the cookie. Logout-all revokes every token and session for the current user. Google callback creates a missing active, email-confirmed user with the `User` role, then follows the JWT/refresh/session flow.

### Account and Administration

Authenticated account endpoints return the current profile, update names, change a password, list sessions, and revoke an owned session. Admin endpoints list/read/update/delete users, manage active status, manage roles, and reset passwords. Self-deletion, deletion of the last admin, and disabling an admin are blocked.

### BoardGameGeek Integration

Authenticated BGG endpoints store/read a username for the `bgg` platform and make an XML collection request to BoardGameGeek for a connection test. The controller reports API reachability, user existence, collection accessibility, and item counts; it does not import games.

### Steam Integration

`SteamOpenIdService` creates a protected state and nonce for Steam OpenID, validates the callback and freshness of the provider nonce, and verifies the assertion server-to-server with Steam's `check_authentication` endpoint. `SteamController` stores the verified SteamID64 in `external_user_id` and the profile name in `external_username`; the authenticated XPBRO account is taken from the protected state. The callback does not change XPBRO sign-in methods or persist Steam tokens. A unique platform/external-ID index prevents linking one Steam account to multiple XPBRO users.

Legacy SteamID64 values stored only as an external username are not considered verified and must be linked again through Steam OpenID.

The Steam profile and connection-test endpoints call Steam Web API `GetPlayerSummaries` and `GetOwnedGames` through the configured server-side `Steam:ApiKey`. Profile and connection-test responses expose Steam profile details when available. Library synchronization maps Steam games to `Game` records, stores Steam playtime in minutes, upserts `xpbro.games`, and associates the games with the current user in `xpbro.user_games`. The imported count is always the user's current total, not only the number inserted during the current request. The reported profile `lastSyncAt` is derived from the latest `user_games.updated_at` value.

### Xbox Account Linking

The authenticated `POST /api/xbox/connect` endpoint starts an optional Microsoft authorization-code flow using the configured `Xbox:ClientId`, `Xbox:ClientSecret`, and `Xbox:RedirectUri`. OAuth state is protected with ASP.NET Core Data Protection, uses PKCE, and is bound to an HttpOnly nonce cookie. The callback exchanges the code for a short-lived Microsoft token, performs Xbox user authentication and XSTS authorization, and reads the signed-in user's profile from Xbox Live. It stores that profile's Gamertag in `external_username` and XUID in `external_user_id`. Microsoft/Xbox tokens are not persisted. This linking flow does not alter XPBRO's password or Google authentication.

### Owned Games Collection

`GET /api/games/collection` uses `ICurrentUserService` to identify the authenticated user, loads owned games and aggregate rankings through `IGamesRepository`, and returns platforms ordered by stable slug with games ordered by external ID. Games are de-duplicated within each platform in the response. Ranking ties share a rank and the next rank is based on the number of users with a strictly larger collection.

### News

`NewsRepository` uses parameterized Npgsql SQL against `xpbro.news_posts`. Published listing uses keyset/cursor predicates over publication time and ID, never `OFFSET`; the `is_pinned` database column is retained but is not used for ordering. `NewsService` treats a null `users.last_read_news_id` as zero unread items and updates it to the latest published news ID for mark-all-read. News admin routes require the `Admin` role.

## Not Implemented

Email verification, forgot/reset password flows, audit logging, background token/session cleanup, Xbox library synchronization, game statistics APIs, and platform synchronization-log APIs are not implemented in the current code. Steam game synchronization is implemented through `SteamController` and `GamesRepository`.

