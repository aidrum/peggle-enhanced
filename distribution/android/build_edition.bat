@echo off
rem Release build of %PEGGLE_EDITION% (HD, iPhone or Console; set by build_hd.bat, build.bat, build_console.bat);
rem the arguments are passed to dotnet. Without -p:ApplicationVersion, the versionCode is the latest GitHub release's
rem (set PEGGLE_RELEASE=<tag> for another), so the APK installs over that release. Offline it's the last one
rem fetched, then the csproj's.
setlocal
cd /d "%~dp0..\.."

set "VERSION_ARG="
echo.%* | findstr /i "ApplicationVersion=" >nul && goto build
set "CACHE=distribution\out\android-release-build"
set "BUILD="
for /f "tokens=6 delims== " %%b in ('gh release view %PEGGLE_RELEASE% --json body -q .body 2^>nul ^| findstr /c:"peggle-build"') do set "BUILD=%%b"
if defined BUILD (
  if not exist distribution\out mkdir distribution\out
  >"%CACHE%" echo %BUILD%
  echo versionCode %BUILD% ^(from the GitHub release^)
) else if exist "%CACHE%" (
  set /p BUILD=<"%CACHE%"
  echo warning: couldn't read the GitHub release; using the last versionCode fetched
) else (
  echo warning: couldn't read the GitHub release; using the csproj's versionCode
)
if defined BUILD set "VERSION_ARG=-p:ApplicationVersion=%BUILD%"

:build
dotnet build Peggle.Android -c Release -p:PeggleEdition=%PEGGLE_EDITION% %VERSION_ARG% %*
