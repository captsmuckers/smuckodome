@echo off
rem Run once as Administrator (right-click, Run as administrator).
netsh advfirewall firewall add rule name="SmuckoDome (game UDP)" dir=in action=allow protocol=UDP localport=9960-9979
netsh advfirewall firewall add rule name="SmuckoDome (updates TCP)" dir=in action=allow protocol=TCP localport=9980
echo Done. Also forward these ports on your router to this PC: UDP 9960-9979 and TCP 9980.
pause
