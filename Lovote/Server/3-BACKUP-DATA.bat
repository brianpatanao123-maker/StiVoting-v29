@echo off
title STI Voting - back up the election database
REM Makes a full SQL Server backup of StiVotingDB - voters, votes, candidates, keys -
REM and copies the candidate photos. Change SERVER below if you don't use SQL Server Express.
set "SERVER=localhost\SQLEXPRESS"
cd /d "%~dp0.."
for /f %%i in ('powershell -NoProfile -Command "Get-Date -Format yyyy-MM-dd_HH-mm-ss"') do set "STAMP=%%i"
if not exist "Backups" mkdir "Backups"

where sqlcmd >nul 2>&1
if errorlevel 1 goto :no_sqlcmd

echo Backing up StiVotingDB...
sqlcmd -S "%SERVER%" -E -b -Q "BACKUP DATABASE StiVotingDB TO DISK = N'StiVotingDB_%STAMP%.bak' WITH INIT"
if errorlevel 1 goto :failed
echo.
echo  Saved StiVotingDB_%STAMP%.bak in SQL Server's Backup folder, usually:
echo     C:\Program Files\Microsoft SQL Server\MSSQL16.SQLEXPRESS\MSSQL\Backup
echo  Copy that file to a USB drive.
goto :photos

:no_sqlcmd
echo  sqlcmd was not found. Back up from SSMS instead:
echo     right-click the database StiVotingDB, then Tasks, then Back Up..., then OK
goto :photos

:failed
echo  Backup failed - is SQL Server running? You can also back up from SSMS:
echo     right-click StiVotingDB, then Tasks, then Back Up...

:photos
if not exist "wwwroot\uploads" goto :end
xcopy /e /i /q /y "wwwroot\uploads" "Backups\photos_%STAMP%" >nul
echo  Candidate photos copied to Backups\photos_%STAMP%

:end
echo.
pause
