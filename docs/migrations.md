# Database migrations runbook

Never put connection strings, host names or credentials in this repo.

## Local development
- `scripts/dev-db.zsh up` starts a throwaway Postgres 17 container (Podman). `scripts/dev-api.zsh` starts it if needed and runs the API against it.
- In Development against a local DB, the API applies pending migrations and seeds synthetic data into an empty DB on startup (`Data/DevSeeder.cs`). `scripts/dev-db.zsh reset` wipes it.
- The API refuses to start against a non-local DB unless `BUDGET_ALLOW_REMOTE_DB=1` is set (`Data/LocalDatabaseGuard.cs`). Local means a unix-socket directory (a host starting with `/`, how production connects, with no password), `localhost` or a loopback address. This also blocks `dotnet ef` commands, because the EF tools start the app.

## Schema
Money is `numeric(18,2)`, dates are `date`, coordinates `numeric(9,6)`. Foreign keys are `RESTRICT`: the database refuses to delete a row that is still used.

## Creating a migration
1. Change the model.
2. With the local DB env loaded (`set -a; source ~/.config/budget/db.env; set +a`): `dotnet tool restore` once, then `dotnet ef migrations add <Name> --project src/WebApi`.
3. Start the API locally to confirm it applies cleanly, and commit the migration files with the PR.

## Rules
- Migrations are additive and safe to repeat: the previous version must run on the new schema, because a rollback swaps the code and not the schema.
- Destructive changes (drop or rename a column, narrow a type) take two releases: expand (add the new, write both), then contract (remove the old). An exception needs the owner's explicit decision, a backup taken just before, and a test of the transformation on synthetic data.

## Applying to production
union applies migrations during a deploy (`docs/releasing.md`): after the owner approves the `production` environment it dumps the database, then runs the image's migrate executable (`src/Migrate`) with no network, before the new version starts. The release run's summary shows the idempotent SQL for review. Tests and CI's `image` job run the executable twice on a fresh database.

A failed migration fails the deploy and leaves the running version in place. union's dump from before the migration, and its daily offsite backup, are the ways back for the data; restoring is the owner's step (union's `docs/RUNBOOK.md`). Claude never approves the environment or sets `BUDGET_ALLOW_REMOTE_DB`.
