@echo off
rem Closes a running Insomnia (so the exe can be replaced), rebuilds, then starts the new build.
cd /d "%~dp0"
del /q build.done 2>nul
taskkill /im Insomnia.exe /f >nul 2>&1
timeout /t 2 /nobreak >nul
powershell -NoProfile -ExecutionPolicy Bypass -Command "& { & .\build.ps1 -SkipInstaller *>&1 | Tee-Object -FilePath build.log; \"EXITCODE=$LASTEXITCODE\" | Out-File -Append build.log }"
if exist artifacts\publish\win-x64\Insomnia.exe start "" "artifacts\publish\win-x64\Insomnia.exe"
echo finished> build.done
