@echo off
setlocal
pushd "%~dp0"

set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"

if not exist "%CSC%" (
    echo ERROR: .NET Framework C# compiler not found.
    popd
    exit /b 10
)

if not exist "Build" mkdir "Build"

"%CSC%" /nologo /target:winexe /platform:anycpu /optimize+ /debug- /out:Build\PSRun.exe /reference:System.dll PSRun.cs
set "BUILD_RESULT=%ERRORLEVEL%"

if not "%BUILD_RESULT%"=="0" (
    echo ERROR: Compilation failed with exit code %BUILD_RESULT%.
    popd
    exit /b %BUILD_RESULT%
)

echo.
echo Build successful: %CD%\Build\PSRun.exe
echo Version: 1.0.0
popd
exit /b 0
