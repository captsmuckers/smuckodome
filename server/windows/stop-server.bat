@echo off
rem Stops the room manager and every lobby (kicks anyone playing).
powershell -NoProfile -Command "Get-CimInstance Win32_Process | Where-Object { ($_.Name -like 'SuburbanDisaster*' -or $_.Name -eq 'godot.exe') -and ($_.CommandLine -match '--directory|--server') } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force }"
echo Stopped. (Close the start-server window too, or it will start the manager again.)
