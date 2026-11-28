@echo off
rem Stops the manager and every lobby (kicks anyone playing).
taskkill /f /fi "WINDOWTITLE eq Suburban Disaster*" >nul 2>&1
wmic process where "name='godot.exe' and commandline like '%%--directory%%'" call terminate >nul 2>&1
wmic process where "name='godot.exe' and commandline like '%%--server%%'" call terminate >nul 2>&1
echo Stopped.
