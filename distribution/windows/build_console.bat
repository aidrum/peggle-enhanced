@echo off
cd /d "%~dp0..\.."
dotnet build Peggle.Desktop -p:PeggleEdition=Console -c Release
