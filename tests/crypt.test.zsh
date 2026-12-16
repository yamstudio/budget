#!/usr/bin/env zsh
# Tests for the encrypted-path guards: scripts/check-crypt.zsh, the -t mode and the encrypted-path rules of scripts/check-no-data.zsh,
# the commit-msg and pre-push hooks, scripts/setup-hooks.zsh (fail closed) and scripts/crypt-unlock.zsh.
# Everything is invented: parser "code" is a line of text, the private term is a made-up word, the key is generated per test run.
# Needs git-crypt; without it the tests say SKIPPED (they do not pretend to pass).
emulate -L zsh
setopt err_exit no_unset pipe_fail

if ! command -v git-crypt >/dev/null 2>&1; then
  print -- "SKIPPED crypt tests: git-crypt is not installed"
  exit 0
fi

typeset -g root=${0:A:h:h}
typeset -gi failures=0 total=0
typeset -ga trash=()
typeset -g origin key out
typeset -g term_file zero=0000000000000000000000000000000000000000
# The machine's real lists must not decide a test; one invented term does.
export BUDGET_PRIVATE_TERMS=/nonexistent
export GIT_AUTHOR_NAME=tester GIT_AUTHOR_EMAIL=tester@example.invalid GIT_COMMITTER_NAME=tester GIT_COMMITTER_EMAIL=tester@example.invalid
trap 'rm -rf -- $trash' EXIT

tmp() { local d; d="$(mktemp -d)"; trash+=( $d ); print -r -- $d }

check() {  # check <expect pass|fail> <description> <command...>
  local expect=$1 desc=$2; shift 2
  local rc=0
  total+=1
  out="$("$@" 2>&1)" || rc=$?
  if [[ $expect == pass && $rc -eq 0 ]] || [[ $expect == fail && $rc -ne 0 ]]; then
    print -- "ok   $desc"
  else
    print -- "FAIL $desc (expected $expect, exit $rc)"
    failures+=1
  fi
}

# One origin repository: the tooling, two invented encrypted files, a key file.
d=$(tmp); origin=$d/origin; key=$d/test.key
mkdir -p $origin; builtin cd $origin
git init -q -b master .
git-crypt init >/dev/null 2>&1
mkdir -p scripts .githooks loaders/src loaders/tests loaders/docs
cp $root/scripts/{check-no-data,check-crypt,setup-hooks,crypt-unlock}.zsh scripts/
cp $root/.githooks/{pre-commit,commit-msg,pre-push} .githooks/
print -r -- '* text=auto eol=lf' > .gitattributes
print -r -- 'loaders/src/** filter=git-crypt diff=git-crypt' >> .gitattributes
print -r -- 'loaders/tests/** filter=git-crypt diff=git-crypt' >> .gitattributes
print -r -- 'loaders/docs/** filter=git-crypt diff=git-crypt' >> .gitattributes
print -r -- 'invented parser line' > loaders/src/institution1.py
print -r -- 'invented test line' > loaders/tests/test_institution1.py
print -r -- 'invented note' > loaders/docs/findings.md
print -r -- 'invented readme' > README.md
git add -A
git commit -q -m 'invented origin'
git-crypt export-key $key
chmod 600 $key
print -r -- zebracorp > $d/terms; term_file=$d/terms

clone() {  # clone <locked|unlocked> -> prints the new clone's path
  local c; c=$(tmp)/c
  git clone -q $origin $c
  builtin cd $c
  [[ $1 == unlocked ]] && git-crypt unlock $key >/dev/null 2>&1
  print -r -- $c
}
guard() { $root/scripts/check-crypt.zsh "$@"; }
data()  { $root/scripts/check-no-data.zsh "$@"; }

# --- a repository with no encrypted paths: the guard stays out of the way
d=$(tmp); builtin cd $d; git init -q -b master .; print -r -- hi > README.md; git add README.md; git commit -q -m x
check pass "no loaders directory: nothing to check (staged)" guard
check pass "no loaders directory: nothing to check (-a)" guard -a

# --- the good case, in the origin and in an unlocked clone
builtin cd $origin
check pass "ciphertext with allowed names (-a)" guard -a
check pass "ciphertext with allowed names (every commit)" guard -r HEAD
c=$(clone unlocked); builtin cd $c
check pass "unlocked clone: the files read as plaintext" test "$(<loaders/src/institution1.py)" = 'invented parser line'
check pass "unlocked clone: still ciphertext in the commit" guard -a

# --- plaintext under an encrypted path (a clone that was never unlocked, default settings)
c=$(clone locked); builtin cd $c
print -r -- 'invented plaintext edit' > loaders/src/institution1.py
git add loaders/src/institution1.py
check fail "plaintext staged under an encrypted path" guard
git commit -q --no-verify -m 'invented'
check fail "plaintext in a commit (range)" guard -r 'HEAD~1..HEAD'
print -r -- 'invented plaintext note' > loaders/docs/findings.md; git add loaders/docs/findings.md
check fail "a plaintext note staged under loaders/docs" guard
check fail "plaintext in a commit: the pre-push hook refuses" zsh -c "print -r -- 'refs/heads/x $(git rev-parse HEAD) refs/heads/x $zero' | $c/.githooks/pre-push"

# --- the same clone with the fail-closed settings: the add itself fails
c=$(clone locked); builtin cd $c
$root/scripts/setup-hooks.zsh >/dev/null
print -r -- 'invented plaintext edit' > loaders/src/institution1.py
check fail "locked clone with fail-closed settings: staging plaintext is refused" git add loaders/src/institution1.py
check pass "locked clone: nothing was staged" test -z "$(git diff --cached --name-only)"
git checkout -q -- loaders/src/institution1.py 2>/dev/null || true
check pass "unlock script: removes the fail-closed settings and unlocks" $c/scripts/crypt-unlock.zsh $key
check pass "after the unlock the file reads as plaintext" test "$(<loaders/src/institution1.py)" = 'invented parser line'
print -r -- 'invented change' > loaders/src/institution1.py
check pass "unlocked clone, hooks on: an edit commits (ciphertext, allowed name)" zsh -c 'git add loaders/src/institution1.py && git commit -q -m "invented change"'
check pass "the committed blob is ciphertext" guard -r 'HEAD~1..HEAD'
chmod 644 $key
check fail "unlock script: a key file readable by others is refused" $c/scripts/crypt-unlock.zsh $key
chmod 600 $key

# --- names, file types, attributes, stray files, GPG mode
c=$(clone unlocked); builtin cd $c
print -r -- 'x' > loaders/src/example_bank.py; git add loaders/src/example_bank.py
check fail "a name that is not on the allowlist" guard
git reset -q; rm loaders/src/example_bank.py
print -r -- 'x' > loaders/src/institution2_notes.py; git add loaders/src/institution2_notes.py
check fail "an institution name with a suffix that is not allowed" guard
git reset -q; rm loaders/src/institution2_notes.py
print -r -- 'x' > loaders/src/institution2_parser.py; git add loaders/src/institution2_parser.py
check pass "an institution name with an allowed suffix" guard
git reset -q; rm loaders/src/institution2_parser.py
print -r -- 'x' > loaders/src/registry.py; git add loaders/src/registry.py
check pass "the generic name registry (the institution mapping file) is allowed" guard
git reset -q; rm loaders/src/registry.py
print -r -- 'x' > loaders/docs/institution4.md; git add loaders/docs/institution4.md
check pass "a docs note named after an institution number is allowed" guard
git reset -q; rm loaders/docs/institution4.md
print -r -- 'x' > loaders/docs/example_bank.md; git add loaders/docs/example_bank.md
check fail "a docs note with a name that is not on the allowlist" guard
git reset -q; rm loaders/docs/example_bank.md
print -r -- 'x' > loaders/docs/findings.py; git add loaders/docs/findings.py
check fail "a .py file under docs" guard
git reset -q; rm loaders/docs/findings.py
print -r -- 'x' > loaders/src/institution1.txt; git add loaders/src/institution1.txt
check fail "a file that is not .py under the encrypted paths" guard
git reset -q; rm loaders/src/institution1.txt
print -r -- 'x' > loaders/notes.py; git add loaders/notes.py
check fail "a stray file under loaders/ outside src and tests" guard
git reset -q; rm loaders/notes.py
print -r -- '[project]' > loaders/pyproject.toml; git add loaders/pyproject.toml
check pass "pyproject.toml may stay plain" guard
git reset -q; rm loaders/pyproject.toml
mkdir -p .git-crypt/keys/default/0; print -r -- 'x' > .git-crypt/keys/default/0/FAKE.gpg; git add -f .git-crypt/keys/default/0/FAKE.gpg
check fail "a .git-crypt directory (GPG mode) is refused" guard
git reset -q; rm -rf .git-crypt
grep -v 'loaders/docs' .gitattributes > .gitattributes.new; mv .gitattributes.new .gitattributes
git add .gitattributes
check fail "an attributes file that no longer protects loaders/docs" guard

# --- private terms: messages, ref names, file names, and the encrypted content that is NOT scanned
export BUDGET_PRIVATE_TERMS=$term_file
c=$(clone unlocked); builtin cd $c
check fail "a private term in a message (-t)" zsh -c "print -r -- 'add zebracorp parser' | $root/scripts/check-no-data.zsh -t"
check pass "a message without one (-t)" zsh -c "print -r -- 'add a parser' | $root/scripts/check-no-data.zsh -t"
print -r -- 'x' > zebracorp.txt; git add zebracorp.txt
check fail "a private term in a file name" data
git reset -q; rm zebracorp.txt
print -r -- 'a real name: zebracorp' > loaders/src/institution1.py; git add loaders/src/institution1.py
check pass "encrypted content may hold the term (the guard reads ciphertext, not the plaintext git would show)" data
check pass "and it is stored as ciphertext" guard
git reset -q; git checkout -q -- loaders/src/institution1.py
print -r -- 'a real name: zebracorp' > README.md; git add README.md
check fail "the same term in a plain file is blocked" data
git reset -q; git checkout -q -- README.md
git config --local core.hooksPath .githooks
print -r -- 'invented' > loaders/src/institution3.py; git add loaders/src/institution3.py
check fail "commit-msg hook: a private term in the message stops the commit" git commit -q -m 'add zebracorp parser'
check pass "commit-msg hook: a clean message commits" git commit -q -m 'add a parser'
sha=$(git rev-parse HEAD)
check pass "pre-push hook: clean commits and ref pass" zsh -c "print -r -- 'refs/heads/feature $sha refs/heads/feature $zero' | $c/.githooks/pre-push"
check fail "pre-push hook: a private term in the branch name stops the push" zsh -c "print -r -- 'refs/heads/zebracorp $sha refs/heads/zebracorp $zero' | $c/.githooks/pre-push"
git commit -q --no-verify --allow-empty -m 'about zebracorp'
sha=$(git rev-parse HEAD)
check fail "pre-push hook: a private term in a commit message (hooks were skipped at commit time) stops the push" zsh -c "print -r -- 'refs/heads/feature $sha refs/heads/feature $zero' | $c/.githooks/pre-push"

print -- "$((total - failures))/$total passed"
(( failures == 0 ))
