# XPBRO Backend

ASP.NET Core Web API targeting .NET 10. The solution provides authentication, role-based user administration, session management, BoardGameGeek and Steam integrations, an owned-games collection endpoint, and PostgreSQL/Supabase repository implementations.

The solution is organized into `XpBro.Api`, `XpBro.Models`, `XpBro.RepoInterfaces`, and `XpBro.SupabaseRepo`. Database access uses Npgsql and parameterized ADO.NET SQL; Entity Framework, Dapper, ASP.NET Identity, and Supabase Auth are not used.

## Owned games collection

Authenticated clients can request `GET /api/games/collection` with the existing bearer access token. The current user is resolved from the token identity; no user ID is accepted from the client. The response groups all owned games by platform and includes aggregate total, board, and digital rankings:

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

When the user owns no games, the endpoint returns an empty `platforms` array and `null` ranks with zero participants for the relevant categories.

See the [database schema documentation](./xpbro_database_v2_schema.md) and the implementation context in [`.github/context`](./.github/context/) for current details.
