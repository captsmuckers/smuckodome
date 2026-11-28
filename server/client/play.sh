#!/bin/sh
# Suburban Disaster launcher (until there's a proper build). Needs Godot 4.7.2 as ./godot or on PATH.
cd "$(dirname "$0")"
G=./godot; [ -x "$G" ] || G=godot
exec "$G" --main-pack "$PWD/content.pck" -- --use-patch --engine-args=--main-pack,"$PWD/content.pck"
