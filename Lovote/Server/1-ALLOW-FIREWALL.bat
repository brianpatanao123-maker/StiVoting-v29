@echo off
title STI Voting - allow other computers to connect
REM Run this ONCE on the server laptop: right-click, then "Run as administrator".
net session >nul 2>&1
if errorlevel 1 goto :not_admin

echo Opening port 5080 for computers on the local network...
netsh advfirewall firewall delete rule name="STI Voting port 5080" >nul 2>&1
netsh advfirewall firewall add rule name="STI Voting port 5080" dir=in action=allow protocol=TCP localport=5080 profile=private,domain
echo.
echo Done. Also make sure your Wi-Fi or Ethernet network is set to "Private" in Windows Settings:
echo    Settings, Network and internet, Wi-Fi or Ethernet, your network, Private network.
goto :end

:not_admin
echo.
echo  Please close this window, right-click this file and choose "Run as administrator".

:end
echo.
pause
