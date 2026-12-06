# Hosting

Budget is built to run on **union** (public repo `yamstudio/union`), a shared single-VM host. Union's `docs/APP-CONTRACT.md` is the authority on what an app must be and what it gets; this file says how Budget meets it.

**This repo is public.** Tenant, subscription and object ids, host names, the domain and union's own values never appear in a tracked file, log, comment or PR.

**Not deployable yet:** the app has no sign-in of its own, and union provides none. Nothing may deploy this image before it does.

## The image

`Containerfile` builds one arm64 image: the API, the built UI in `static/` next to it, and the migrate executable in `/migrate`. The UI and .NET build stages run on the build machine's architecture, so no emulation is needed. `.dockerignore` is a whitelist, so nothing outside the listed sources can reach a layer. There is no `USER` line on purpose: union runs the container with `--userns=keep-id`.

The `union.*` labels describe it. `union.label` is `budget`: the host name label, the unix user and the database name. The first deploy claims it for the deploy identity.

CI's `image` job builds it on an Arm runner and checks it with union's contract tool, pinned to a union commit.

## At run time

- The root filesystem is read-only and `/tmp` is small. Nothing may write next to the binaries.
- The app listens on the unix socket `APP_SOCKET`, removing a stale one first. There is no TCP port and no HTTPS redirect.
- `APP_PUBLIC_URL` gives the one host name the app answers to.
- Only `X-Forwarded-Proto` is taken from the edge's forwarded headers, and only when `APP_SOCKET` is set.
- Cookie keys live under `$APP_DATA`.
- The database is Postgres over a unix socket with peer authentication: `PGHOST`, `PGUSER`, `PGDATABASE`, no password. `ConnectionStrings__BudgetDbConnection` overrides it locally and in CI.
- `LocalDatabaseGuard` accepts a unix socket or loopback only. Invented data is never seeded when `APP_SOCKET` is set.
- `GET /health` answers 200 only when the database answers. It needs no sign-in and carries no detail.
- A CDN sits in front: API answers are `no-store`, and the built UI is `private`.
- Settings passed at deploy can only be `APP_*`, `ASPNETCORE_*` or `DOTNET_*`, never `BUDGET_*`.

## Migrations

`union.migrate` names the migrate executable. For each deploy union dumps the database, then runs it with no network before the new version starts. It must be safe to repeat, and migrations stay additive. A failure leaves the running version in place.

## Logs are public on failure

When a deploy fails, what the migration and the app printed is shown in the deploy job's log, and this repository's logs are public. The app must never log amounts, names, notes or places: EF logging stays at `Warning` outside development, sensitive data logging is never enabled, and the migrate executable prints only the SQLSTATE of a Postgres data error.

## Constraints from the platform

- Requests: 8 MiB body, 60 s read timeout.
- Memory (256 MiB by default) and database size are capped.
- No secrets, scheduled jobs or second process.
- Trusted Postgres extensions only: a restore runs as the app's own role.

## Working with union

Union's repository is read-only from here. Report gaps to the owner or a union session; do not work around them.
