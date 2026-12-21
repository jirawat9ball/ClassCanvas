English | [ภาษาไทย](README.th.md)

# ClassCanvas (v1.0.0)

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
- `Ctrl + Shift + D` : Toggle Draw Mode
- `Ctrl + Shift + Z` : Undo
- `Ctrl + Shift + Y` : Redo
- `Ctrl + Shift + K` : Toggle Keystroke Display
- `Enter` / `Esc` : Confirm / Cancel during Region Selection

## System Requirements
- Windows 10 or Windows 11 (.NET Framework 4.8 built-in)

## Build & Package
- Build executable: run `build.bat` (outputs `bin\Release\ClassCanvas.exe`)
- Create portable zip: run `package-portable.bat` (outputs `dist\ClassCanvas_v1.0.0_Portable.zip`)
- Create installer (`Setup.exe`): open `installer\ClassCanvas.iss` with **Inno Setup** and compile.

> **Windows SmartScreen Note:** When running an unsigned `.exe` for the first time, Windows may show *"Windows protected your PC"*. Click **More info** → **Run anyway**. For public distribution, signing the executable with a Code Signing Certificate is recommended.
