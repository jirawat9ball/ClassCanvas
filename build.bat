@echo off
setlocal
cd /d "%~dp0"
taskkill /F /IM ClassCanvas.exe >nul 2>&1
set CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe
set WPF=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF

if not exist bin\Release mkdir bin\Release

"%CSC%" /nologo /target:winexe /optimize+ /platform:anycpu ^
  /win32icon:assets\ClassCanvas.ico ^
  /out:bin\Release\ClassCanvas.exe ^
  /r:System.dll ^
  /r:System.Core.dll ^
  /r:System.Drawing.dll ^
  /r:System.Windows.Forms.dll ^
  /r:System.Xaml.dll ^
  /r:"%WPF%\PresentationCore.dll" ^
  /r:"%WPF%\WindowsBase.dll" ^
  src\Program.cs ^
  src\AssemblyInfo.cs ^
  src\Localization.cs ^
  src\NativeMethods.cs ^
  src\IconFactory.cs ^
  src\GifRecorder.cs ^
  src\RegionSelectorForm.cs ^
  src\DrawingOverlayForm.cs ^
  src\KeyOverlayForm.cs ^
  src\RecordingBorderForm.cs ^
  src\ToolbarForm.cs

if %ERRORLEVEL% neq 0 (
    echo Build failed!
    pause
    exit /b %ERRORLEVEL%
)
echo Build succeeded: bin\Release\ClassCanvas.exe
pause
