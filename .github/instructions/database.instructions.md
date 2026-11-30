# Database Instructions

Before modifying database-related code:

- Consult the authoritative database setup script in ../../XpBro.SupabaseRepo/Supabase-Initial-Setup.txt.
- Respect existing table and column names.
- Respect primary keys and foreign keys.
- Check existing relationships before proposing changes.
- Do not invent tables, columns or stored procedures.
- Keep database access code consistent with the actual schema.
- Do not create migration files or use migration tooling. Add database changes as idempotent SQL to `../../XpBro.SupabaseRepo/Supabase-Initial-Setup.txt`.
