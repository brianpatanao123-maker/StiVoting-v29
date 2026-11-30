@echo off
REM Puts a "LoVote" icon on the desktop and in the project folder.
REM Double-clicking it starts the server (2-START-SERVER.bat) and opens the admin sign-in.
REM Run this again if you move or copy the project folder.

cd /d "%~dp0.."
powershell -NoProfile -Command ^
  "$ws = New-Object -ComObject WScript.Shell;" ^
  "foreach ($dir in [Environment]::GetFolderPath('Desktop'), (Get-Location).Path) {" ^
  "  $s = $ws.CreateShortcut((Join-Path $dir 'LoVote.lnk'));" ^
  "  $s.TargetPath = (Resolve-Path 'Server\2-START-SERVER.bat').Path;" ^
  "  $s.WorkingDirectory = (Resolve-Path 'Server').Path;" ^
  "  $s.IconLocation = (Resolve-Path 'wwwroot\img\lovote-app.ico').Path + ',0';" ^
  "  $s.Description = 'Start the LoVote server and open the admin sign-in';" ^
  "  $s.Save() }"
echo LoVote shortcut made on the desktop and in %CD%
pause
