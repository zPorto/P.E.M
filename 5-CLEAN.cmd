@echo off
setlocal EnableExtensions
title P.E.M - 5. Clean
call :COLORS

echo.
echo %CYAN%============================================================%RESET%
echo %CYAN%%BOLD%  STEP 5 - Delete build leftovers%RESET%
echo %CYAN%  Passo 5 - Apagar sobras da montagem%RESET%
echo %CYAN%============================================================%RESET%
echo.
echo   %RED%Deletes:%RESET% Build\ and the bin\ and obj\ folders inside Source\.
echo   %GREEN%Keeps:%RESET%   your source code, Drivers\, Docs\ and Release\.
echo.
echo %GRAY%  Apaga: Build\ e as pastas bin\ e obj\ dentro de Source\.%RESET%
echo %GRAY%  Mantem: o codigo-fonte, Drivers\, Docs\ e Release\.%RESET%
echo.
choice /C YN /N /M "  Continue? Y/N / Continuar? Y/N: "
if errorlevel 2 goto CANCELLED

cd /d "%~dp0"
set FAILED=0
if exist "Build" rmdir /s /q "Build"
if exist "Build" set FAILED=1
for %%P in (PEM-App PEM-Setup Preflight) do (
    if exist "Source\%%P\bin" rmdir /s /q "Source\%%P\bin"
    if exist "Source\%%P\obj" rmdir /s /q "Source\%%P\obj"
    if exist "Source\%%P\bin" set FAILED=1
    if exist "Source\%%P\obj" set FAILED=1
)

echo.
if "%FAILED%"=="1" goto PARTLY
echo %GREEN%%BOLD%  Done. Run 2-BUILD.cmd to build again.%RESET%
echo %GREEN%  Pronto. Rode 2-BUILD.cmd para montar de novo.%RESET%
call :WAIT
exit /b 0

:PARTLY
echo %YELLOW%%BOLD%  Some folders could not be deleted: a program is using them.%RESET%
echo %YELLOW%  Algumas pastas nao foram apagadas: um programa esta usando.%RESET%
echo %GRAY%  Close P.E.M, Preflight and Visual Studio, then run this again.%RESET%
echo %GRAY%  Feche o P.E.M, o Preflight e o Visual Studio e rode de novo.%RESET%
call :WAIT
exit /b 1

:CANCELLED
echo.
echo %YELLOW%  Cancelled. Nothing was deleted. / Cancelado. Nada foi apagado.%RESET%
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
