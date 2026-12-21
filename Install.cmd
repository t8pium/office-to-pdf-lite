@echo off
setlocal
set "DEST=%LOCALAPPDATA%\OfficeToPdfLite"
set "STAGE=%LOCALAPPDATA%\OfficeToPdfLite-stage-%RANDOM%-%RANDOM%"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if exist "%DEST%" (
 echo An installation already exists at "%DEST%".
 echo Uninstall it first or keep using it. No files were changed.
 pause
 exit /b 1
)
if not exist "%~dp0office2pdf.exe" (
 echo Copy the official office2pdf.exe beside Install.cmd first.
 pause
 exit /b 1
)
if exist "%STAGE%" exit /b 1
mkdir "%STAGE%" || goto fail
if exist "%~dp0OfficeToPdf.exe" (
 copy /Y "%~dp0OfficeToPdf.exe" "%STAGE%\OfficeToPdf.exe" >nul || goto fail
) else (
 if not exist "%CSC%" goto fail
 "%CSC%" /nologo /target:winexe /platform:anycpu /optimize+ /reference:System.Windows.Forms.dll /reference:Microsoft.VisualBasic.dll /out:"%STAGE%\OfficeToPdf.exe" "%~dp0src\OfficeToPdf.cs"
 if errorlevel 1 goto fail
)
for %%F in (office2pdf.exe "Enable PPTX recycling.cmd" "Disable PPTX recycling.cmd" Uninstall.cmd README.md) do (
 copy /Y "%~dp0%%~F" "%STAGE%\%%~F" >nul || goto fail
)
if exist "%~dp0LICENSE" (
 copy /Y "%~dp0LICENSE" "%STAGE%\LICENSE" >nul || goto fail
)
if exist "%DEST%" goto fail
move "%STAGE%" "%DEST%" >nul || goto fail
if not exist "%DEST%\OfficeToPdf.exe" goto fail
echo Installed at "%DEST%\OfficeToPdf.exe".
echo Test disposable files using Open with before setting defaults.
echo Automatic recycling is OFF. Word and Excel originals are always kept.
start "" explorer "%DEST%"
pause
exit /b 0
:fail
if exist "%STAGE%" rmdir /s /q "%STAGE%"
echo Setup failed. Default apps were not changed.
pause
exit /b 1
