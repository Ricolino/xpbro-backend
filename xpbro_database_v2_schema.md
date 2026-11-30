# XPBRO Database Schema

This document summarizes the PostgreSQL/Supabase setup in `XpBro.SupabaseRepo/Supabase-Initial-Setup.txt`. The script is idempotent and creates the `xpbro` schema plus the `pgcrypto` and `citext` extensions.

## Schema Objects

### Identity and access

- `xpbro.users`: UUID identity, case-insensitive unique email, optional password/Google identifiers, names, email-confirmed and active flags, and timestamps.
- `xpbro.roles`: serial ID, unique role name, description, and creation timestamp. The script seeds `Admin`, `Manager`, and `User`.
- `xpbro.user_roles`: composite `(user_id, role_id)` membership table with cascade foreign keys.

### Authentication and sessions

- `xpbro.refresh_tokens`: user-linked unique token, expiry, revocation timestamp, and replacement token.
- `xpbro.email_verification_tokens`: user-linked unique UUID token with expiry and usage timestamp.
- `xpbro.password_reset_tokens`: user-linked unique UUID token with expiry and usage timestamp.
- `xpbro.user_sessions`: user and optional refresh-token links, IP address, user agent, creation/last-seen timestamps, and revocation timestamp.
- `xpbro.audit_logs`: optional user link, action/entity identifiers, JSON details, and creation timestamp.

### Gaming and external platforms

- `xpbro.platforms`: UUID platform catalog with unique slug, constrained `platform_type` (`board` or `digital`), supported authentication type, active flag, and creation timestamp.
- `xpbro.user_platforms`: user/platform links with external IDs/usernames, optional external tokens, active flag, and timestamps.
- `xpbro.games`: platform-linked catalog entries with unique `(platform_id, external_game_id)`, name, image URL, JSONB metadata, and timestamps.
- `xpbro.user_games`: user/game collection links with playtime, status, favorite flag, and timestamps; `(user_id, game_id)` is unique.
- `xpbro.game_stats`: user-platform/game statistics with playtime, match/win/loss counters, JSONB extra data, sync timestamp, non-negative checks, and a unique `(user_platform_id, game_id)` pair.
- `xpbro.platform_sync_logs`: synchronization history for user platforms, including status and timing fields.

## Relationships and Constraints

Users are the parent of roles through `user_roles`, refresh tokens, verification/reset tokens, sessions, audit records, connected platforms, and user-game collections. Platforms are referenced by connected user platforms and games. Games are referenced by user collections and statistics. The setup script defines cascade, restrict, and set-null behavior on the foreign keys and creates indexes for common user, token, platform, game, statistics, and synchronization lookups.

The script also creates an `updated_at` trigger for `xpbro.users` and inserts default platform records with classifications: Steam and Epic Games are digital, while Board Game Arena and BoardGameGeek are board platforms. Check the setup script for the authoritative column definitions, constraints, indexes, and seed values.

## API Usage in This Repository

The current API directly uses:

- `users`, `roles`, and `user_roles` for registration, authentication, RBAC, administration, and profile management.
- `refresh_tokens` and `user_sessions` for login, refresh rotation, logout, and session management.
- `platforms` and `user_platforms` for the authenticated BGG username/profile and connection test.
- `games` through Steam synchronization and the authenticated `GET /api/games/collection` endpoint, which reads user-owned games from `user_games`, groups them by platform, and calculates aggregate collection rankings.

The API currently has no endpoint flow for email verification, password reset, audit logs, or game statistics. The schema documents those tables because they are present in the setup script, not because the API implements them.
