@echo off
rem SmuckoDome room manager WITHOUT a window (for people who prefer a console).
rem Most people should just run "SmuckoDome Server.exe" instead: same server, with a dashboard.
rem Friends' games talk to UDP 9960, lobbies use UDP 9961-9979, updates download over TCP 9980.
rem Updates install themselves from GitHub (see below). Copying a newer content.pck over the old one also works.
cd /d "%~dp0"
set EXE="SmuckoDome Server.console.exe"
if not exist %EXE% (
  echo Missing "SmuckoDome Server.console.exe" - copy the whole server folder from the release.
  pause
  exit /b 1
)
if not exist content.pck (
  echo Missing content.pck.
  pause
  exit /b 1
)
rem Updates: each time the manager starts, it checks this GitHub repo's latest release and installs a newer one.
rem To turn it off, put a file named no-auto-update.txt next to this script.
set UPDATE_REPO=captsmuckers/smuckodome
if exist no-auto-update.txt set UPDATE_REPO=
rem Optional: public HTTPS address for downloads (e.g. an NPM proxy host pointing at this machine's port 9980).
set CONTENT_URL=
if exist content-url.txt set /p CONTENT_URL=<content-url.txt
if not exist run mkdir run
:loop
rem Run from a private copy so content.pck can be replaced while lobbies are running.
del /q run\*.pck >nul 2>&1
set RUNPACK=run\content-%RANDOM%%RANDOM%.pck
copy /y content.pck %RUNPACK% >nul
set EXTRA=
if not "%CONTENT_URL%"=="" set EXTRA=--content-url=%CONTENT_URL%
if not "%UPDATE_REPO%"=="" set EXTRA=%EXTRA% --update-from=%UPDATE_REPO%
%EXE% --headless -- --patch=%RUNPACK% --directory --port=9960 --rooms=9961-9979 --max-rooms=19 --idle-exit=300 --content=%RUNPACK% --http-port=9980 --watch=content.pck %EXTRA%
echo Manager stopped. Restarting in 3 s. Close this window to stop the server.
timeout /t 3 /nobreak >nul
goto loop
