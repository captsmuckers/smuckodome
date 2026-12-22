#!/usr/bin/env python3
"""Lilith's kart lines (port/core/Kart/KartLilithLines.cs) in her own voice, offline, with the bartender's own tools (README.md here:
install.sh --tier=all). Several takes a line; each is checked by numbers (length, silence, level, the words speech-to-text hears) and the
best one kept.

    python3 tools/bartender/kart_lines.py OUT_DIR [--ports 7857,7858] [--threads 6]

Writes OUT_DIR/<group>_<nn>.wav (24 kHz mono, trimmed, one loudness), OUT_DIR/report.txt and OUT_DIR/all_lines.wav (every line in order). A
line already there is kept. The audio is NOT for git (README.md, Voice); copy the <group>_<nn>.wav files into
port/unity/Assets/StreamingAssets/lilith_kart (git-ignored) before a build that should have her voice."""
import base64
import difflib
import io
import json
import math
import os
import re
import struct
import subprocess
import sys
import time
import urllib.request
import wave

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(HERE, "..", "..", "port", "core", "Kart", "KartLilithLines.cs")
CACHE = os.environ.get("SMUCKODOME_BARTENDER_CACHE", os.path.expanduser("~/.cache/smuckodome-bartender"))
MODEL = "tts-1.7b-q8"
# How to spell a line for the voice, where she'd say it wrong (the game's text stays as it is). "Begging already? Mm. Louder." was joined by
# hand from takes of its three parts, her Mm a long one that rises and falls; so were some pauses.
SAY = {"hit_11": "I've seen herses in more of a hurry.", "first_04": "You had one job gorgeous. Staying ahead of me.", "answer_06": "Begging already? Mmmmmmm... Louder."}
RATE = 24000
args = [a for a in sys.argv[1:] if not a.startswith("--")]
opt = dict(zip([a[2:] for a in sys.argv[1:] if a.startswith("--")], [sys.argv[i + 2] for i, a in enumerate(sys.argv[1:]) if a.startswith("--")]))
OUT = args[0]
TTS, STT = (int(x) for x in opt.get("ports", "7857,7858").split(","))


def lines():
    o, group = [], None
    for l in open(os.environ.get("KART_LINES", SRC), encoding="utf-8"):
        m = re.search(r"string\[\] (\w+) =", l)
        if m:
            group, n = m.group(1).lower(), 0
        m = re.match(r'\s*"(.*)",\s*$', l)
        if m and group:
            n += 1
            o.append(("%s_%02d" % (group, n), m.group(1)))
    return o


def post(port, path, body, ctype="application/json"):
    r = urllib.request.Request("http://127.0.0.1:%d%s" % (port, path), data=body, headers={"Content-Type": ctype})
    return urllib.request.urlopen(r, timeout=600).read()


def up(port, path, secs=180):
    for _ in range(secs * 2):
        try:
            urllib.request.urlopen("http://127.0.0.1:%d%s" % (port, path), timeout=2)
            return
        except urllib.error.HTTPError:
            return
        except Exception:
            time.sleep(0.5)
    sys.exit("nothing answers on %d" % port)


def synth(text, seed):
    words = len(text.split())
    body = {"input": text, "voice": "lilith", "language": "English", "response_format": "pcm", "seed": seed, "max_new_tokens": math.ceil(((1 + 0.4 * words) * 2 + 2) * 12.5)}
    b = post(TTS, "/v1/audio/speech", json.dumps(body).encode())
    n = len(b) // 2
    return [v / 32768.0 for v in struct.unpack("<%dh" % n, b[:n * 2])]


def wav(x, rate=RATE):
    f = io.BytesIO()
    w = wave.open(f, "wb")
    w.setnchannels(1); w.setsampwidth(2); w.setframerate(rate)
    w.writeframes(b"".join(struct.pack("<h", int(max(-1.0, min(1.0, v)) * 32767)) for v in x))
    w.close()
    return f.getvalue()


def heard(x):
    y = []   # to 16 kHz
    for i in range(int(len(x) * 16000 / RATE)):
        p = i * RATE / 16000
        j = int(p)
        y.append(x[j] + (x[min(j + 1, len(x) - 1)] - x[j]) * (p - j))
    y = [0.0] * 4000 + y + [0.0] * 8000
    b = "smuckolines"
    parts = b"".join(("--%s\r\nContent-Disposition: form-data; name=\"%s\"%s\r\n\r\n" % (b, n, f)).encode() + d + b"\r\n" for n, f, d in (
        ("file", "; filename=\"in.wav\"\r\nContent-Type: audio/wav", wav(y, 16000)), ("response_format", "", b"json"), ("temperature", "", b"0.0")))
    return json.loads(post(STT, "/inference", parts + ("--%s--\r\n" % b).encode(), "multipart/form-data; boundary=" + b))["text"].replace("\n", " ").strip()


def norm(t):
    t = re.sub(r"\b(mm+|hm+|mhm|aw+|oh|ah|um)\b", " ", t.lower().replace("’", "'"))   # (sighs aren't words)
    return re.sub(r"[^a-z0-9' ]", " ", t).replace("'", "").split()


def errors(want, got):
    a, b = norm(want), norm(got)
    m = sum(t.size for t in difflib.SequenceMatcher(None, a, b, False).get_matching_blocks())
    return max(len(a), len(b)) - m


def windows(x, ms=20):
    n = int(RATE * ms / 1000)
    return [math.sqrt(sum(v * v for v in x[i:i + n]) / n) for i in range(0, len(x) - n, n)]


def trimmed(x):
    r = windows(x)
    if not r or max(r) < 0.005:
        return []
    lim = max(r) * 0.03
    a = next(i for i, v in enumerate(r) if v > lim)
    b = len(r) - next(i for i, v in enumerate(reversed(r)) if v > lim)
    n = int(RATE * 0.02)
    return x[max(0, a * n - 1200):min(len(x), b * n + 2400)]


def judge(text, x):
    """(badness, what's wrong) of a trimmed take."""
    r = windows(x)
    secs, words = len(x) / RATE, len(text.split())
    lim = max(r) * 0.04
    gap = most = 0
    for v in r:
        gap = gap + 1 if v < lim else 0
        most = max(most, gap)
    clipped = sum(1 for v in x if abs(v) > 0.995)
    says = heard(x)
    e = errors(text, says)
    pace = max(0.0, secs - 0.55 * (len(re.findall(r"[.?!,]", text)) - 1)) / words   # (her pauses are hers)
    why = []
    if e: why.append("%d words off" % e)
    if pace > 0.75: why.append("slow %.2f s a word" % pace)
    if pace < 0.2: why.append("rushed %.2f s a word" % pace)
    if most * 0.02 > 1.1: why.append("a hole of %.1f s" % (most * 0.02))
    if clipped > 8: why.append("%d samples clipped" % clipped)
    return e * 10 + max(0.0, pace - 0.6) * 20 + max(0.0, most * 0.02 - 0.9) * 8 + clipped * 0.2, ", ".join(why), says, secs


def level(x):
    """One loudness (the loud half of its windows at -17 dB), never over -1 dB; ends faded."""
    r = sorted(windows(x))
    loud = math.sqrt(sum(v * v for v in r[len(r) // 2:]) / max(1, len(r) - len(r) // 2))
    g = min(10 ** (-17 / 20) / loud, 10 ** (-1 / 20) / max(abs(v) for v in x))
    n = int(RATE * 0.012)
    return [v * g * min(1.0, i / n, (len(x) - 1 - i) / n) for i, v in enumerate(x)]


inst = json.load(open(os.path.join(CACHE, "install.json")))
os.makedirs(OUT, exist_ok=True)
todo = lines()
procs = [subprocess.Popen(c, stdout=open(os.path.join(OUT, n + ".log"), "w"), stderr=subprocess.STDOUT) for n, c in (
    ("tts", [inst["bin"]["tts_server"], "--model", inst["models"][MODEL], "--codec", inst["models"]["codec"], "--host", "127.0.0.1", "--port", str(TTS), "--device", "CPU"] + opt.get("tts", "").split()),
    ("stt", [inst["bin"]["whisper_server"], "-m", inst["models"]["stt-base"], "--host", "127.0.0.1", "--port", str(STT), "-t", "4"]))]
rep = open(os.path.join(OUT, "report.txt"), "a")
try:
    up(TTS, "/v1/models"); up(STT, "/")
    v = inst["voices"][MODEL]
    b64 = lambda p: base64.b64encode(open(p, "rb").read()).decode()
    post(TTS, "/v1/audio/voices", json.dumps({"name": "lilith", "spk_b64": b64(v["spk"]), "rvq_b64": b64(v["rvq"])}).encode())
    for name, text in todo:
        path = os.path.join(OUT, name + ".wav")
        if os.path.exists(path):
            continue
        best, good = None, 0
        for k in range(12):
            x = trimmed(synth(SAY.get(name, text), 1000 + k * 7919))
            if len(x) < RATE // 3:
                continue
            bad, why, says, secs = judge(text, x)
            print(name, k, "%.1f" % bad, why or "ok", "|", says, flush=True)
            if best is None or bad < best[0]:
                best = (bad, why, says, secs, x, k)
            good += not why
            if good >= 3:
                break   # (three clean takes: the best of them)
        open(path, "wb").write(wav(level(best[4])))
        rep.write("%s\ttake %d\t%.2f s\t%s\t%s\t| heard: %s\n" % (name, best[5], best[3], best[1] or "ok", text, best[2]))
        rep.flush()
finally:
    for p in procs:
        p.terminate()
whole = []
for name, _ in todo:
    w = wave.open(os.path.join(OUT, name + ".wav"))
    b = w.readframes(w.getnframes())
    whole += [q / 32768.0 for q in struct.unpack("<%dh" % (len(b) // 2), b)] + [0.0] * int(RATE * 0.9)
open(os.path.join(OUT, "all_lines.wav"), "wb").write(wav(whole))
print("done", len(todo))
