#!/usr/bin/env zsh
# Blocks commits that look like they contain real financial data or secrets.
# Default: checks what is staged. -a: checks every tracked file. -t: checks the text on standard input (a commit message, a pull
# request title or body, a branch name) against the same rules and lists. -h: help.
# Files under the encrypted paths (git-crypt) are not read here: when the clone is unlocked git would show their plaintext, which
# legitimately holds real names. scripts/check-crypt.zsh checks those instead (ciphertext only, allowed file names). Their NAMES are checked.
# It never prints matched content, only the file and the reason. It cannot recognise a real vendor name or amount unless
# listed: fixtures and examples are still invented by hand.
#
# Real names (resource, account and host names, the domain, ids) cannot be written here, so they are read from lists
# outside the repository, one term per line, matched case-insensitively: ~/.config/budget/private-terms (this app's) and
# ~/.config/union/private-terms (the platform's), when present. BUDGET_PRIVATE_TERMS names other files (colon separated).
# A term matches anywhere, inside longer words too. Written as word:<term> it matches only as a whole word, for short
# names that ordinary words contain.
# CI has no such list, so the hook on this machine is the check that knows them.
main() {
  emulate -L zsh
  setopt err_exit no_unset pipe_fail extended_glob

  typeset -a opt_h opt_a opt_t files bad
  zparseopts -D -E -- h=opt_h a=opt_a t=opt_t
  if (( $#opt_h )); then
    print -u2 -- "usage: ${0:t} [-a | -t] [-h]"
    print -u2 -- "  checks staged changes (or all tracked files with -a, or the text on standard input with -t) for data and secret patterns"
    return 0
  fi
  if ! git rev-parse --git-dir >/dev/null 2>&1; then
    print -u2 -- "check-no-data: not inside a git repository"
    return 2
  fi
  cd "$(git rev-parse --show-toplevel)"

  if (( $#opt_t )); then
    files=( '(text)' )
  elif (( $#opt_a )); then
    files=( ${(f)"$(git -c core.quotepath=off ls-files)"} )
  else
    files=( ${(f)"$(git -c core.quotepath=off diff --cached --name-only --diff-filter=ACMR)"} )
  fi

  local config=${XDG_CONFIG_HOME:-$HOME/.config} terms_file term
  typeset -a terms terms_files
  terms_files=( ${(s.:.)BUDGET_PRIVATE_TERMS:-$config/budget/private-terms:$config/union/private-terms} )
  for terms_file in $terms_files; do
    if [[ -r $terms_file ]]; then
      terms+=( ${(f)"$(grep -v -e '^[[:space:]]*#' -e '^[[:space:]]*$' -- $terms_file || true)"} )
    fi
  done

  # This repository's own public names: the platform's list holds them, because the platform's repository may not.
  terms=( ${terms:#(#i)(belfast|budget|yamstudio)} )

  # Path rules: regex (matched against the lower-cased path), reason.
  typeset -a path_rules=(
    '(^|/)\.env(\.[^/]*)?$'                          'environment file'
    '\.(pem|pfx|p12|key|kdbx)$'                      'key or certificate file'
    '(^|/)(export|exports|backup|backups)/'          'export or backup directory'
    '\.(csv|tsv|xls|xlsx|ods|ofx|qfx|qif|pdf)$'      'looks like a statement or spreadsheet export'
    '\.(sql|dump|bak|bacpac|db|sqlite|sqlite3)$'     'database dump or file'
    '\.tfvars$'                                      'Terraform variables file (environment-specific values)'
    '(^|/)backend\.hcl$'                             'Terraform backend config (environment-specific names)'
    '\.tfstate(\.[^/]*)?$'                           'Terraform state'
    '(^|/)\.terraform/'                              'Terraform working directory'
  )
  # Content rules: grep flags, regex, reason. Matched lines are never printed.
  typeset -a content_rules=(
    '-E'  'eyJ[A-Za-z0-9_-]{10,}\.eyJ[A-Za-z0-9_-]{10,}'  'looks like a JWT or access token'
    '-E'  '[Bb]earer[[:space:]]+[A-Za-z0-9._~+/=-]{20,}'  'looks like a bearer token'
    '-iE' '(tenant|client|subscription).*[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}' 'tenant, client or subscription id'
    # A value that starts with $ is a variable, not a password.
    '-E'  '(Password|Pwd)=[^$;"[:space:]][^;"[:space:]]{3,}'  'looks like a connection string password'
    '-E'  '-----BEGIN [A-Z ]*PRIVATE KEY-----'            'private key'
    '-E'  '(AccountKey|SharedAccessSignature|sig)=[A-Za-z0-9%+/=]{20,}' 'looks like a storage key or SAS'
    '-iE' '/subscriptions/[0-9a-f]{8}-'                   'Azure resource id'
    '-iE' '[A-Za-z0-9-]+\.(database\.windows|azurewebsites|blob\.core\.windows|vault\.azure|cloudapp\.azure)\.(net|com)' 'names an Azure host'
  )

  local f text i
  typeset -a match
  for f in $files; do
    for (( i = 1; i <= $#path_rules; i += 2 )); do
      if [[ ${f:l} =~ ${path_rules[i]} && $f != *.example ]]; then
        bad+=( "$f: ${path_rules[i+1]}" )
      fi
    done

    # A file name that holds a private term (names are public even when the content is encrypted).
    for term in $terms; do
      match=( -qiF )
      [[ $term == word:?* ]] && match=( -qiwF )
      if print -r -- $f | grep $match -- ${term#word:}; then
        bad+=( "$f: the file name contains a term from a private-terms list" )
        break
      fi
    done

    # Encrypted paths: the content is not read here (see the header); scripts/check-crypt.zsh checks them.
    if [[ $f != '(text)' && "$(git check-attr filter -- $f 2>/dev/null)" == *': filter: git-crypt' ]]; then
      continue
    fi

    # The guard and its tests necessarily contain the patterns.
    if [[ $f == scripts/check-no-data.zsh || $f == tests/guard.test.zsh ]]; then
      continue
    fi
    if (( $#opt_t )); then
      text="$(cat)"
    elif (( $#opt_a )); then
      text="$(grep -I '' -- $f 2>/dev/null || true)"
    else
      text="$(git diff --cached -U0 --no-color -- $f | grep '^+' | grep -v '^+++ ' || true)"
    fi
    [[ -n $text ]] || continue

    for (( i = 1; i <= $#content_rules; i += 3 )); do
      if print -r -- $text | grep ${content_rules[i]} -q -- ${content_rules[i+1]}; then
        # Placeholder all-zero ids are fine.
        if [[ ${content_rules[i+2]} == 'tenant, client or subscription id' ]]; then
          if ! print -r -- $text | grep -iE -- ${content_rules[i+1]} | grep -qvE '0{8}-0{4}-0{4}-0{4}-0{12}'; then
            continue
          fi
        fi
        bad+=( "$f: ${content_rules[i+2]}" )
      fi
    done

    # E-mail addresses, except the bot and no-reply addresses and example domains. Lock files carry package authors'.
    if [[ ${f:t} != (package-lock.json|.terraform.lock.hcl) ]] \
        && print -r -- $text | grep -oE '[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}' \
        | grep -qvE '@(example\.[a-z]+|users\.noreply\.github\.com|anthropic\.com)$'; then
      bad+=( "$f: contains an e-mail address" )
    fi

    for term in $terms; do
      match=( -qiF )
      [[ $term == word:?* ]] && match=( -qiwF )
      if print -r -- $text | grep $match -- ${term#word:}; then
        bad+=( "$f: contains a term from a private-terms list" )
        break
      fi
    done
  done

  if (( $#bad )); then
    print -u2 -- "check-no-data: blocked. This repository is public; real financial data and secrets must never be committed."
    print -u2 -- "  ${(F)bad}"
    print -u2 -- "Fix the files (use invented examples). Do not bypass this check."
    return 1
  fi
}
main "$@"
