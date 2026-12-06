#!/bin/bash
# budget-datamove
# Runs as root on the platform host. Prints one hash over every row of every table, for comparing before and after a restore.
set -euo pipefail
db=budget
rows() { runuser -u "$db" -- psql -X -qAt -v ON_ERROR_STOP=1 -h /var/run/postgresql -d "$db" -c "COPY (SELECT * FROM \"$1\" ORDER BY 1) TO STDOUT"; }
hash=$(for table in ExpenseCategory IncomeCategory IncomeSource PaymentMethod Vendor Expense Income Budget; do
  echo "== $table"
  rows "$table"
done | sha256sum | cut -d' ' -f1)
echo "fingerprint: $hash"
echo "datamove: fingerprint ok"
