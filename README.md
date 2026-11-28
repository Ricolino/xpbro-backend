# XPBRO Backend

ASP.NET Core Web API targeting .NET 10. The solution provides authentication, role-based user administration, session management, BoardGameGeek account integration, and PostgreSQL/Supabase repository implementations.

The solution is organized into `XpBro.Api`, `XpBro.Models`, `XpBro.RepoInterfaces`, and `XpBro.SupabaseRepo`. Database access uses Npgsql and parameterized ADO.NET SQL; Entity Framework, Dapper, ASP.NET Identity, and Supabase Auth are not used.

See the [database schema documentation](./xpbro_database_v2_schema.md) and the implementation context in [`.github/context`](./.github/context/) for current details.
