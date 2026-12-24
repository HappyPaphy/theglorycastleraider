@echo off
rem Drop a character .json here to build its rig and sprite sheet, or its .blend to render your edited animations.
setlocal
if "%~1"=="" (
  echo Drop a character .json or .blend on this file.
  if not defined NOPAUSE pause
  exit /b 1
)
set "BLENDER_EXE="
for /f "delims=" %%B in ('dir /b /ad /on "%ProgramFiles%\Blender Foundation" 2^>nul') do if exist "%ProgramFiles%\Blender Foundation\%%B\blender.exe" set "BLENDER_EXE=%ProgramFiles%\Blender Foundation\%%B\blender.exe"
if not defined BLENDER_EXE (
  echo Blender was not found in "%ProgramFiles%\Blender Foundation".
  if not defined NOPAUSE pause
  exit /b 1
)
set "MODE=build"
if /i "%~x1"==".blend" set "MODE=render"
if /i "%~2"=="grid" set "MODE=grid"
"%BLENDER_EXE%" -b --factory-startup --python-exit-code 1 -P "%~dp0animate.py" -- %MODE% "%~dpn1.json"
set "RESULT=%ERRORLEVEL%"
if not defined NOPAUSE pause
exit /b %RESULT%
