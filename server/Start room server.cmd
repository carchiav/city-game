@echo off
rem The port that the VPN passes on to this computer. Put yours here.
set PORT=27540
rem owner/name of the repository with the releases. Empty: rooms only, no updates.
set REPO=

cd /d "%~dp0"
if not "%REPO%"=="" set REPO=--repo %REPO%
:again
"%~dp0CityRooms.exe" --port %PORT% --files "%~dp0files" %REPO%
echo The room server has stopped. It starts again in 10 seconds. Close this window to end it.
"%SystemRoot%\System32\ping.exe" -n 11 127.0.0.1 >nul
goto again