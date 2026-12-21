@echo off
setlocal
call build.bat
if %ERRORLEVEL% neq 0 exit /b %ERRORLEVEL%

if not exist dist mkdir dist
powershell -NoProfile -Command "Compress-Archive -Path 'bin\Release\ClassCanvas.exe','README.md' -DestinationPath 'dist\ClassCanvas_v1.0.1_Portable.zip' -Force"
if %ERRORLEVEL% neq 0 (
    echo Failed to create portable zip!
    exit /b %ERRORLEVEL%
)
echo Portable package created: dist\ClassCanvas_v1.0.1_Portable.zip
