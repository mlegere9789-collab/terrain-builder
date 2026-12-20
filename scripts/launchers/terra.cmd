@echo off
rem Terrain Builder command line for Windows: runs cli\terra.dll with the .NET 8 runtime.
rem Usage: terra <command> [options]      (terra help lists every command)
rem Needs the .NET 8 runtime (not the SDK): https://dotnet.microsoft.com/download/dotnet/8.0
rem Put this folder on the PATH, or run it from here: .\terra help
where dotnet >nul 2>nul
if errorlevel 1 (
  echo terra needs the .NET 8 runtime, which was not found on this computer.
  echo Install ".NET Runtime 8" from https://dotnet.microsoft.com/download/dotnet/8.0 and run this command again.
  echo Or use terra.exe from this folder, which needs nothing installed ^(when the package holds it^).
  exit /b 9009
)
dotnet "%~dp0cli\terra.dll" %*
exit /b %ERRORLEVEL%
