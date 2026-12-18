@echo off
setlocal
title Moltrax Music - Receiver setup
pushd "%~dp0"
if errorlevel 1 exit /b 1
where.exe node.exe >nul 2>&1
if errorlevel 1 (
  echo Install Node.js 24 LTS from https://nodejs.org/ and run Setup.cmd again.
  pause
  popd
  exit /b 1
)
node.exe launch.mjs
set "status=%ERRORLEVEL%"
echo.
pause
popd
exit /b %status%
