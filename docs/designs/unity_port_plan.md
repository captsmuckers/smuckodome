# SmuckoDome Unity port: task guide for a local model

> External plan (another model), 2026-12-07, read from commit 2e9a04c. Reference for the future Unity port; decisions in it are proposals until the owner confirms them.


## Approach

Give the local model small, self-contained translation tasks with a test attached, and keep every decision that crosses files with Claude or the owner. A local model is reliable on "turn this 300-line rules file into C# that passes these tests" and unreliable on "design the networking".

### The size of the job

Measured on the repo at commit `2e9a04c`:

| Item | Count |
| --- | --- |
| GDScript files | 281 |
| GDScript lines, total | 202,894 |
| Of which lab (test) scripts | 21,158 |
| Scene files | 1 (everything is built in code) |
| Models (.glb) | 222 |
| Sounds (.ogg) | 799 |
| Largest single script | 9,332 lines (Deadline) |

At about 400 source lines per task, the non-lab code is roughly 450 tasks. That number is why the cheap model does the volume and why review has to be mostly automatic.

### Three principles

1. **Port behaviour, not lines.** GDScript on Godot nodes does not map one-to-one onto Unity components. Each task ports what a piece of code does, checked by a test, and is free to be idiomatic C#.
2. **Separate rules from engine first.** Game rules (odds, turns, scoring, settings, procedural generation, bot decisions) are plain logic and port mechanically. Anything that touches physics, the camera, input, networking or rendering is engine work and needs a design before anyone translates it.
3. **The labs are the specification.** The project has about 21,000 lines of labs that assert how things behave. Port the assertions as Unity tests before the code they cover, so the local model always has a target to hit.

### An assumption to confirm

This guide assumes the local model has a limited context window and is weaker than Claude at reasoning across many files. Its exact limits were not looked up. Run the calibration in the last section on five tasks and adjust the task size up or down from what you see.

## Decisions before the first task

Seven choices shape every task card. Make them once, with Claude, and write the answers into a conventions file that is pasted into every task.

| Decision | Why it matters | Recommendation |
| --- | --- | --- |
| **Scope** | Every mode ported is weeks of tasks | Port the yard, the pre-match and results flow, the casino and the modes people actually vote for. Leave the parked modes (Moving Day, Hot Tub Rally, Hose Down, Ready or Not, Duck Duck Goose) behind |
| **Networking library** | It decides how every mode sends state and whether the player's own movement can be predicted | Compare the current releases of Netcode for GameObjects, FishNet and Mirror. Pick one that supports a dedicated server build and client-side prediction, which the feel guide depends on |
| **Physics** | The Godot build is tuned on Jolt; Unity's default physics will not reproduce those numbers | Accept that every physics value is re-tuned. Carry designs and target feel over, not constants |
| **Player controller** | The current body is a physics rigid body, which is hard to predict on the client | Build a kinematic character controller for shooter and platformer modes, and keep a physics-driven body only where the party chaos needs it |
| **Levels** | Everything is built in code today, with one scene file | Keep code-built levels for the first pass so the port stays mechanical. Move a level to hand-built prefabs only when the art overhaul reaches it |
| **Project conventions** | The local model will invent structure if none is given | Fix the Unity version, folder layout, namespaces, naming, the input system and the UI system before task 1 |
| **What stays text** | Rules data ports for free if it is data | Move weapon tables, mode cards, settings schemas and tuning values to JSON or ScriptableObjects once, and have both builds read the same files during the port |

Two more things Claude should write before the local model starts:

- **A GDScript to C# cheat sheet** for this codebase: how `Dictionary`, `Array`, signals, `@rpc`, `preload`, `static var` and the project's own helpers (`Build`, `Net`, `Interp`, `Seeded`) translate. One page, pasted into every task.
- **The core interfaces**, as C# with no bodies: the mode base class, the round machine, the network facade, the wallet, the settings store. The local model fills these in; it never defines them.

## Work breakdown

The port runs in seven phases. The local model carries phases 1, 4 and most of 5 and 6; Claude and the owner carry the parts where a wrong design costs months.

| Phase | What is in it | Who writes it | Done when |
| --- | --- | --- | --- |
| 0. Foundations | Decisions, conventions file, cheat sheet, core interfaces, the test harness, a script that exports expected results from the Godot build | Claude and the owner | An empty Unity project builds, and one sample test runs against exported data |
| 1. Pure logic | Seeded random and procedural generation, teams, wallet and chips, cards, casino odds, records, settings schema and store, artillery sim and terrain grid, bot decision code, name and weapon tables | Local model | Each file's tests pass against the Godot-exported results |
| 2. Vertical slice | Network core, player body, camera, the yard, one small round game, pre-match, results, late join | Claude designs and writes the core; local model fills in leaf code | Two real clients on a dedicated server play one full match and return to the yard |
| 3. Mode framework | Mode base class, round machine, world buttons, HUD frame, bots, practice | Claude writes the skeletons; local model ports the bodies | The slice's round game runs on the framework with its labs ported and passing |
| 4. Small and medium modes | The round-machine games and team games, in batches that share a base class | Local model | Each mode's ported labs pass and a two-client smoke test completes |
| 5. Casino | Tables one at a time on top of the phase 1 odds and chips code | Local model for table rules; Claude for the area loading and fairness checks | Odds tests match, and the chips ledger balances after a scripted night |
| 6. Large modes | Deadline, Lunch Wars, both Tower Wars, kart | Claude writes a split map first; local model ports each piece; Claude owns shooting, movement and camera | Ported labs pass and the owner plays a full match |

### What suits the local model

- **Good:** one file or one section in, one C# file out; rules with clear inputs and outputs; data tables; test code; mechanical renames; documentation comments.
- **With a skeleton from Claude:** a mode's rule machine, a casino table, a HUD panel, a bot.
- **Not for the local model:** anything that defines an interface other tasks use, networking design, the player controller, the camera, physics interactions such as grab and carry, lag compensation, shaders, and performance work.

### Files too large for one task

At least thirteen scripts are over 2,500 lines, and the largest is 9,332. For each, Claude first writes a split map: a table of line ranges, the C# class each becomes, and what each depends on. The local model then ports one row at a time. The split map is also the review checklist.

## The task card

Every task the local model receives is one card in the same format. The card carries everything the model needs, because it will not go looking.

### Template

```markdown
# TASK <id>: <one-line goal>

## Source
<path> lines <a>-<b>   (paste the code below, nothing else from the repo)

## Target
<Assets/...path.cs>, namespace <...>, class <...>

## You are given (do not change)
- The conventions file
- The GDScript to C# cheat sheet
- These interfaces: <paste signatures only>

## Behaviour to keep
- <3 to 8 bullet points in plain words>

## Tests that must pass
<path to test file, or paste the test>

## Do not
- Add features, rename public members, or change numbers
- Call any API not in the conventions file or the given interfaces
- Touch files other than the target

## Output
The complete target file, then a list titled UNSURE with anything you guessed.
```

### Rules for writing cards

- **One file out per card.** Source is at most about 400 lines; split anything longer.
- **Tests come first.** A card without a test is a card for Claude, not for the local model.
- **Paste, do not point.** The model sees only what is on the card.
- **State the dependencies as signatures.** Never ask the model to read another file to learn an API.
- **Ask for the UNSURE list every time.** It tells the reviewer where to look and costs nothing.

### A filled example

```markdown
# TASK L1-014: Port the records store

## Source
scripts/records.gd lines 43-358

## Target
Assets/Scripts/Core/Records.cs, namespace Smucko.Core, static class Records

## You are given (do not change)
- conventions.md, cheatsheet.md
- interface IWalletKeys { string KeyOf(int peerId); bool IsBot(int peerId); }
- interface IClock { long UnixNow(); }
- interface IFiles { string ReadOrNull(string path); void WriteAtomic(string path, string text); }

## Behaviour to keep
- One JSON file per mode; mode ids are cleaned to a-z, 0-9 and underscore, max 48 characters
- Players are stored by wallet key, never by name; the name is updated on each record
- Counters add; best-value stats keep the best, with "low" meaning lower is better
- A zero or non-finite value never becomes a best unless the stat is "low"
- Summary returns the top 5 per stat, shared ranks for equal values, earlier time first
- Bots and players without a key are skipped

## Tests that must pass
Assets/Tests/Core/RecordsTests.cs (12 cases exported from the Godot records lab)

## Do not
- Change the JSON shape (the Godot server's files must load)
- Use UnityEngine types; this file is plain C#

## Output
The complete Records.cs, then UNSURE.
```

The behaviour list in the example is taken from the real `scripts/records.gd`. The interface names, paths and test count are placeholders until phase 0 defines them.

## Review loop

Claude should read as little generated code as possible. Machines check first, and Claude sees only what passed, plus the parts the local model flagged.

### The loop for one task

1. **Local model writes** the target file from the card.
2. **Compile gate.** The project builds with no errors. On failure the compiler output goes back to the local model, up to three attempts.
3. **Test gate.** The card's tests pass. Same retry rule.
4. **Static gate.** A script checks that only the target file changed, no public member was renamed, and no API outside the allowed list is called.
5. **Claude reviews** the diff summary, the UNSURE list and the test results. Claude opens the full file only when one of those looks wrong.
6. **Merge**, or Claude rewrites the card with what was missing and it goes round again.

A task that fails three times at a gate is not retried. It goes to Claude with the errors, because the card or the design is usually what is wrong.

### Keeping Claude's share small

- **Review in batches.** Ten passed tasks from the same area in one review costs far less than ten separate ones.
- **Sample, do not read everything.** For pure logic with good tests, read one file in five. Read every file that touches networking, money (chips, wallet, payouts) or fairness.
- **Let Claude write tests, not code.** A test written once guards every retry. This is the best use of the stronger model in phases 1, 4 and 5.
- **Keep a lessons file.** Each time review finds a repeated mistake, add one line to the cheat sheet so the local model stops making it.

### Calibrate before committing

Before planning the full schedule, run five phase 1 cards of different sizes (about 100, 200, 400, 800 and 1,500 source lines). Record first-try pass rate and retries for each. Set the standard card size at the largest one that passes within two attempts, and re-check whenever the local model or its settings change.

### Rules for the whole port

- The Godot build stays playable until the Unity build has run a full game night. Friends keep playing on Godot in the meantime.
- No behaviour changes during the port. Improvements from the game feel guide go in after a mode is ported and passing, except movement prediction, which is designed into phase 2.
- Every mode is tested with two real clients on a dedicated server before it counts as done. The Godot project's worst bugs were in paths only clients run.
- The owner's standing rules carry over unchanged: no on-screen text notices, no walk-on pads, a strictly fair casino, adult tone.

### Open questions for the owner

1. Which modes are in scope for the first Unity release?
2. Is the art overhaul happening during the port or after it? Doing both at once makes it hard to tell a port bug from an art change.
3. Will the dedicated server stay on the Windows box, and do friends' machines include anything other than Windows?

### Owner answers (2026-12-07)
1. Scope: leave the parked modes behind. Port the smaller games first; the large ones (Deadline, Lunch Wars, both Tower Wars, kart) last.
2. Port first, art overhaul second.
3. The owner's dedicated server stays where it is (Windows). The server build should support Windows, Linux and Docker. Players are on Windows and Linux, so the client must ship for both (this also rules out H.264-only video: use VP8/WebM, which Unity decodes on every platform).

### Owner answers (2026-12-08)
4. Networking library: **FishNet** (built-in client prediction, dedicated server builds), pulled in through the package manager, not copied into the repo.
5. Unity editor on **both** machines: the VM builds and runs tests headless, the gaming PC play-tests. The owner logs in to Unity Hub once on each.
6. Pure logic (phase 1) is written as a plain C# library (netstandard2.1) that Unity references, tested with `dotnet test` against results exported from the Godot build, so the local model can run overnight with automatic checks.
