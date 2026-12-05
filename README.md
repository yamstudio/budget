# Budget

A budgeting app where my data stays with me, not with a bank. Inspired by Clarity Money.

Single user. Three pages: **Activity** (one feed of expenses and incomes, with search, filters and quick add), **Insights** (where money goes and comes from, and budget vs. actual) and **Lists** (vendors, payment methods, categories, income sources), plus a **Budgets** grid.

## Stack
- `src/WebApi`: ASP.NET Core (net11) Web API, EF Core, SQL Server. The committed `src/WebApi/openapi.json` is the contract; a test fails if the API drifts from it.
- `src/UI`: React 19, TypeScript, Vite, Ant Design, Apache ECharts, Leaflet, TanStack Query. The API client is generated from the contract.
- `infra`: Terraform for Azure. `.github/workflows`: CI, and a release-triggered deploy.

## Run it locally
You need the .NET 11 SDK, Node 26 and Podman (the database is a throwaway SQL Server container).

```sh
scripts/dev-api.zsh          # starts the local DB, migrates, seeds invented data, serves the API on :5054
cd src/UI && npm ci && npm start   # the UI on :5173, proxying /api
```

Checks: `scripts/test-api.zsh` for the API tests; in `src/UI`, `npm run check` (types, lint, formatting, tests).

## Where to read more
`CLAUDE.md` has the conventions, the commands and the safety rules. `docs/` covers releasing, migrations, identities, budgets and vendor places.
