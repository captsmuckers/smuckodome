#!/usr/bin/env bash
# THE YARD's free models: Poly Haven (polyhaven.com), CC0, glTF with 1k textures, no account. Each becomes ID_1k.gltf.zip in the
# downloads folder's assets3/ (SMUCKO_PC_RUN, default ~/Projects/smuckodome-shots/pc_run), where ThirdPartySetup.Fetch finds it
# (Editor/ThirdPartySetup.Yard.cs YardZips). Usage: tools/yard_models.sh [ID ...]   (no ID: all the yard uses)
set -eu
OUT="${SMUCKO_PC_RUN:-$HOME/Projects/smuckodome-shots/pc_run}/assets3"
[ $# -gt 0 ] || set -- $(sed -n 's/.*("\([A-Za-z0-9_]*\)_1k\.gltf\.zip".*/\1/p' "$(dirname "$0")/../port/unity/Assets/SmuckoDome/Editor/ThirdPartySetup.Yard.cs")
mkdir -p "$OUT"
python3 -I - "$OUT" "$@" <<'PY'
import hashlib, json, os, sys, urllib.request, zipfile
out = sys.argv[1]
def get(u): return urllib.request.urlopen(urllib.request.Request(u, headers={"User-Agent": "yard-models/1.0"}), timeout=60).read()
for a in sys.argv[2:]:
    to = os.path.join(out, a + "_1k.gltf.zip")
    if os.path.exists(to):
        continue
    f = json.loads(get("https://api.polyhaven.com/files/" + a))["gltf"]["1k"]["gltf"]
    files = {a + "_1k.gltf": f, **f["include"]}
    with zipfile.ZipFile(to + ".part", "w", zipfile.ZIP_DEFLATED) as z:
        for name, e in files.items():
            if name.startswith("/") or ".." in name:
                raise SystemExit("odd file name " + name)
            data = get(e["url"])
            if hashlib.md5(data).hexdigest() != e["md5"]:
                raise SystemExit("broken download " + name)
            z.writestr(name, data)
    os.replace(to + ".part", to)
    print(a, os.path.getsize(to) // 1024, "KB")
PY
