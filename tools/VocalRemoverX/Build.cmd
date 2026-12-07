@echo off
cd /d "%~dp0"
dotnet publish VocalRemoverX.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o "%~dp0publish"
if errorlevel 1 exit /b 1
echo Build complete: publish\DJRussoVocalRemoverX.exe
