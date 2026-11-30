# Copilot Instructions

## Documentation maintenance
- For every code, API, database, configuration, or architecture change, review the relevant documentation and context files under `.github`.
- Update `.github/context/XPBRO_API_CONTRACT.md`, `.github/context/XPBRO_BACKEND_IMPLEMENTATION.md`, `.github/context/XPBRO_MASTER_CONTEXT.md`, or other relevant `.github` documentation whenever the change affects their scope.
- When the frontend repository is available in the workspace, review and update its `docs/ai-context/FRONTEND_BACKEND_INTEGRATION.md` and relevant API-facing frontend documentation whenever a backend API contract or integration behavior changes.
- Keep documented routes, response contracts, repository capabilities, implemented features, and not-implemented features consistent with the codebase.
- All repository documentation, Copilot instructions, code comments, and other project-maintenance text must be written in English; do not add Romanian text to project files.

## API Route Conventions
- Use the `/api` prefix for all API routes; for example, use `/api/games/...` rather than omitting the prefix.

## Database Access
- Do not use Entity Framework or any ORM; database access must use the existing Npgsql parameterized ADO.NET repository pattern.

## Database Management
- Never use migration files or migration tooling; all database changes must be delivered as idempotent SQL in the authoritative Supabase-Initial-Setup script for manual execution.
