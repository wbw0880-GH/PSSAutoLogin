@echo off
setlocal
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
    echo .NET Framework C# compiler was not found.
    pause
    exit /b 1
)
"%CSC%" /nologo /target:winexe /platform:anycpu /optimize+ /win32manifest:"%~dp0app.manifest" /out:"%~dp0PSSAutoLogin.exe" /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Security.dll /reference:System.Runtime.Serialization.dll "%~dp0src\Program.cs" "%~dp0src\Models.cs" "%~dp0src\Storage.cs" "%~dp0src\MainForm.cs" "%~dp0src\Automation\GameAutomation.cs" "%~dp0src\Automation\NativeMethods.cs"
if errorlevel 1 (
    echo Build failed.
    pause
    exit /b 1
)
echo Built PSSAutoLogin.exe
