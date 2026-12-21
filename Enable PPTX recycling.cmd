@echo off
setlocal
set "DEST=%LOCALAPPDATA%\OfficeToPdfLite"
if not exist "%DEST%\OfficeToPdf.exe" (
 echo Install Office to PDF Lite first.
 pause
 exit /b 1
)
echo WARNING: Replacing PPTX with PDF loses editability and animations.
echo Even valid PDFs can render content incorrectly or omit material.
echo Windows Recycle Bin settings and cloud sync can affect recoverability.
echo Back up important presentations. DOCX and XLSX will never be recycled.
choice /C YN /M "Enable automatic PPTX recycling"
if errorlevel 2 exit /b 0
> "%DEST%\recycle-pptx.enabled" echo enabled
if errorlevel 1 exit /b 1
echo PPTX automatic recycling enabled.
pause
