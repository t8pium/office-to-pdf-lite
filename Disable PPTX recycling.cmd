@echo off
setlocal
set "FLAG=%LOCALAPPDATA%\OfficeToPdfLite\recycle-pptx.enabled"
if exist "%FLAG%" del "%FLAG%"
if exist "%FLAG%" (
 echo Could not remove the flag.
 pause
 exit /b 1
)
echo Automatic recycling disabled.
pause
