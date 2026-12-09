@echo off
rem SmuckoDome room manager for the Unity build (replaces server\windows\start-server.bat of the Godot build).
rem Friends' games talk to UDP 9960, lobbies use UDP 9961-9979, the status page and /version are on TCP 9980.
rem Every lobby is the Unity dedicated server (SmuckoDomeServer.exe) from SmuckoDomeServer-windows-x64.zip.
rem The manager unpacks that zip into run\build-...\ and starts lobbies from there, so the zip can be replaced
rem (by hand or by the auto-update) while lobbies are running.
cd /d "%~dp0"
set EXE=SmuckoDomeRoomManager.exe
set BUILD=SmuckoDomeServer-windows-x64.zip
if not exist %EXE% (
  echo Missing %EXE% - copy the whole server folder from the release.
  pause
  exit /b 1
)
rem Updates: at start and every 10 minutes the manager checks this GitHub repo's latest release and installs a newer
rem server build by itself (then restarts; running lobbies keep going). To turn it off, put a file named
rem no-auto-update.txt next to this script.
set UPDATE_REPO=captsmuckers/smuckodome
if exist no-auto-update.txt set UPDATE_REPO=
if not exist %BUILD% if "%UPDATE_REPO%"=="" (
  echo Missing %BUILD%. Download it from the GitHub release, or delete no-auto-update.txt.
  pause
  exit /b 1
)
rem Optional: a public address clients are told about (e.g. an NPM proxy host pointing at this machine's port 9980).
set CONTENT_URL=
if exist content-url.txt set /p CONTENT_URL=<content-url.txt
:loop
set EXTRA=
if not "%CONTENT_URL%"=="" set EXTRA=--content-url=%CONTENT_URL%
if not "%UPDATE_REPO%"=="" set EXTRA=%EXTRA% --update-from=%UPDATE_REPO%
%EXE% --directory --port=9960 --rooms=9961-9979 --max-rooms=19 --idle-exit=300 --content=%BUILD% --http-port=9980 --watch=%BUILD% --log-file=server.log --bug-file=bug_reports.jsonl --room-logs=logs %EXTRA%
echo Manager stopped. Restarting in 3 s. Close this window to stop the server.
timeout /t 3 /nobreak >nul
goto loop
