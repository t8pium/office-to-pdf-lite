@echo off
setlocal
set "DEST=%LOCALAPPDATA%\OfficeToPdfLite"
if not exist "%DEST%\OfficeToPdf.exe" (
 echo No installation found.
 pause
 exit /b 0
)
echo First change any Office to PDF Lite file associations in Windows Settings.
echo The installation folder will be removed, including its configuration.
echo Your documents and the original PPTX-to-PDF Lite installation are not touched.
choice /C YN /M "Remove Office to PDF Lite"
if errorlevel 2 exit /b 0
cd /d "%TEMP%"
rmdir /s /q "%DEST%"
