@echo off
title LoVote SERVER - close this window to stop the server
REM Starts the voting server so other computers on the network can vote.
REM This window must stay open while voting is going on.

cd /d "%~dp0.."
echo Project folder: %CD%
echo.

if not exist "StiVoting.csproj" goto :no_project
where dotnet >nul 2>&1
if errorlevel 1 goto :no_dotnet

REM Already running (maybe in a hidden window)? Open the admin sign-in and offer to stop it here.
powershell -NoProfile -Command "try{(New-Object Net.Sockets.TcpClient('127.0.0.1',5080)).Close();exit 0}catch{exit 1}"
if not errorlevel 1 goto :running

REM Open the admin sign-in as soon as the server answers (it gives up after 3 minutes).
REM Never add -WindowStyle Hidden here: the helper shares this window, so it would hide this window too.
start "" /b powershell -NoProfile -Command "for($i=0;$i -lt 180;$i++){try{(New-Object Net.Sockets.TcpClient('127.0.0.1',5080)).Close();Start-Process 'http://localhost:5080/admin/login.html';break}catch{Start-Sleep 1}}"

REM Don't let the laptop sleep while the server runs - plugged in.
powercfg /change standby-timeout-ac 0 >nul 2>&1
powercfg /change hibernate-timeout-ac 0 >nul 2>&1

echo Starting STI Voting. The first start can take 1-2 minutes.
echo The very first time it downloads the SQL Server driver, so be connected to the internet once.
echo It uses the SQL Server database StiVotingDB - make sure SQL Server is running.
echo The addresses for the voting computers appear below. DO NOT CLOSE THIS WINDOW.
echo The admin sign-in opens in your browser when the server is ready. Close this window to stop the server.
echo.
call :links
REM The open lock file stops a second double-click from starting a second server.
set "SERVED="
2>nul (9>"%TEMP%\lovote-server.lock" call :serve)
if not defined SERVED goto :starting
echo.
echo The server has stopped. Read the messages above if it stopped by itself.
goto :end

:serve
set "SERVED=1"
dotnet run -c Release --no-launch-profile -- --urls http://0.0.0.0:5080 --environment Production 2>&1
exit /b

:starting
echo  LoVote is ALREADY STARTING in another window. The sign-in opens when it is ready.
echo  If nothing opens after a few minutes, close every LoVote window and double-click the icon again.
goto :end

:running
title LoVote SERVER - already running, press S to stop it
start "" "http://localhost:5080/admin/login.html"
echo  The LoVote server is ALREADY RUNNING (started earlier, maybe without a window).
echo  The admin sign-in has been opened in your browser.
echo.
call :links
echo  Press S to STOP the server now.
echo  Or just close this window to leave it running.
choice /c S /n >nul
powershell -NoProfile -Command "Get-NetTCPConnection -LocalPort 5080 -State Listen -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.OwningProcess -Force }"
echo.
echo  The server has stopped. Double-click the LoVote icon to start it again.
goto :end

REM Voter link for every connected network (Wi-Fi, cable, Mobile hotspot).
:links
echo  ===== Links for the voting computers (type one in their browser) =====
powershell -NoProfile -Command "Get-NetIPAddress -AddressFamily IPv4 | Where-Object { $_.IPAddress -notmatch '^(127|169\.254)\.' } | ForEach-Object { $a = Get-NetAdapter -InterfaceIndex $_.InterfaceIndex -ErrorAction SilentlyContinue; if ($a.Status -eq 'Up') { $n = if ($_.IPAddress -eq '192.168.137.1') { 'Mobile hotspot' } else { $_.InterfaceAlias }; '  {0,-24} http://{1}:5080' -f $n, $_.IPAddress } }"
echo  Use the link for the network the voting computers are on (same Wi-Fi, cable or hotspot).
echo  Admin (this laptop only):  http://localhost:5080/admin/login.html
echo  =====================================================================
echo.
exit /b

:no_project
echo  This file must stay inside the project's "Server" folder.
echo  Unzip StiVoting-v9.zip first - don't run it from inside the zip - then open
echo  the StiVoting folder, then Server, and double-click 2-START-SERVER.bat again.
goto :end

:no_dotnet
echo  The .NET 8 SDK is not installed, or the PC hasn't been restarted since installing it.
echo  Download ".NET SDK 8.0" for Windows x64 from:
echo     https://dotnet.microsoft.com/download/dotnet/8.0
echo  Install it, restart the PC, then double-click this file again.
goto :end

:end
echo.
pause
