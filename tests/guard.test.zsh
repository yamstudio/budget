#!/usr/bin/env zsh
# Tests for scripts/check-no-data.zsh. Bad strings are assembled at runtime and
# are invented; nothing here is real data.
emulate -L zsh
setopt err_exit no_unset pipe_fail

typeset -g guard=${0:A:h:h}/scripts/check-no-data.zsh
typeset -gi failures=0 total=0
typeset -ga dirs=()
typeset -g out
# The machine's real lists must not decide a test.
export BUDGET_PRIVATE_TERMS=/nonexistent
trap 'rm -rf -- $dirs' EXIT

fresh_repo() {
  local d
  d="$(mktemp -d)"
  dirs+=( $d )
  builtin cd $d
  git init -q -b master .
}

stage() {  # stage <path> <content>
  mkdir -p -- ${1:h}
  print -r -- "$2" > $1
  git add -- $1
}

run_guard() {  # run_guard [args]; sets $out, returns the guard's status
  local rc=0
  out="$($guard "$@" 2>&1)" || rc=$?
  return $rc
}

check() {  # check <expect pass|fail> <description> [guard args]
  local expect=$1 desc=$2; shift 2
  local rc=0
  total+=1
  run_guard "$@" || rc=$?
  if [[ $expect == pass && $rc -eq 0 ]] || [[ $expect == fail && $rc -eq 1 ]]; then
    print -- "ok   $desc"
  else
    print -- "FAIL $desc (expected $expect, exit $rc)"
    failures+=1
  fi
}

jwt="eyJ""hbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJ""zdWIiOiIxMjM0NTY3ODkwIn0"
fresh_repo; stage README.md "just words"
check pass "clean change"

fresh_repo; stage .env "A=1"
check fail "env file"
fresh_repo; stage .env.example "A="
check pass "env example file"
fresh_repo; stage statement.csv "a,b"
check fail "csv file"
fresh_repo; stage data/Activity.XLSX "x"
check fail "spreadsheet, upper-case extension"
fresh_repo; stage card.qfx "x"
check fail "bank export file"
fresh_repo; stage stub.pdf "x"
check fail "pdf file"
fresh_repo; stage budget.dump "x"
check fail "database dump"
fresh_repo; stage src/activity/exportCsv.ts "export const a = 1"
check pass "source file with a similar name"
fresh_repo; stage exports/a.txt "x"
check fail "exports directory"
fresh_repo; stage key.pem "x"
check fail "key file"
fresh_repo; stage infra/terraform.tfvars "x = 1"
check fail "tfvars file"
fresh_repo; stage infra/terraform.tfvars.example "x = 1"
check pass "tfvars example file"
fresh_repo; stage infra/backend.hcl "x = 1"
check fail "backend.hcl"
fresh_repo; stage infra/backend.hcl.example "x = 1"
check pass "backend.hcl example"
fresh_repo; stage infra/x.tfstate "{}"
check fail "tfstate"
fresh_repo; stage infra/x.tfstate.backup "{}"
check fail "tfstate backup"
fresh_repo; stage infra/.terraform/p.txt "x"
check fail ".terraform directory"
fresh_repo; stage infra/.terraform.lock.hcl "provider"
check pass "provider lock file is committable"

fresh_repo; stage notes.md "token $jwt"
check fail "jwt in content"
fresh_repo; stage notes.md "Authorization: Bearer abcdefghijklmnopqrstuvwxyz0123456789"
check fail "bearer token in content"
fresh_repo; stage notes.md 'tenant id: 11111111-2222-3333-4444-555555555555'
check fail "tenant guid in content"
fresh_repo; stage notes.md 'tenant id: 00000000-0000-0000-0000-000000000000'
check pass "all-zero placeholder guid"
fresh_repo; stage notes.md 'a plain id 11111111-2222-3333-4444-555555555555 with no keyword'
check pass "guid without a tenant/client/subscription keyword"
fresh_repo; stage notes.md 'Server=x;Password=hunter2hunter2;'
check fail "connection string password"
fresh_repo; stage notes.md 'https://example.blob.core.windows.net/images'
check fail "azure storage host name"

fresh_repo; stage notes.md "-----BEGIN ""RSA PRIVATE KEY-----"
check fail "private key"
fresh_repo; stage notes.md 'see /subscriptions/11111111-2222-3333-4444-555555555555/x'
check fail "azure resource id"
fresh_repo; stage notes.md 'myserver.database.windows.net'
check fail "azure host name"
fresh_repo; stage notes.md 'mail someone@somewhere.org'
check fail "e-mail address"
fresh_repo; stage notes.md 'mail someone@example.com'
check pass "example e-mail address"

terms="$(mktemp)"; dirs+=( $terms )
printf '# comment\nSecretStoreName\n' > $terms
export BUDGET_PRIVATE_TERMS=/nonexistent:$terms
fresh_repo; stage a.md "about secretstorename here"
check fail "private term from a later list, case-insensitive"
fresh_repo; stage a.md "nothing"
check pass "private terms present but not matched"
# Nothing but the file and the reason is ever printed, however many files are looked at.
printf 'SecretStoreName\nOtherSecretName\n' > $terms
fresh_repo; stage a.md "secretstorename"; stage b.md "nothing"; stage c.md "nothing"
run_guard -a || true
total+=1
if [[ ${out:l} == *secretstorename* || ${out:l} == *othersecretname* ]]; then
  print -- "FAIL output printed a private term"; failures+=1
else
  print -- "ok   output never prints a private term"
fi
printf 'word:Acme\n' > $terms
fresh_repo; stage a.md "paid at ACME, then left"
check fail "word term as a whole word, case-insensitive"
fresh_repo; stage a.md "the acmeism movement"
check pass "word term inside a longer word"
printf 'Belfast\nbudget\n' > $terms
fresh_repo; stage a.md "Belfast and Budget"
check pass "the repository's own public names are not private"
export BUDGET_PRIVATE_TERMS=/nonexistent

fresh_repo; stage ci.yml 'echo "Database=b;Password=$pw"'
check pass "password taken from a variable"

fresh_repo; stage README.md "ok"; print "A=1" > .env
check pass "unstaged bad file is ignored in staged mode"
fresh_repo; stage README.md "ok"
check pass "-a on a clean tree" -a
fresh_repo; stage .env "A=1"
check fail "-a catches tracked env file" -a

fresh_repo; stage notes.md "token $jwt"
run_guard || true
total+=1
if [[ $out == *$jwt* ]]; then
  print -- "FAIL output leaked the matched content"; failures+=1
else
  print -- "ok   output does not echo matched content"
fi

print -- "$((total - failures))/$total passed"
(( failures == 0 ))
