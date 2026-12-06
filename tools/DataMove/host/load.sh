#!/bin/bash
# budget-datamove
# Runs as root on the platform host. Fetches the encrypted script with the host's own identity (no storage token exists),
# decrypts it and runs it as the app's own role, which is no superuser. Prints a verdict only, never data.
# The caller sets DATAMOVE_SHA256, and DATAMOVE_BLOB_URL unless payload.cms is already in place.
set -euo pipefail
umask 077
dir=${DATAMOVE_DIR:-/root/budget-datamove}
db=budget
pglog=${DATAMOVE_PGLOG:-$(ls -1 /var/log/postgresql/postgresql-*-main.log | tail -1)}
payload=$dir/payload.cms

[[ -s $dir/key.pem ]] || { echo "load: no key on this host (run prepare first)"; exit 1; }

if [[ -n ${DATAMOVE_BLOB_URL:-} ]]; then
  imds='http://169.254.169.254/metadata/identity/oauth2/token?api-version=2018-02-01&resource=https%3A%2F%2Fstorage.azure.com%2F'
  code=000
  # A new role assignment takes minutes to take effect.
  for _ in $(seq 1 20); do
    token=$(curl -fsS --max-time 10 -H 'Metadata: true' "$imds" | sed -n 's/.*"access_token" *: *"\([^"]*\)".*/\1/p')
    code=$(printf 'Authorization: Bearer %s\nx-ms-version: 2023-11-03\n' "$token" | curl -sS --max-time 60 -H @- -o "$payload" -w '%{http_code}' "$DATAMOVE_BLOB_URL") || code=000
    [[ $code == 200 ]] && break
    sleep 15
  done
  unset token
  [[ $code == 200 ]] || { echo "load: download failed (HTTP $code)"; exit 1; }
fi
echo "$DATAMOVE_SHA256  $payload" | sha256sum --check --status || { echo "load: the payload is not the one that was packaged"; exit 1; }

# The plaintext lives in memory only, and only until this script ends.
plain=$(mktemp /dev/shm/budget-datamove.XXXXXX)
admin() { runuser -u postgres -- psql -X -q -v ON_ERROR_STOP=1 -d postgres -c "$1"; }
restore() {
  rm -f "$plain"
  admin "ALTER ROLE $db RESET log_min_messages" && admin "ALTER ROLE $db RESET log_min_error_statement" || echo "load: WARNING, the role's log settings were not reset"
}
trap restore EXIT
openssl cms -decrypt -binary -inform DER -inkey "$dir/key.pem" -recip "$dir/cert.pem" -in "$payload" -out "$plain" 2>/dev/null \
  || { echo "load: decryption failed"; exit 1; }

# A failed statement would be written to the server log with rows in it. Only a superuser setting on the role stops that.
admin "ALTER ROLE $db SET log_min_messages = 'panic'"
admin "ALTER ROLE $db SET log_min_error_statement = 'panic'"
before=$(stat -c %s "$pglog")

status=0
runuser -u "$db" -- psql -X -q -v ON_ERROR_STOP=1 -v VERBOSITY=sqlstate -h /var/run/postgresql -d "$db" -f - \
  <"$plain" >"$dir/psql.out" 2>"$dir/psql.err" || status=$?

# grep -c prints 0 and fails when nothing matches.
echo "server log lines from the app's role during the load: $(tail -c +$((before + 1)) "$pglog" | grep -c "$db@$db" || true)"

if [[ $status == 0 ]] && grep -qx datamove-committed "$dir/psql.out"; then
  echo "load: match (committed)"
  echo "datamove: load ok"
  exit 0
fi
code=$(sed -n 's/.*ERROR:  \([0-9A-Z]\{5\}\).*/\1/p' "$dir/psql.err" | head -1)
case $code in
  BM001) echo "load: refused, the target is not empty" ;;
  BM002) echo "load: MISMATCH, nothing committed" ;;
  BM003) echo "load: an id sequence is behind its table, nothing committed" ;;
  BM004) echo "load: refused, the schema is not the one the data was packaged for" ;;
  *) echo "load: failed, nothing committed (SQLSTATE ${code:-unknown})" ;;
esac
exit 1
