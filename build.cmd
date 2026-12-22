@echo off
rem Builds PadSwitch.exe with the C# compiler that ships with Windows (.NET Framework 4).
rem Nothing to install: the Windows Runtime metadata also ships with Windows 10 and 11.
cd /d "%~dp0"
set FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
set MD=%WINDIR%\System32\WinMetadata
if "%1"=="" (set OUT=PadSwitch.exe) else (set OUT=%1)
"%FW%\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 ^
 /win32manifest:src\app.manifest /win32icon:src\app.ico /resource:src\pads\ps4.png,PadSwitch.pads.ps4.png /resource:src\pads\ps5.png,PadSwitch.pads.ps5.png /resource:src\pads\xbox.png,PadSwitch.pads.xbox.png /resource:src\pads\x360.png,PadSwitch.pads.x360.png /resource:src\pads\pro.png,PadSwitch.pads.pro.png /resource:src\pads\joycon.png,PadSwitch.pads.joycon.png /resource:src\pads\8bitdo.png,PadSwitch.pads.8bitdo.png /resource:src\pads\gamesir.png,PadSwitch.pads.gamesir.png /resource:src\pads\ps3.png,PadSwitch.pads.ps3.png /resource:src\pads\joyconl.png,PadSwitch.pads.joyconl.png /resource:src\pads\joyconr.png,PadSwitch.pads.joyconr.png /resource:src\pads\steam.png,PadSwitch.pads.steam.png /out:%OUT% ^
 /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll ^
 "/r:%MD%\Windows.Foundation.winmd" "/r:%MD%\Windows.Gaming.winmd" "/r:%MD%\Windows.Devices.winmd" "/r:%MD%\Windows.System.winmd" ^
 "/r:%FW%\System.Runtime.dll" "/r:%FW%\System.Runtime.WindowsRuntime.dll" "/r:%FW%\System.Runtime.InteropServices.WindowsRuntime.dll" ^
 src\Native.cs src\Calibration.cs src\Settings.cs src\Remap.cs src\RemapDialog.cs src\WgiBattery.cs src\EngineTest.cs ^
 src\PadPicture.cs src\PadOptions.cs src\PadOptionsDialog.cs src\Startup.cs src\Profiles.cs src\ProfileDialog.cs src\ShortcutsDialog.cs src\Xusb.cs src\DriverCheck.cs src\KnownPads.cs src\Engine.cs src\App.cs
if errorlevel 1 exit /b 1
if not exist SDL3.dll echo Note: put SDL3.dll (x64, from https://github.com/libsdl-org/SDL/releases) next to PadSwitch.exe.
exit /b 0
