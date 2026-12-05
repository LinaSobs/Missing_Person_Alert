@echo off
setlocal
cd /d "%~dp0frontend"
echo Writing frontend\.env ...
> .env echo VITE_USE_LOCAL_DATA=false
>> .env echo VITE_API_BASE_URL=http://missing-person-alert.runasp.net
echo.
type .env
echo.
echo Testing the hosted API ...
curl.exe -s -o NUL -w "GET /api/cases/alerts   -> HTTP %%{http_code}\n" http://missing-person-alert.runasp.net/api/cases/alerts
curl.exe -s -o NUL -w "GET /api/sightings/public -> HTTP %%{http_code}\n" http://missing-person-alert.runasp.net/api/sightings/public
echo.
if not exist node_modules call npm install
call npm run dev
