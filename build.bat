@echo off
setlocal
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
    echo .NET Framework C# compiler was not found.
    pause
    exit /b 1
)
set "OPENCV_VERSION=4.13.0.20261107"
set "OPENCV_DLL=%~dp0packages\opencvsharp4.%OPENCV_VERSION%\lib\netstandard2.0\OpenCvSharp.dll"
set "OPENCV_NATIVE=%~dp0packages\opencvsharp4.runtime.win.slim.%OPENCV_VERSION%\runtimes\win-x64\native\OpenCvSharpExtern.dll"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0tools\restore-packages.ps1"
if errorlevel 1 exit /b 1
set "APP_ICON=%~dp0src\Properties\PSSAutoLogin.ico"
"%CSC%" /nologo /target:winexe /platform:anycpu /optimize+ /win32icon:"%APP_ICON%" /resource:"%APP_ICON%",PSSAutoLogin.ico /win32manifest:"%~dp0app.manifest" /out:"%~dp0PSSAutoLogin.exe" /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Security.dll /reference:System.Runtime.Serialization.dll /reference:"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\netstandard.dll" /reference:"%OPENCV_DLL%" "%~dp0src\Program.cs" "%~dp0src\Models.cs" "%~dp0src\Storage.cs" "%~dp0src\Storage.Backups.cs" "%~dp0src\MainForm.cs" "%~dp0src\MainForm.Accounts.cs" "%~dp0src\MainForm.Backups.cs" "%~dp0src\MainForm.Shortcut.cs" "%~dp0src\QuickSwitchForm.cs" "%~dp0src\Automation\GameAutomation.cs" "%~dp0src\Automation\InputDriver.cs" "%~dp0src\Automation\NativeMethods.cs" "%~dp0src\Vision\GameVision.cs" "%~dp0src\Properties\AssemblyInfo.cs" "%~dp0src\Vision\FieldFocus.cs" "%~dp0src\MainForm.Vision.cs" "%~dp0src\MainForm.Batch.cs" "%~dp0src\AccountTransfer.cs" "%~dp0src\MainForm.Transfer.cs" "%~dp0src\MainForm.Launch.cs" "%~dp0src\ReleaseUpdate.cs" "%~dp0src\MainForm.Update.cs"
if errorlevel 1 (
    echo Build failed.
    pause
    exit /b 1
)
copy /y "%OPENCV_DLL%" "%~dp0OpenCvSharp.dll" >nul
copy /y "%OPENCV_NATIVE%" "%~dp0OpenCvSharpExtern.dll" >nul
copy /y "%~dp0app.config" "%~dp0PSSAutoLogin.exe.config" >nul
copy /y "%~dp0packages\system.memory.4.6.3\lib\net462\System.Memory.dll" "%~dp0System.Memory.dll" >nul
copy /y "%~dp0packages\system.buffers.4.6.1\lib\net462\System.Buffers.dll" "%~dp0System.Buffers.dll" >nul
copy /y "%~dp0packages\system.numerics.vectors.4.6.1\lib\net462\System.Numerics.Vectors.dll" "%~dp0System.Numerics.Vectors.dll" >nul
copy /y "%~dp0packages\system.runtime.compilerservices.unsafe.6.1.2\lib\net462\System.Runtime.CompilerServices.Unsafe.dll" "%~dp0System.Runtime.CompilerServices.Unsafe.dll" >nul
echo Built PSSAutoLogin.exe with OpenCvSharp %OPENCV_VERSION%
