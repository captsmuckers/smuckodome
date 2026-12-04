#!/bin/sh
# Post a release's notes to the owner's Discord channel through a webhook.
#   tools/discord_post.sh [TAG]      TAG defaults to the latest release; notes are read from GitHub
# tools/publish.sh calls this after every publish. The webhook URL lives OUTSIDE the repo (it's public):
#   ~/.config/smuckodome/discord_webhook   (one line: https://discord.com/api/webhooks/...)
# No file = nothing is posted. A failed post never fails a publish.
cd "$(dirname "$0")/.."
HOOK_FILE="${SMUCKO_DISCORD_WEBHOOK_FILE:-$HOME/.config/smuckodome/discord_webhook}"
[ -f "$HOOK_FILE" ] || { echo "discord: no webhook file ($HOOK_FILE); not posting."; exit 0; }
TAG=${1:-$(gh release view --json tagName -q .tagName)}
gh release view "$TAG" --json tagName,url,body > /tmp/smucko_rel_$$.json || { echo "discord: can't read release $TAG"; exit 0; }
python3 - "$HOOK_FILE" /tmp/smucko_rel_$$.json <<'PY'
import json, re, sys, urllib.request
hook = open(sys.argv[1]).read().strip()
rel = json.load(open(sys.argv[2]))
body = rel["body"]
body = re.sub(r"\n*Content version `[^`]*`\s*$", "", body).strip()   # server-only line
title_line = ""
lines = body.splitlines()
if lines and lines[0].startswith("#"):
    title_line = lines[0].lstrip("#").strip()
    body = "\n".join(lines[1:]).strip()
title = "SmuckoDome %s is out!" % rel["tagName"]
if title_line and title_line.lower().lstrip("v") != rel["tagName"].lower().lstrip("v"):
    title += " " + title_line
if len(body) > 4000:
    body = body[:3990].rsplit("\n", 1)[0] + "\n…"
payload = {
    "username": "SmuckoDome",
    "embeds": [{
        "title": title[:256],
        "url": rel["url"],
        "description": body,
        "color": 0xF2B233,
        "footer": {"text": "Your game picks up the update next time you join."},
    }],
}
req = urllib.request.Request(hook, data=json.dumps(payload).encode(),
                             headers={"Content-Type": "application/json", "User-Agent": "SmuckoDome-publish"})
try:
    urllib.request.urlopen(req, timeout=20)
    print("discord: posted %s" % rel["tagName"])
except Exception as e:
    print("discord: post failed (%s); the release itself is fine" % e)
PY
rm -f /tmp/smucko_rel_$$.json
exit 0
