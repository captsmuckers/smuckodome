@echo off
rem Run once as Administrator (right-click, Run as administrator).
netsh advfirewall firewall add rule name="Suburban Disaster (game UDP)" dir=in action=allow protocol=UDP localport=7777-7787
netsh advfirewall firewall add rule name="Suburban Disaster (updates TCP)" dir=in action=allow protocol=TCP localport=7790
echo Done. Also forward these ports on your router to this PC: UDP 7777-7787 and TCP 7790.
pause
