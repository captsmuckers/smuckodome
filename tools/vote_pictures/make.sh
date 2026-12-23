#!/usr/bin/env bash
# The vote menu's pictures: cuts them out of real screenshots by pictures.tsv, to Resources/UI/Games/<id>.jpg (640 x 360; needs
# ImageMagick). Usage: tools/vote_pictures/make.sh FOLDER [FOLDER ...]     only some: ONLY="kart siege" tools/vote_pictures/make.sh ...
# By hand works too: put any 16:9 picture there as <game id>.jpg. A game without one shows the plain colour.
set -eu
here="$(cd "$(dirname "$0")" && pwd)"; out="$here/../../port/unity/Assets/SmuckoDome/Resources/UI/Games"
[ $# -gt 0 ] || { sed -n 2,5p "$0"; exit 2; }
mkdir -p "$out"
while IFS=$'\t' read -r id file x y w; do
	[[ -z $id || $id == \#* ]] && continue
	[[ -n ${ONLY:-} && " $ONLY " != *" $id "* ]] && continue
	src=""; for d in "$@"; do [ -f "$d/$file" ] && { src="$d/$file"; break; }; done
	[ -n "$src" ] || { echo "no $file for $id" >&2; continue; }
	W=$(identify -format %w "$src"); cw=$((W * w / 1000))
	magick "$src" -crop "${cw}x$((cw * 9 / 16))+$((W * x / 1000))+$((W * y / 1000))" +repage -resize 640x360! -strip -quality 86 "$out/$id.jpg"
done < "$here/pictures.tsv"
echo "$(ls "$out"/*.jpg | wc -l) pictures, $(du -sh "$out" | cut -f1)"
