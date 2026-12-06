#!/bin/bash
# budget-datamove
# Runs as root on the platform host. Removes the key, the payload and run-command's copies of the scripts of this move (only
# those: they carry the marker line above), and reports whether the server log holds errors from the app's role.
set -euo pipefail
dir=${DATAMOVE_DIR:-/root/budget-datamove}
copies=${DATAMOVE_RUNCOMMAND_DIR:-/var/lib/waagent/run-command/download}
db=budget

rm -rf "$dir"
rm -f /dev/shm/budget-datamove.*
runuser -u postgres -- psql -X -q -v ON_ERROR_STOP=1 -d postgres -c "ALTER ROLE $db RESET log_min_messages" -c "ALTER ROLE $db RESET log_min_error_statement"

marked() { grep -rlx '# budget-datamove' "$copies" 2>/dev/null || true; }
# Includes this script's own copy, which bash already holds open.
for script in $(marked); do rm -rf "$(dirname "$script")"; done
echo "script copies left: $(marked | wc -l)"

errors=0
for log in ${DATAMOVE_PGLOG:-/var/log/postgresql/postgresql-*-main.log*}; do
  [[ -e $log ]] || continue
  found=$(zcat -f "$log" | grep -cE "$db@$db (ERROR|FATAL|STATEMENT|DETAIL|CONTEXT)" || true)
  errors=$((errors + found))
done
echo "server log error lines from the app's role: $errors"
echo "datamove: cleanup ok"
