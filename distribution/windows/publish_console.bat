@echo off
cd /d "%~dp0..\.."
call distribution\windows\msvc_env.bat || exit /b 1
dotnet publish Peggle.Desktop -p:PeggleEdition=Console -c Release -r win-x64 -p:PublishAot=true -p:IlcUseEnvironmentalTools=true -o Peggle.Desktop\bin\Publish\PeggleConsole
