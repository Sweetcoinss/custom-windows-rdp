@echo off
title Start Proxy - GitHub Actions
echo ======================================
echo  Start a new Proxy workflow (gh-proxy-server)
echo ======================================
set /p GH_TOKEN=Paste your GitHub Token then press Enter:
if "%GH_TOKEN%"=="" (
  echo No token entered. Aborted.
  pause
  goto :eof
)
curl.exe -s -X POST -H "Authorization: Bearer %GH_TOKEN%" -H "Accept: application/vnd.github+json" -H "X-GitHub-Api-Version: 2022-11-28" -H "Content-Type: application/json" -d "{\"ref\":\"main\"}" "https://api.github.com/repos/Sweetcoinss/gh-proxy-server/actions/workflows/464394160/dispatches"
echo.
echo Done! Proxy workflow started on GitHub Actions.
echo Open ProxyManager.exe on the Desktop to monitor and connect.
start https://github.com/Sweetcoinss/gh-proxy-server/actions
pause
