@echo off
cd /d "%~dp0"
python build-icon.py || exit /b 1
dotnet publish VocalRemoverX.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish
