# Hosting

Budget runs on **union** (public repo `yamstudio/union`), a shared single-VM host. Union's `docs/APP-CONTRACT.md` is the authority on what an app must be and what it gets; this file says how Budget meets it.

**This repo is public.** Tenant, subscription and object ids, host names, the domain and union's own values never appear in a tracked file, log, comment or PR.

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
- Response headers can only be fully checked on the hosted site (save an entry, open the vendor map and use the address lookup).
- Settings passed at deploy can only be `APP_*`, `ASPNETCORE_*` or `DOTNET_*`, never `BUDGET_*`.

## Sign-in

Union signs nobody in, so the app does (`src/WebApi/Auth/SignIn.cs`).

- OpenID Connect with Entra, authorization code and PKCE, as a public client: there is no client secret.
- Settings, given at deploy: `APP_ENTRA_TENANT_ID`, `APP_ENTRA_CLIENT_ID`, `APP_ENTRA_OWNER_OBJECT_ID`, besides the platform's `APP_PUBLIC_URL`. If any is missing the app does not start. The app registration needs the redirect URI `<public address>/signin-oidc`.
- One tenant and one owner, checked at sign-in and again on every request.
- Everything needs a session except `/health`, `/signin`, the icons and the manifest. The image's `union.public-paths` label lists the same files, and a test keeps the two equal.
- A signed-out page load goes to Entra. A signed-out `/api` call is a 401, never a redirect.
- The session cookie `__Host-budget` is HttpOnly, Secure and SameSite Lax, and lasts eight hours from sign-in; use does not extend it.
- A write the browser marks as coming from another origin (`Sec-Fetch-Site`) is refused: other apps share the parent domain.
- A refused sign-in logs the error codes only, never the message, which can name ids or the account.
- In the UI (`src/UI/src/session.ts`): when a read gets a 401 the page goes to sign-in and comes back. While a form is open or budget cells are unsaved, and after a failed save, the page stays and offers sign-in in a new tab.
- Locally, `BUDGET_DEV_NO_AUTH=1` (set by `scripts/dev-api.zsh`) signs in a fixed development owner. The app refuses to start with it when `APP_SOCKET` is set.

## Deploying

A published release deploys, after approval, through union's pinned deploy action (`docs/releasing.md`); identities are in `docs/identities.md`.

## Migrations

`union.migrate` names the migrate executable. For each deploy union dumps the database, then runs it with no network before the new version starts. It must be safe to repeat, and migrations stay additive. A failure leaves the running version in place.

## Logs are public

This repository's logs are public, so the deploy action's `show-log` is `never`: what the migration and the app printed is not copied into the job log. As a second guard, the app must never log amounts, names, notes or places: EF logging stays at `Warning` outside development, sensitive data logging is never enabled, and the migrate executable prints only the SQLSTATE of a Postgres data error.

## Constraints from the platform

- Requests: 8 MiB body, 60 s read timeout.
- Memory (256 MiB by default) and database size are capped.
- No secrets, scheduled jobs or second process.
- Trusted Postgres extensions only: a restore runs as the app's own role.

## Working with union

Union's repository is read-only from here. Report gaps to the owner or a union session; do not work around them.
