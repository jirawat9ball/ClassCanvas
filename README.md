English | [ภาษาไทย](README.th.md)

# ClassCanvas (v1.0.1)

![ClassCanvas Preview](assets/preview.png)

A lightweight Windows teaching & presentation utility that combines **Screenshot + Screen Annotation + GIF Recorder + Keystroke OSD** in one floating toolbar.

## Features
1. **Screenshot**
   - **Region Screenshot**: Drag to select an area (resizable with 8 handles and movable), annotate or erase on the capture before saving, automatically copy to Clipboard, and choose where to save (`.png` / `.jpg`).
   - **Fullscreen Screenshot**: Capture the entire virtual screen, copy to Clipboard, and save to file.
2. **Screen Annotation**
   - Supports **Freehand Pen (smooth Bezier curves)**, **Rectangle**, **Triangle**, **Circle**, **Arrow**, **Text Tool (type, resize `12pt–72pt`, drag to move, double-click to edit)**, and **Object Eraser (deletes whole strokes/shapes/text)**.
   - Expandable color palette with custom color picker and 3 brush sizes (Thin / Medium / Thick).
   - Supports **Undo**, **Redo**, and **Clear All**.
   - When Draw Mode is turned off, annotations remain visible on screen while mouse clicks pass through to underlying apps.
3. **GIF Screen Recorder**
   - Record either a **Selected Region** (with a red dashed recording border) or **Fullscreen**.
   - Saves looping animated `.gif` files (10 FPS) with a Save File dialog.
4. **Keystroke On-Screen Display (OSD)**
   - Displays pressed keys and key combinations (e.g. `Ctrl + C`, `Alt + Tab`, `Enter`) in a floating pill at the bottom of the screen.
5. **Bilingual UI (`TH` / `EN`)**
   - Switch between Thai and English anytime from the toolbar; your preference is saved automatically.

## Shortcuts
- `PrintScreen` : Capture Region Screenshot (works even when minimized to tray)
- `Ctrl + C` (in Region Selection) : Copy directly to Clipboard
- `Ctrl + Shift + D` : Toggle Draw Mode
- `Ctrl + Shift + Z` : Undo
- `Ctrl + Shift + Y` : Redo
- `Ctrl + Shift + K` : Toggle Keystroke Display
- `Enter` / `Esc` : Confirm / Cancel during Region Selection

## System Requirements
- Windows 10 or Windows 11 (.NET Framework 4.8 built-in)

## Build & Package
- Build executable: run `build.bat` (outputs `bin\Release\ClassCanvas.exe`)
- Create portable zip: run `package-portable.bat` (outputs `dist\ClassCanvas_v1.0.1_Portable.zip`)
- Create installer (`Setup.exe`): open `installer\ClassCanvas.iss` with **Inno Setup** and compile.

## Changelog
### v1.0.1 (Patch)
- **Copy Icon Button & `Ctrl + C`**: Replaced the text "Copy" button in the region selector action bar with a clean Copy icon button (`AppIconType.Copy`) and added `Ctrl + C` support to copy directly to Clipboard without opening the Save dialog.
- **Global `PrintScreen` Hotkey**: Added a low-level keyboard hook so pressing `PrintScreen` triggers Region Screenshot even when the app is minimized to the system tray.
- **Run at Windows Startup (`--minimized`)**: Added automatic startup registration (`HKCU\...\Run`) with a `--minimized` flag and a tray menu toggle (`Run at Windows Startup`), keeping the toolbar hidden in the tray until restored.
- **Custom Tray & Window Icon**: Added a custom-drawn Windows 11-style tray/window icon via `IconFactory.CreateTrayIcon`.
- **Build Script Improvements**: Updated `build.bat` to resolve its own directory and automatically close any running `ClassCanvas.exe` instance before compiling.

> **Windows SmartScreen Note:** When running an unsigned `.exe` for the first time, Windows may show *"Windows protected your PC"*. Click **More info** → **Run anyway**. For public distribution, signing the executable with a Code Signing Certificate is recommended.
