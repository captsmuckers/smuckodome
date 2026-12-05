#!/usr/bin/env python3
"""SENTAI vs KAIJU's voice lines: synthesized with the VOICEVOX ENGINE (https://voicevox.hiroshiba.jp).

    # start a local VOICEVOX ENGINE (0.26.x, CPU build is fine) on 127.0.0.1:50021, then:
    python3 -I games/sentai/gen_voices.py [--work /tmp/vv] [--only st_vo_henshin,st_vo_red_kiai]
        -> audio/st_vo_<event>/<line>.ogg   (then: godot --headless --path . --import)

Every shipped st_vo_* clip comes out of this script: it replaces the event folders it writes (old .ogg and
.ogg.import files go first). The kana and delivery settings are the ones the owner approved from the two sample
rounds (smuckodome-shots/voices, voices2): round-1 settings ("OLD") for 青山龍星 / 白上虎太郎 / 玄野武宏 /
麒ヶ島宗麟, and round-2 gentle settings ("SOFT": no pitch-up, stretch at most x1.6, intonation 1.3-1.4, dry) for
the high voices 九州そら / 四国めたん / 冥鳴ひまり, which hissed on long held vowels under the round-1 settings.
Lines marked (new) weren't in the samples: the GATTAI!? prompt, the kiai and the second squad's roll calls; the v2
lines (specials, RAINBOW BURST, FULL BURST, SUPER GATTAI, the final form's lines) use the same voices and presets.

Casting (games/sentai/game.gd VOICE): hero colour slot -> voice, the same slot in both squads
    0 RED / BLACK     青山龍星 熱血 (81)          also every big team call (henshin, yardranger, gattai, kansei, final)
    1 BLUE / WHITE    白上虎太郎 わーい (32)
    2 YELLOW / ORANGE 九州そら ノーマル (16)
    3 GREEN / PURPLE  冥鳴ひまり ノーマル (14)
    4 PINK / SILVER   四国めたん ノーマル (2)
    5 GOLD            青山龍星 不機嫌 (82): the cool sixth ranger, so he doesn't sound like RED
    kaiju             玄野武宏 ツンギレ (40), pitched down and driven (round-1 villain chain)
    narrator          麒ヶ島宗麟 ノーマル (53)

Post: lead silence cut (so a line lands on its cue), compressor, the preset's effect, a measured gain to -14 LUFS
(a limiter at -1 dBFS), mono 44.1 kHz Ogg Vorbis. Credits: audio/CREDITS.txt ("VOICEVOX:<name>" per voice)."""
import argparse
import json
import os
import subprocess
import sys
import urllib.parse
import urllib.request
from concurrent.futures import ThreadPoolExecutor

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "audio")

# voice key -> (default style id, preset family)
VOICES = {
    "ryusei": (81, "old"),    # 青山龍星 熱血
    "gold": (82, "old"),      # 青山龍星 不機嫌
    "kotaro": (32, "old"),    # 白上虎太郎 わーい
    "sora": (16, "soft"),     # 九州そら ノーマル
    "himari": (14, "soft"),   # 冥鳴ひまり ノーマル
    "metan": (2, "soft"),     # 四国めたん ノーマル
    "takehiro": (40, "old"),  # 玄野武宏 ツンギレ
    "sorin": (53, "old"),     # 麒ヶ島宗麟 ノーマル
}
# per-line style overrides (from the samples)
STYLE = {("ryusei", "yatta"): 83, ("kotaro", "nani"): 34, ("takehiro", "laugh"): 39, ("sora", "nani"): 18,
         ("metan", "nani"): 6}

# Round-1 presets (gen_voicevox.py). bump: the held last vowel goes this much higher.
OLD = {
    "big":    dict(speed=1.10, pitch=0.06, inton=1.75, vol=1.4, stretch=3.2, bump=0.04, fx="hall"),
    "shout":  dict(speed=1.15, pitch=0.05, inton=1.6,  vol=1.4, stretch=2.4, bump=0.04, fx="dry"),
    "call":   dict(speed=1.12, pitch=0.04, inton=1.6,  vol=1.4, stretch=2.0, bump=0.04, fx="room"),
    "react":  dict(speed=1.15, pitch=0.07, inton=1.8,  vol=1.4, stretch=2.0, bump=0.04, fx="dry"),
    "vil":    dict(speed=1.05, pitch=0.00, inton=1.7,  vol=1.4, stretch=2.4, bump=0.04, fx="villain"),
    "vilbig": dict(speed=1.00, pitch=0.00, inton=1.8,  vol=1.4, stretch=3.0, bump=0.04, fx="villainhall"),
    "laugh":  dict(speed=1.05, pitch=0.03, inton=1.9,  vol=1.4, stretch=1.6, bump=0.04, fx="villain"),
    "narr":   dict(speed=1.12, pitch=0.02, inton=1.5,  vol=1.3, stretch=1.5, bump=0.04, fx="room"),
}
# Round-2 gentle presets for the high voices (gen_voicevox2.py)
SOFT = {
    "big":   dict(speed=1.10, pitch=0.0, inton=1.35, vol=1.4, stretch=1.6, bump=0.0, fx="dry"),
    "shout": dict(speed=1.15, pitch=0.0, inton=1.35, vol=1.4, stretch=1.5, bump=0.0, fx="dry"),
    "call":  dict(speed=1.12, pitch=0.0, inton=1.3,  vol=1.4, stretch=1.4, bump=0.0, fx="dry"),
    "react": dict(speed=1.15, pitch=0.0, inton=1.4,  vol=1.4, stretch=1.4, bump=0.0, fx="dry"),
}

# AquesTalk-style kana: ' = accent nucleus, / or 、 = phrase break, 、、 = a dramatic pause
KIAI = [("toh", "ト'オッ"), ("haa", "ハ'アッ"), ("seiya", "セ'イヤッ")]   # (new)
KIAI_OPEN = {"himari"}   # her final ッ came out as a long breathy hiss (half the frames noise-like): no ッ for her
YATTA = "ヤッタ'ア"
NANI = "ナ'ニイ？"
# hero colour slot -> voice key; the squads' roll calls
SLOT_VOICE = ["ryusei", "kotaro", "sora", "himari", "metan", "gold"]
SLOT_NAME = ["red", "blue", "yellow", "green", "pink", "gold"]   # (the voice events are named after the first squad's colours)
CALLS = {   # colour -> (kana, slot)
    "red": ("アカレ'ンジャア", 0), "blue": ("アオレ'ンジャア", 1), "yellow": ("キレ'ンジャア", 2),
    "green": ("ミドレ'ンジャア", 3), "pink": ("モモレ'ンジャア", 4), "gold": ("ゴオルドレ'ンジャア", 5),
    # the second squad (new)
    "black": ("クロレ'ンジャア", 0), "white": ("シロレ'ンジャア", 1), "orange": ("オレンジレ'ンジャア", 2),
    "purple": ("ムラサキレ'ンジャア", 3), "silver": ("ギンレ'ンジャア", 4),
}
SPECIALS = {   # colour -> (kana, slot): each hero's signature special, shouted as it lands (v2 combat; new)
    "red": ("レッドキ'ック", 0), "blue": ("ブルウスプラ'ッシュ", 1), "yellow": ("イエロオサ'ンダア", 2),
    "green": ("グリインサイク'ロン", 3), "pink": ("ピンクハアトア'ロオ", 4), "gold": ("ゴオルドバ'スタア", 5),
    "black": ("ブラックキ'ック", 0), "white": ("ホワイトスプラ'ッシュ", 1), "orange": ("オレンジサ'ンダア", 2),
    "purple": ("パアプルサイク'ロン", 3), "silver": ("シルバアハアトア'ロオ", 4),
}
KAIJU = [   # game.gd KAIJU order: event suffix, kana of the name
    ("mowgaron", "モオガ'ロン"), ("binboragon", "ビンボラ'ゴン"), ("sprinkloid", "スプリンクロ'イド"),
    ("gnomegul", "ノオムグ'ル"), ("hosedra", "ホオスド'ラ"), ("grillgantua", "グリルガ'ンチュア"),
]


def clips():
    """[(event, file stem, voice, line key, kana, preset)]"""
    out = [
        # the squad's big calls (2D, over the telops)
        ("st_vo_henshin", "henshin", "ryusei", "henshin", "ヘンシ'ン", "big"),
        ("st_vo_team", "yardranger", "ryusei", "yardranger", "テエエンセ'ンタイ、、ヤアドレ'ンジャア", "big"),
        ("st_vo_gattai_q", "minna_gattai", "ryusei", "minna_gattai", "ミンナ'、ガッタ'イダ", "shout"),   # (new)
        ("st_vo_gattai", "gattai", "ryusei", "gattai", "ガッタ'イ", "big"),
        ("st_vo_kansei", "daiyardoh_kansei", "ryusei", "daiyardoh_kansei", "ダイヤ'アドオ、カンセ'エ", "shout"),
        ("st_vo_final", "final_attack", "ryusei", "final_attack", "ファイナルア'タック、ヘッジクリ'ッパア/セ'イバア", "big"),
        # v2 (three phases, over-the-top combat): the team special, the pilots' synced move, SUPER GATTAI
        ("st_vo_rainbow", "rainbow_burst", "ryusei", "rainbow", "レ'インボオ、バ'アスト", "big"),
        ("st_vo_full_burst", "full_burst", "ryusei", "full_burst", "ダイヤ'アドオ、フルバ'アスト", "big"),
        ("st_vo_super_gattai", "super_gattai", "gold", "super_gattai", "ス'ウパア、ガッタ'イ", "big"),
        ("st_vo_super_kansei", "super_kansei", "ryusei", "super_kansei", "スウパアダイヤ'アドオ、カンセ'エ", "shout"),
        # the narrator
        ("st_vo_title", "title", "sorin", "title", "テエエンセ'ンタイ、、ヤアドレ'ンジャア", "big"),
        ("st_vo_jikai", "jikai", "sorin", "jikai", "ジ'カイ、、テエエンセ'ンタイ、ヤアドレ'ンジャア、、オタノシ'ミニ", "narr"),
        # the kaiju
        ("st_vo_kyodaika", "kyodaika", "takehiro", "kyodaika", "キョダ'イカ", "vilbig"),
        ("st_vo_laugh", "laugh", "takehiro", "laugh", "フハハハハ'ハ、ワ'アッハッハッハッハ", "laugh"),
        ("st_vo_kaiju_nani", "nani", "takehiro", "nani", NANI, "vil"),
        # v2: the kaiju rises as its FINAL FORM ("not yet... it's not over!") and fires its sweeping beam
        ("st_vo_final_form", "mada_owaran", "takehiro", "final_form", "マダダ'、、マダオワラ'ン", "vilbig"),
        ("st_vo_kaiju_beam", "hakai_kousen", "takehiro", "beam", "ハカイコ'オセン", "vilbig"),
    ]
    for key, kana in KAIJU:
        out.append(("st_vo_summon_" + key, "ideyo_" + key, "takehiro", "ideyo", "イデ'ヨ、" + kana, "vil"))
    for col, (kana, slot) in CALLS.items():
        out.append(("st_vo_call_" + col, col + "ranger", SLOT_VOICE[slot], "call", kana, "call"))
    for col, (kana, slot) in SPECIALS.items():
        out.append(("st_vo_sp_" + col, "special_" + col, SLOT_VOICE[slot], "special", kana, "shout"))
    for slot, v in enumerate(SLOT_VOICE):
        ev = "st_vo_" + SLOT_NAME[slot]
        for k, kana in KIAI:
            out.append((ev + "_kiai", "kiai_" + k, v, "kiai", kana.rstrip("ッ") if v in KIAI_OPEN else kana, "react"))
        out.append((ev + "_yatta", "yatta", v, "yatta", YATTA, "react"))
        out.append((ev + "_nani", "nani", v, "nani", NANI, "react"))
    return out


API = "http://127.0.0.1:50021"


def post(path, params, body=None):
    req = urllib.request.Request(f"{API}{path}?{urllib.parse.urlencode(params)}",
                                 data=json.dumps(body).encode() if body is not None else b"", method="POST",
                                 headers={"Content-Type": "application/json"})
    with urllib.request.urlopen(req, timeout=600) as r:
        return r.read()


def stretch_last(q, factor, bump):
    """Hold the last real vowel (ヘンシーーン, ガッタイーー); before a final ン / ッ, the vowel before it."""
    moras = q["accent_phrases"][-1]["moras"]
    i = len(moras) - 1
    while i > 0 and moras[i]["vowel"] in ("N", "cl"):
        i -= 1
    moras[i]["vowel_length"] *= factor
    moras[i]["pitch"] += bump
    if i < len(moras) - 1:
        moras[-1]["vowel_length"] *= 1.3


def synth(job, raw_dir):
    ev, stem, v, line, kana, preset = job
    sid, fam = VOICES[v]
    sid = STYLE.get((v, line), sid)
    p = (OLD if fam == "old" else SOFT)[preset]
    longpause = 0.55 if "、、" in kana else 0.3
    aps = json.loads(post("/accent_phrases", {"text": kana.replace("、、", "、"), "speaker": sid, "is_kana": "true"}))
    q = json.loads(post("/audio_query", {"text": "あ", "speaker": sid}))
    q["accent_phrases"] = aps
    for ap in aps:
        if ap.get("pause_mora"):
            ap["pause_mora"]["vowel_length"] = max(ap["pause_mora"]["vowel_length"], longpause)
    stretch_last(q, p["stretch"], p["bump"])
    q.update(speedScale=p["speed"], pitchScale=p["pitch"], intonationScale=p["inton"], volumeScale=p["vol"],
             prePhonemeLength=0.05, postPhonemeLength=0.15, outputSamplingRate=44100, outputStereo=False)
    wav = os.path.join(raw_dir, f"{ev}__{stem}.wav")
    with open(wav, "wb") as f:
        f.write(post("/synthesis", {"speaker": sid}, q))
    return wav, p["fx"]


# lead silence off (the engine pads ~50 ms + the first consonant's quiet onset), with a 4 ms fade-in
TRIM = "silenceremove=start_periods=1:start_duration=0:start_threshold=-48dB,afade=t=in:d=0.004"
TAIL = "areverse,silenceremove=start_periods=1:start_duration=0:start_threshold=-60dB,areverse"
COMP = "acompressor=threshold=-20dB:ratio=4:attack=5:release=80:makeup=4"
HALL = "aecho=0.8:0.6:70|140|230:0.35|0.22|0.12,apad=pad_dur=0.35"
FX = {
    "dry": COMP,
    "room": f"{COMP},aecho=0.8:0.7:35|60:0.18|0.10",
    "hall": f"{COMP},{HALL}",
    # villain: ~3 semitones down at about the same tempo, driven into a soft clip, then compressed
    "villain": f"asetrate=44100*0.84,aresample=44100,atempo=1.12,volume=9dB,asoftclip=type=tanh,{COMP},aecho=0.8:0.6:45|90:0.2|0.1",
    "villainhall": f"asetrate=44100*0.82,aresample=44100,atempo=1.14,volume=9dB,asoftclip=type=tanh,{COMP},{HALL}",
}
LUFS = -14.0
LIMIT = "alimiter=limit=0.89:attack=1:release=40:level=false"   # (-1 dBFS peaks, so every clip can reach LUFS)


def loudness(path):
    # (looped: EBU R128 measures 400 ms blocks, so a 0.25 s kiai alone would read as silence)
    r = subprocess.run(["ffmpeg", "-nostats", "-stream_loop", "7", "-i", path, "-af", "ebur128", "-f", "null", "-"],
                       capture_output=True, text=True, check=True)
    return float([ln.split()[1] for ln in r.stderr.splitlines() if ln.strip().startswith("I:")][-1])


def encode(wav, fx, out):
    """Effects, then a measured gain to LUFS (the samples' one-pass loudnorm missed short clips by up to 4 dB)."""
    mid = wav[:-4] + "_fx.wav"
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", wav, "-af", f"{TRIM},{FX[fx]},aresample=44100,{TAIL}",
                    "-ac", "1", "-ar", "44100", "-c:a", "pcm_f32le", mid], check=True)
    gain = LUFS - loudness(mid)
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", mid, "-af", f"volume={gain:.2f}dB,{LIMIT}",
                    "-ac", "1", "-ar", "44100", "-c:a", "libvorbis", "-q:a", "4", out], check=True)


def main():
    global API
    ap = argparse.ArgumentParser()
    ap.add_argument("--engine", default=API, help="the VOICEVOX ENGINE's address")
    ap.add_argument("--work", default="/tmp/sentai_voices", help="scratch folder for the raw engine WAVs")
    ap.add_argument("--only", default="", help="comma-separated events to (re)make")
    a = ap.parse_args()
    API = a.engine.rstrip("/")
    raw = os.path.join(a.work, "raw")
    os.makedirs(raw, exist_ok=True)
    only = set(x for x in a.only.split(",") if x)
    jobs = [j for j in clips() if not only or j[0] in only]
    if not jobs:
        sys.exit("nothing to make")
    with ThreadPoolExecutor(4) as ex:
        res = list(ex.map(lambda j: synth(j, raw), jobs))
    for ev in sorted(set(j[0] for j in jobs)):
        d = os.path.join(ROOT, ev)
        os.makedirs(d, exist_ok=True)
        for f in os.listdir(d):
            if f.endswith(".ogg") or f.endswith(".ogg.import"):
                os.remove(os.path.join(d, f))
    for (ev, stem, *_), (wav, fx) in zip(jobs, res):
        encode(wav, fx, os.path.join(ROOT, ev, stem + ".ogg"))
    print("%d clips in %d events" % (len(jobs), len(set(j[0] for j in jobs))))


if __name__ == "__main__":
    main()
