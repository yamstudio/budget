#!/usr/bin/env zsh
# Rehearses the whole move on SYNTHETIC data only: a throwaway SQL Server container with the old schema and made-up rows
# -> export -> import into a throwaway Postgres database on the local dev server -> verify. Needs scripts/dev-db.zsh up.
# Passwords are generated per run and never printed. Nothing here touches any real database.
set -euo pipefail
cd ${0:A:h}/../..
set -a; source ${XDG_CONFIG_HOME:-$HOME/.config}/budget-dev/db.env; set +a

NAME=budget-rehearse-sql
PORT=14334
work="$(mktemp -d)"            # outside the repo
pw="$(head -c 24 /dev/urandom | base64 | tr -dc 'A-Za-z0-9')aA1"
cleanup() {
  podman rm -f $NAME >/dev/null 2>&1 || true
  podman exec budget-dev-pg psql -U postgres -c "DROP DATABASE IF EXISTS \"Rehearse_$$\" WITH (FORCE)" >/dev/null 2>&1 || true
  rm -rf $work
}
trap cleanup EXIT

podman run -d --name $NAME -p 127.0.0.1:$PORT:1433 -e ACCEPT_EULA=Y -e MSSQL_SA_PASSWORD=$pw mcr.microsoft.com/mssql/server:2022-latest >/dev/null
for i in {1..90}; do [[ "$(podman logs $NAME 2>&1)" == *"ready for client connections"* ]] && break; sleep 2; done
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
target="${ConnectionStrings__BudgetDbConnection/Database=Budget;/Database=Rehearse_$$;}"
file=$work/export.json

dotnet run --project tools/DataMove -- export $file
[[ "$(stat -c %a $file)" == 600 ]] || { print -u2 "export file is not mode 600"; exit 1; }
ConnectionStrings__BudgetDbConnection=$target dotnet run --project tools/DataMove -- import $file
ConnectionStrings__BudgetDbConnection=$target dotnet run --project tools/DataMove -- verify $file
print "Rehearsal passed."
