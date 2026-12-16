#!/usr/bin/env zsh
# Guards the encrypted part of the repository (git-crypt, key file mode). It never needs the key: a git-crypt blob starts with
# NUL GITCRYPT NUL, so "is this ciphertext" can be answered by anyone, including CI.
#
# Under loaders/src/, loaders/tests/ and loaders/docs/ (the encrypted paths) every file must be:
#   - ciphertext (one plaintext blob in a public repository stays public for good, in every later clone),
#   - a .py file (a .md file under docs/) whose directory and file names come from an allowlist (file names are NOT encrypted: institution<N> and
#     a few generic words, never an institution's name).
# Also required: .gitattributes marks both paths for git-crypt (the protected set cannot shrink silently); only a few plain files may sit
# directly under loaders/ (pyproject.toml, pdm.lock, README.md); and no .git-crypt/ directory is tracked: that directory holds a key
# wrapped for a GPG user, and published it opens every commit for as long as the wrapping holds. Key file mode has none.
#
# Default: the staged index (pre-commit). -r <range>: every commit of a git revision range, given as one argument, e.g. "a..b" or
# "<sha> --not --remotes" (pre-push, CI). -a: everything tracked at HEAD. -h: help. Prints paths and reasons, never content.
main() {
  emulate -L zsh
  setopt err_exit no_unset pipe_fail extended_glob

  typeset -a opt_h opt_a opt_r bad
  zparseopts -D -E -- h=opt_h a=opt_a r:=opt_r
  if (( $#opt_h )); then
    print -u2 -- "usage: ${0:t} [-a | -r <revision range>] [-h]"
    print -u2 -- "  checks the encrypted paths: ciphertext only, allowed names, attributes, no .git-crypt directory"
    return 0
  fi
  if ! git rev-parse --git-dir >/dev/null 2>&1; then
    print -u2 -- "check-crypt: not inside a git repository"
    return 2
  fi
  cd "$(git rev-parse --show-toplevel)"

  local magic='00 47 49 54 43 52 59 50 54 00'
  local institution='institution[0-9]+(_(parser|layout|helpers|rows|text|csv|pdf|[0-9]+))*'
  local generic='(__init__|conftest|common|bundle|schema|reader|checks|cli|registry)'
  local name_re="^(${institution}|test_${institution}|${generic}|test_${generic})\$"
  local docs_re="^(${institution}|findings|notes|layouts)\$"
  typeset -a plain_ok=( pyproject.toml pdm.lock README.md )
  typeset -a required=(
    'loaders/src/** filter=git-crypt diff=git-crypt'
    'loaders/tests/** filter=git-crypt diff=git-crypt'
    'loaders/docs/** filter=git-crypt diff=git-crypt'
  )
  typeset -A judged

  is_cipher() {  # is_cipher <blob>
    local size
    size="$(git cat-file -s $1)"
    (( size == 0 )) && return 0                       # git-crypt leaves an empty file empty
    [[ "$(git cat-file blob $1 | head -c 10 | od -An -tx1 | tr -s ' ' | sed -e 's/^ //' -e 's/ $//')" == $magic ]]
  }

  check_entries() {  # reads "<blob>\t<path>" lines of one tree
    local sha entry rest part stem any=0 attr=
    typeset -a parts
    while IFS=$'\t' read -r sha entry; do
      case $entry in
        .git-crypt|.git-crypt/*)
          bad+=( "$entry: a .git-crypt directory is tracked; only key file mode is allowed (a wrapped key in a public repository opens all history)" ) ;;
        .gitattributes)
          attr=$sha
          if is_cipher $sha && [[ $(git cat-file -s $sha) != 0 ]]; then bad+=( ".gitattributes: is encrypted (git-crypt needs it in the clear)" ); fi ;;
        loaders/docs/*)
          any=1
          [[ -n ${judged[$sha:$entry]-} ]] && continue
          judged[$sha:$entry]=1
          is_cipher $sha || bad+=( "$entry: under an encrypted path but not ciphertext" )
          [[ $entry == *.md ]] || bad+=( "$entry: only .md files may sit under loaders/docs" )
          rest=${entry#loaders/docs/}
          parts=( ${(s:/:)rest} )
          for part in $parts; do
            stem=${part%.md}
            [[ $stem =~ $docs_re ]] || { bad+=( "$entry: the name '$stem' is not on the allowlist (institution<N>, findings, notes or layouts; names are not encrypted)" ); break }
          done ;;
        loaders/src/*|loaders/tests/*)
          any=1
          [[ -n ${judged[$sha:$entry]-} ]] && continue
          judged[$sha:$entry]=1
          is_cipher $sha || bad+=( "$entry: under an encrypted path but not ciphertext" )
          [[ $entry == *.py ]] || bad+=( "$entry: only .py files may sit under the encrypted paths" )
          rest=${entry#loaders/}; rest=${rest#*/}      # relative to src/ or tests/
          parts=( ${(s:/:)rest} )
          for part in $parts; do
            stem=${part%.py}
            [[ $stem =~ $name_re ]] || { bad+=( "$entry: the name '$stem' is not on the allowlist (institution<N> or a generic word; names are not encrypted)" ); break }
          done ;;
        loaders/*)
          (( ${plain_ok[(Ie)${entry#loaders/}]} )) || bad+=( "$entry: under loaders/ but outside src/ and tests/ (only ${(j:, :)plain_ok} may be plain)" ) ;;
      esac
    done
    if (( any )); then
      local line
      for line in $required; do
        { [[ -n $attr ]] && git cat-file blob $attr | grep -qxF -- $line } || bad+=( ".gitattributes: missing the line '$line'" )
      done
    fi
  }

  local c
  if (( $#opt_r )); then
    for c in ${(f)"$(git rev-list --reverse ${=opt_r[2]})"}; do
      git -c core.quotepath=off ls-tree -r $c | sed -E 's/^[0-9]+ [a-z]+ ([0-9a-f]+)\t/\1\t/' | check_entries
    done
  elif (( $#opt_a )); then
    git -c core.quotepath=off ls-tree -r HEAD | sed -E 's/^[0-9]+ [a-z]+ ([0-9a-f]+)\t/\1\t/' | check_entries
  else
    git -c core.quotepath=off ls-files -s | sed -E 's/^[0-9]+ ([0-9a-f]+) [0-9]\t/\1\t/' | check_entries
  fi

  if (( $#bad )); then
    print -u2 -- "check-crypt: blocked. The encrypted part of a public repository must be ciphertext and carry no institution names."
    print -u2 -- "  ${(Fu)bad}"
    print -u2 -- "Fix it (set up the clone with scripts/setup-hooks.zsh, unlock with scripts/crypt-unlock.zsh). Do not bypass this check."
    return 1
  fi
}
main "$@"
