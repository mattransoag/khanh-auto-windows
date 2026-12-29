@echo off
setlocal EnableExtensions DisableDelayedExpansion
rem Run manually in Microsoft Deployment and Imaging Tools Environment (admin).
rem Only supports standard ADK install path. Only creates ISO.
set "PE=%ProgramFiles(x86)%\Windows Kits\10\Assessment and Deployment Kit\Windows Preinstallation Environment"
if not exist "%PE%\copype.cmd" (echo Official ADK and WinPE add-on required.& exit /b 1)
if not exist "%PE%\MakeWinPEMedia.cmd" (echo Official WinPE add-on required.& exit /b 1)
set "LAB=%USERPROFILE%\KAW5-WinPE-%RANDOM%-%RANDOM%"
if exist "%LAB%" (echo Output exists. Stop.& exit /b 1)
echo Output will be "%LAB%\WinPE-amd64.iso"
choice /C YN /N /M "Build ISO only (Y/N)?"
if errorlevel 2 exit /b 2
call "%PE%\copype.cmd" amd64 "%LAB%" || exit /b 3
rem /bootex requires supported newer ADK; fail closed if unsupported.
call "%PE%\MakeWinPEMedia.cmd" /ISO "%LAB%" "%LAB%\WinPE-amd64.iso" /bootex || exit /b 4
certutil -hashfile "%LAB%\WinPE-amd64.iso" SHA256
echo Done. ISO file only; no USB formatting.
