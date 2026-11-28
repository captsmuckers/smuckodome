#!/bin/sh
# Prints versions from git tags (vMAJOR.MINOR.PATCH).
#   tools/version.sh latest          -> 0.3.0   (0.0.0 if there are no tags yet)
#   tools/version.sh next [patch|minor|major]   -> the bumped version
#   tools/version.sh dev             -> 0.3.1-dev.<commit>   (unpublished builds)
cd "$(dirname "$0")/.."
L=$(git tag -l 'v[0-9]*.[0-9]*.[0-9]*' | sed 's/^v//' | sort -t. -k1,1n -k2,2n -k3,3n | tail -1)
[ -n "$L" ] || L=0.0.0
MA=${L%%.*}; R=${L#*.}; MI=${R%%.*}; PA=${R#*.}
case "$1" in
  latest) echo "$L" ;;
  next)
    case "${2:-patch}" in
      major) echo "$((MA + 1)).0.0" ;;
      minor) echo "$MA.$((MI + 1)).0" ;;
      patch) echo "$MA.$MI.$((PA + 1))" ;;
      *) echo "bump must be patch, minor or major" >&2; exit 1 ;;
    esac ;;
  dev) echo "$MA.$MI.$((PA + 1))-dev.$(git rev-parse --short HEAD)" ;;
  *) echo "usage: tools/version.sh latest|next [patch|minor|major]|dev" >&2; exit 1 ;;
esac
