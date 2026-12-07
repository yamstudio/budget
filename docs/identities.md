# Identities, secrets and Terraform

Read this before touching `infra/identity/`, `.github/workflows/`, or any Azure role assignment for this app.

**The repo is public.** Never put subscription, tenant, resource group, storage account, object ids, host names, the domain or the owner's login into a committed file, a workflow log, a PR or a commit message. They live in gitignored files locally and in GitHub environment secrets.

## The model

Nothing holds a password, key or client secret for this app. A workflow job proves who it is with a short-lived token that GitHub signs, and Entra ID answers only if that token names a context approved in advance.

**The rule: no workflow identity may ever be able to change who is allowed to do what.** `infra/identity/` is applied only by the owner, from a laptop, and no workflow identity has any right on its state.

## Identities

| Identity | Used by | May do |
|---|---|---|
| `belfast-union-deploy` | `deploy.yml` and `union-ops.yml`, environment `production` | call union's deploy API (app role `deploy`) and write image archives under its own prefix; no read, list or delete |
| `belfast-signin` | the app's sign-in (`docs/hosting.md`) | nothing in Azure; a public client with one redirect URI, assignment required, the owner the one assignment |

**Never recreate `belfast-union-deploy`.** Its object id is the app's namespace on union: label, database and images belong to it. It and `belfast-signin` have `prevent_destroy`.

## Terraform (`infra/identity/`)

All the Terraform this app has: the two identities above and the storage account holding this layer's own state (private, versioned, Entra-only). The host, the database and its backups belong to union.

- Values come from gitignored `terraform.tfvars` (`terraform.tfvars.example` says what each is) and `backend.hcl` (copy `backend.hcl.example`).
- `terraform init -backend-config=backend.hcl`, then `terraform plan` (read it; do not paste it anywhere public), then `terraform apply`.
- `terraform output` lists the ids for the GitHub secrets (`docs/releasing.md`).
- State can contain whatever an attribute holds: treat it as sensitive.
- CI checks `fmt` and `validate` only, without credentials. Locally do not run `terraform fmt -recursive`: it also rewrites the gitignored `terraform.tfvars`.

### From nothing

The layer manages the account that holds its own state. Create the resource group by hand, add a gitignored `local_override.tf` with `terraform { backend "local" {} }`, `init`, `apply`; then delete the override, wait for the new blob role to take effect, `terraform init -migrate-state -backend-config=backend.hcl`, check that `plan` reports no changes, and delete the local state files.

### Rules for Claude
- Allowed without asking: `terraform fmt`, `terraform init -backend=false`, `terraform validate`.
- `plan`, `output`, or anything using the owner's login only when the owner asks. Never `apply`, `destroy`, `import` or `state`.
- Never destroy the state account or its container.

## What GitHub holds

The `UNION_*` secrets of the `production` environment (`docs/releasing.md`). They are identifiers, not credentials; they are secrets because GitHub variables are printed in the public log.

## Immutable subject

The repository's OIDC setting `use_immutable_subject` is on, so GitHub puts the numeric owner and repository ids in the subject (`repo:<owner>@<owner id>/<repo>@<repo id>:<context>`) and a renamed, transferred or re-created repository cannot inherit the trust. Entra compares the subject exactly, so only this form is trusted, from the variable `github_repo`; never commit the ids. Check it with `gh api repos/<owner>/<repo>/actions/oidc/customization/sub`.

A job can only become an identity whose trusted context it runs in. For an environment, its rules (required reviewer, allowed refs) must pass first, and the job needs `permissions: id-token: write`.

## Do not

- Make any workflow identity able to apply `infra/identity/`.
- Commit `terraform.tfvars`, `backend.hcl`, state, or any name or id from them.
