@echo off
rem Run once as Administrator (right-click, Run as administrator).
netsh advfirewall firewall delete rule name="SmuckoDome (game UDP)" >nul 2>&1
netsh advfirewall firewall delete rule name="SmuckoDome (updates TCP)" >nul 2>&1
netsh advfirewall firewall add rule name="SmuckoDome (game UDP)" dir=in action=allow protocol=UDP localport=9960-9979
netsh advfirewall firewall add rule name="SmuckoDome (status TCP)" dir=in action=allow protocol=TCP localport=9980
echo Done. Forward UDP 9960-9979 on your router to this PC. TCP 9980 only needs to reach your home network
echo (it is the status page); forward it too only if you want /version reachable from outside.
pause
