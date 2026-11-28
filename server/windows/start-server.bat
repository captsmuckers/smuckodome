@echo off
rem SmuckoDome room manager. Leave this window open, or run it at startup (see README-SERVER.txt).
rem Friends' games talk to UDP 9960, lobbies use UDP 9961-9979, updates download over TCP 9980.
rem To update the game: copy the new content.pck over the old one. The manager notices within 5 s.
cd /d "%~dp0"
set EXE=SmuckoDome.console.exe
if not exist %EXE% (
  echo Missing SmuckoDome.console.exe - copy the whole server folder from the release.
  pause
  exit /b 1
)
if not exist content.pck (
  echo Missing content.pck.
  pause
  exit /b 1
)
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
%EXE% --headless -- --patch=%RUNPACK% --directory --port=9960 --rooms=9961-9979 --max-rooms=19 --idle-exit=300 --content=%RUNPACK% --http-port=9980 --watch=content.pck %EXTRA%
echo Manager stopped. Restarting in 3 s. Close this window to stop the server.
timeout /t 3 /nobreak >nul
goto loop
