@echo off
rem Double-click: convert everything in settings.json. Or drop models/folders on this file.
setlocal
set "BLENDER_EXE="
for /f "delims=" %%B in ('dir /b /ad /on "%ProgramFiles%\Blender Foundation" 2^>nul') do if exist "%ProgramFiles%\Blender Foundation\%%B\blender.exe" set "BLENDER_EXE=%ProgramFiles%\Blender Foundation\%%B\blender.exe"
if not defined BLENDER_EXE (
  echo Blender was not found in "%ProgramFiles%\Blender Foundation".
  if not defined NOPAUSE pause
  exit /b 1
)
"%BLENDER_EXE%" -b --factory-startup --python-exit-code 1 -P "%~dp0convert.py" -- %*
set "RESULT=%ERRORLEVEL%"
if not defined NOPAUSE pause
exit /b %RESULT%
