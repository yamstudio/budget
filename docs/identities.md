# Identities and secrets: who can do what, and why

Read this before touching `infra/identity/`, `.github/workflows/`, or any Azure role assignment for this app.

**The repo is public.** Never put subscription, tenant, resource group, SQL server, storage account, host name, domain or the owner's login into a committed file, a workflow log, a PR or a commit message. They live in gitignored `terraform.tfvars` and `backend.hcl` files locally (`infra/README.md`) and in masked GitHub secrets.

## The model

Nothing in GitHub or Azure holds a password, key or client secret for this app. A workflow job proves who it is with a short-lived token that GitHub signs, and Entra ID hands back an access token only if that token names a context we pre-approved.

**The rule: no workflow identity may ever be able to change who is allowed to do what.** `infra/identity/` is applied only by the owner, from a laptop; its state is in its own container (`tfstate-identity`) that no CI identity can read or write.

## Union

The app runs on union. Its identities are in `infra/identity/union.tf`.

| Identity | Used by | May do |
|---|---|---|
| `belfast-union-deploy` | `deploy.yml` and `union-ops.yml`, environment `production` | call union's deploy API (app role `deploy`) and write image archives under its own prefix; no read, list or delete |
| `belfast-signin` | the app's sign-in (`docs/hosting.md`) | nothing in Azure; a public client with one redirect URI, assignment required, the owner the one assignment |

**Never recreate `belfast-union-deploy`.** Its object id is the app's namespace on union: label, database and images belong to it. It and `belfast-signin` have `prevent_destroy`.

To apply: add the `union_*` values to `infra/identity/terraform.tfvars` (`terraform.tfvars.example` says where each comes from), then `terraform init -backend-config=backend.hcl`, `terraform plan`, read it (it should only add), `terraform apply`. `terraform output` lists the ids for the GitHub secrets (`docs/releasing.md`).

## What GitHub holds

| Kind | Name | Where |
|---|---|---|
| secrets | `UNION_*` (`docs/releasing.md`) | environment `production` |
| secrets | `TF_VARS`, `TF_BACKEND` (the contents of `infra/terraform.tfvars` and `infra/backend.hcl`) | repository; old database check only |
| variable | `AZURE_CLIENT_ID` | environment `production-migrations`; old database check only |

The secrets are identifiers, not credentials. GitHub variables are printed in the public log, so no tenant value is one.

## Immutable subject

The repository's OIDC setting `use_immutable_subject` is on, so GitHub puts the numeric owner and repository ids in the subject (`repo:<owner>@<owner id>/<repo>@<repo id>:<context>`) and a renamed, transferred or re-created repository cannot inherit the trust. Entra compares the subject exactly, so `infra/identity/` trusts only this form, from the variable `github_repo_immutable`; never commit the ids. Check it with `gh api repos/<owner>/<repo>/actions/oidc/customization/sub`.

A job can only become an identity whose trusted context it runs in. For an environment, that environment's rules (required reviewer, allowed refs) must pass first, and the job needs `permissions: id-token: write`.

## The old Azure site

The live site runs on Azure App Service and Azure SQL until the move. Its identities are in `infra/identity/main.tf`, `signin.tf`, `signin_app.tf` and `access.tf`, and go when the resources go.

- `belfast-migrate` is the one a workflow on `master` still uses (**Verify production DB access**): it opens and closes its own SQL firewall rule and is a database user with `db_ddladmin`, `db_datareader`, `db_datawriter`.
- `belfast-plan`, `belfast-infra` and `belfast-deploy` serve only the earlier workflow carried by old release tags (`infra/identity/main.tf` has their grants).
- `belfast-web` is the app registration behind the site's login page (App Service's built-in sign-in, proven with the managed identity `belfast-web-signin`, no secret). **Do not delete it while the site is live**: nobody could sign in. A session lasts 8 hours; test a sign-in change in a private window.
- SCM and FTP basic authentication are disabled on the web app. Do not turn them on.

## Do not

- Make any workflow identity able to apply `infra/identity/`.
- Commit `terraform.tfvars`, `backend.hcl`, state, or any name or id from them.
