@echo off
cd /d "%~dp0"
start "NET FM local server" /min node server.js
timeout /t 2 /nobreak >nul
start "" "C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe" --app=http://127.0.0.1:17841
