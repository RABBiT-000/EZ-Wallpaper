@echo off
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
for %%P in (x86 x64) do "%CSC%" /nologo /target:winexe /platform:%%P /out:WallpaperStudio_%%P.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll WallpaperStudio.cs Theme.cs State.cs /r:System.Xml.dll /r:System.Xml.Linq.dll || goto fail
echo Built WallpaperStudio_x86.exe and WallpaperStudio_x64.exe
pause
exit /b
:fail
echo Build failed.
pause
