@echo off
setlocal
cd /d "%~dp0"
docker compose version >nul 2>&1
if errorlevel 1 (
  echo Install Docker Desktop with Docker Compose, then run this file again.
  goto :failed
)
docker info --format "{{.OSType}}" 2>nul | findstr /x linux >nul
if errorlevel 1 (
  echo Open Docker Desktop, select Linux containers, and wait for the engine to start.
  goto :failed
)
echo Starting Foundit. The first run downloads the containers and the text and image models.
docker compose up -d --build --wait --wait-timeout 3600
if errorlevel 1 goto :logs
powershell -NoProfile -Command "$end=(Get-Date).AddMinutes(3); do { try { $r=Invoke-RestMethod 'http://127.0.0.1:8080/api/stats/public' -TimeoutSec 5; if ($null -ne $r.totalReports) {exit 0} } catch {}; Start-Sleep 2 } while ((Get-Date) -lt $end); exit 1"
if errorlevel 1 goto :logs
echo Foundit is ready at http://localhost:8080
start "" "http://localhost:8080"
exit /b 0

:logs
docker compose ps -a
docker compose logs --tail 20
echo Startup did not finish. Check the messages above and run this file again.
:failed
pause
exit /b 1
