@echo off
rem Suburban Disaster room manager. Leave this window open, or run it at startup (see README-SERVER.txt).
rem Friends' games talk to UDP 7777, lobbies use UDP 7778-7787, updates download over TCP 7790.
rem To update the game: copy the new content.pck over the old one. The manager notices within 5 s.
cd /d "%~dp0"
if not exist godot.exe (
  echo Missing godot.exe. Download "Godot 4.7.2 Windows 64-bit", and put the *console* exe here renamed to godot.exe.
  pause
  exit /b 1
)
if not exist content.pck (
  echo Missing content.pck.
  pause
  exit /b 1
)
rem Optional: public HTTPS address for downloads (e.g. an NPM proxy host pointing at this machine's port 7790).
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
godot.exe --headless --main-pack %RUNPACK% -- --directory --port=7777 --rooms=7778-7787 --max-rooms=10 --idle-exit=300 --content=%RUNPACK% --http-port=7790 --watch=content.pck %EXTRA%
echo Manager stopped. Restarting in 3 s. Close this window to stop the server.
timeout /t 3 /nobreak >nul
goto loop
