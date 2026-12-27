@echo off
rem The port that the VPN passes on to this computer. Put yours here.
set PORT=27540
rem owner/name of the repository with the releases. Empty: rooms only, no updates.
set REPO=carchiav/city-game
rem The password for the rooms is the first line of password.txt in this folder. Without that file everybody can use them.

rem This file starts the program again whenever it ends, so it may replace itself with a newer one.
set CITY_ROOMS_AGAIN=1

cd /d "%~dp0"
if not "%REPO%"=="" set REPO=--repo %REPO%
if "%~1"=="hidden" goto hidden
:again
"%~dp0CityRooms.exe" --port %PORT% --files "%~dp0files" %REPO%
if %errorlevel%==5 goto again
if errorlevel 3 if not errorlevel 4 goto there
echo The room server has stopped. It starts again in 10 seconds. Close this window to end it.
"%SystemRoot%\System32\ping.exe" -n 11 127.0.0.1 >nul
goto again

:there
echo You can close this window.
pause >nul
exit /b

rem Started by Windows itself: no window, what it says goes into log\log.txt
:hidden
if not exist "%~dp0log" mkdir "%~dp0log"
if exist "%~dp0log\log.txt" move /y "%~dp0log\log.txt" "%~dp0log\log before.txt" >nul
:on
"%~dp0CityRooms.exe" --port %PORT% --files "%~dp0files" %REPO% >>"%~dp0log\log.txt" 2>&1
if %errorlevel%==5 goto on
"%SystemRoot%\System32\ping.exe" -n 31 127.0.0.1 >nul
goto on