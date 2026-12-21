# Running PC cards with a local model (Unity PlayMode gate)

PHASE4 cards marked **PC** need the Unity editor, so they run on the gaming PC (Unity 6000.3.30f1 under
`~/Unity/Hub/Editor/6000.3.30f1/Editor/Unity`, licence active). The judge is `tools/unity_gate.sh` (card P4-S-RUN-01):
the PlayMode tests of one class, headless, in the dotnet gate's format.

```
tools/unity_gate.sh [--locked] <TestClass>
  PASS  ProfileLabTests  2/2
  GATE ProfileLabTests PASS 2/2          <- always the last line; exit 0 only on PASS
```

- `<TestClass>` is Unity's `-testFilter`: a class name (`ProfileLabTests`), a full name, or a regex (`"A|B"`). No
  match = `GATE <filter> FAIL 0/0`.
- A compile error prints `FAIL  build:` with every `error CS....` line (file(line,col): message), then `GATE ... FAIL 0/0`.
- A failing test prints its class line, the NUnit message (the lab's `PCLAB ...` line and the assert) and the
  `SmuckoDome` frames of the stack, then `GATE ... FAIL n/m`.
- `--locked`: FAIL if `port/tests`, `port/golden`, `port/unity/Assets/SmuckoDome/Tests` or `tools/unity_gate.sh` differ
  from git HEAD (modified or new files), like `port/run_checks.sh --locked`. The test for a card is written and
  committed (by Claude, or a person) BEFORE the model gets the card; the model may only touch the card's Target files.
- One class takes 30 s to a few minutes (Unity start ~20 s + the tests). `TIMEOUT` (default 1800 s) caps a run.

## The loop (same shape as `~/Projects/smuckodome-llm-runner/runner.sh` on the VM)

For each card, in a clean branch/worktree of `unity-first-open`:

1. **Prompt**: the card text (PHASE4 0.3: Source lines pasted, Target, interfaces, behaviour, tests, do-not, UNSURE),
   CONVENTIONS.md, CHEATSHEET.md, `Modes/Template/TemplateMode.cs`, one lab test class as the pattern
   (`Tests/PlayMode/LobbyLabTests.cs`), and the test class it must pass (read-only).
2. **Model turn**: `opencode run` (or the runner's agent) with the model on halo, working directory = the clone,
   allowed to edit only the card's Target paths.
3. **Gate**: `tools/unity_gate.sh --locked <TestClass>`. Feed the whole output back to the model on FAIL (the
   build errors / assert lines are written for that), up to N tries.
4. **Also run** `port/run_checks.sh --locked` when the card touched `port/core` (the engine-free library keeps its own
   gate), and `tools/unity_gate.sh --locked LobbyLabTests` (or the whole suite: `tools/unity_gate.sh .`) before
   accepting, so a card can't break the slice.
5. **Accept**: both gates PASS -> keep the diff as `<card>.patch` (no commits by the runner; a person or Claude reviews
   and commits). FAIL after N tries -> keep the transcript and the last gate output for a person.

Sketch (bash, per card):

```bash
cd "$CLONE"
for try in 1 2 3; do
  opencode run --model "$MODEL" "$(cat prompts/$CARD.md; [ -f gate.out ] && { echo; echo 'Gate output:'; cat gate.out; })"
  tools/unity_gate.sh --locked "$TEST_CLASS" > gate.out 2>&1 && break
done
tail -1 gate.out                      # GATE <class> PASS|FAIL n/m
git diff > "$OUT/$CARD.patch"
```

## Rules on the PC (it is the owner's gaming PC)

- One Unity per project at a time: the gate refuses to start while another editor has `port/unity` open. Run cards
  one after another, or give each worker its own clone.
- Never run Unity gates during a Godot release test (`~/smuckodome_release_test.sh`): its labs are timing-sensitive.
- Labs and tests use `LAB_PORT` .. `LAB_PORT`+19 (Tests/PlayMode/LabPort.cs): on the PC set `LAB_PORT=7800` (the PC owns 7800-7849); never 9960-9980.
- Headless only (`-batchmode -nographics`): no windows on the owner's desktop.
- No commits, pushes or tags from the runner.
