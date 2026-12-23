# Lilith, the AI bartender: sidecar install and tiers

Lilith tends the bar at SMUCKO'S. Players talk to her by text or push-to-talk; she answers in her own (cloned) voice,
with lip sync, a mood and a bar action (pour, slide a drink, refuse, lean in, wipe a glass). Everything runs on the
**server/host machine**, on **one GPU at most**, shared with the game. The install steps up automatically to whatever
the machine can handle and steps down at runtime if a stage keeps timing out.

```
push-to-talk wav ─► whisper.cpp (CPU, base.en) ─► text ─┐        typed chat skips STT
game state (chips, last order, recent win/loss, tab) ───┤
                                                        ▼
            llama.cpp: call 1 picks the action (no persona, temp 0.3, JSON enum)
                       call 2 writes her line + mood (persona, temp 1.0, told what her body does)
                                                        ▼
            qwentts.cpp: Qwen3-TTS Base clone (speaker embedding only, no ref_text) ─► wav
                                                        ▼
            Rhubarb Lip Sync ─► mouth cues A-H,X ─► rhubarb_to_arkit.json blend shapes (Unity)
```

No Python ships. The sidecar is four native programs (llama-server, whisper-server, qwentts tts-server, rhubarb); the
orchestration is C# in `port/core/Bartender` (engine-free, tested in `port/tests/Bartender`), which the game server
runs in-process.

| File | What |
| --- | --- |
| `manifest.tsv` | Every pinned download (URL + sha256 + size; git commit for qwentts) and the tier `limit` rows. One source of truth for both installers and the C# planner. |
| `install.sh` / `install.ps1` | Installers (Linux / Windows): probe, pick a tier, download, verify, build qwentts.cpp, build the clone voice, write `install.json`. |
| `persona.json` | Lilith's persona (brief, style, liked lines, scripted lines, event barks, moods, actions). |
| `rhubarb_to_arkit.json` | Rhubarb mouth shapes and mood overlays as ARKit-52 blend-shape weights, for the Unity side. |
| `cli/` | `bartender-cli`: a dev driver for the Core API (probe, plan, run the real sidecar, pre-render, measure). Not shipped. |
| `port/core/Bartender/` | Probe parsing, `TierPlanner`, `BartenderBrain` (2-call split, rotating liked lines, repeat check, earlier words only while they matter, moods), `ScriptedBartender`, `StageGovernor`, HTTP clients, `PrerenderCache`, `BartenderService`, `BartenderHost` (the launcher). |

Models and binaries are never committed and never go in the game zips: the installer puts them in a per-user cache.

## Tiers

`--bartender=auto|full|compact|prerender|off` on the server command line (default auto). The planner keeps
**1.5 GB of VRAM free for the game** when the host also plays (`headroom_playing`); a dedicated headless server keeps
512 MB (`headroom_dedicated`, `--dedicated` for the installer). Budget = free VRAM − headroom. It always uses ONE GPU
(the one with the most free VRAM): llama-server gets `-dev <that device>`, tts-server `--device <that device>`.
Integrated GPUs are skipped unless a tier is forced, and even then a discrete card always wins (an APU's "free VRAM" is system RAM). Limits measured on an RTX 5080, 2026-12-20: llama 3514 MiB, full TTS 2965, compact TTS 1934; re-measured in a 15-line live session (take 2): llama 3738 median / 3992 max (its KV cache grows over a session), full TTS 3498, so the limits are now 4300 and 3800. Take 3 (18 lines): llama 3959 median / 3991 max, full TTS 3498 flat; the first start's pre-render (10 lines) peaked lower than that, at llama 2771 / TTS 2916 MiB, so it needs no extra room (an earlier one-off reading of 4716 MiB for the TTS during a pre-render wasn't seen again). Speech-to-text always runs on the CPU.

| Tier / rung | Needs (budget) | LLM (Qwen3-4B-Instruct Q4_K_M) | Voice (Qwen3-TTS Base clone) | STT | Live chat | Planned VRAM |
| --- | --- | --- | --- | --- | --- | --- |
| full | ≥ 8100 MiB (≈ 9.6 GB free while playing) | GPU, all layers | 1.7B Q8_0 on the GPU | CPU base.en | yes | ~7.5 GB in play (llama ~3990 + TTS ~3500 MiB); the first start's pre-render peaks lower (2771 + 2916 MiB) |
| compact (GPU) | ≥ 6250 MiB | GPU, all layers | 0.6B Q8_0 on the GPU | CPU | yes | ~6.3 GB |
| compact (CPU voice) | ≥ 4300 MiB, ≥ 6 cores | GPU, all layers | 0.6B Q8_0 on the CPU | CPU | yes | ~4.3 GB |
| compact (partial) | ≥ 2000 MiB, ≥ 6 cores | GPU, as many layers as fit (rest CPU) | 0.6B Q8_0 on the CPU | CPU | yes | 2.0-4.3 GB |
| prerender | no usable GPU, ≥ 6 GB RAM | none | 0.6B Q8_0 on the CPU, **once**: every scripted line and event bark is rendered at first run and cached | none | no: scripted text replies (keyword intent → action → a pre-rendered line) | 0 |
| off | < 6 GB RAM, or `--bartender=off` | none | none | none | scripted text only | 0 |
| (cpu-live) | only when `full`/`compact` is forced with no GPU | CPU | 0.6B on the CPU | CPU | yes, slowly | 0 |

The VRAM figures are estimates (weights + KV cache at `-c 2048` + compute buffers + ~250 MiB driver context per
process), kept in `manifest.tsv` `limit` rows. **Measure them on real GPUs and correct the rows** (see below).

Step-down at runtime: every stage has a time limit (STT 6 s, both LLM calls 12 s, TTS first audio 4 s and at most
1.25x real time + 2 s, lip sync 5 s). A stage that fails or times out falls back at once (LLM → a scripted reply with
its pre-rendered voice; TTS → text only) and is counted. 3 failures in a row, or 4 of the last 6, trip the
`StageGovernor`; `BartenderHost.MaybeStepDownAsync` then re-probes and restarts the sidecar one rung lower. A rung that
fails to start (missing file, process exits, port taken, health check timeout) also steps down; the floor is `off`,
where she still answers with scripted text.

Why 0.6B for compact and prerender: on the speaker-embedding similarity proxy (Qwen3-TTS's own speaker encoder, cosine
to the reference; a male voice scores 0.926, halo's owner-approved GPU clone 0.996) the clones score 1.7B Q8 0.991,
1.7B Q4 0.991, **0.6B Q8 0.992**, 0.6B Q4 0.987, and 0.6B Q8 is ~1.5x faster than 1.7B Q8 on the CPU. Samples for a
listening check: `~/Projects/smuckodome-shots/ai_bartender/tts_variants/` (owner machine).

## Hardware table (expected)

| Machine | Free VRAM while playing | Auto rung | Expected reply latency (end of speech → audio) |
| --- | --- | --- | --- |
| No GPU / integrated only | - | prerender | instant (cached line), no live chat |
| GTX 1050 / 1650 (2-4 GB) | 1-3 GB | prerender or compact (partial) | partial: ~6-10 s |
| RTX 2060 6 GB, host playing | ~3.5-4.5 GB | compact (partial, ~28 of 36 layers) | ~6-10 s (TTS on the CPU dominates) |
| RTX 2060 6 GB, dedicated | ~5.9 GB | compact (GPU) | ~3-5 s |
| RTX 3060 12 GB / RX 6700 XT, host playing | ~8-9 GB | full | ~3-4 s |
| RTX 3080 / 4070+ (≥ 10 GB) | ≥ 8 GB | full | ~2-3 s |

Latency estimates combine the VM's CPU measurements below with published llama.cpp speeds for a 4B Q4 model
(~60-120 tok/s on these GPUs) and halo's Qwen3-TTS GPU figure (first audio ~0.15 s, ~0.45x real time on a P4000).
They are not measured yet; see "Test on a host GPU".

## Install

Linux (needs curl, sha256sum, tar, unzip; building qwentts.cpp needs git, cmake, a C++17 compiler, and Vulkan headers +
glslc for a Vulkan build):
```
tools/bartender/install.sh              # probe, pick the tier, install it (and every lower tier, for step-down)
tools/bartender/install.sh --probe      # only show what it sees and would pick
tools/bartender/install.sh --tier=all --dedicated --seed=$HOME/ai-models   # everything; reuse local files with the same sha256
```
Windows (PowerShell 5+; building qwentts.cpp needs git, CMake and the VS 2022 C++ build tools, plus the Vulkan SDK or
CUDA toolkit for a GPU build):
```
powershell -ExecutionPolicy Bypass -File tools\bartender\install.ps1 [-Tier auto|full|compact|prerender|off|all] [-Dedicated] [-Probe]
```

What it does:
1. Probes: `nvidia-smi` (NVIDIA free VRAM), `vulkaninfo --summary` (Linux) / `Win32_VideoController` (Windows) to pick
   the backend, then `llama-server --list-devices` from the downloaded llama.cpp for every vendor's free VRAM and the
   device name. Backend: Linux any GPU → Vulkan (NVIDIA too; one 36 MB build), Windows NVIDIA → CUDA 12.4 (+ cudart),
   other GPUs → Vulkan, none → CPU. `--backend=` overrides.
2. Downloads the pinned prebuilt binaries for the OS/backend: llama.cpp `b13002`, whisper.cpp `b5907` (CPU builds; STT
   is CPU-only by design), Rhubarb 1.14.0. Every file is sha256-checked; a bad file is deleted and the install stops.
3. Builds **qwentts.cpp** at commit `f7e9ad57` (no upstream releases). Prebuilt plan for the public game: a GitHub
   Actions workflow builds `tts-server` + `qwen-codec` for linux-x64 {cpu, vulkan} and win-x64 {cpu, vulkan, cuda} at the
   pinned commit and attaches the zips to our own release; their sha256s go into `manifest.tsv` as `bin qwentts` rows and
   the build step becomes a fallback. Until then `--qwentts-dir=DIR` / `-QwenttsDir` takes an existing build.
4. Downloads the models of the chosen tier **and every lower tier** (so step-down never needs a download) from pinned
   Hugging Face commits.
5. Builds the clone voice: `qwen-codec --talker <talker> -i voice_ref.wav` writes the speaker embedding (`.spk`) and
   codes (`.rvq`) per talker model. The runtime registers them **without ref_text** (speaker embedding only; with a
   transcript the voice goes flat).
6. Writes `<cache>/install.json`, which `BartenderHost` reads.

Disk: prerender ~1.3 GB, compact ~3.9 GB, full ~6.0 GB of models (+ ~0.3 GB of binaries and the qwentts build; the CUDA builds add ~0.6-1 GB).

Per-user locations (never the repo, never the zips):

| | Linux | Windows |
| --- | --- | --- |
| Cache (binaries, models, voice, pre-rendered lines, logs, install.json) | `${XDG_CACHE_HOME:-~/.cache}/smuckodome-bartender` | `%LOCALAPPDATA%\SmuckoDome\bartender` |
| Persona override + voice reference | `${XDG_CONFIG_HOME:-~/.config}/smuckodome-bartender/{persona.json,voice_ref.wav}` | `%APPDATA%\SmuckoDome\bartender\...` |

`--uninstall` / `-Uninstall` deletes the cache.

### Voice

The clone reference ("velvet purr", 61 s, made with Qwen3-TTS VoiceDesign) is not in the repo. Put it at the voice
reference path above (or `--voice-ref=`) before installing. Without it she speaks with the TTS model's default voice.

### Persona

`tools/bartender/persona.json` is Lilith's shipped persona. To tweak her without a commit, copy it to the persona
override path above (or set `SMUCKODOME_BARTENDER_PERSONA=/path/persona.json`) and edit the copy; a broken override is
reported and the shipped one is used. The pre-render cache is keyed by line text, so changed lines are rendered on the
next start.

## Running

The game server owns the sidecar: `BartenderHost.StartAsync` probes, plans, starts the processes on
**127.0.0.1:7866 (llama), 7867 (whisper), 7868 (tts)** (7865 reserved, 7869 spare), waits for their health checks,
registers the voice and builds `BartenderService`; `Stop()` kills only the processes it started. In the prerender tier
it starts tts-server only until every line is rendered, then stops it. If a port already answers (another server's
sidecar on the same machine), that rung does not start and it steps down: one bartender sidecar per machine.
The Unity call site is a TODO in `BartenderHost.cs` (boot, chat/push-to-talk routing, event barks, sending
audio + cues to clients).

`Stop()` also cancels a start or first-start pre-render in progress: the log says `bartender: start cancelled
(quitting)` or `bartender: pre-render cancelled (N of M lines done; the other K render on the next start)`, and the
next start renders only the missing lines. Each LLM reply logs `bartender: line retries N (reasons), llm X s; session
turns T, retries R (mean a turn, max, turns retried); top: reasons` (a retry costs about one LLM call; at most 2 a
turn, none started after 1.2 s of line calls). Orders: one waiting order per player on top of the one she's making;
a further order is refused as "queued".

Dev driver (needs the .NET 8 SDK; `DOTNET_ROOT` must point at it if it is not installed system-wide):
```
dotnet build tools/bartender/cli
B=tools/bartender/cli/bin/Debug/net8.0/bartender-cli
$B probe                                         # real probe + plan + the exact command lines
$B probe --fake-gpu="NVIDIA GeForce RTX 2060:6144:4200"   # what a 2060 with the game running would get
$B run --prerender --events --say="Can I get a whiskey sour?"           # auto tier, render missing lines, talk
$B run --bartender=compact --say="..." --wav=player.wav --repeat=3      # forced compact; prints per-stage SUMMARY lines
```

### What she's shown of the conversation

The line call sees earlier words only when the customer's words now are about them (`LineTopic.cs`, `LineText.TiesTo`): "Why not?" or
"Is it yours?" gets the last two exchanges with her reply, something unclear ("Are you any good?") the last one, an order or a new
subject none. Showing them every time made her go back to a subject for two more replies. A line that still does is cut or retried
(`LeftBehind`), except about one time in ten: a callback. A retry is told the reason and their words, never its rejected line: a 4B
model says again what it's shown. For the same reason nothing about one prop (the mirror) belongs in the brief or the shown examples;
she's told about it when it comes up (`MirrorHint`, `MirrorFact`).

`bartender-cli talks` plays the scripted conversations in `cli/talks.txt` (or `--file=cli/talks_switch.txt`: one question, then a change) to a running llama-server (text only) and counts the
replies stuck on a subject the player has left, and the ones on it that don't name it (read those: many are fine answers):
```
llama-server -m <the LLM gguf> --host 127.0.0.1 --port 9990 -c 2048 -np 2 --jinja -dev none -t 6
$B talks --llm=http://127.0.0.1:9990 --out=talks.tsv --seed=1 --time-scale=0.015     # on a CPU: 7-20 s a reply
```
`--time-scale` shrinks the measured times, so a slow CPU run retries as often as a GPU does.

### Variety and made-up history

- `Freshness.cs`: each line gets an angle ("dry understatement", "a soft warning about the drink"), dealt like a shuffled deck, about her,
  the drink, the room or what was just said, never the player's past. The words and openings of her last 14 lines, to anyone, cool down
  through a `logit_bias` on the line call: no prompt, no retry, and she never sees the word. Only words that are one token (asked of
  llama-server's `/tokenize` once a word): a bias on a piece of a word garbles others.
- What's in the prompt comes back: all the tone pairs in every prompt, and angles that named an outcome ("a tip", "what they'll be like
  after it"), became templates (56 tips in 1280 answers). So three pairs are dealt per answer from 28, angles say what to do and never
  what to say, and a sentence's shape ("You're not ...", "You're asking ...", `LineText.Frames`) rests for 25 lines, to anyone. A night
  starts with the model's stock lines already resting (`Freshness.Stock`).
- Dry, not poetic (`LineTone.cs`): the persona's "tone" pairs (something said to her -> an approved line, word for word) show how a joke
  of hers works, the angles ask for jokes about the person or their words, and imagery or a comparison comes at most once in ten lines. Also there:
  no hint read out, no order read back, nothing free, no drink that isn't on the menu, no sentence twice in a night.
- A repair never leaves a sentence hanging: a cut that takes away what the next sentence leans on, or a question's answer, isn't made (a
  retry instead). Most answers that made no sense came from cuts.
- Never cool down a common verb: with "like" cooled, "Do you like it here?" got "I don't it. I it."
- `LineMadeUp.cs` (part of `HistoryClaim`): what a calm line says a player did or keeps doing that tonight doesn't show is cut or
  retried. When she snaps, anything goes. The chip count is in her prompt only when money comes up.
- Slips that cost a retry before are mended in place: "Ah, Rosa.", "Another ...", the third pour that opens with the drink, "a shot".

`measure_talks.py FILE.tsv...` counts it (`--claims` prints the calm lines to judge by hand, `--pairs BEFORE AFTER N` random answers to
the same questions); `cli/talks_night.txt` is one long night with three customers. On a graphics card, before and after in one command:
```
tools/bartender/talks_batch.sh        # results and summary.txt in ~/pctest_out/lilith-variety
```

## Measured on the VM (CPU only: Ryzen 9 3950X, 12 vCPU, no GPU)

Other agents were busy on the VM (load average 4-9), so these are busy-machine numbers.

**Install** (`install.sh --tier=all --seed=~/ai-models`: models seeded from disk, ~270 MB of binaries + whisper model
downloaded, qwentts.cpp CPU build, two clone voices): 60 s. Clone voice build (`qwen-codec --talker`): ~10 s per talker.

**Prerender tier** (auto on this VM), first start: 36 lines (21 scripted replies + 15 event barks) rendered in 447 s,
~12 s a line: synth median 6.3 s (0.6B Q8 streamed on the CPU, RTF 1.28), Rhubarb dialog-text lip sync median 5.8 s.
tts-server then stops. Later starts: the cache is complete, so no sidecar runs at all; a chat reply (keyword intent →
scripted line → cached wav + cues) takes < 1 ms.

**Forced compact with no GPU** (rung cpu-live: LLM, TTS and STT all on the CPU), 14 exchanges (10 typed, 4
push-to-talk), median / max in seconds:

| Stage | median | max |
| --- | --- | --- |
| sidecar start (llm / stt / tts) | 3 / 0.5 / 1.5 | |
| STT whisper.cpp base.en (CPU) | 0.67 | 0.90 |
| LLM action call | 1.95 | 2.88 |
| LLM line, time to first token | 1.72 | 4.76 (cold prompt cache) |
| LLM both calls | 6.26 | 10.2 |
| TTS first audio (streamed) | 0.20 | 0.26 |
| TTS whole line (0.6B Q8, RTF ~1.25) | 5.15 | 9.13 |
| audio length | 4.16 | 7.44 |
| Rhubarb phonetic lip sync | 1.89 | 2.54 |
| **total (wav in → wav + cues out)** | **13.8** | **19.0** |

One TTS timeout came from a 2-word line that kept generating; the TTS request now caps `max_new_tokens` by line
length (rerun: 6/6 fine, total median 12.7 s). So the CPU alone is too slow for live chat, as planned: live tiers need
the LLM on a GPU.

**Qwen3-TTS talker variants on this CPU** (`qwen-tts` CLI, 4 lines, model load included; similarity = speaker-encoder
cosine to the reference, male floor 0.926):

| Talker | Size | RTF | Similarity mean (min) |
| --- | --- | --- | --- |
| 1.7B Base Q8_0 (full) | 2.08 GB | 1.88 | 0.991 (0.989) |
| 1.7B Base Q4_K_M | 1.22 GB | 1.55 | 0.991 (0.990) |
| 0.6B Base Q8_0 (compact, prerender) | 0.99 GB | 1.33 | 0.992 (0.990) |
| 0.6B Base Q4_K_M | 0.63 GB | 1.15 | 0.987 (0.984) |

## Known issues

- The 4B model often opens with the customer's name ("Vinny. Another?") and her lines get short and samey within one
  conversation; the repeat check catches near-copies only. Candidates: a style rule against name openers, more varied
  liked lines, or a 7-9B model on full-tier GPUs (only a different GGUF row).
- The action call misfires sometimes at temperature 0.3 ("Hi." → lean_in, a blackjack complaint → refuse).
- The reply is returned after the whole line is synthesised and lip-synced; streaming TTS audio to the client (first
  audio is ~0.2 s) and running Rhubarb in parallel would cut perceived latency by several seconds.
- install.ps1 is untested (no Windows machine or pwsh on the VM).

## Test on a host GPU (e.g. the RTX 2060 on the Windows host)

1. Install: `install.ps1 -Tier all -Backend cuda` (and once more with `-Backend vulkan -Cache <another dir>` to compare
   backends). Put the voice reference in `%APPDATA%\SmuckoDome\bartender\voice_ref.wav` first.
2. `bartender-cli probe` and `probe --dedicated`: check the free VRAM it reads matches Task Manager, and the rung.
3. Without the game: `run --bartender=full --repeat=3 --script=lines.txt` then `--bartender=compact`, and with the
   planner's auto choice. Record the `SUMMARY` lines.
4. With the game running and the host playing in the casino: repeat step 3 with auto.
5. What to measure:
   - **Reply latency**: `stt_s`, `llm_action_s`, `llm_say_ttft_s`, `llm_total_s`, `tts_first_audio_s`, `tts_total_s`,
     `audio_s`, `lipsync_s`, `total_s` (median and max over ≥ 10 exchanges). Target: `total_s` ≤ 5 s for full/compact.
   - **The game's FPS drop**: FPS in the casino with the sidecar idle and while she answers, vs `--bartender=off`
     (avg and 1% lows). Target: < 10% average drop while idle, no hitch > 100 ms while she answers.
   - **VRAM**: `nvidia-smi --query-compute-apps=pid,used_memory --format=csv` (or Task Manager per process) for
     llama-server and tts-server after loading and after 10 replies. Compare with the `vram_*` limit rows and correct
     them; check the game never runs out of VRAM (headroom 1.5 GB).
   - **Step-down**: start a heavy GPU load mid-session and check the governor steps down instead of stalling.
   - Voice quality: listen to the full (1.7B) and compact (0.6B) lines side by side.

## Licences

Everything the sidecar downloads or runs is permissive. Nothing GPL ships: Kokoro (whose phonemizer pulls in GPL-3.0
espeak-ng) was dropped from the shipped path; the prerender tier uses the Qwen clone on the CPU instead.

| Component | Licence | Notes |
| --- | --- | --- |
| llama.cpp / ggml (llama-server) | MIT | prebuilt release b13002 |
| NVIDIA CUDA runtime DLLs (cudart bundle, CUDA builds only) | NVIDIA CUDA EULA (redistributable runtime) | optional; Vulkan builds avoid it |
| whisper.cpp (whisper-server) | MIT | prebuilt release b5907 |
| Whisper base.en / small.en weights (ggml conversion) | MIT (OpenAI) | |
| qwentts.cpp (tts-server, qwen-codec) | MIT | built from source at f7e9ad57 |
| Qwen3-TTS-12Hz 0.6B/1.7B Base + Tokenizer-12Hz (GGUF by Serveurperso) | Apache-2.0 | |
| Qwen3-4B-Instruct-2507 (GGUF by unsloth) | Apache-2.0 | |
| Rhubarb Lip Sync 1.14.0 | MIT | bundles PocketSphinx (BSD-2-Clause) and its acoustic model |
| "velvet purr" reference voice | owner's asset | made with Qwen3-TTS VoiceDesign (Apache-2.0 model output); not in the repo |
| port/core/Bartender, these scripts, persona.json | the game's own code and content | |
