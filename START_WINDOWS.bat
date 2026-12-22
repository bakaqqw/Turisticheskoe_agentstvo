@echo off
cd /d "%~dp0"
set "TRAVEL_OPEN_BROWSER=1"
dotnet run --project kursovaya_rabota_product.csproj --no-launch-profile
if errorlevel 1 pause
