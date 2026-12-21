@echo off
setlocal
cd /d "%~dp0"
if not exist "bin\Release\ClassCanvas.exe" (
    call build.bat
)
start "" "bin\Release\ClassCanvas.exe"
