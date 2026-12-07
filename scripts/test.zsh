#!/usr/bin/env zsh
# Runs every tests/*.test.zsh. Stops at the first failing file.
emulate -L zsh
setopt err_exit no_unset pipe_fail

typeset -a opt_h
zparseopts -D -E -- h=opt_h
if (( $#opt_h )); then
  print -u2 -- "usage: ${0:t} [-h]   run all tests/*.test.zsh"
  exit 0
fi
for t in ${0:A:h:h}/tests/*.test.zsh(N); do
  print -- "== ${t:t}"
  zsh $t
done
