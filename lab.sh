#!/bin/sh
# Run control-feel scenarios headless and print metrics. Usage: ./lab.sh [scenario ...]
cd "$(dirname "$0")"
for s in ${@:-turn carry_box carry_cake carry_couch slap throw drive tape}; do
  timeout 60 godot --headless --path . --fixed-fps 60 -- --host --name=Lab --mode=lab --lab="$s" 2>&1 | grep -E "^LAB|SCRIPT ERROR|ERROR:" | grep -v "Jolt"
done
