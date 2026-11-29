#!/bin/sh
# For every scenario in lab.sh's list, print the mode it runs in; flag prefixed families that fall to the default.
cd "$(dirname "$0")/.."
eval "$(sed -n '/^mode_of() {/,/^}/p' lab.sh)"
for s in $(sed -n 's/^for s in \${@:-\(.*\)}; do$/\1/p' lab.sh); do
  m=$(mode_of "$s"); echo "$s $m"
done
