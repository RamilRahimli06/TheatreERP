---
name: EF Core schema bootstrap without migrations
description: Use EnsureCreatedAsync instead of MigrateAsync; must drop __EFMigrationsHistory first.
---

EnsureCreatedAsync checks whether ANY user table exists in PostgreSQL (via pg_class query).
If `__EFMigrationsHistory` was created by a previous MigrateAsync call, EnsureCreatedAsync
sees a non-empty database and skips schema creation — leaving application tables missing.

**Why:** EF checks `COUNT(*) FROM pg_class WHERE relkind IN ('r','v','m','f','p') AND ns NOT IN system schemas`.
This counts __EFMigrationsHistory as a real table.

**How to apply:** Before EnsureCreatedAsync, run:
```csharp
await db.Database.ExecuteSqlRawAsync("DROP TABLE IF EXISTS \"__EFMigrationsHistory\"");
await db.Database.EnsureCreatedAsync();
```
This is idempotent: if app tables already exist, EnsureCreatedAsync returns false and changes nothing.
