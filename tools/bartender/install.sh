#!/usr/bin/env bash
# Lilith bartender sidecar installer (Linux). Windows: install.ps1. Everything is described in README.md.
#
#   tools/bartender/install.sh                      probe the machine, pick a tier, download + build what it needs
#   tools/bartender/install.sh --tier=compact       force a tier: auto|full|compact|prerender|off|all
#   tools/bartender/install.sh --dedicated          headless server: plan with less VRAM headroom (no game on this GPU)
#   tools/bartender/install.sh --probe              only print what the probe sees and the tier it would pick
#   tools/bartender/install.sh --uninstall          delete the cache (models, binaries, voice, pre-rendered lines)
# Other options:
#   --backend=auto|cpu|vulkan|cuda   llama.cpp / qwentts build (auto: any GPU -> vulkan, none -> cpu)
#   --cache=DIR                      default ${XDG_CACHE_HOME:-~/.cache}/smuckodome-bartender
#   --voice-ref=WAV                  clone reference (default ${XDG_CONFIG_HOME:-~/.config}/smuckodome-bartender/voice_ref.wav)
#   --seed=DIR[:DIR]                 reuse files already on disk (same name + same sha256) instead of downloading
#   --qwentts-dir=DIR                use an existing qwentts.cpp build (DIR/build/tts-server) instead of building one
#   --stt=base|small                 whisper model (base.en default; small.en is ~2x slower on the CPU, more accurate)
#   --jobs=N                         build jobs (default: all cores)
# Needs: bash, curl, sha256sum, tar, unzip; to build qwentts.cpp: git, cmake, a C++17 compiler (+ Vulkan headers and
# glslc for --backend=vulkan, the CUDA toolkit for cuda). Nothing is written outside the cache dir.
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
MANIFEST="$HERE/manifest.tsv"
OS=linux
TIER=auto; BACKEND=auto; DEDICATED=0; PROBE_ONLY=0; UNINSTALL=0; STT=base
CACHE="${XDG_CACHE_HOME:-$HOME/.cache}/smuckodome-bartender"
CONF="${XDG_CONFIG_HOME:-$HOME/.config}/smuckodome-bartender"
VOICE_REF=""; SEEDS="${BARTENDER_SEED:-}"; QWENTTS_DIR=""; JOBS="$(nproc 2>/dev/null || echo 4)"
for a in "$@"; do
	case "$a" in
		--tier=*) TIER="${a#*=}" ;;
		--backend=*) BACKEND="${a#*=}" ;;
		--dedicated) DEDICATED=1 ;;
		--probe) PROBE_ONLY=1 ;;
		--uninstall) UNINSTALL=1 ;;
		--cache=*) CACHE="${a#*=}" ;;
		--voice-ref=*) VOICE_REF="${a#*=}" ;;
		--seed=*) SEEDS="${a#*=}" ;;
		--qwentts-dir=*) QWENTTS_DIR="${a#*=}" ;;
		--stt=*) STT="${a#*=}" ;;
		--jobs=*) JOBS="${a#*=}" ;;
		-h|--help) sed -n '2,20p' "$0"; exit 0 ;;
		*) echo "unknown option $a (see --help)" >&2; exit 2 ;;
	esac
done
case "$TIER" in auto|full|compact|prerender|off|all) ;; *) echo "--tier must be auto|full|compact|prerender|off|all" >&2; exit 2 ;; esac
case "$BACKEND" in auto|cpu|vulkan|cuda) ;; *) echo "--backend must be auto|cpu|vulkan|cuda" >&2; exit 2 ;; esac
[ -n "$VOICE_REF" ] || VOICE_REF="$CONF/voice_ref.wav"
say() { printf '[bartender] %s\n' "$*" >&2; }
die() { printf '[bartender] ERROR: %s\n' "$*" >&2; exit 1; }

if [ "$UNINSTALL" = 1 ]; then
	case "$CACHE" in */smuckodome-bartender|*/smuckodome-bartender/) ;; *) die "refusing to delete $CACHE (not a smuckodome-bartender dir)" ;; esac
	rm -rf -- "$CACHE"; say "removed $CACHE"; exit 0
fi

# ---------- manifest ----------
limit() { awk -F'\t' -v n="$1" '$1=="limit" && $2==n {print $3; f=1} END {if (!f) exit 1}' "$MANIFEST"; }
# row KIND ID OS BACKEND -> "file sha bytes url tiers" of the first match ("any" matches every OS / backend)
row() { awk -F'\t' -v k="$1" -v i="$2" -v o="$3" -v b="$4" \
	'$1==k && $2==i && ($3==o || $3=="any") && ($4==b || $4=="any") {print $6"\t"$7"\t"$8"\t"$9"\t"$5; exit}' "$MANIFEST"; }
models_for() { awk -F'\t' -v t="$1" '$1=="model" { n=split($5, a, ","); for (j=1;j<=n;j++) if (a[j]==t) print $2 }' "$MANIFEST"; }

# ---------- probe ----------
CORES="$(nproc 2>/dev/null || echo 1)"
RAM_MB="$(awk '/^MemTotal:/ {print int($2/1024)}' /proc/meminfo 2>/dev/null || echo 0)"
GPU_NAME=""; GPU_FREE=-1; GPU_VENDOR=""
if command -v nvidia-smi >/dev/null 2>&1; then
	line="$(nvidia-smi --query-gpu=name,memory.free --format=csv,noheader,nounits 2>/dev/null | sort -t, -k2 -n -r | head -1 || true)"
	if [ -n "$line" ]; then GPU_NAME="${line%,*}"; GPU_FREE="$(echo "${line##*,}" | tr -d ' ')"; GPU_VENDOR=nvidia; fi
fi
if [ -z "$GPU_NAME" ] && command -v vulkaninfo >/dev/null 2>&1; then
	# first discrete GPU (software and integrated devices are skipped, as the runtime planner does)
	GPU_NAME="$(vulkaninfo --summary 2>/dev/null | awk -F'= ' '/deviceType/ {t=$2} /deviceName/ {if (t ~ /DISCRETE/) {print $2; exit}}' || true)"
	[ -n "$GPU_NAME" ] && GPU_VENDOR=vulkan
fi
if [ "$BACKEND" = auto ]; then BACKEND=cpu; [ -n "$GPU_NAME" ] && BACKEND=vulkan; fi
say "probe: $CORES cores, ${RAM_MB} MiB RAM, GPU: ${GPU_NAME:-none}${GPU_NAME:+ (free ${GPU_FREE} MiB)}; backend $BACKEND"

mkdir -p "$CACHE/dl" "$CACHE/bin" "$CACHE/models" "$CACHE/voice" "$CACHE/logs"

# ---------- downloads ----------
sha_of() { sha256sum "$1" | cut -d' ' -f1; }
fetch() { # fetch FILE SHA URL DEST
	local file="$1" sha="$2" url="$3" dest="$4"
	if [ -f "$dest" ] && [ "$(sha_of "$dest")" = "$sha" ]; then return 0; fi
	local IFS=:
	for d in $SEEDS; do
		[ -d "$d" ] || continue
		while IFS= read -r cand; do
			if [ "$(sha_of "$cand")" = "$sha" ]; then
				cp --reflink=auto "$cand" "$dest.part" && mv "$dest.part" "$dest"; say "seeded $file from $cand"; return 0
			fi
		done < <(find "$d" -name "$file" -type f 2>/dev/null)
	done
	unset IFS
	say "downloading $file"
	curl -fsSL --retry 3 --retry-delay 2 -C - -o "$dest.part" "$url" || die "download failed: $url"
	local got; got="$(sha_of "$dest.part")"
	[ "$got" = "$sha" ] || { rm -f "$dest.part"; die "sha256 mismatch for $file (got $got, want $sha)"; }
	mv "$dest.part" "$dest"
}
install_bin() { # install_bin ID BACKEND -> prints the extract dir
	local r; r="$(row bin "$1" "$OS" "$2")"; [ -n "$r" ] || die "no $1 build for $OS/$2 in the manifest"
	local file sha bytes url; IFS=$'\t' read -r file sha bytes url _ <<<"$r"
	local dir="$CACHE/bin/$1-${sha:0:12}"
	if [ ! -f "$dir/.ok" ]; then
		fetch "$file" "$sha" "$url" "$CACHE/dl/$file"
		rm -rf "$dir"; mkdir -p "$dir"
		case "$file" in
			*.tar.gz) tar xzf "$CACHE/dl/$file" -C "$dir" ;;
			*.zip) unzip -q "$CACHE/dl/$file" -d "$dir" ;;
		esac
		touch "$dir/.ok"; rm -f "$CACHE/dl/$file"
	fi
	echo "$dir"
}
find_exe() { find "$1" -type f -name "$2" -perm -u+x 2>/dev/null | head -1; }

LLAMA_DIR="$(install_bin llama "$BACKEND")"
if [ "$BACKEND" = cuda ]; then install_bin llama-cudart cuda >/dev/null; fi
LLAMA_SERVER="$(find_exe "$LLAMA_DIR" llama-server)"; [ -n "$LLAMA_SERVER" ] || die "llama-server not found in $LLAMA_DIR"

# llama.cpp's own device list gives free VRAM for every vendor (and the device name the runtime passes to -dev)
if [ "$BACKEND" != cpu ]; then
	devs="$("$LLAMA_SERVER" --list-devices 2>&1 | sed -n 's/^ *\(\(CUDA\|Vulkan\|ROCm\)[0-9]*\): \(.*\) (\([0-9]*\) MiB, \([0-9]*\) MiB free)$/\5\t\1\t\3/p' || true)"
	# integrated GPUs report system RAM as free VRAM: a discrete card always wins (same test as ProbeParse.LooksIntegrated)
	igpu='integrated|uhd graphics|iris|llvmpipe|processor|ryzen|radeon[^\t]*graphics|radeon [0-9][0-9][0-9]m|\(radv (raven|raven2|picasso|renoir|cezanne|lucienne|barcelo|rembrandt|vangogh|mendocino|raphael|raphael_mendocino|phoenix|hawk_point|strix|strix_point|strix_halo|krackan|gfx11[0-9][0-9])'
	dev="$(printf '%s\n' "$devs" | grep -v -i -E "$igpu" | grep -v -i -E '^$' | sort -n -r | head -1 || true)"
	[ -n "$dev" ] || dev="$(printf '%s\n' "$devs" | sort -n -r | head -1 || true)"
	if [ -n "$dev" ]; then IFS=$'\t' read -r GPU_FREE GPU_DEV GPU_NAME <<<"$dev"; say "llama.cpp sees $GPU_DEV: $GPU_NAME, $GPU_FREE MiB free"
	else say "llama.cpp ($BACKEND) sees no GPU"; GPU_FREE=-1; fi
fi

# ---------- tier (same limit rows and order as port/core/Bartender/TierPlanner.cs) ----------
HEAD="$(limit headroom_playing)"; [ "$DEDICATED" = 1 ] && HEAD="$(limit headroom_dedicated)"
BUDGET=0; [ "$GPU_FREE" -ge 0 ] 2>/dev/null && BUDGET=$(( GPU_FREE > HEAD ? GPU_FREE - HEAD : 0 ))
auto_tier() {
	local llm full small mn cores_min
	llm="$(limit vram_llm)"; full="$(limit vram_tts_full)"; small="$(limit vram_tts_compact)"; mn="$(limit vram_llm_min)"; cores_min="$(limit cpu_tts_min_cores)"
	if [ "$BUDGET" -ge $(( llm + full )) ]; then echo full
	elif [ "$BUDGET" -ge $(( llm + small )) ] || { [ "$BUDGET" -ge "$mn" ] && [ "$CORES" -ge "$cores_min" ]; }; then echo compact
	elif [ "$RAM_MB" -ge "$(limit ram_min)" ]; then echo prerender
	else echo off; fi
}
[ "$TIER" = auto ] && TIER="$(auto_tier)"
say "VRAM budget ${BUDGET} MiB (headroom ${HEAD} MiB$([ "$DEDICATED" = 1 ] && echo ', dedicated')); tier: $TIER"
[ "$PROBE_ONLY" = 1 ] && exit 0
# full installs compact + prerender too, compact installs prerender: the runtime can step down without a download
case "$TIER" in
	all|full) TIERS="full compact prerender" ;;
	compact) TIERS="compact prerender" ;;
	prerender) TIERS="prerender" ;;
	off) TIERS="" ;;
esac
if [ -z "$TIERS" ]; then
	printf '{"version":1,"os":"%s","backend":"%s","cache":"%s","tiers":[],"bin":{},"models":{},"voices":{}}\n' "$OS" "$BACKEND" "$CACHE" > "$CACHE/install.json"
	say "tier off: nothing to install"; exit 0
fi
LIVE=0; case " $TIERS " in *" compact "*) LIVE=1 ;; esac

# ---------- binaries ----------
RHUBARB="$(find_exe "$(install_bin rhubarb any)" rhubarb)"
WHISPER_SERVER=""
if [ "$LIVE" = 1 ]; then WHISPER_SERVER="$(find_exe "$(install_bin whisper any)" whisper-server)"; fi

# qwentts.cpp has no prebuilt releases: build it at the pinned commit (or use --qwentts-dir).
if [ -z "$QWENTTS_DIR" ]; then
	IFS=$'\t' read -r _ QT_COMMIT _ QT_URL _ <<<"$(row src qwentts any any)"
	QWENTTS_DIR="$CACHE/bin/qwentts-${QT_COMMIT:0:12}-$BACKEND"
	if [ ! -x "$QWENTTS_DIR/build/tts-server" ]; then
		for t in git cmake c++; do command -v "$t" >/dev/null 2>&1 || die "building qwentts.cpp needs $t (or pass --qwentts-dir=DIR with a build)"; done
		say "building qwentts.cpp ${QT_COMMIT:0:12} ($BACKEND); this takes a few minutes"
		rm -rf "$QWENTTS_DIR"
		git clone -q "$QT_URL" "$QWENTTS_DIR"
		git -C "$QWENTTS_DIR" -c advice.detachedHead=false checkout -q "$QT_COMMIT"
		git -C "$QWENTTS_DIR" submodule update -q --init --recursive
		flags=(-DCMAKE_BUILD_TYPE=Release)
		[ "$BACKEND" = vulkan ] && flags+=(-DGGML_VULKAN=ON)
		[ "$BACKEND" = cuda ] && flags+=(-DGGML_CUDA=ON)
		gen=(); command -v ninja >/dev/null 2>&1 && gen=(-G Ninja)
		( cd "$QWENTTS_DIR" && cmake -B build "${gen[@]}" "${flags[@]}" >"$CACHE/logs/qwentts-build.log" 2>&1 \
			&& cmake --build build -j "$JOBS" --target tts-server qwen-codec >>"$CACHE/logs/qwentts-build.log" 2>&1 ) \
			|| die "qwentts.cpp build failed (log: $CACHE/logs/qwentts-build.log). The $BACKEND build needs cmake and a C++ compiler$([ "$BACKEND" = vulkan ] && echo ", plus the Vulkan-Headers and SPIRV-Headers dev packages (e.g. vulkan-headers spirv-headers / libvulkan-dev spirv-headers; or put a private install on CMAKE_PREFIX_PATH)"). Or try --backend=cpu"
	fi
fi
TTS_SERVER="$QWENTTS_DIR/build/tts-server"; QWEN_CODEC="$QWENTTS_DIR/build/qwen-codec"
[ -x "$TTS_SERVER" ] && [ -x "$QWEN_CODEC" ] || die "no tts-server / qwen-codec in $QWENTTS_DIR/build"

# ---------- models ----------
declare -A MODEL=()
for t in $TIERS; do
	for id in $(models_for "$t"); do
		[ -n "${MODEL[$id]:-}" ] && continue
		IFS=$'\t' read -r file sha _ url _ <<<"$(row model "$id" any any)"
		fetch "$file" "$sha" "$url" "$CACHE/models/$file"; MODEL[$id]="$CACHE/models/$file"
	done
done
if [ "$LIVE" = 1 ] && [ "$STT" = small ]; then
	IFS=$'\t' read -r file sha _ url _ <<<"$(row model stt-small any any)"
	fetch "$file" "$sha" "$url" "$CACHE/models/$file"; MODEL[stt-base]="$CACHE/models/$file" # the runtime reads the stt-base slot
fi

# ---------- voice clone: speaker embedding from the reference, NO ref_text ----------
VOICES=""
if [ -f "$VOICE_REF" ]; then
	refsha="$(sha_of "$VOICE_REF")"
	for id in "${!MODEL[@]}"; do
		case "$id" in tts-*) ;; *) continue ;; esac
		vd="$CACHE/voice/$id"
		if [ ! -f "$vd/ref.spk" ] || [ "$(cat "$vd/ref.sha256" 2>/dev/null)" != "$refsha" ]; then
			say "building the clone voice for $id"
			mkdir -p "$vd"; cp "$VOICE_REF" "$vd/ref.wav"
			"$QWEN_CODEC" --model "${MODEL[codec]}" --talker "${MODEL[$id]}" --device CPU -i "$vd/ref.wav" >"$CACHE/logs/voice-$id.log" 2>&1 \
				|| die "voice build failed (log: $CACHE/logs/voice-$id.log)"
			echo "$refsha" > "$vd/ref.sha256"
		fi
		VOICES="$VOICES${VOICES:+,}\"$id\":{\"spk\":\"$vd/ref.spk\",\"rvq\":\"$vd/ref.rvq\"}"
	done
else
	say "no voice reference at $VOICE_REF: she will use the TTS model's default voice (see README 'Voice')"
fi

# ---------- install.json (read by port/core/Bartender InstallInfo) ----------
j() { printf '"%s":"%s"' "$1" "$(printf '%s' "$2" | sed 's/\\/\\\\/g; s/"/\\"/g')"; }
models_json=""; for id in "${!MODEL[@]}"; do models_json="$models_json${models_json:+,}$(j "$id" "${MODEL[$id]}")"; done
tiers_json=""; for t in $TIERS; do tiers_json="$tiers_json${tiers_json:+,}\"$t\""; done
cat > "$CACHE/install.json.tmp" <<EOF
{"version":1,"os":"$OS","backend":"$BACKEND","cache":"$CACHE","tiers":[$tiers_json],
"bin":{$(j llama_server "$LLAMA_SERVER"),$(j whisper_server "$WHISPER_SERVER"),$(j tts_server "$TTS_SERVER"),$(j qwen_codec "$QWEN_CODEC"),$(j rhubarb "$RHUBARB")},
"models":{$models_json},
"voices":{$VOICES}}
EOF
mv "$CACHE/install.json.tmp" "$CACHE/install.json"
say "installed tiers: $TIERS -> $CACHE/install.json"
say "the game server starts and stops the sidecar itself (--bartender=auto|full|compact|prerender|off)"
case " $TIERS " in *" full "*) say "note: the first start pre-renders her scripted lines; that peaked at about 2.8 GB (LLM) + 2.9 GB (TTS) of VRAM, under the ~4.0 + 3.5 GB she uses in play (measured on an RTX 5080, 2026-12-20)" ;; esac
