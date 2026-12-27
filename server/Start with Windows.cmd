@echo off
rem Double-click once: from then on the room server starts with Windows. Again: set it up anew, or take it out.
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy Bypass -File "%~dp0autostart.ps1" %*
if errorlevel 1 pause