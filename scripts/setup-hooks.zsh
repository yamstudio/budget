#!/usr/bin/env zsh
# Points this clone's git at the repository's hooks (.githooks) and, in a clone that is not unlocked, sets git-crypt's filters to fail
# closed: without the key a plaintext edit under the encrypted paths would otherwise be committed as plaintext (git-crypt does not stop it).
# Idempotent. -n: dry run. -h: help.
main() {
  emulate -L zsh
  setopt err_exit no_unset pipe_fail

  typeset -a opt_h opt_n
  zparseopts -D -E -- h=opt_h n=opt_n
  if (( $#opt_h )); then
    print -u2 -- "usage: ${0:t} [-n] [-h]"
    print -u2 -- "  sets core.hooksPath to .githooks for this clone (-n: show what would change)"
    return 0
  fi
  cd "$(git rev-parse --show-toplevel)"

  local current
  current="$(git config --local --get core.hooksPath || true)"
  if [[ $current == .githooks ]]; then
    print -- "hooks already configured"
    fail_closed
    return 0
  fi
  if [[ -n $current ]]; then
    print -- "existing core.hooksPath '$current' will be remembered in budget.previous-hooks-path"
    if (( ! $#opt_n )); then
      git config --local budget.previous-hooks-path "$current"
    fi
  fi
  if (( $#opt_n )); then
    print -- "dry run: would set core.hooksPath to .githooks"
    return 0
  fi
  git config --local core.hooksPath .githooks
  print -- "set core.hooksPath to .githooks"
  fail_closed
}

# A clone without the key has no git-crypt key under its git directory. There the clean filter is `false`, so staging a file under
# an encrypted path fails instead of storing plaintext; smudge and textconv pass the bytes through. After an unlock git-crypt's own
# settings are left alone (scripts/crypt-unlock.zsh removes these first).
fail_closed() {
  local gitdir
  gitdir="$(git rev-parse --git-dir)"
  if [[ -e $gitdir/git-crypt/keys/default ]]; then
    print -- "unlocked clone: git-crypt's own filter settings left as they are"
    return 0
  fi
  if (( $#opt_n )); then
    print -- "dry run: would set git-crypt's filters to fail closed (locked clone)"
    return 0
  fi
  git config --local filter.git-crypt.required true
  git config --local filter.git-crypt.clean false
  git config --local filter.git-crypt.smudge cat
  git config --local diff.git-crypt.textconv cat
  print -- "locked clone: git-crypt's filters set to fail closed"
}
main "$@"
