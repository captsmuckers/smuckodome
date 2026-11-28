#!/bin/sh
# Start a new mini-game from the template: games/<id>/game.gd (a tiny working game to replace).
#   tools/new_game.sh <id> "<NAME>" "<type>" ["<author>"]
#   type: Free-for-all | Teams | 1 vs All | Co-op | Crews
# Example: tools/new_game.sh lawn_chairs "LAWN CHAIRS" "Free-for-all" "Athena"
set -e
cd "$(dirname "$0")/.."
id="$1"; name="$2"; type="$3"; author="${4:-unknown}"
if [ -z "$id" ] || [ -z "$name" ] || [ -z "$type" ]; then
  sed -n '2,5p' "$0"; exit 1
fi
case "$id" in *[!a-z0-9_]*|_*) echo "id must be lower_snake_case (a-z 0-9 _), not starting with _"; exit 1 ;; esac
case "$type" in "Free-for-all"|"Teams"|"1 vs All"|"Co-op"|"Crews") ;; *) echo "type must be one of: Free-for-all, Teams, 1 vs All, Co-op, Crews"; exit 1 ;; esac
if [ -e "games/$id" ]; then echo "games/$id already exists"; exit 1; fi
if grep -q "\"$id\":" scripts/game.gd; then echo "\"$id\" is already a built-in mode id"; exit 1; fi
mkdir -p "games/$id"
sed -e "s/__ID__/$id/g" -e "s/__NAME__/$name/g" -e "s/__TYPE__/$type/g" -e "s/__AUTHOR__/$author/g" \
  games/_template/game.gd > "games/$id/game.gd"
echo "Created games/$id/game.gd (a working 'kiddie pool' game: replace it with yours)."
echo "Check it any time:  LAB_PORT=<your port> tools/check_game.sh $id"
