# SmuckoDome room manager (Unity build)

The Godot `--directory` (scripts/directory.gd) and the server window (scripts/server/panel.gd, bug_page.gd) ported to a
standalone .NET 8 console program. Friends' games talk to it over UDP to list lobbies and create new ones; every lobby
is its own Unity dedicated server process on its own port. Same protocol, heartbeats, flags and defaults as Godot.

Logic: `port/core/RoomManager/` (engine-free, tested by `port/run_checks.sh RoomManager`: golden data from the real
directory.gd plus scenario tests with fake processes, clock, files and HTTP). This folder adds sockets, processes and
the GitHub download. Unity never compiles `port/core/RoomManager` (its asmdef needs the define `SMUCKO_ROOM_MANAGER`),
so the game build is not affected by it.

## Build

```sh
~/.dotnet/dotnet build port/roommanager -r linux-x64          # or -r win-x64
~/.dotnet/dotnet publish port/roommanager -c Release -r win-x64 -o out/win      # one self-contained .exe (~65 MB)
~/.dotnet/dotnet publish port/roommanager -c Release -r linux-x64 -o out/linux
docker build -f port/roommanager/Dockerfile -t smuckodome-server port
```

A Debug build needs the .NET 8 runtime (`DOTNET_ROOT=~/.dotnet`); the Release publish does not.

## Flags

| Flag | Default | Meaning |
| --- | --- | --- |
| `--directory` | | accepted (the Godot mode switch); the program is always the manager |
| `--port=N` | 9960 | UDP port for the game's server list |
| `--rooms=A-B` | 9961-9979 | lobby ports (one per lobby) |
| `--max-rooms=N` | 19 | at most this many lobbies (never more than the port range) |
| `--idle-exit=S` | 300 | passed to every lobby: it quits after S seconds with nobody in it |
| `--content=ZIP or DIR` | | the Unity dedicated server build lobbies run. A zip is unpacked to `run/build-<time>/` next to it |
| `--room-exe=PATH` | `SmuckoDomeServer.exe` / `SmuckoDomeServer.x86_64` | the lobby executable; relative = inside the build. Without `--content`: any path |
| `--http-port=N` | 9980 | status page, bug reports and `/version` (opened with `--content` or `--http-port`) |
| `--status=lan\|local\|off` | lan | who may open the status pages: private addresses, loopback only, nobody. Never through a reverse proxy |
| `--watch=FILE` | | exit with code 3 when FILE changes (the start script restarts the manager on the new build) |
| `--update-from=OWNER/REPO` | | check the latest GitHub release at start and every 10 minutes; needs `--watch` |
| `--update-asset=NAME` | `SmuckoDomeServer-windows-x64.zip` / `SmuckoDomeServer-linux-x64.zip` | the release asset to install |
| `--content-url=URL` | | told to clients as `content.url` |
| `--log-file=F` | | manager log (rotated to F.old past 5 MB) |
| `--bug-file=F` | `bug_reports.jsonl` next to the exe | bug reports players send from lobbies |
| `--room-logs=DIR` | | each lobby's Unity log goes to `DIR/room-PORT.log` |

Relative paths are next to the executable. Exit codes: 0 stopped, 1 could not start (ports in use, no build), 3 restart.

Lobbies are started as
`SmuckoDomeServer -batchmode -nographics [-logFile DIR/room-PORT.log] -- --no-patch --server --port=N --room=NAME --idle-exit=S --dir-port=P [--pass=X]`
(the same user flags as Godot; the Unity build's LaunchArgs reads what follows `--`).

## Updates

A release must contain the line ``Content version `X.Y.Z` `` in its notes (as today) and the assets
`SmuckoDomeServer-windows-x64.zip` and `SmuckoDomeServer-linux-x64.zip`: the Unity dedicated server build with a
`version.txt` (the same version) at the top of the zip, or inside one top-level folder. The manager downloads the asset
for its OS, checks GitHub's sha256 digest, saves it over `--watch` and restarts on it. Lobbies already running finish
on the old build; the new manager adopts them through their heartbeats. Copying a new zip over the old one by hand
does the same.

## Status page

`http://SERVER:9980/` from the home network: players, lobbies (with Close), version and update state ("Check for
updates"), LAN address, uptime and the live log with a per-lobby filter. `/bugs`: bug reports, newest first, with
mark read. `/status.json` and `/bugs.json` for scripts. `/version` answers everyone.

## Windows server

1. Put `SmuckoDomeRoomManager.exe` and the scripts from `windows/` in a folder, e.g. `C:\SmuckoDome`.
2. Run `open-firewall.bat` once as Administrator; forward UDP 9960-9979 on the router.
3. Double-click `start-server.bat`. With auto-update on, it downloads the server build on the first start.
   `stop-server.bat` stops the manager and all lobbies. Start with Windows: Task Scheduler, "At startup", run
   `start-server.bat`.

## Linux / Docker

`linux/start-server.sh` is the same loop (settings through environment variables, see its header). The Dockerfile runs
it under tini; use `--network host` (see the Dockerfile header for port mapping instead).
