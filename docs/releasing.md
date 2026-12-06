# Releasing to production

Merging to `master` does **not** deploy. `master` is kept releasable by CI (PR checks are required, and CI also runs on every push to `master`). Production changes only when the owner publishes a GitHub Release and approves the deploy. The app runs on union (`docs/hosting.md`).

**This repo and its logs are public.** Every tenant value is a GitHub environment secret; never paste one anywhere.

## Cut a release (owner)
1. GitHub, **Releases**, **Draft a new release**.
2. **Choose a tag** and create a new one targeting `master`: semantic versioning with a `v` prefix (`vMAJOR.MINOR.PATCH`), patch for fixes, minor for features.
3. **Generate release notes** and read them; that is your review of what ships.
4. **Publish release** (not a draft or pre-release: those do not deploy).
5. In Actions, **Deploy Budget to union**: when the checks are done, read the run summary (the commits and, for a schema change, the SQL) and approve the **production** environment. The one approval covers the migration and the deploy. Approve within a day: the image archive is kept for one day, and after that the whole run must be repeated.
6. The run succeeds only when union reports the new version healthy (`/health` answers, which includes the database) and runs the very archive CI built. Still open the app and save something: health does not prove the UI or sign-in works.

## What the workflow does
- **guard:** the ref must be a `v*` tag on `master`'s history.
- **checks:** all of CI again, including the image build and union's contract check. The archive deployed is the one checked.
- **changes:** lists the commits since the previous release and prints the idempotent migration SQL if migrations changed.
- **deploy:** after approval, signs in as `belfast-union-deploy` (GitHub OIDC), uploads the archive and asks union to deploy it. union dumps the database, runs the image's migrate executable with no network, switches versions and probes health. A new version that does not become healthy is replaced by the previous one.

When a deploy fails, the output of the migration and the app is printed in the job log, which is public (`docs/hosting.md`, "Logs are public on failure"). Read it, and delete the run's logs if anything private is in it.

## Status and rollback
Actions, **Budget on union - status and rollback**, run from `master` or a `v*` tag, and approve.
- `status`: which archive runs and which is kept as the previous one.
- `rollback`: swaps the two; running it again swaps back. The schema is not rolled back, which is why migrations are additive.

To put an older release back, run **Deploy Budget to union** by hand from that tag. A tag from before union carries the earlier Azure workflow and deploys to the old site, if it still exists.

## One-time setup (owner)
1. Apply the identity layer (`docs/identities.md`, "Union").
2. GitHub environment `production`: add yourself as **required reviewer**; allow the `v*` tags and the `master` branch (for status and rollback).
3. Set these as **secrets of that environment**. Pipe each value on standard input (`... | gh secret set NAME --env production`); `--body -` would store a literal `-`.

   | Secret | Value |
   |---|---|
   | `UNION_TENANT_ID` | the Entra tenant id |
   | `UNION_DEPLOY_CLIENT_ID` | identity output `union_deploy_client_id` |
   | `UNION_DEPLOY_OBJECT_ID` | identity output `union_deploy_object_id` |
   | `UNION_API_AUDIENCE` | the audience of union's deploy API |
   | `UNION_DEPLOY_URL` | `https://union.<domain>` |
   | `UNION_IMAGES_URL` | union's `images_url` platform output |
   | `UNION_APP_ENV` | one line of JSON with `APP_ENTRA_TENANT_ID`, `APP_ENTRA_CLIENT_ID` (output `union_signin_client_id`) and `APP_ENTRA_OWNER_OBJECT_ID` |

4. Branch protection of `master`: add `image` to the required checks.
5. Run `status` before the first release. A 404 means the host runs an older union than the pinned client.

## Updating union's pin
`ci.yml` (contract check), `deploy.yml` and `union-ops.yml` pin union's actions to one commit sha. Move all three together; Dependabot ignores them.

## If a release run fails
- The workflow file of a release run is the one **at the tag's commit**: fix on `master`, then cut a new tag.
- A release that never deployed can be deleted with its tag; otherwise it counts as the "previous release" for the next summary.
- A run that failed before `deploy` changed nothing in production.

## Rules for Claude
- Claude cuts a release only when the owner asks for one in that session. It never runs the deploy or rollback workflows, never approves the `production` environment and never bypasses the `guard` job.
- When asked to cut a release:
  1. Make sure everything intended is merged and the latest `master` CI run is green.
  2. Pick the version from the latest tag (`git tag --sort=-v:refname`).
  3. Say beforehand whether migrations changed (`git diff --stat <last-tag>..master -- src/WebApi/Migrations`).
  4. `gh release create vX.Y.Z --target master --title vX.Y.Z --generate-notes`, watch the run to the approval, and after the owner approves, to the end; report each job.
  5. Read the deploy log for anything private, and remind the owner to open the site.
