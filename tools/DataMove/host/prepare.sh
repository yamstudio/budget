#!/bin/bash
# budget-datamove
# Runs as root on the platform host (az vm run-command). Makes a one-time key pair whose private half never leaves the host,
# prints the public certificate, and says whether the database is ready for the load. The host has no zsh, hence bash.
set -euo pipefail
umask 077
dir=${DATAMOVE_DIR:-/root/budget-datamove}
db=budget

mkdir -p "$dir"
if [[ ! -s $dir/key.pem || ! -s $dir/cert.pem ]]; then
  openssl req -x509 -newkey rsa:3072 -nodes -days 7 -subj /CN=budget-datamove -keyout "$dir/key.pem" -out "$dir/cert.pem" 2>/dev/null
fi

query() { runuser -u "$db" -- psql -X -qAt -v ON_ERROR_STOP=1 -h /var/run/postgresql -d "$db" -c "$1"; }
rows=$(query 'SELECT (SELECT count(*) FROM "Expense") + (SELECT count(*) FROM "Income") + (SELECT count(*) FROM "Budget") + (SELECT count(*) FROM "Vendor")
  + (SELECT count(*) FROM "ExpenseCategory") + (SELECT count(*) FROM "IncomeCategory") + (SELECT count(*) FROM "IncomeSource") + (SELECT count(*) FROM "PaymentMethod")')
if [[ $rows == 0 ]]; then echo "target empty: yes"; else echo "target empty: no"; fi
echo "server: $(query 'SHOW server_version' | cut -d' ' -f1)"
cat "$dir/cert.pem"
echo "datamove: prepare ok"
