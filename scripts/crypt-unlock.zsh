#!/usr/bin/env zsh
# Unlocks this clone with the git-crypt key file: scripts/crypt-unlock.zsh <key file>. -h: help.
# A locked clone has git-crypt's filters set to fail closed (scripts/setup-hooks.zsh): a plaintext edit cannot be committed by mistake. Those
# settings are removed here, git-crypt puts its own in place, and if the unlock fails the clone is locked down again.
main() {
  emulate -L zsh
  setopt err_exit no_unset pipe_fail

  typeset -a opt_h
  zparseopts -D -E -- h=opt_h
  if (( $#opt_h || $# != 1 )); then
    print -u2 -- "usage: ${0:t} <key file>"
    print -u2 -- "  unlocks the encrypted part of this clone with a git-crypt key file (key file mode only)"
    return $(( $#opt_h ? 0 : 2 ))
  fi
  local key=$1
  [[ -r $key ]] || { print -u2 -- "crypt-unlock: cannot read the key file"; return 2 }
  if [[ -n "$(find $key -perm /077 2>/dev/null)" ]]; then
    print -u2 -- "crypt-unlock: the key file is readable by others; run chmod 600 on it"
    return 2
  fi
  cd "$(git rev-parse --show-toplevel)"
  local setting
  for setting in filter.git-crypt.required filter.git-crypt.clean filter.git-crypt.smudge diff.git-crypt.textconv; do
    git config --local --unset $setting 2>/dev/null || true
  done
  if ! git-crypt unlock $key; then
    ${0:A:h}/setup-hooks.zsh >/dev/null
    print -u2 -- "crypt-unlock: the unlock failed; the clone is locked down again"
    return 1
  fi
  print -- "unlocked"
}
main "$@"
