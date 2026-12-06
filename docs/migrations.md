# Database migrations runbook

Never put connection strings, hostnames or credentials in this repo.

## Local development (safe, automated)
- `scripts/dev-db.zsh up` starts a throwaway Postgres 17 container (Podman). `scripts/dev-api.zsh` starts it if needed and runs the API against it.
- In Development against a local DB, the API applies pending migrations and seeds synthetic data into an empty DB on startup (`Data/DevSeeder.cs`). `scripts/dev-db.zsh reset` wipes it.
- The API refuses to start against a non-local DB unless `BUDGET_ALLOW_REMOTE_DB=1` is set (`Data/LocalDatabaseGuard.cs`); there is no hosting exemption. Local means a unix-socket directory (a host starting with `/`, how production will connect: `Host=<socket dir>;Username=<unix user>;Database=<name>`, no password), `localhost` or a loopback address. This also blocks `dotnet ef` commands, because the EF tools start the app.

## The Postgres baseline
The SQL Server migration history is gone; one `Baseline` migration creates the whole schema for Postgres (money `numeric(18,2)`, dates `date`, coordinates `numeric(9,6)`). Foreign keys are `RESTRICT`: the database refuses to delete a row that is still used. Future migrations are additive as before.

## One-off data move (SQL Server to Postgres)
`tools/DataMove` moves the real data once, from the old Azure SQL database into union's Postgres, through a verified local copy and an encrypted file. The steps, their checks and how to back out: `tools/DataMove/README.md`. Running any of it against real data or cloud resources needs the owner's explicit say-so.

## Creating a migration
1. Change the model.
2. With the local DB env loaded (`set -a; source ~/.config/budget/db.env; set +a`): `dotnet tool restore` once, then `dotnet ef migrations add <Name> --project src/WebApi`.
3. Start the API locally to confirm it applies cleanly, and commit the migration files with the PR.
4. Destructive changes (drop/rename column, narrowing a type) go in two releases: expand (add new, dual-write), then contract (remove old) in a later release. The owner can decide on an exception for a small table: `BudgetMonthRows` rewrote the budget table in place (copy to a staging table, transform, drop it), with the rows exported first and the transformation tested on synthetic data. An exception needs the owner's explicit decision and a pre-release export, because the restore window is only 7 days.

## Applying to production
union applies migrations during a deploy (`docs/releasing.md`): after the owner approves the `production` environment it dumps the database, then runs the image's migrate executable (`src/Migrate`) with no network, before the new version starts. The release run's summary shows the idempotent SQL for review. Tests and CI's `image` job run the executable twice on a fresh database.

Rules:
- Migrations are additive and safe to repeat: the previous version must run on the new schema, because a rollback swaps the code and not the schema. Destructive changes are split into expand then contract across two releases.
- A failed migration fails the deploy and leaves the running version in place. union's dump from before the migration is the way back for the data; restoring it is the owner's step (union's runbook).
- Claude must never approve the environment or set `BUDGET_ALLOW_REMOTE_DB`.

## The old Azure SQL database
Until the data has moved and Azure SQL is deleted, the owner can check access to it without changing anything: Actions, **Verify production DB access** (approval-gated, as `belfast-migrate`). It has a 7-day point-in-time restore and no long-term backup.
