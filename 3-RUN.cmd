@echo off
setlocal EnableExtensions
title P.E.M - 3. Run
call :COLORS

set "EXE=%~dp0Build\PEM\PEM.exe"

echo.
echo %CYAN%============================================================%RESET%
echo %CYAN%%BOLD%  STEP 3 - Start P.E.M from the Build folder%RESET%
echo %CYAN%  Passo 3 - Iniciar o P.E.M da pasta Build%RESET%
echo %CYAN%============================================================%RESET%
echo.

if exist "%EXE%" goto START
echo %RED%%BOLD%  P.E.M is not built yet. Run 2-BUILD.cmd first.%RESET%
echo %RED%  O P.E.M ainda nao foi montado. Rode 2-BUILD.cmd primeiro.%RESET%
call :WAIT
exit /b 1

:START
echo %YELLOW%  Windows will ask for administrator permission: click Yes.%RESET%
echo %YELLOW%  O Windows vai pedir permissao de administrador: clique em Sim.%RESET%
echo.
set "PEM_EXE=%EXE%"
powershell -NoProfile -Command "Start-Process -FilePath $env:PEM_EXE -Verb RunAs"
if errorlevel 1 (
    echo %RED%  P.E.M was not started: administrator permission was not given.%RESET%
    echo %RED%  O P.E.M nao foi iniciado: a permissao de administrador nao foi dada.%RESET%
    call :WAIT
    exit /b 1
)
echo %GREEN%  P.E.M started. Look for its window or its tray icon.%RESET%
echo %GREEN%  P.E.M iniciado. Procure a janela ou o icone na bandeja.%RESET%
timeout /t 3 >nul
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
