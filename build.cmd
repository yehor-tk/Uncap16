@echo off
rem Rebuilds A16Control.exe from src with the compiler that comes with Windows.
cd /d "%~dp0"
%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe -nologo -target:winexe -platform:x64 -optimize -r:System.Management.dll -win32manifest:src\app.manifest -out:A16Control.exe src\*.cs
