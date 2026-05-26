---
name: PostgreSQL URI parsing
description: Replit DATABASE_URL is a URI; Npgsql needs a key=value connection string.
---

Replit supplies DATABASE_URL as `postgresql://user:pass@host/db?sslmode=…`.
Npgsql's NpgsqlConnectionStringBuilder rejects URI-format strings — it only accepts `Host=…;Database=…;…` key=value format.

**Why:** Passing the URI directly throws `ArgumentException: Couldn't set postgresql://...`.

**How to apply:** Parse manually in Program.cs before configuration is built:
```csharp
var uri = new Uri(databaseUrl);
var userInfo = uri.UserInfo.Split(':', 2);
var connStr = $"Host={uri.Host};Port={...};Database={uri.AbsolutePath.TrimStart('/')};
               Username={...};Password={...};SSL Mode=Disable";
builder.Configuration["ConnectionStrings:DefaultConnection"] = connStr;
```
Set `SSL Mode=Disable` for Replit's internal network; no certificate required.
