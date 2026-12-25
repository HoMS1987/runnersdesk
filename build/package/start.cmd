@echo off
rem Starts RunnersDesk from the portable package. All data stays in the "data" folder next to this file (ADR 0013).
rem The quotes keep a folder name with "&" in one piece.
set "RUNNERSDESK_DATA=%~dp0data"
rem The program shows a symbol near the clock and opens the browser. "start" lets this window close at once.
start "" "%~dp0app\RunnersDesk.exe"
