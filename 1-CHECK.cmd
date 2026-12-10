@echo off
setlocal EnableExtensions
title P.E.M - 1. Check this computer
call :COLORS

echo.
echo %CYAN%============================================================%RESET%
echo %CYAN%%BOLD%  STEP 1 - Is this computer ready to BUILD P.E.M?%RESET%
echo %CYAN%  Passo 1 - Este computador esta pronto para MONTAR o P.E.M?%RESET%
echo %CYAN%============================================================%RESET%
echo.

set MISSING=0

echo %BOLD%[1/4] .NET 8 SDK%RESET%  %GRAY%needed to build / necessario para montar%RESET%
where dotnet >nul 2>nul
if errorlevel 1 goto NO_DOTNET
dotnet --list-sdks | findstr /B "8." >nul
if errorlevel 1 goto NO_DOTNET
echo       %GREEN%OK%RESET%
goto CHECK_DLL
:NO_DOTNET
echo       %RED%MISSING / FALTANDO%RESET%  %CYAN%https://dotnet.microsoft.com/download/dotnet/8.0%RESET%
set MISSING=1

:CHECK_DLL
echo.
echo %BOLD%[2/4] Drivers\interception.dll%RESET%
if exist "%~dp0Drivers\interception.dll" (echo       %GREEN%OK%RESET%) else (
    echo       %RED%MISSING / FALTANDO%RESET%  %CYAN%http://www.oblita.com/interception%RESET%
    echo       %GRAY%from library\x64\interception.dll / de library\x64\interception.dll%RESET%
    set MISSING=1
)

echo.
echo %BOLD%[3/4] Drivers\Driver.exe%RESET%  %GRAY%Interception installer, bundled into the installer%RESET%
if exist "%~dp0Drivers\Driver.exe" (echo       %GREEN%OK%RESET%) else (
    echo       %RED%MISSING / FALTANDO%RESET%  %CYAN%http://www.oblita.com/interception%RESET%
    echo       %GRAY%command line installer\install-interception.exe, renamed to Driver.exe%RESET%
    set MISSING=1
)

echo.
echo %BOLD%[4/4] Drivers\ViGEmBus_1.22.0_x64_x86_arm64.exe%RESET%  %GRAY%bundled into the installer%RESET%
if exist "%~dp0Drivers\ViGEmBus_1.22.0_x64_x86_arm64.exe" (echo       %GREEN%OK%RESET%) else (
    echo       %RED%MISSING / FALTANDO%RESET%  %CYAN%https://github.com/nefarius/ViGEmBus/releases/tag/setup-v1.22.0%RESET%
    set MISSING=1
)

echo.
if "%MISSING%"=="0" goto ALL_GOOD
echo %RED%============================================================%RESET%
echo %RED%%BOLD%  Fix the items marked MISSING, then run this again.%RESET%
echo %RED%  Resolva os itens FALTANDO e rode de novo.%RESET%
echo %RED%============================================================%RESET%
call :WAIT
exit /b 1

:ALL_GOOD
echo %GREEN%============================================================%RESET%
echo %GREEN%%BOLD%  All good. Next: 2-BUILD.cmd%RESET%
echo %GREEN%  Tudo certo. Proximo: 2-BUILD.cmd%RESET%
echo %GREEN%============================================================%RESET%
call :WAIT
exit /b 0

:WAIT
echo.
echo %GRAY%  Press any key to close / Aperte uma tecla para fechar...%RESET%
pause >nul
exit /b 0

:COLORS
for /F "delims=#" %%E in ('"prompt #$E# & for %%E in (1) do rem"') do set "ESC=%%E"
set "RESET=%ESC%[0m"
set "BOLD=%ESC%[1m"
set "GRAY=%ESC%[90m"
set "RED=%ESC%[91m"
set "GREEN=%ESC%[92m"
set "YELLOW=%ESC%[93m"
set "CYAN=%ESC%[96m"
exit /b 0
