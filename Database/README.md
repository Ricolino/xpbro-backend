# XPBRO database setup

Run the single authoritative, idempotent setup script:

```powershell
psql "$env:ConnectionStrings__Db" -f .\XpBro.SupabaseRepo\Supabase-Initial-Setup.txt
```

Alternatively, use an explicit connection string:

```powershell
psql "Host=<host>;Port=5432;Database=<database>;Username=<user>;Password=<password>;SSL Mode=Require" -f .\XpBro.SupabaseRepo\Supabase-Initial-Setup.txt
```

The script is idempotent. It adds `users.last_read_news_id`, creates `xpbro.news_posts`, creates the keyset-pagination indexes, and inserts 30 sample posts across all supported News types. The API itself does not run schema changes at startup. No migration files or migration tooling are used.
