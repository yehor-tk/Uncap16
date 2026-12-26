@echo off
rem Runs the simulator (cooling tables of the laptop, GPU switching rules), the key test and the window test. Changes nothing on the laptop.
setlocal
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist tests\bin mkdir tests\bin
%CSC% -nologo -platform:x64 -out:tests\bin\sim.exe tests\sim.cs src\Control.cs || exit /b 1
%CSC% -nologo -platform:x64 -out:tests\bin\keys.exe tests\keys.cs src\Keys.cs || exit /b 1
%CSC% -nologo -platform:x64 -r:System.Management.dll -main:A16.WindowTest -out:tests\bin\window.exe tests\window.cs src\*.cs || exit /b 1
set BAD=0
tests\bin\sim.exe > tests\bin\sim.txt || set BAD=1
findstr /b "BAD failures" tests\bin\sim.txt
tests\bin\keys.exe || set BAD=1
tests\bin\window.exe > tests\bin\window.txt || set BAD=1
findstr /b "BAD window" tests\bin\window.txt
if %BAD%==0 (echo All tests passed) else (echo Something failed, see tests\bin)
exit /b %BAD%
