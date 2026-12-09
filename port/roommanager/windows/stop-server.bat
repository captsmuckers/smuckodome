@echo off
rem Stops the room manager and every lobby it runs (kicks anyone playing).
powershell -NoProfile -Command "Get-CimInstance Win32_Process | Where-Object { ($_.Name -eq 'SmuckoDomeRoomManager.exe' -and $_.CommandLine -match '--directory') -or ($_.Name -eq 'SmuckoDomeServer.exe' -and $_.CommandLine -match '--server') } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force }"
echo Stopped. (Close the start-server window too, or it will start the manager again.)
