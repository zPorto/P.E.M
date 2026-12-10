@echo off
setlocal EnableExtensions
title P.E.M - 4. Preflight (deep check)
call :COLORS

set "EXE=%~dp0Build\PEM\Preflight.exe"

echo.
echo %CYAN%============================================================%RESET%
echo %CYAN%%BOLD%  STEP 4 - Deep check of Windows (when something does not work)%RESET%
echo %CYAN%  Passo 4 - Verificacao profunda do Windows (quando algo falha)%RESET%
echo %CYAN%============================================================%RESET%
echo.
echo   Looks at Secure Boot, Core Isolation, ViGEmBus, Interception,
echo   DS4Windows and pending restarts.
echo %GRAY%  Verifica Secure Boot, Isolamento de nucleo, ViGEmBus, Interception,%RESET%
echo %GRAY%  DS4Windows e reinicios pendentes.%RESET%
echo.

if exist "%EXE%" goto START
echo %RED%%BOLD%  Preflight is not built yet. Run 2-BUILD.cmd first.%RESET%
echo %RED%  O Preflight ainda nao foi montado. Rode 2-BUILD.cmd primeiro.%RESET%
call :WAIT
exit /b 1

:START
echo %YELLOW%  Windows will ask for administrator permission: click Yes.%RESET%
echo %YELLOW%  O Windows vai pedir permissao de administrador: clique em Sim.%RESET%
echo.
set "PEM_EXE=%EXE%"
powershell -NoProfile -Command "Start-Process -FilePath $env:PEM_EXE -Verb RunAs -Wait"
if errorlevel 1 (
    echo %RED%  Preflight was not started: administrator permission was not given.%RESET%
    echo %RED%  O Preflight nao foi iniciado: a permissao de administrador nao foi dada.%RESET%
    call :WAIT
    exit /b 1
)

echo.
echo %GREEN%  Preflight finished. / Preflight terminou.%RESET%
echo   Full log / Registro completo:
echo     %CYAN%C:\ProgramData\PEM\Logs\preflight.log%RESET%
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
