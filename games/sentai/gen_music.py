#!/usr/bin/env python3
"""SENTAI vs KAIJU music: two original instrumental tokusatsu battle tracks, composed in code. CC0, original.

    python3 games/sentai/gen_music.py --sf2 /path/to/FluidR3_GM.sf2
    SENTAI_SF2=/path/to/FluidR3_GM.sf2 python3 games/sentai/gen_music.py

Makes:
  audio/music/sentai_street.ogg  "Cardboard City Brawl": the street fight (heroes on foot vs the rubber-suit kaiju).
      E minor -> G major chorus, ~169 bpm, 64 bars (90.9 s). Distorted power-chord riff, picked bass, rock drums,
      brass-section stabs, synth-brass / saw lead, trumpet chorus, overdriven guitar solo.
  games/sentai/theme.ogg         "DAI-YARDOH, Combine!": the giant robot battle.
      C minor -> Eb major fanfare -> F major climax, ~144.6 bpm, 48 bars (79.7 s). Brass fanfare (trumpets, horns,
      trombones), timpani, orchestra hits, string ostinato, wordless choir pad, heavy guitars, half-time drums.

Both loop cleanly: the last bar is a turnaround (B7 -> Em, G -> Cm) and the song is rendered three times in a row with
the middle pass cut out sample-exact, so reverb/release tails from the end bleed into the start exactly as they do in
the game's loop. No fade, no silence at either end.

How it works: stdlib-only MIDI writer -> fluidsynth renders the MIDI with a General MIDI soundfont -> ffmpeg EQ /
compressor / gain to -16 LUFS / limiter -> Ogg Vorbis 80 kbps, 44.1 kHz.
Needs: python3, fluidsynth, ffmpeg, and a GM soundfont. Made with FluidR3_GM.sf2 (Frank Wen, MIT licence), from
Debian's fluid-soundfont-gm 3.1-6 (https://deb.debian.org/debian/pool/main/f/fluid-soundfont/); the soundfont is
NOT in the repo. Rendered audio from it carries no extra terms beyond crediting it (audio/CREDITS.txt).

Options: --sf2 PATH, --only street|robot, --work DIR (keep intermediate .mid/.wav there).
"""
import argparse
import array
import os
import random
import re
import shutil
import struct
import subprocess
import sys
import tempfile

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SR = 44100
PPQ = 480
TARGET_LUFS = -16.0

# ---------------------------------------------------------------- note helpers
NOTE = {"C": 0, "D": 2, "E": 4, "F": 5, "G": 7, "A": 9, "B": 11}


def pc(name):
    """Pitch class of a root name: 'E', 'F#', 'Bb'."""
    n = NOTE[name[0]]
    for ch in name[1:]:
        if ch == "#":
            n += 1
        elif ch == "b":
            n -= 1
    return n % 12


def midi(name):
    """'C4' -> 60, 'F#5', 'Bb3'."""
    m = re.fullmatch(r"([A-G][#b]?)(-?\d)", name)
    if not m:
        raise ValueError(name)
    letter = m.group(1)
    n = NOTE[letter[0]] + (1 if "#" in letter else 0) - (1 if letter.endswith("b") and len(letter) == 2 else 0)
    return n + 12 * (int(m.group(2)) + 1)


QUALITY = {"": (0, 4, 7), "m": (0, 3, 7), "7": (0, 4, 7, 10), "sus4": (0, 5, 7), "5": (0, 7)}


def chord(sym):
    """'Em' -> (root pc, intervals)."""
    m = re.fullmatch(r"([A-G][#b]?)(m|7|sus4|5)?", sym)
    if not m:
        raise ValueError(sym)
    return pc(m.group(1)), QUALITY[m.group(2) or ""]


def in_range(p, lo):
    """The pitch of pitch class p at or above lo (within one octave)."""
    return lo + ((p - lo) % 12)


def voicing(sym, lo, n=3):
    """Close-position chord tones starting at/above lo, n notes (cycling up)."""
    r, iv = chord(sym)
    tones = sorted(in_range((r + i) % 12, lo) for i in iv)
    out = []
    k = 0
    while len(out) < n:
        out.append(tones[k % len(tones)] + 12 * (k // len(tones)))
        k += 1
    return out


def parse_line(s):
    """'E5:1 r:.5 G5:1.5' -> [(pitch or None, beats)]."""
    out = []
    for tok in s.split():
        name, dur = tok.split(":")
        out.append((None if name == "r" else midi(name), float(dur)))
    return out


# ---------------------------------------------------------------- song model + MIDI writer
class Song:
    def __init__(self, tempo_us, bars, seed):
        self.tempo_us = tempo_us
        self.bars = bars
        self.rnd = random.Random(seed)
        self.notes = {}   # ch -> [(beat, dur, pitch, vel)]
        self.setup = {}   # ch -> (program, volume, pan, reverb, chorus)

    def chan(self, ch, program, vol=100, pan=64, reverb=40, chorus=0):
        self.setup[ch] = (program, vol, pan, reverb, chorus)
        self.notes.setdefault(ch, [])

    def note(self, ch, beat, dur, pitch, vel, human=4):
        if pitch is None:
            return
        v = max(1, min(127, int(vel + self.rnd.randint(-human, human))))
        self.notes[ch].append((beat, dur, pitch, v))

    def chordnotes(self, ch, beat, dur, pitches, vel):
        for p in pitches:
            self.note(ch, beat, dur, p, vel)

    def line(self, ch, beat, s, vel, shift=0, legato=0.92):
        for p, d in parse_line(s):
            if p is not None:
                self.note(ch, beat, d * legato, p + shift, vel)
            beat += d
        return beat

    def length_beats(self):
        return self.bars * 4

    def seconds(self):
        return self.length_beats() * self.tempo_us / 1e6

    def write_midi(self, path, passes=3):
        """Format-1 MIDI with the whole song repeated `passes` times."""
        def vlq(n):
            b = [n & 0x7F]
            n >>= 7
            while n:
                b.append((n & 0x7F) | 0x80)
                n >>= 7
            return bytes(reversed(b))

        def track(events):
            events.sort(key=lambda e: (e[0], e[1]))
            data = b""
            last = 0
            for t, _order, msg in events:
                data += vlq(t - last) + msg
                last = t
            data += vlq(0) + b"\xff\x2f\x00"
            return b"MTrk" + struct.pack(">I", len(data)) + data

        total_ticks = self.length_beats() * PPQ
        tracks = []
        meta = [(0, 0, b"\xff\x51\x03" + self.tempo_us.to_bytes(3, "big")),
                (0, 0, b"\xff\x58\x04\x04\x02\x18\x08")]
        tracks.append(track(meta))
        for ch in sorted(self.setup):
            prog, vol, pan, rev, cho = self.setup[ch]
            ev = [(0, 0, bytes([0xB0 | ch, 0, 0])),           # bank 0 (drums on ch 9 use the kit anyway)
                  (0, 0, bytes([0xC0 | ch, prog])),
                  (0, 0, bytes([0xB0 | ch, 7, vol])),
                  (0, 0, bytes([0xB0 | ch, 10, pan])),
                  (0, 0, bytes([0xB0 | ch, 91, rev])),
                  (0, 0, bytes([0xB0 | ch, 93, cho]))]
            for k in range(passes):
                off = k * total_ticks
                for beat, dur, p, v in self.notes[ch]:
                    t0 = off + int(round(beat * PPQ))
                    t1 = off + max(int(round((beat + dur) * PPQ)), int(round(beat * PPQ)) + 1)
                    ev.append((t0, 2, bytes([0x90 | ch, p, v])))
                    ev.append((t1, 1, bytes([0x80 | ch, p, 0])))   # offs sort before ons at the same tick
            # final silence pad so fluidsynth renders the last pass completely
            ev.append((passes * total_ticks + PPQ * 8, 3, bytes([0xB0 | ch, 123, 0])))
            tracks.append(track(ev))
        with open(path, "wb") as f:
            f.write(b"MThd" + struct.pack(">IHHH", 6, 1, len(tracks), PPQ))
            for t in tracks:
                f.write(t)


# GM drum keys
KICK, SNARE, RIM, CHH, OHH, PHH, CRASH, CRASH2, RIDE, CHINA = 36, 38, 37, 42, 46, 44, 49, 57, 51, 52
TOM_HI, TOM_HM, TOM_LM, TOM_LO, FLOOR_HI, FLOOR_LO = 50, 48, 47, 45, 43, 41
DR = 9


def fill(s, bar, big):
    """Drum fill over the last 2 beats (big) or last beat (small) of the bar."""
    b0 = bar * 4
    if big:
        seq = [SNARE, SNARE, TOM_HI, TOM_HI, TOM_HM, TOM_LM, FLOOR_HI, FLOOR_LO]
        for i, k in enumerate(seq):
            s.note(DR, b0 + 2 + i * 0.25, 0.2, k, 92 + i * 3)
        s.note(DR, b0 + 2, 0.2, KICK, 110)
        s.note(DR, b0 + 3, 0.2, KICK, 110)
    else:
        for i in range(4):
            s.note(DR, b0 + 3 + i * 0.25, 0.2, SNARE, 80 + i * 8)
        s.note(DR, b0 + 3, 0.2, KICK, 105)


# =============================================================== TRACK 1: STREET FIGHT
def street():
    s = Song(tempo_us=355000, bars=64, seed=1975)   # 169.0 bpm
    GL, GR, BASS, BRASS, SBR, SAW, TPT, STR, SOLO, PAD = 0, 1, 2, 3, 4, 5, 6, 7, 8, 10
    s.chan(GL, 30, vol=92, pan=24, reverb=18)
    s.chan(GR, 30, vol=92, pan=104, reverb=18)
    s.chan(BASS, 34, vol=110, pan=64, reverb=0)
    s.chan(BRASS, 61, vol=92, pan=58, reverb=45)
    s.chan(SBR, 62, vol=104, pan=70, reverb=40, chorus=30)
    s.chan(SAW, 81, vol=52, pan=64, reverb=40, chorus=40)
    s.chan(TPT, 56, vol=100, pan=70, reverb=50)
    s.chan(STR, 48, vol=72, pan=40, reverb=60)
    s.chan(SOLO, 29, vol=100, pan=78, reverb=55)
    s.chan(PAD, 63, vol=64, pan=88, reverb=55, chorus=40)
    s.chan(DR, 0, vol=112, pan=64, reverb=22)

    # bar index -> (section, chord). Riff bars carry riff names.
    plan = []
    plan += [("riff", r) for r in ("R1", "R2", "R1", "R4")]                                  # 0-3 intro riff
    plan += [("verse", c) for c in "Em C D Em Em C D B".split()]                            # 4-11
    plan += [("verse2", c) for c in "Em C D Em Em C D B".split()]                           # 12-19
    plan += [("pre", c) for c in "Am Bm C D Am Bm C D".split()]                             # 20-27
    plan += [("chorus", c) for c in "G D Em C G D C D".split()]                             # 28-35
    plan += [("chorus2", c) for c in "G D Em C Am C B B".split()]                           # 36-43
    plan += [("riff", r) for r in ("R1", "R2", "R1", "R4")]                                  # 44-47
    plan += [("solo", c) for c in "Em C Am B Em C Am B".split()]                            # 48-55
    plan += [("riffcall", r) for r in ("R1", "R2", "R1", "R4", "R1", "R2", "R1", "R5")]   # 56-63 (R5 -> B, loops to 0)
    assert len(plan) == 64

    # riffs: 8 eighth-note roots per bar; lowercase = palm-muted E chug, uppercase = accented power chord
    RIFF = {"R1": "e e G e e A e G", "R2": "e e G e D D C D", "R4": "C C C C D D B B", "R5": "C C D D B B B B"}
    RIFF_CHORD = {"R1": "Em", "R2": "Em", "R4": "C", "R5": "C"}

    def power(root_pc, lo=40):
        r = in_range(root_pc, lo)
        return [r, r + 7, r + 12]

    def bass_root(root_pc):
        return in_range(root_pc, 28)   # E1..D#2

    prev_sec = None
    for bar, (sec, c) in enumerate(plan):
        b0 = bar * 4
        new_sec = sec != prev_sec
        prev_sec = sec
        last8 = (bar % 8) == 7
        last4 = (bar % 4) == 3
        is_riff = sec.startswith("riff")

        # ---------------- guitars + bass
        if is_riff:
            toks = RIFF[c].split()
            for i, t in enumerate(toks):
                rp = pc(t.upper())
                accent = t.isupper()
                dur = 0.46 if accent else 0.3
                vel = 108 if accent else 84
                pw = power(rp)
                s.chordnotes(GL, b0 + i * 0.5, dur, pw, vel)
                s.chordnotes(GR, b0 + i * 0.5 + 0.01, dur, pw, vel - 4)
                bp = bass_root(rp)
                s.note(BASS, b0 + i * 0.5, 0.42, bp + (12 if (not accent and i % 2 == 1) else 0), 100 if accent else 88)
                if accent and (i == 0 or toks[i - 1].upper() != t.upper()):
                    s.chordnotes(BRASS, b0 + i * 0.5, 0.35, [p + 24 for p in power(rp, 40)][:2] + [in_range(rp, 64) + 12], 100)
            if c in ("R4", "R5"):
                # B chord at the end of the turnaround: brass gets the major third (dominant pull to Em)
                s.chordnotes(BRASS, b0 + 3, 0.9, [midi("B4"), midi("D#5"), midi("F#5")], 98)
        else:
            rp, iv = chord(c)
            pw = power(rp)
            bp = bass_root(rp)
            if sec in ("verse", "verse2"):
                for i in range(8):
                    acc = i in (0, 3, 6)
                    s.chordnotes(GL, b0 + i * 0.5, 0.46 if acc else 0.3, pw, 106 if acc else 82)
                    if sec == "verse2" or acc:
                        s.chordnotes(GR, b0 + i * 0.5 + 0.01, 0.46 if acc else 0.3, pw, 100 if acc else 78)
                    s.note(BASS, b0 + i * 0.5, 0.42, bp + (12 if i in (3, 7) else 0), 100 if acc else 86)
                # brass stabs: on 1 and the and-of-2 (the "hey!" hits)
                v = voicing(c, 67)
                s.chordnotes(BRASS, b0, 0.4, v, 96)
                s.chordnotes(BRASS, b0 + 1.5, 0.4, v, 90)
            elif sec == "pre":
                for i in range(8):
                    s.chordnotes(GL, b0 + i * 0.5, 0.46, pw, 92 + (12 if i % 2 == 0 else 0))
                    s.chordnotes(GR, b0 + i * 0.5 + 0.01, 0.46, pw, 88 + (12 if i % 2 == 0 else 0))
                    s.note(BASS, b0 + i * 0.5, 0.45, bp, 96 + (8 if i % 2 == 0 else 0))
                s.chordnotes(STR, b0, 3.9, voicing(c, 60, 4), 70 + (bar - 20) * 3)
                s.chordnotes(PAD, b0, 3.9, voicing(c, 55, 3), 66)
            elif sec in ("chorus", "chorus2"):
                # GL: driving 8ths, GR: big sustained power chord with a push on the and-of-4
                for i in range(8):
                    s.chordnotes(GL, b0 + i * 0.5, 0.44, pw, 104 if i % 2 == 0 else 88)
                s.chordnotes(GR, b0, 3.4, pw + [pw[0] + 19], 104)
                for i in range(8):   # octave-popping bass, the slap-ish chorus drive
                    s.note(BASS, b0 + i * 0.5, 0.4, bp + (12 if i % 2 == 1 else 0), 104 if i % 2 == 0 else 94)
                s.chordnotes(STR, b0, 3.9, voicing(c, 62, 4), 82)
                s.chordnotes(PAD, b0, 3.9, voicing(c, 55, 3), 72)
            elif sec == "solo":
                for i in range(8):
                    acc = i in (0, 3, 6)
                    s.chordnotes(GL, b0 + i * 0.5, 0.46 if acc else 0.3, pw, 100 if acc else 80)
                    s.note(BASS, b0 + i * 0.5, 0.42, bp + (12 if i in (3, 7) else 0), 100 if acc else 86)
                s.chordnotes(GR, b0, 1.4, pw, 96)
                s.chordnotes(GR, b0 + 1.5, 2.3, pw, 92)
                s.chordnotes(PAD, b0, 3.9, voicing(c, 55, 3), 62)
                if c == "B":
                    s.chordnotes(BRASS, b0 + 2, 1.5, [midi("B4"), midi("D#5"), midi("F#5")], 92)

        # ---------------- drums
        crash_here = new_sec or bar % 8 == 0
        if crash_here:
            s.note(DR, b0, 1.0, CRASH, 112)
        if sec in ("chorus", "chorus2"):
            for i in range(8):
                if i == 0 and crash_here:
                    continue
                s.note(DR, b0 + i * 0.5, 0.2, RIDE if i % 2 == 0 else OHH, 92 if i % 2 == 0 else 70)
            kicks = [0, 1.5, 2, 3.5]
        elif sec == "pre":
            for i in range(8):
                s.note(DR, b0 + i * 0.5, 0.2, OHH if i % 2 == 1 else CHH, 78 if i % 2 == 0 else 66)
            kicks = [0, 1, 2, 3] if bar >= 24 else [0, 2, 2.5]   # four-on-the-floor build in the second half
        elif is_riff:
            for i in range(8):
                if i == 0 and crash_here:
                    continue
                s.note(DR, b0 + i * 0.5, 0.2, CHH, 86 if i % 2 == 0 else 64)
            kicks = [i * 0.5 for i, t in enumerate(RIFF[c].split()) if t.isupper()] + [0]
        else:
            for i in range(8):
                if i == 0 and crash_here:
                    continue
                s.note(DR, b0 + i * 0.5, 0.2, CHH, 84 if i % 2 == 0 else 62)
            kicks = [0, 1.5, 2, 2.5] if sec == "solo" else [0, 1.75, 2, 2.5]
        fill_big = last8
        fill_small = last4 and not last8
        cut = 2 if fill_big else (3 if fill_small else 4)
        for k in sorted(set(kicks)):
            if k < cut:
                s.note(DR, b0 + k, 0.2, KICK, 112)
        for sn in (1, 3):
            if sn < cut:
                s.note(DR, b0 + sn, 0.2, SNARE, 108)
        if sec == "pre" and bar == 27:
            # snare build into the chorus: 8ths then 16ths
            for i in range(4):
                s.note(DR, b0 + i * 0.5, 0.2, SNARE, 80 + i * 5)
            for i in range(8):
                s.note(DR, b0 + 2 + i * 0.25, 0.2, SNARE, 96 + i * 3)
            s.note(DR, b0 + 2, 0.2, KICK, 110)
            s.note(DR, b0 + 3, 0.2, KICK, 110)
        elif fill_big:
            fill(s, bar, True)
        elif fill_small:
            fill(s, bar, False)

    # ---------------- melodies
    verse_lead = [
        "B4:.5 E5:1 F#5:.5 G5:1 A5:1",
        "B5:1.5 A5:.5 G5:1 E5:1",
        "F#5:.5 G5:.5 A5:1 D5:1 F#5:1",
        "E5:3 r:1",
        "B4:.5 E5:1 F#5:.5 G5:1 A5:1",
        "B5:1.5 C6:.5 B5:1 G5:1",
        "A5:.5 B5:.5 A5:1 F#5:1 D5:1",
        "D#5:2 F#5:1 B5:1",
    ]
    for i, ln in enumerate(verse_lead):
        b = (4 + i) * 4
        s.line(SBR, b, ln, 104)
        s.line(SAW, b, ln, 84)
    for i, ln in enumerate(verse_lead):    # verse 2: trumpet doubles the lead on the second half
        b = (12 + i) * 4
        s.line(SBR, b, ln, 106)
        s.line(SAW, b, ln, 88)
        if i >= 4:
            s.line(TPT, b, ln, 98)

    pre_lead = [
        "C5:1 E5:1 A5:2",
        "D5:1 F#5:1 B5:2",
        "C6:2 B5:1 G5:1",
        "A5:4",
        "E5:1 A5:1 C6:2",
        "D6:1 B5:1 F#5:2",
        "G5:1 C6:1 E6:2",
        "D6:2 r:1 A5:.5 C6:.5",
    ]
    for i, ln in enumerate(pre_lead):
        b = (20 + i) * 4
        s.line(SBR, b, ln, 100, legato=0.97)
        s.line(SAW, b, ln, 80, legato=0.97)

    chorus_a = [
        "B5:1.5 A5:.5 G5:1 D5:1",
        "F#5:1.5 G5:.5 A5:2",
        "G5:1 B5:1 E6:1.5 D6:.5",
        "C6:2 B5:1 A5:1",
        "B5:1.5 A5:.5 G5:1 D6:1",
        "D6:1 C6:.5 B5:.5 A5:2",
        "E6:1.5 D6:.5 C6:1 E6:1",
        "D6:3 A5:.5 C6:.5",
    ]
    chorus_b = chorus_a[:4] + [
        "C6:1.5 B5:.5 A5:1 E5:1",
        "G5:1 A5:1 C6:1 E6:1",
        "D#6:2 B5:2",
        "F#5:1 A5:1 B5:1 D#6:1",
    ]
    for i, ln in enumerate(chorus_a + chorus_b):
        b = (28 + i) * 4
        s.line(TPT, b, ln, 108)
        s.line(BRASS, b, ln, 98, shift=-12)
        s.line(SAW, b, ln, 70)

    solo = [
        "E5:.5 G5:.5 A5:.5 B5:.5 D6:.5 B5:.5 A5:.5 G5:.5",
        "E5:1 G5:.5 C6:1.5 B5:.5 G5:.5",
        "A5:.5 C6:.5 E6:1 D6:.5 C6:.5 A5:1",
        "B5:2 D#6:.5 F#6:.5 B5:1",
        "E6:1.5 D6:.5 B5:1 G5:1",
        "C6:.5 B5:.5 G5:.5 E5:.5 G5:1 C6:1",
        "A5:1 C6:1 E6:1 A6:1",
        "F#6:.5 D#6:.5 B5:.5 F#5:.5 D#5:1 B4:1",
    ]
    for i, ln in enumerate(solo):
        s.line(SOLO, (48 + i) * 4, ln, 110, shift=-12, legato=0.98)

    call = {
        "R1": "E5:.5 r:.5 E5:.5 G5:1 E5:.5 A5:1",
        "R2": "B5:1.5 A5:.5 G5:1 D5:1",
        "R4": "C6:1 r:.5 C6:.5 D6:1 B5:1",
        "R5": "C6:1 D6:1 D#6:2",
    }
    for i, r in enumerate(("R1", "R2", "R1", "R4", "R1", "R2", "R1", "R5")):
        b = (56 + i) * 4
        s.line(SBR, b, call[r], 106)
        s.line(SAW, b, call[r], 84)
        if i >= 4:
            s.line(TPT, b, call[r], 100)
    return s


# =============================================================== TRACK 2: GIANT ROBOT
def robot():
    s = Song(tempo_us=415000, bars=48, seed=1979)   # 144.6 bpm
    GL, GR, BASS, BRASS, TPT, HRN, TBN, STR, CHOIR, TIMP, HIT, OST, TUBA = 0, 1, 2, 3, 4, 5, 6, 7, 8, 10, 11, 12, 13
    s.chan(GL, 30, vol=80, pan=20, reverb=20)
    s.chan(GR, 30, vol=80, pan=108, reverb=20)
    s.chan(BASS, 33, vol=104, pan=64, reverb=5)
    s.chan(BRASS, 61, vol=94, pan=64, reverb=60)
    s.chan(TPT, 56, vol=106, pan=74, reverb=60)
    s.chan(HRN, 60, vol=110, pan=48, reverb=70)
    s.chan(TBN, 57, vol=98, pan=56, reverb=60)
    s.chan(STR, 48, vol=86, pan=36, reverb=70)
    s.chan(CHOIR, 52, vol=88, pan=80, reverb=90)
    s.chan(TIMP, 47, vol=112, pan=64, reverb=60)
    s.chan(HIT, 55, vol=96, pan=64, reverb=60)
    s.chan(OST, 48, vol=82, pan=92, reverb=45)
    s.chan(TUBA, 58, vol=84, pan=64, reverb=40)
    s.chan(DR, 0, vol=108, pan=64, reverb=40)

    plan = []
    plan += [("intro", c) for c in "Cm Cm Ab Bb".split()]                       # 0-3
    plan += [("themeA", c) for c in "Cm Ab Bb Cm Cm Ab Fm G".split()]          # 4-11
    plan += [("themeB", c) for c in "Eb Bb Cm Ab Eb Bb Ab Bb".split()]         # 12-19
    plan += [("bridge", c) for c in "Ab Bb Gm Cm Ab Bb Csus4 C".split()]       # 20-27
    plan += [("climax", c) for c in "F C Dm Bb F C Bb C".split()]              # 28-35
    plan += [("reprise", c) for c in "Cm Ab Bb Cm Cm Ab Fm G".split()]         # 36-43
    plan += [("outro", c) for c in "Ab Bb G G".split()]                         # 44-47 -> loops to Cm
    assert len(plan) == 48

    def power(rp, lo=40):
        r = in_range(rp, lo)
        return [r, r + 7, r + 12]

    prev = None
    for bar, (sec, c) in enumerate(plan):
        b0 = bar * 4
        new_sec = sec != prev
        prev = sec
        rp, iv = chord(c)
        pw = power(rp)
        broot = in_range(rp, 28)          # E1..D#2
        troot = in_range(rp, 41)          # timpani F2..E3
        last4 = bar % 4 == 3
        last8 = bar % 8 == 7

        # ---------------- harmony instruments
        if sec == "intro":
            # "DA, d-DAAA": the launch hits
            v = voicing(c, 60, 4)
            for t, d, vel in ((0, 0.5, 112), (0.75, 0.25, 96), (1.5, 2.3, 110)):
                s.chordnotes(BRASS, b0 + t, d, v, vel)
                s.chordnotes(TBN, b0 + t, d, [p - 12 for p in voicing(c, 48, 2)], vel - 6)
                s.chordnotes(GL, b0 + t, d, pw, vel - 4)
                s.chordnotes(GR, b0 + t + 0.01, d, pw, vel - 6)
                s.note(BASS, b0 + t, d, broot, vel - 6)
                s.note(TIMP, b0 + t, min(d, 1.0), troot, vel)
            s.chordnotes(HIT, b0, 0.5, voicing(c, 60, 3), 108)
            s.chordnotes(HIT, b0 + 1.5, 0.5, voicing(c, 60, 3), 100)
            # 8th-note string ostinato underneath, getting louder
            for i in range(4, 8):
                s.note(OST, b0 + i * 0.5, 0.4, in_range(rp, 55) + (7 if i % 2 else 0), 70 + bar * 6)
            if bar == 3:   # timpani roll into the theme
                for i in range(8):
                    s.note(TIMP, b0 + 2 + i * 0.25, 0.25, troot, 70 + i * 6)
        else:
            # guitars: heavy 8th chugs (themes), sustained in the bridge/outro
            if sec in ("bridge", "outro"):
                s.chordnotes(GL, b0, 3.8, pw, 96)
                s.chordnotes(GR, b0 + 0.01, 3.8, pw, 92)
            else:
                for i in range(8):
                    acc = i in (0, 3, 6) if sec in ("themeA", "reprise") else i % 2 == 0
                    s.chordnotes(GL, b0 + i * 0.5, 0.46 if acc else 0.3, pw, 104 if acc else 80)
                    s.chordnotes(GR, b0 + i * 0.5 + 0.01, 0.46 if acc else 0.3, pw, 100 if acc else 76)
            # bass + tuba
            if sec in ("bridge", "outro"):
                for i in range(4):
                    s.note(BASS, b0 + i, 0.9, broot, 98)
                s.note(TUBA, b0, 3.8, broot + 12, 92)
            else:
                for i in range(8):
                    s.note(BASS, b0 + i * 0.5, 0.44, broot + (12 if i == 7 else 0), 100 if i % 2 == 0 else 88)
                s.note(TUBA, b0, 1.8, broot + 12, 96)
                s.note(TUBA, b0 + 2, 1.8, broot + 12, 90)
            # string ostinato: root-5th-octave-5th 8ths (the "robot gears turning")
            if sec in ("themeA", "themeB", "climax", "reprise"):
                base = in_range(rp, 55)
                pat = [0, 7, 12, 7, 0, 7, 12, 15 if 3 in iv else 16]
                for i, d in enumerate(pat):
                    s.note(OST, b0 + i * 0.5, 0.42, base + d, 92 if i % 4 == 0 else 78)
            # pads
            if sec in ("themeB", "bridge", "climax", "reprise", "outro"):
                s.chordnotes(CHOIR, b0, 3.95, voicing(c, 60, 4 if sec in ("climax", "reprise") else 3),
                             86 if sec in ("climax", "reprise", "outro") else 76)
            if sec in ("themeA", "bridge"):
                s.chordnotes(STR, b0, 3.95, voicing(c, 53, 4), 74)
            # brass punctuation
            if sec in ("themeA", "reprise"):
                s.chordnotes(TBN, b0, 0.9, [p - 12 for p in voicing(c, 50, 3)], 100)
                s.chordnotes(TBN, b0 + 2.5, 0.45, [p - 12 for p in voicing(c, 50, 3)], 92)
            if sec in ("themeB", "climax"):
                s.chordnotes(BRASS, b0, 1.6, voicing(c, 55, 3), 84)
                s.chordnotes(BRASS, b0 + 2, 1.6, voicing(c, 55, 3), 80)
                s.chordnotes(TBN, b0, 3.8, [p - 12 for p in voicing(c, 48, 2)], 82)
            if sec == "outro":
                s.chordnotes(BRASS, b0, 3.8, voicing(c, 58, 4), 96)
                s.chordnotes(TBN, b0, 3.8, [p - 12 for p in voicing(c, 48, 3)], 94)
            # timpani + orchestra hits
            if sec in ("themeA", "reprise", "climax"):
                s.note(TIMP, b0, 0.9, troot, 108)
                s.note(TIMP, b0 + 2.5, 0.5, troot, 92)
            elif sec == "bridge":
                for i in range(8):   # tribal timpani 8ths
                    s.note(TIMP, b0 + i * 0.5, 0.45, troot if i % 4 != 3 else troot + 7 - (12 if troot + 7 > 55 else 0),
                           100 if i % 4 == 0 else 78)
            elif sec == "themeB":
                s.note(TIMP, b0, 0.9, troot, 100)
            if new_sec or (sec in ("climax", "reprise") and bar % 2 == 0) or sec == "outro":
                s.chordnotes(HIT, b0, 0.6, voicing(c, 60, 3), 110)
            if sec == "outro" and bar >= 46:
                for i in range(16):   # G pedal: timpani roll crescendo back to the launch hits
                    s.note(TIMP, b0 + i * 0.25, 0.25, troot, min(124, 60 + (bar - 46) * 32 + i * 2))
                if bar == 47:
                    s.chordnotes(HIT, b0 + 3, 0.4, [midi("G4"), midi("B4"), midi("D5"), midi("F5")], 116)

        # ---------------- drums
        crash_here = new_sec or bar % 4 == 0
        if crash_here:
            s.note(DR, b0, 1.5, CRASH, 114)
            if sec in ("climax", "reprise", "intro"):
                s.note(DR, b0, 1.5, CRASH2, 104)
        if sec == "intro":
            for t in (0, 0.75, 1.5):
                s.note(DR, b0 + t, 0.2, KICK, 116)
                s.note(DR, b0 + t, 0.2, FLOOR_LO, 100)
            s.note(DR, b0 + 1.5, 0.2, SNARE, 110)
            if bar != 3:
                s.note(DR, b0 + 3, 0.2, SNARE, 96)
                s.note(DR, b0 + 3.5, 0.2, SNARE, 104)
            kicks, snares = [], []
        elif sec in ("themeA", "reprise"):
            # half-time stomp: snare only on 3, kicks push around it
            for i in range(8):
                if not (i == 0 and crash_here):
                    s.note(DR, b0 + i * 0.5, 0.2, RIDE if sec == "reprise" else CHH, 84 if i % 2 == 0 else 64)
            kicks = [0, 0.75, 1.5, 3.5] if sec == "themeA" else [0, 0.5, 0.75, 1.5, 3, 3.5]
            snares = [2]
        elif sec in ("themeB", "climax"):
            for i in range(4):
                if not (i == 0 and crash_here):
                    s.note(DR, b0 + i, 0.2, CRASH if (sec == "climax" and i == 2) else RIDE, 96 if i % 2 == 0 else 84)
                s.note(DR, b0 + i + 0.5, 0.2, RIDE, 70)
            kicks = [0, 1.5, 2, 3.5]
            snares = [1, 3]
        elif sec == "bridge":
            # tom groove (floor toms march) under the choir
            for i in range(8):
                s.note(DR, b0 + i * 0.5, 0.2, FLOOR_LO if i % 2 == 0 else FLOOR_HI, 96 if i % 4 == 0 else 78)
            kicks = [0, 2]
            snares = [3] if bar % 2 else []
        else:   # outro
            for i in range(4):
                s.note(DR, b0 + i, 0.2, RIDE, 90)
            kicks = [0, 2] if bar < 46 else [0, 1, 2, 3]
            snares = [1, 3] if bar < 46 else []
        big = last8
        small = last4 and not last8
        cut = 2 if big else (3 if small else 4)
        if bar == 47:
            # snare roll crescendo under the timpani roll, last 2 beats; ends on a flam into bar 1's hits
            for i in range(16):
                s.note(DR, b0 + i * 0.25, 0.2, SNARE, 60 + i * 4)
            cut = 0
        elif bar == 46:
            for i in range(8):
                s.note(DR, b0 + i * 0.5, 0.2, SNARE, 64 + i * 3)
        for k in kicks:
            if k < cut:
                s.note(DR, b0 + k, 0.2, KICK, 114)
        for sn in snares:
            if sn < cut:
                s.note(DR, b0 + sn, 0.2, SNARE, 110)
        if sec != "intro" and bar not in (46, 47):
            if big:
                fill(s, bar, True)
            elif small:
                fill(s, bar, False)

    # ---------------- melodies
    theme_a = [
        "G4:.75 G4:.25 C5:2 D5:.5 Eb5:.5",
        "Eb5:1.5 D5:.5 C5:1 Ab4:1",
        "D5:1.5 Bb4:.5 F5:2",
        "G5:2 Eb5:1 C5:1",
        "G4:.75 G4:.25 C5:2 D5:.5 Eb5:.5",
        "Ab5:1.5 G5:.5 Eb5:1 C5:1",
        "F5:1 Ab5:1 C6:1.5 Bb5:.5",
        "B5:2 D6:2",
    ]
    theme_b = [
        "Bb4:.5 Eb5:.5 G5:1.5 F5:.5 Eb5:1",
        "F5:1.5 D5:.5 Bb4:2",
        "C5:.5 Eb5:.5 G5:1.5 Ab5:.5 G5:1",
        "Ab5:2 G5:1 F5:1",
        "Eb5:.5 G5:.5 Bb5:1.5 Ab5:.5 G5:1",
        "F5:1 G5:.5 Ab5:.5 Bb5:2",
        "C6:1.5 Bb5:.5 Ab5:1 Eb5:1",
        "D5:1 F5:1 Bb5:2",
    ]
    bridge = [
        "C5:2 Eb5:2",
        "D5:2 F5:2",
        "G5:2 Bb5:2",
        "G5:4",
        "Ab5:2 C6:2",
        "Bb5:2 D6:2",
        "F5:4",
        "E5:2 G5:2",
    ]
    outro = [
        "Ab5:1.5 G5:.5 F5:1 Eb5:1",
        "D5:1 F5:1 Bb5:2",
        "B5:4",
        "D6:2 B5:1 G5:1",
    ]
    # theme A: horns + trombones carry it low and heroic, strings on top
    for i, ln in enumerate(theme_a):
        b = (4 + i) * 4
        s.line(HRN, b, ln, 108, shift=-12)
        s.line(STR, b, ln, 84, legato=0.98)
    # theme B: trumpet fanfare, horns an octave under
    for i, ln in enumerate(theme_b):
        b = (12 + i) * 4
        s.line(TPT, b, ln, 110)
        s.line(HRN, b, ln, 100, shift=-12)
    # bridge: choir-like strings + horns
    for i, ln in enumerate(bridge):
        b = (20 + i) * 4
        s.line(STR, b, ln, 92, legato=0.99)
        s.line(HRN, b, ln, 96, shift=-12, legato=0.99)
    # climax: theme B up a whole step (F major), everyone
    for i, ln in enumerate(theme_b):
        b = (28 + i) * 4
        s.line(TPT, b, ln, 114, shift=2)
        s.line(HRN, b, ln, 106, shift=-10)
        s.line(STR, b, ln, 90, shift=2, legato=0.98)
    # reprise: theme A in full (trumpets on top)
    for i, ln in enumerate(theme_a):
        b = (36 + i) * 4
        s.line(TPT, b, ln, 110)
        s.line(HRN, b, ln, 106, shift=-12)
        s.line(STR, b, ln, 88, legato=0.98)
    for i, ln in enumerate(outro):
        b = (44 + i) * 4
        s.line(TPT, b, ln, 110, legato=0.97)
        s.line(HRN, b, ln, 104, shift=-12, legato=0.97)
    return s


# =============================================================== render
def run(cmd, **kw):
    return subprocess.run(cmd, check=True, stdout=subprocess.PIPE, stderr=subprocess.PIPE, text=True, **kw)


def measure(path):
    """(integrated LUFS, true peak dBTP) of an audio file."""
    r = subprocess.run(["ffmpeg", "-hide_banner", "-nostats", "-i", path, "-af", "ebur128=peak=true", "-f", "null", "-"],
                       stdout=subprocess.PIPE, stderr=subprocess.PIPE, text=True)
    tail = r.stderr[r.stderr.rfind("Summary:"):]
    lufs = float(re.search(r"I:\s+(-?[\d.]+) LUFS", tail).group(1))
    peak = float(re.search(r"Peak:\s+(-?[\d.inf]+) dBFS", tail).group(1))
    return lufs, peak


def pass_lag(raw, n, work, search=2000):
    """Samples by which pass 3 starts later than n samples after pass 2 (cross-correlation, mono)."""
    pcm = os.path.join(work, "lag.pcm")
    run(["ffmpeg", "-y", "-hide_banner", "-loglevel", "error", "-i", raw, "-ac", "1", "-f", "s16le", pcm])
    with open(pcm, "rb") as f:
        a = array.array("h", f.read())
    os.remove(pcm)
    best = None
    for at in (n + SR // 2, n + n // 2):            # two spots in pass 2; they must agree
        ref = [(i, a[at + i]) for i in range(0, SR // 3, 6)]
        top = max(range(-search, search + 1), key=lambda lag: sum(v * a[at + n + lag + i] for i, v in ref))
        if best is not None and abs(top - best) > 2:
            sys.exit(f"pass timing drifts ({best} vs {top} samples); cannot cut a clean loop")
        best = top
    return best


CHAIN = ("highpass=f=32,equalizer=f=220:t=q:w=1.0:g=-2.0,equalizer=f=2800:t=q:w=1.2:g=1.5,"
         "acompressor=threshold=0.125:ratio=2.5:attack=8:release=150:makeup=1")


def render(song, sf2, out_ogg, work):
    name = os.path.splitext(os.path.basename(out_ogg))[0]
    mid = os.path.join(work, name + ".mid")
    raw = os.path.join(work, name + "_raw.wav")
    pre = os.path.join(work, name + "_pre.wav")
    fin = os.path.join(work, name + "_final.wav")
    song.write_midi(mid, passes=3)
    run(["fluidsynth", "-ni", "-q", "-g", "0.5", "-r", str(SR), "-O", "float", "-T", "wav",
         "-o", "synth.polyphony=1024", "-F", raw, sf2, mid])
    n = int(round(song.seconds() * SR))
    # fluidsynth's MIDI player keeps time in whole milliseconds, so pass 3 does not start exactly n samples after
    # pass 2 (we saw ~30 samples off). Measure the real period by cross-correlating the two passes and cut exactly
    # one real period starting where pass 2 nominally starts: start and end land on the same musical phase.
    period = n + pass_lag(raw, n, work)
    trim = f"atrim=start_sample={n}:end_sample={n + period},asetpts=N/SR/TB"
    # pass 1: measure loudness of the processed middle pass
    run(["ffmpeg", "-y", "-hide_banner", "-loglevel", "error", "-i", raw, "-af", f"{CHAIN},{trim}",
         "-c:a", "pcm_f32le", pre])
    lufs, _ = measure(pre)
    gain = TARGET_LUFS - lufs
    # pass 2: the same chain + gain + limiter over all three passes, then cut the middle one (periodic -> seamless)
    for _ in range(2):
        run(["ffmpeg", "-y", "-hide_banner", "-loglevel", "error", "-i", raw, "-af",
             f"{CHAIN},volume={gain:.2f}dB,alimiter=limit=0.89:attack=4:release=60:level=0,{trim}",
             "-c:a", "pcm_f32le", fin])
        lufs2, _ = measure(fin)
        if abs(lufs2 - TARGET_LUFS) < 0.4:
            break
        gain += TARGET_LUFS - lufs2
    run(["ffmpeg", "-y", "-hide_banner", "-loglevel", "error", "-i", fin, "-ar", str(SR),
         "-c:a", "libvorbis", "-b:a", "80k", out_ogg])
    lufs3, peak3 = measure(out_ogg)
    print(f"{out_ogg}: {period} samples (pass lag {period - n:+d}) ({period / SR:.2f} s), {60e6 / song.tempo_us:.1f} bpm, "
          f"{lufs3:.1f} LUFS, peak {peak3:.1f} dBTP")


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--sf2", default=os.environ.get("SENTAI_SF2", "/usr/share/sounds/sf2/FluidR3_GM.sf2"))
    ap.add_argument("--only", choices=("street", "robot"))
    ap.add_argument("--work", help="keep intermediate files here")
    a = ap.parse_args()
    if not os.path.isfile(a.sf2):
        sys.exit(f"soundfont not found: {a.sf2} (pass --sf2 or set SENTAI_SF2)")
    for tool in ("fluidsynth", "ffmpeg"):
        if not shutil.which(tool):
            sys.exit(f"needs {tool}")
    work = a.work or tempfile.mkdtemp(prefix="sentai_music_")
    os.makedirs(work, exist_ok=True)
    try:
        if a.only in (None, "street"):
            render(street(), a.sf2, os.path.join(ROOT, "audio", "music", "sentai_street.ogg"), work)
        if a.only in (None, "robot"):
            render(robot(), a.sf2, os.path.join(ROOT, "games", "sentai", "theme.ogg"), work)
    finally:
        if not a.work:
            shutil.rmtree(work, ignore_errors=True)


if __name__ == "__main__":
    main()
