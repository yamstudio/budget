# One-off data move (SQL Server to union's Postgres)

Moves the real data once. Delete `tools/` afterwards.

## How it works
1. The host makes a key pair; only the public certificate leaves it.
2. The source is exported, imported into a throwaway Postgres on the laptop (data files in memory) and verified there. A `pg_dump --data-only` (no migration history), wrapped in checks, is piped into encryption for that certificate; the plaintext script is never a file.
3. The encrypted file goes to a temporary storage account in a resource group of its own (`belfast-datamove`; soft delete and versioning off). The VM reads it with its own identity, so no SAS or account key exists.
4. On the host the script runs as the app's own role in one transaction. It requires the expected migration history and empty tables, loads, compares row counts and money sums per month and per category with what **SQL Server** reported, checks that every id sequence is past its table, and only then commits. It prints a verdict, never data.

A failed statement would put rows into the Postgres log, so for the load only, the app's role is set not to log errors (reset afterwards, and again by cleanup).

Files in progress live in `$XDG_RUNTIME_DIR/budget-datamove-<uid>` (or under `/dev/shm`), in memory: a reboot loses them, and the steps start again from `prepare`.

## Rehearsal
`zsh tools/DataMove/rehearse.zsh` runs export, packaging and every host script on synthetic data in throwaway containers, including the refusals. It does not reach Azure: the upload, the download with the VM's identity and run-command run for the first time in the real move. Tests: `dotnet run --project tools/DataMove.Tests` with the local database environment loaded.

## Before the day
- **union's offsite backup is on** (union's `docs/RUNBOOK.md`, "Offsite backup and restore"), and one run of it has been seen to succeed. Do not load real data without it.
- The release is deployed and healthy (the load needs the schema). Do not enter anything on the new site until the load says `match`.
- Rehearsal passed on the commit being used, and that commit has the same migrations as the release.
- The laptop has `az` signed in as the owner, Podman, the .NET SDK and `openssl`.

## The runbook
Every step is the owner's, or Claude's with the owner's explicit go for that step. Placeholders stand for real names; set those in your own shell and never write them into the repository.

```zsh
export UNION_RG=<union resource group> UNION_VM=<union vm>
move=tools/DataMove/move.zsh
```

1. **Freeze the old site** (nothing may be written after the export): `az webapp stop -g <rg> -n <web app>`.
2. **Let this machine reach SQL Server** (it has only the "Allow Azure services" rule): `az sql server firewall-rule create -g <rg> -s <sql server> -n datamove --start-ip-address <my ip> --end-ip-address <my ip>`.
3. `zsh $move prepare` — expect `target empty: yes`.
4. Set the source without it reaching shell history or output, signing in with your `az` login:
   ```zsh
   read -rs "DATAMOVE_SOURCE?source connection string: "; export DATAMOVE_SOURCE
   # Server=tcp:<sql server>.database.windows.net,1433;Database=<db>;Authentication=Active Directory Default;Encrypt=True
   DATAMOVE_ALLOW_REMOTE_SOURCE=1 zsh $move package
   unset DATAMOVE_SOURCE
   ```
   Expect `local verify: match`. On a mismatch, stop and read the file it names yourself (it holds real figures).
5. Remove the firewall rule: `az sql server firewall-rule delete -g <rg> -s <sql server> -n datamove`, then check with `az sql server firewall-rule list`.
6. `zsh $move upload`
7. `zsh $move load` — expect `load: match (committed)` and 0 server log lines.
8. `zsh $move cleanup` — removes the host's key and payload, run-command's script copies, the temporary resource group and the local files. Expect `script copies left: 0` and `server log error lines from the app's role: 0`. If errors are counted, read those lines on the host and remove any that hold data.
9. Open the new site: sign in, compare Activity and Insights with what you know, save and delete a test entry, check the vendor map and the address lookup.
10. **Prove the backup restores.** With nothing being entered meanwhile: `zsh $move fingerprint`; run a backup and restore that same file (union's runbook); `zsh $move fingerprint` again. The two hashes must be equal. Then restart the app (redeploy, or roll back and forth) and open the site. (The fingerprint steps leave copies of their script on the host; they hold no data.)

Azure SQL stays untouched until step 10 has passed; deleting it is part of the decommission, not of this move.

## Backing out
| Where it stopped | What to do |
|---|---|
| Before `load` | `zsh $move cleanup`, delete the firewall rule if still there, `az webapp start`. Nothing changed anywhere. |
| `upload` failed part way | `zsh $move cleanup`, then start again from `prepare`. |
| `load` said anything but `match` | Nothing was committed. Fix the cause and run `load` again, or back out as above. |
| Loaded, but the new site is wrong, and nothing new was entered there | `az webapp start` the old site and use it. To load again, empty the tables first (below). |
| Loaded, and entries were made on the new site | The old site does not have them: note them before going back, and enter them again. |

Emptying the loaded tables (destructive; only while the old database is still the truth), on the host with run-command:

```
runuser -u budget -- psql -h /var/run/postgresql -d budget -c 'TRUNCATE "Expense", "Income", "Budget", "Vendor", "ExpenseCategory", "IncomeCategory", "IncomeSource", "PaymentMethod" RESTART IDENTITY'
```

## The pieces
`export`, `import`, `verify`, `sql-before` and `sql-after` are the .NET tool (`Program.cs`); a non-local source also needs `DATAMOVE_ALLOW_REMOTE_SOURCE=1`. `move.zsh` drives the steps from the laptop. `host/*.sh` run as root on the host through run-command (bash: the host has no zsh).
