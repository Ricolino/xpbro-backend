# XPBRO Master Context

## Scope

This document describes the current implementation in the `XpBro.Backend.slnx` solution. It does not describe a separate frontend or features that are only present in the database setup script.

For frontend integration work, the sibling `xpbro-frontend` repository maintains
`docs/ai-context/FRONTEND_BACKEND_INTEGRATION.md`. Keep that context aligned
with verified API behavior whenever the backend contract changes.

## Solution Architecture

The solution contains four .NET 10 projects:

- `XpBro.Models` contains plain models for users, authentication sessions and refresh tokens, platforms, and games.
- `XpBro.RepoInterfaces` defines repository contracts and references `XpBro.Models`.
- `XpBro.SupabaseRepo` implements the repository contracts with Npgsql and parameterized ADO.NET SQL against PostgreSQL/Supabase, including News. It references `XpBro.Models` and `XpBro.RepoInterfaces`.
- `XpBro.Api` is the ASP.NET Core Web API. It references the repository projects, configures authentication, authorization, CORS, Swagger, Serilog, HTTP clients, dependency injection, controllers, and startup admin seeding.

The runtime data path is `HTTP client -> ASP.NET Core API -> repository interface -> Npgsql -> PostgreSQL schema xpbro`. Entity Framework, Dapper, ASP.NET Identity, and Supabase Auth are not used by the projects.

## Runtime Configuration

`XpBro.Api` reads the following configuration sections:

- `ConnectionStrings:Db` for the PostgreSQL connection.
- `Jwt:Issuer`, `Jwt:Audience`, and `Jwt:Key`; the access-token lifetime in the current service is 15 minutes.
- `Google:ClientId`, `Google:ClientSecret`, and the Google callback path `/signin-google`.
- `SeedAdmin:Email`, `SeedAdmin:Password`, `SeedAdmin:FirstName`, and `SeedAdmin:LastName` for the startup admin seed.
- `Frontend:Url` for the Google callback redirect. This key is read by code but is not present in the checked-in appsettings files.
- `Steam:ApiKey` for Steam Web API profile and owned-games requests.
- `Steam:OpenIdReturnUrl` for Steam OpenID; configure the exact backend callback URL ending in `/api/steam/callback` (HTTPS except localhost development).
- `Xbox:ClientId`, `Xbox:ClientSecret`, and `Xbox:RedirectUri` for optional Microsoft/Xbox account linking. Configure the client secret outside source control and register the exact backend callback URI.
- `News:PageSize` for the public News cursor page size; the default is 10.

Development Swagger is enabled only in the Development environment. CORS allows `http://localhost:5173`, `https://xpbro.com`, and `https://www.xpbro.com`.

## Authentication and Authorization

- Passwords are hashed and verified with BCrypt.Net-Next.
- JWT bearer authentication validates issuer, audience, lifetime, and the symmetric signing key.
- JWT claims contain the user ID (`sub`), email, and one role claim per assigned role.
- Access tokens are generated for 15 minutes.
- Refresh tokens are cryptographically generated, stored in `xpbro.refresh_tokens`, rotated on refresh, and sent in the `refreshToken` cookie.
- The refresh cookie is HttpOnly, Secure, SameSite=None, and expires after 30 days.
- Google OAuth uses a temporary `ExternalCookie`, then issues the same JWT and refresh-token flow.
- `UsersController` requires the `Admin` role; `AccountController`, `AuthController` logout endpoints, and `BggController` require authentication where declared by their attributes.

Login rejects missing users, inactive users, unconfirmed email addresses, users without a password hash, and invalid passwords. Registration creates an active, unconfirmed user and assigns the `User` role. A Google-created user is active, email-confirmed, and assigned the `User` role.

## Controllers and Endpoints

### AuthController (`/api/auth`)

- `POST /register` creates a password user.
- `POST /login` validates credentials and returns `{ "accessToken": "..." }`; it also creates a refresh token and session.
- `POST /refresh` validates and rotates the refresh cookie token, creates a new session, and returns an access token.
- `POST /logout` revokes the cookie token and its session.
- `POST /logout-all` revokes all refresh tokens and sessions for the current user.
- `GET /google/login` starts Google OAuth.
- `GET /google/callback` processes Google claims, creates a missing user, sets the refresh cookie, and redirects to `{Frontend:Url}/auth/callback?token=...`.

Email verification, forgot-password, and reset-password endpoints are not implemented.

### AccountController (`/api/account`, authenticated)

- `GET /me` returns the current profile and roles.
- `PUT /profile` updates first and last names.
- `PUT /change-password` verifies the current password and saves a new BCrypt hash. Google-only accounts cannot use this operation.
- `GET /sessions` lists the current user's sessions and active status.
- `DELETE /sessions/{id}` revokes a session after checking ownership.

### UsersController (`/api/users`, Admin role required)

Supports listing and retrieving users, updating email/profile fields, enabling/disabling users, assigning/removing roles, resetting passwords, listing a user's roles, and deleting users. An administrator cannot disable an admin, delete itself, or delete the last remaining admin.

### BggController (`/api/bgg`, authenticated)

- `GET /connection-test` loads the current user's BGG username, calls the BoardGameGeek XML collection endpoint, and reports reachability, user existence, collection accessibility, and item counts.
- `PUT /username` stores the current user's BGG username in `xpbro.user_platforms` for the platform with slug `bgg`.
- `GET /profile` returns the stored BGG username.

### SteamController (`/api/steam`)

- `GET /profile` returns Steam configuration/connection state, optional profile display data, the Steam library count, the total imported XPBRO count, and nullable last-sync activity.
- `POST /connect` starts Steam OpenID account linking for the current active XPBRO user.
- `GET /callback` validates Steam's signed OpenID assertion and associates the verified SteamID64 with the user carried in protected state. It redirects to the frontend profile and does not change XPBRO authentication.
- `GET /connection-test` checks Steam profile/library access and reports Steam and XPBRO library counts.
- `POST /sync` upserts Steam games into `games` and associates them with the current user in `user_games`.

### XboxController (`/api/xbox`)

- `GET /profile` requires XPBRO authentication and returns the saved Gamertag plus configured/connected status.
- `POST /connect` requires XPBRO authentication and returns a Microsoft authorization URL for optional Xbox account linking.
- `GET /callback` validates the protected OAuth state and nonce, exchanges the authorization code for a short-lived Xbox profile lookup, and stores the authenticated account's Gamertag and XUID.
- Xbox OAuth tokens are not persisted. The XUID is stored in `xpbro.user_platforms.external_user_id`; the Gamertag is stored in `external_username`.

### GamesController (`/api/games`, authenticated)

- `GET /collection` returns the current user's owned games grouped by platform, including platform classification and aggregate total, board, and digital rankings. The user is always taken from the bearer-token identity.

## Services and Repositories

Registered API services are `PasswordService`, `RefreshTokenService`, `CurrentUserService`, `JwtService`, `XboxOAuthService`, `SteamOpenIdService`, `NewsService`, and `AdminSeederService`. Repositories are `UserRepository`, `RoleRepository`, `TokenRepository`, `SessionRepository`, `GamesRepository`, `PlatformsRepository`, and `NewsRepository`.

The repository contracts expose user CRUD/status/email operations, role assignment and lookup, refresh-token lifecycle operations, session lifecycle operations, platform lookup and external identifiers/usernames, linked external-account upserts, basic game insertion, Steam library synchronization, imported-library statistics, owned-game projections, and aggregate collection rankings. `GamesRepository.Insert` still throws `NotImplementedException` after a successful direct insert; Steam synchronization uses the transactional `SyncUserGames` flow instead.

## Database Schema

The checked-in setup script creates the `xpbro` PostgreSQL schema, `pgcrypto` and `citext` extensions, and these tables:

- `users`, `roles`, `user_roles`
- `refresh_tokens`, `email_verification_tokens`, `password_reset_tokens`, `user_sessions`, `audit_logs`
- `news_posts`; `users.last_read_news_id` stores the authenticated user's News read marker.
- `platforms`, `user_platforms`, `games`, `user_games`, `game_stats`, `platform_sync_logs`

The script seeds the `Admin`, `Manager`, and `User` role definitions and platform records. Platforms have a constrained `platform_type` value of `board` or `digital`; Steam, Epic Games, and Xbox are digital, while Board Game Arena and BoardGameGeek are board platforms. Xbox uses `oauth2` and Steam uses `openid` as their platform authentication types. A unique index prevents linking one external account to multiple XPBRO users on the same platform. The API currently uses users, roles, user roles, refresh tokens, sessions, platforms, user platforms, games, and user-game records through external account linking, Steam synchronization, and the owned-games collection endpoint. Email-token, password-reset, audit, game-stats, and sync-log tables have no corresponding API flow in this solution.

`XpBro.SupabaseRepo/Supabase-Initial-Setup.txt` creates the News schema and seeds 30 mixed announcement, release, and maintenance posts. The setup script is idempotent and is the only database script to run; no migration files or migration tooling are used.

## Startup Seeding

At startup, `AdminSeederService` checks `AnyAdminsExist()`. If no admin exists, it creates one from the `SeedAdmin` configuration section, marks it active and email-confirmed, hashes the configured password, and assigns the `Admin` role. The code does not contain fixed credentials.

## Known Implementation Gaps

- Email verification and password recovery services/controllers are absent.
- There is no background cleanup job invoking token or session `DeleteExpired` methods.
- Game catalog management, game statistics APIs, and platform synchronization-log APIs are not implemented beyond the repository methods described above; the owned-games collection endpoint is implemented.
- Xbox account linking resolves and stores an authenticated user's XUID, but Xbox library synchronization is not implemented.
- Application Insights, file logging, and frontend components are not configured by this repository.
