@echo off
rem Starts RunnersDesk from the portable package. All data stays in the "data" folder next to this file (ADR 0013).
rem The quotes keep a folder name with "&" in one piece.
set "RUNNERSDESK_DATA=%~dp0data"
rem The server finds its web files relative to the working directory, so start it from its own folder.
cd /d "%~dp0app"
RunnersDesk.Server.exe
pause
