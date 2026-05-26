---
name: dotnet-ef global tool on Nix .NET 10
description: dotnet-ef global tool targets net8.0 and cannot run on the .NET 10 Nix SDK.
---

The Replit Nix environment only ships .NET 10. The dotnet-ef global tool (even v9.0.5) targets net8.0
and fails with "You must install .NET to run this application" because the net8.0 runtime is absent.

**Why:** Global tools ship as self-contained net8.0 apps; the Nix .NET 10 SDK doesn't include net8.0.

**How to apply:** Do not use dotnet-ef migrations in this environment.
Use `db.Database.EnsureCreatedAsync()` (with the __EFMigrationsHistory drop guard) for schema bootstrap.
If migrations are ever required, generate them locally (with .NET 8/9 SDK) and commit the files.
