#!/usr/bin/env zsh
# Rehearses the whole move on SYNTHETIC data only: a throwaway SQL Server container with the old schema and made-up rows ->
# move.zsh package -> the host scripts in a throwaway "host" container (Postgres 17, peer authentication, the load running as a
# role that is no superuser). Also checks the refusals. The Azure steps (upload, download, run-command) are not rehearsed.
# Passwords are generated per run and never printed. Nothing here touches any real database or cloud resource.
set -euo pipefail
cd ${0:A:h}/../..

NAME=budget-rehearse-sql
HOST=budget-rehearse-host
PORT=14334
work="$(mktemp -d)"            # outside the repo
export DATAMOVE_WORK=$work/move
pw="$(head -c 24 /dev/urandom | base64 | tr -dc 'A-Za-z0-9')aA1"
cleanup() {
  podman rm -f $NAME $HOST >/dev/null 2>&1 || true
  rm -rf $work
}
trap cleanup EXIT
fail() { print -u2 -- "REHEARSAL FAILED: $*"; exit 1 }

podman run -d --name $NAME -p 127.0.0.1:$PORT:1433 -e ACCEPT_EULA=Y -e MSSQL_SA_PASSWORD=$pw mcr.microsoft.com/mssql/server:2022-latest >/dev/null
# It accepts logins a little after it reports being ready, so wait for a login.
for i in {1..90}; do podman exec $NAME /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -P $pw -Q "SELECT 1" >/dev/null 2>&1 && break; sleep 2; done
sql() { podman exec -i $NAME /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -P $pw -b "$@" }

sql -Q "CREATE DATABASE Old"
sql -d Old <<'SQL'
CREATE TABLE ExpenseCategory (ExpenseCategoryID int IDENTITY PRIMARY KEY, DisplayName nvarchar(64) NOT NULL, Description nvarchar(256) NOT NULL, Necessity int NOT NULL);
CREATE TABLE IncomeCategory (IncomeCategoryID int IDENTITY PRIMARY KEY, DisplayName nvarchar(64) NOT NULL, Description nvarchar(256) NOT NULL);
CREATE TABLE IncomeSource (IncomeSourceID int IDENTITY PRIMARY KEY, DisplayName nvarchar(64) NOT NULL, Description nvarchar(256) NOT NULL);
CREATE TABLE PaymentMethod (PaymentMethodID int IDENTITY PRIMARY KEY, DisplayName nvarchar(64) NOT NULL, Description nvarchar(256) NOT NULL);
CREATE TABLE Vendor (VendorID int IDENTITY PRIMARY KEY, DisplayName nvarchar(64) NOT NULL, Description nvarchar(256) NOT NULL, Kind int NOT NULL,
  Address nvarchar(256) NULL, City nvarchar(64) NULL, Region nvarchar(64) NULL, Country nvarchar(64) NULL, Latitude decimal(9,6) NULL, Longitude decimal(9,6) NULL);
CREATE TABLE Expense (ExpenseID int IDENTITY PRIMARY KEY, ExpenseCategoryID int NOT NULL REFERENCES ExpenseCategory, VendorID int NOT NULL REFERENCES Vendor,
  PaymentMethodID int NOT NULL REFERENCES PaymentMethod, Amount decimal(18,2) NOT NULL, Date date NOT NULL, Note nvarchar(512) NULL);
CREATE TABLE Income (IncomeID int IDENTITY PRIMARY KEY, IncomeCategoryID int NOT NULL REFERENCES IncomeCategory, IncomeSourceID int NOT NULL REFERENCES IncomeSource,
  Amount decimal(18,2) NOT NULL, Date date NOT NULL, Note nvarchar(512) NULL);
CREATE TABLE Budget (BudgetID int IDENTITY PRIMARY KEY, ExpenseCategoryID int NOT NULL REFERENCES ExpenseCategory, Month date NOT NULL, Amount decimal(18,2) NOT NULL);

INSERT ExpenseCategory VALUES ('Groceries','g',1), ('Fun','f',2), ('Misc','m',0);
INSERT IncomeCategory VALUES ('Salary','s');
INSERT IncomeSource VALUES ('Employer','e');
INSERT PaymentMethod VALUES ('Card','c');
INSERT Vendor VALUES ('Shop','s',1,'1 Main St','Town',NULL,'XX',12.345678,-98.765432), ('Online','o',2,NULL,NULL,NULL,NULL,NULL,NULL);
INSERT Expense VALUES (1,1,1,10.10,'2030-01-05','n'), (1,2,1,20.20,'2030-01-31',NULL), (2,1,1,0.07,'2030-02-01',N'café ☕'), (3,2,1,-5.50,'2030-02-28',NULL);
INSERT Income VALUES (1,1,1000.50,'2030-01-31',NULL), (1,1,-120.25,'2030-02-15','deduction');
INSERT Budget VALUES (1,'2030-01-01',300), (1,'2030-02-01',310.25), (2,'2030-02-01',50);
SQL

export DATAMOVE_SOURCE="Server=127.0.0.1,$PORT;Database=Old;User Id=sa;Password=$pw;TrustServerCertificate=True"

# The "host": what union gives the app's database, as far as the load depends on it.
podman run -d --name $HOST --tmpfs /var/lib/postgresql/data --tmpfs /var/log/postgresql:mode=1777 -e POSTGRES_HOST_AUTH_METHOD=trust docker.io/library/postgres:17 \
  -c logging_collector=on -c log_directory=/var/log/postgresql -c log_filename=postgresql-17-main.log -c "log_line_prefix=%m [%p] %q%u@%d " >/dev/null
for i in {1..60}; do podman exec $HOST pg_isready -h 127.0.0.1 -U postgres >/dev/null 2>&1 && break; sleep 2; done
as_budget() { podman exec -i $HOST runuser -u budget -- psql -X -qAt -v ON_ERROR_STOP=1 -d budget "$@" }
podman exec $HOST useradd --system --no-create-home budget
podman exec $HOST psql -U postgres -q -c 'CREATE ROLE budget LOGIN' -c 'CREATE DATABASE budget OWNER budget'
podman exec $HOST sh -c 'printf "local all postgres trust\nlocal all all peer\n" > "$PGDATA/pg_hba.conf"'
podman exec $HOST psql -U postgres -qAtc 'SELECT pg_reload_conf()' >/dev/null
dotnet tool restore >/dev/null
ConnectionStrings__BudgetDbConnection="Host=/tmp;Database=unused" dotnet tool run dotnet-ef migrations script --idempotent --project src/WebApi -o $work/schema.sql >/dev/null
sed '1s/^\xEF\xBB\xBF//' $work/schema.sql | as_budget >/dev/null
[[ "$(as_budget -c 'SELECT usesuper FROM pg_user WHERE usename = current_user' 2>/dev/null)" == f ]] || fail "the load role is a superuser"

podman cp tools/DataMove/host $HOST:/datamove-scripts
log=/var/log/postgresql/postgresql-17-main.log
host_run() { local step=$1; shift; podman exec -e DATAMOVE_PGLOG=$log "$@" $HOST bash /datamove-scripts/$step.sh }
mkdir -p -m 700 $DATAMOVE_WORK
host_run prepare > $work/prepare.out
[[ "$(<$work/prepare.out)" == *"target empty: yes"* ]] || fail "prepare did not see an empty target"
sed -n '/BEGIN CERTIFICATE/,/END CERTIFICATE/p' $work/prepare.out > $DATAMOVE_WORK/cert.pem

print -- "-- a failed package leaves no staging server and no plaintext"
DATAMOVE_SOURCE="Server=127.0.0.1,1;Database=Old;User Id=sa;Password=x;Connect Timeout=2" zsh tools/DataMove/move.zsh package >/dev/null 2>&1 && fail "package succeeded without a source"
podman container exists budget-datamove-pg && fail "the staging server was left running"
[[ ! -e $DATAMOVE_WORK/export.json && ! -e $DATAMOVE_WORK/payload.cms ]] || fail "files were left behind"

zsh tools/DataMove/move.zsh package
podman container exists budget-datamove-pg && fail "the staging server was left running"
[[ ! -e $DATAMOVE_WORK/export.json ]] || fail "the plaintext export was left behind"
podman cp $DATAMOVE_WORK/payload.cms $HOST:/root/budget-datamove/payload.cms
sha=$(<$DATAMOVE_WORK/sha256)
load() { host_run load -e DATAMOVE_SHA256=$sha 2>&1 || true }
expect() { local out="$(load)"; print -r -- "$out"; [[ $out == *$1* ]] || fail "expected '$1'" }
empty() { [[ "$(as_budget -c 'SELECT (SELECT count(*) FROM "Expense") + (SELECT count(*) FROM "Vendor")')" == 0 ]] || fail "rows were left behind" }

print -- "-- a row that fails to load: nothing committed, nothing about it in the server log"
as_budget -c 'ALTER TABLE "Expense" ADD CONSTRAINT rehearsal CHECK ("Amount" < 0) NOT VALID'
expect "SQLSTATE 23514"
empty
[[ "$(podman exec $HOST cat $log)" != *"Failing row"* ]] || fail "data reached the server log"
# The control: without the load's setting, the same kind of failure does write the row.
as_budget -c "INSERT INTO \"ExpenseCategory\" (\"DisplayName\", \"Description\", \"Necessity\") VALUES (NULL, 'control', 0)" >/dev/null 2>&1 && fail "the control insert succeeded"
[[ "$(podman exec $HOST cat $log)" == *"Failing row"* ]] || fail "the log check cannot see a leak"
as_budget -c 'ALTER TABLE "Expense" DROP CONSTRAINT rehearsal'

print -- "-- totals that differ: nothing committed"
as_budget -c 'CREATE FUNCTION rehearsal() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN NEW."Amount" := NEW."Amount" + 0.01; RETURN NEW; END $$' \
  -c 'CREATE TRIGGER rehearsal BEFORE INSERT ON "Income" FOR EACH ROW EXECUTE FUNCTION rehearsal()'
expect "MISMATCH"
empty
as_budget -c 'DROP TRIGGER rehearsal ON "Income"' -c 'DROP FUNCTION rehearsal()'

print -- "-- another schema"
as_budget -c "INSERT INTO \"__EFMigrationsHistory\" VALUES ('99999999999999_Later', '0')"
expect "schema is not the one"
as_budget -c "DELETE FROM \"__EFMigrationsHistory\" WHERE \"MigrationId\" = '99999999999999_Later'"

print -- "-- a payload that is not the packaged one"
real=$sha; sha=$(printf '0%.0s' {1..64}); expect "not the one that was packaged"; sha=$real

print -- "-- the real load, then a second one"
expect "datamove: load ok"
first="$(host_run fingerprint)"
expect "the target is not empty"
[[ "$(host_run fingerprint)" == "$first" ]] || fail "the refused load changed the data"

# New rows continue after the loaded ids.
next="$(as_budget -c "INSERT INTO \"Expense\" (\"ExpenseCategoryID\", \"VendorID\", \"PaymentMethodID\", \"Amount\", \"Date\") VALUES (1, 1, 1, 1, '2030-03-01') RETURNING \"ExpenseID\"")"
[[ $next == 5 ]] || fail "the next expense id is not 5"
[[ "$(host_run fingerprint)" != "$first" ]] || fail "the fingerprint did not notice a new row"
[[ "$(podman exec $HOST psql -U postgres -qAtc "SELECT count(*) FROM pg_db_role_setting")" == 0 ]] || fail "the role's log settings were not reset"

print -- "-- cleanup removes this move's script copies and nothing else"
podman exec $HOST sh -c 'mkdir -p /copies/1 /copies/2 && cp /datamove-scripts/load.sh /copies/1/script.sh && echo "echo other" > /copies/2/script.sh'
out="$(host_run cleanup -e DATAMOVE_RUNCOMMAND_DIR=/copies)"
print -r -- "$out"
[[ $out == *"script copies left: 0"* ]] || fail "copies left"
podman exec $HOST sh -c 'test ! -e /copies/1 && test -e /copies/2/script.sh && test ! -e /root/budget-datamove' || fail "cleanup removed the wrong things"
print "Rehearsal passed."
