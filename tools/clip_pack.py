#!/usr/bin/env python3
"""Pack a gameplay clip's frames (scripts/clip_lab.gd: DIR/f0000.png...) for the pre-match screen.

  clip_pack.py sdclip DIR OUT.sdclip [--fmt webp|jpg] [--q 60] [--budget-kb 550]
               [--manifest clips/manifest.json --mode ID --commit SHA]   (also record it in the manifest)
  clip_pack.py theora DIR OUT.ogv [--kbps 300 | --budget-kb 550] [--manifest ... --mode ID --commit SHA]
  clip_pack.py sheet  DIR OUT.jpg [--n 4]          (contact frames, for the owner's review)
  clip_pack.py frame  CLIP.sdclip OUT.png [--k 0]  (one frame back out, to compare quality)

.sdclip, version 1 (read by scripts/ui/level_clip.gd show_mode_clip):
  8 bytes   b"SDCLIP1\\n"
  4 bytes   header length H, little-endian u32
  H bytes   UTF-8 JSON {"w","h","fps","fmt","frames","offsets":[...],"sizes":[...]} (offsets from the blob start)
  ...       the frames, each a whole WebP (or JPG) image, back to back
Each frame is a still image (no inter-frame coding), so Godot decodes it with Image.load_webp_from_buffer: no
plugin, no import step, and the file can sit in a .pck as-is. --budget-kb picks the best quality that fits.
Needs ffmpeg (libwebp, libtheora) and, for sheets, ImageMagick.
"""
import json
import os
import shutil
import struct
import subprocess
import sys
import tempfile

MAGIC = b"SDCLIP1\n"


def frames_of(d):
    fs = sorted(f for f in os.listdir(d) if f.startswith("f") and f.endswith(".png"))
    if not fs:
        sys.exit("no frames in " + d)
    return fs


def info_of(d):
    p = os.path.join(d, "info.json")
    return json.load(open(p)) if os.path.exists(p) else {}


def encode(d, fmt, q, tmp):
    """Every frame encoded at quality q (0-100) into tmp; returns the list of byte strings."""
    for f in os.listdir(tmp):
        os.remove(os.path.join(tmp, f))
    src = os.path.join(d, "f%04d.png")
    if fmt == "webp":
        args = ["-c:v", "libwebp", "-quality", str(q), "-compression_level", "6", "-preset", "picture"]
        out = os.path.join(tmp, "e%04d.webp")
    else:
        # ffmpeg's mjpeg qscale: 2 (best) .. 31; map q 100..0 onto it
        args = ["-q:v", str(max(2, min(31, round(31 - q * 0.29))))]
        out = os.path.join(tmp, "e%04d.jpg")
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-start_number", "0", "-i", src] + args + ["-start_number", "0", out], check=True)
    return [open(os.path.join(tmp, f), "rb").read() for f in sorted(os.listdir(tmp))]


def write_sdclip(blobs, out, w, h, fps, fmt):
    offs, o = [], 0
    for b in blobs:
        offs.append(o)
        o += len(b)
    head = json.dumps({"w": w, "h": h, "fps": fps, "fmt": fmt, "frames": len(blobs), "offsets": offs,
                       "sizes": [len(b) for b in blobs]}, separators=(",", ":")).encode()
    tmp = out + ".part"
    with open(tmp, "wb") as f:
        f.write(MAGIC + struct.pack("<I", len(head)) + head)
        for b in blobs:
            f.write(b)
    os.replace(tmp, out)
    return os.path.getsize(out)


def cmd_sdclip(d, out, fmt="webp", q=60, budget_kb=0):
    info = info_of(d)
    n = len(frames_of(d))
    w, h, fps = int(info.get("w", 640)), int(info.get("h", 360)), int(info.get("fps", 12))
    tmp = tempfile.mkdtemp(prefix="sdclip_")
    try:
        if budget_kb > 0:   # the best quality that fits the budget (binary search over q)
            lo, hi, best = 5, 95, None
            while lo <= hi:
                mid = (lo + hi) // 2
                blobs = encode(d, fmt, mid, tmp)
                if sum(map(len, blobs)) <= budget_kb * 1024:
                    best, lo = (mid, blobs), mid + 1
                else:
                    hi = mid - 1
            if best is None:
                best = (5, encode(d, fmt, 5, tmp))
            q, blobs = best
        else:
            blobs = encode(d, fmt, q, tmp)
    finally:
        shutil.rmtree(tmp, ignore_errors=True)
    size = write_sdclip(blobs, out, w, h, fps, fmt)
    print("PACKED %s %d frames %dx%d @%d fps %s q%d %.0f KB" % (out, n, w, h, fps, fmt, q, size / 1024))
    return q, size


def theora_once(d, out, kbps, fps):
    tmp = out + ".part.ogv"
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-framerate", str(fps), "-start_number", "0",
                    "-i", os.path.join(d, "f%04d.png"), "-an", "-c:v", "libtheora", "-b:v", "%dk" % kbps,
                    "-g", str(fps * 4), tmp], check=True)
    os.replace(tmp, out)
    return os.path.getsize(out)


def cmd_theora(d, out, kbps=300, budget_kb=0):
    """Ogg Theora, no audio. --budget-kb picks the bitrate that fills the budget (then trims if it overshot)."""
    info = info_of(d)
    fps = int(info.get("fps", 12))
    if budget_kb > 0:
        secs = len(frames_of(d)) / float(fps)
        kbps = max(60, int(budget_kb * 8.192 / secs * 0.95))
        for _ in range(4):
            size = theora_once(d, out, kbps, fps)
            if size <= budget_kb * 1024:
                break
            kbps = max(60, int(kbps * budget_kb * 1024 / size * 0.95))
    else:
        size = theora_once(d, out, kbps, fps)
    print("THEORA %s %d kbit/s %.0f KB" % (out, kbps, size / 1024))
    return kbps, size


def cmd_sheet(d, out, n=4):
    fs = frames_of(d)
    pick = [os.path.join(d, fs[min(len(fs) - 1, round(i * (len(fs) - 1) / max(1, n - 1)))]) for i in range(n)]
    subprocess.run(["montage"] + pick + ["-tile", "%dx1" % n, "-geometry", "+2+2", "-background", "#222", out], check=True)
    print("SHEET " + out)


def cmd_manifest(path, mode, clip, d, commit, q):
    """Record (or update) one mode in clips/manifest.json."""
    m = json.load(open(path)) if os.path.exists(path) else {}
    m.setdefault("format", 1)
    modes = m.setdefault("modes", {})
    info = info_of(d)
    import datetime
    modes[mode] = {"rev": int(info.get("rev", 1)), "date": datetime.date.today().isoformat(), "commit": commit,
                   "bytes": os.path.getsize(clip), "frames": int(info.get("frames", 0)), "fps": int(info.get("fps", 12)),
                   "w": int(info.get("w", 640)), "h": int(info.get("h", 360)), "quality": q,
                   "renderer": info.get("renderer", ""), "render": info.get("render", "")}
    m["modes"] = dict(sorted(modes.items()))
    tmp = path + ".part"
    json.dump(m, open(tmp, "w"), indent=1)
    os.replace(tmp, path)


def cmd_frame(clip, out, k):
    """One frame of an .sdclip as a picture (magick converts it)."""
    b = open(clip, "rb").read()
    assert b[:8] == MAGIC, "not an sdclip"
    n = struct.unpack("<I", b[8:12])[0]
    h = json.loads(b[12:12 + n])
    k = min(k, h["frames"] - 1)
    o = 12 + n + h["offsets"][k]
    tmp = out + "." + h["fmt"]
    open(tmp, "wb").write(b[o:o + h["sizes"][k]])
    subprocess.run(["magick", tmp, out], check=True)
    os.remove(tmp)


def main(a):
    if len(a) < 3:
        sys.exit(__doc__)
    opts = {}
    pos = []
    i = 0
    while i < len(a):
        if a[i].startswith("--"):
            opts[a[i][2:]] = a[i + 1]
            i += 2
        else:
            pos.append(a[i])
            i += 1
    cmd, d, out = pos[0], pos[1], pos[2]
    if cmd == "sdclip":
        q, _size = cmd_sdclip(d, out, opts.get("fmt", "webp"), int(opts.get("q", 60)), int(opts.get("budget-kb", 0)))
        if "manifest" in opts:
            cmd_manifest(opts["manifest"], opts["mode"], out, d, opts.get("commit", ""), q)
    elif cmd == "theora":
        kbps, _size = cmd_theora(d, out, int(opts.get("kbps", 300)), int(opts.get("budget-kb", 0)))
        if "manifest" in opts:
            cmd_manifest(opts["manifest"], opts["mode"], out, d, opts.get("commit", ""), "%dk" % kbps)
    elif cmd == "frame":
        cmd_frame(d, out, int(opts.get("k", 0)))
    elif cmd == "sheet":
        cmd_sheet(d, out, int(opts.get("n", 4)))
    else:
        sys.exit(__doc__)


if __name__ == "__main__":
    main(sys.argv[1:])
