#!/usr/bin/env zsh
# Points this clone's git at the repository's hooks (.githooks). Idempotent.
# -n: dry run. -h: help.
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
}
main "$@"
