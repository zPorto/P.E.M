@echo off
setlocal EnableExtensions
title P.E.M - 0. Interception driver (install / uninstall)
call :COLORS

rem Developer helper for this project folder. People who use PEMSetup.exe do not need it:
rem the installer installs and removes Interception itself.

net session >nul 2>&1
if errorlevel 1 goto ELEVATE

set "INST=%~dp0Drivers\Driver.exe"
set "SVC=HKLM\SYSTEM\CurrentControlSet\Services"

:MENU
cls
call :HEADER
call :STATUS
echo.
echo %BOLD%  What do you want to do? / O que voce quer fazer?%RESET%
echo.
echo    %CYAN%[1]%RESET%  Install Interception      %GRAY%/ Instalar o Interception%RESET%
echo    %CYAN%[2]%RESET%  Uninstall Interception    %GRAY%/ Desinstalar o Interception%RESET%
echo    %CYAN%[3]%RESET%  Check the status again    %GRAY%/ Verificar o estado de novo%RESET%
echo    %CYAN%[Q]%RESET%  Quit                      %GRAY%/ Sair%RESET%
echo.
choice /C 123Q /N /M "  Press 1, 2, 3 or Q / Aperte 1, 2, 3 ou Q: "
if errorlevel 4 goto END
if errorlevel 3 goto MENU
if errorlevel 2 goto UNINSTALL
goto INSTALL

rem ---------------------------------------------------------------- install
:INSTALL
echo.
if not exist "%INST%" goto NO_INSTALLER
if "%REGD%"=="1" (
    echo %YELLOW%  Interception is already installed. Installing again is usually not needed.%RESET%
    echo %GRAY%  O Interception ja esta instalado. Instalar de novo normalmente nao e preciso.%RESET%
    echo.
    choice /C YN /N /M "  Run the installer anyway? Y/N / Rodar o instalador mesmo assim? Y/N: "
    if errorlevel 2 goto MENU
)
echo.
echo %CYAN%  Installing... / Instalando...%RESET%
echo.
"%INST%" /install
set "EC=%ERRORLEVEL%"
set "ACTION=install"
goto RESULT

rem ---------------------------------------------------------------- uninstall
:UNINSTALL
echo.
if not exist "%INST%" goto NO_INSTALLER
if "%REGD%"=="0" (
    echo %YELLOW%  Interception is not installed: there is nothing to remove.%RESET%
    echo %GRAY%  O Interception nao esta instalado: nao ha nada para remover.%RESET%
    call :WAIT
    goto MENU
)
tasklist /FI "IMAGENAME eq PEM.exe" /NH 2>nul | findstr /I /C:"PEM.exe" >nul
if not errorlevel 1 (
    echo %YELLOW%  P.E.M is running. Turn it off and close it before removing the driver.%RESET%
    echo %GRAY%  O P.E.M esta aberto. Desligue e feche o P.E.M antes de remover o driver.%RESET%
    echo.
)
echo %RED%%BOLD%  Without Interception, P.E.M cannot read the keyboard and mouse.%RESET%
echo %RED%  Sem o Interception, o P.E.M nao consegue ler o teclado e o mouse.%RESET%
echo %GRAY%  The driver keeps working until Windows restarts.%RESET%
echo %GRAY%  O driver continua funcionando ate o Windows reiniciar.%RESET%
echo.
choice /C YN /N /M "  Remove Interception? Y/N / Remover o Interception? Y/N: "
if errorlevel 2 goto MENU
echo.
echo %CYAN%  Removing... / Removendo...%RESET%
echo.
"%INST%" /uninstall
set "EC=%ERRORLEVEL%"
set "ACTION=uninstall"
goto RESULT

rem ---------------------------------------------------------------- result
:RESULT
echo.
echo %GRAY%  Driver.exe exit code / codigo de saida: %EC%%RESET%
if "%EC%"=="0" goto RESULT_OK
if "%EC%"=="3010" goto RESULT_OK
echo.
echo %RED%============================================================%RESET%
echo %RED%%BOLD%  Something went wrong (code %EC%).%RESET%
echo %RED%  Algo deu errado (codigo %EC%).%RESET%
echo %RED%============================================================%RESET%
if "%ACTION%"=="install" (
    echo.
    echo %BOLD%  Common causes / Causas comuns:%RESET%
    echo    - Core Isolation / Memory Integrity is ON  %GRAY%Windows Security, Device security%RESET%
    echo      %GRAY%Isolamento de nucleo / Integridade de memoria LIGADO%RESET%
    echo    - An older Interception is still installed  %GRAY%/ Um Interception antigo ainda instalado%RESET%
    echo    - Secure Boot blocks the driver  %GRAY%/ O Secure Boot bloqueia o driver%RESET%
    echo.
    echo %GRAY%  For a full check, run 4-PREFLIGHT.cmd after a build.%RESET%
    echo %GRAY%  Para uma verificacao completa, rode 4-PREFLIGHT.cmd depois de montar.%RESET%
)
call :WAIT
goto MENU

:RESULT_OK
echo.
echo %GREEN%============================================================%RESET%
if "%ACTION%"=="install" (
    echo %GREEN%%BOLD%  Interception installed.%RESET%
    echo %GREEN%  Interception instalado.%RESET%
) else (
    echo %GREEN%%BOLD%  Interception removed.%RESET%
    echo %GREEN%  Interception removido.%RESET%
)
echo %GREEN%============================================================%RESET%
echo.
echo %YELLOW%  Windows must restart before the change takes effect.%RESET%
echo %YELLOW%  O Windows precisa reiniciar para a mudanca valer.%RESET%
echo.
choice /C YN /N /M "  Restart now? Y/N / Reiniciar agora? Y/N: "
if errorlevel 2 goto MENU
shutdown /r /t 15 /c "P.E.M: restarting for the Interception driver."
if errorlevel 1 (
    echo %RED%  The restart could not be started. Restart Windows yourself.%RESET%
    echo %RED%  Nao foi possivel reiniciar. Reinicie o Windows voce mesmo.%RESET%
    call :WAIT
    goto MENU
)
echo.
echo %YELLOW%  Restarting in 15 seconds. To cancel, run: shutdown /a%RESET%
echo %YELLOW%  Reiniciando em 15 segundos. Para cancelar, rode: shutdown /a%RESET%
call :WAIT
goto END

rem ---------------------------------------------------------------- errors
:NO_INSTALLER
echo %RED%%BOLD%  Drivers\Driver.exe was not found.%RESET%
echo %RED%  Drivers\Driver.exe nao foi encontrado.%RESET%
echo.
echo   Download Interception from %CYAN%http://www.oblita.com/interception%RESET%
echo   and put %BOLD%command line installer\install-interception.exe%RESET% in the
echo   Drivers folder, renamed to %BOLD%Driver.exe%RESET%.
echo %GRAY%  Baixe o Interception e coloque o install-interception.exe na pasta%RESET%
echo %GRAY%  Drivers, com o nome Driver.exe.%RESET%
call :WAIT
goto MENU

:ELEVATE
call :HEADER
echo %YELLOW%  Administrator rights are needed. Windows will ask: click Yes.%RESET%
echo %YELLOW%  E preciso ser administrador. O Windows vai perguntar: clique em Sim.%RESET%
set "PEM_SELF=%~f0"
powershell -NoProfile -Command "Start-Process -FilePath $env:PEM_SELF -Verb RunAs"
if errorlevel 1 (
    echo.
    echo %RED%  Not started: administrator permission was not given.%RESET%
    echo %RED%  Nao iniciado: a permissao de administrador nao foi dada.%RESET%
    call :WAIT
    exit /b 1
)
exit /b 0

:END
endlocal
exit /b 0

rem ---------------------------------------------------------------- helpers
:HEADER
echo.
echo %CYAN%============================================================%RESET%
echo %CYAN%%BOLD%  STEP 0 - Interception driver: install or remove%RESET%
echo %CYAN%  Passo 0 - Driver Interception: instalar ou remover%RESET%
echo %CYAN%============================================================%RESET%
echo %GRAY%  Only for this project folder. PEMSetup.exe does this for users.%RESET%
echo %GRAY%  So para esta pasta do projeto. O PEMSetup.exe faz isso para os usuarios.%RESET%
echo.
exit /b 0

rem Same rule as P.E.M's requirements check: Interception registers its filter drivers as the
rem "keyboard" and "mouse" services; a running service means Windows has the driver loaded.
:STATUS
set "REGD=0"
reg query "%SVC%\keyboard" >nul 2>&1 && set "REGD=1"
reg query "%SVC%\mouse" >nul 2>&1 && set "REGD=1"
set "LOADED=0"
sc query keyboard 2>nul | findstr /C:"RUNNING" >nul && set "LOADED=1"
sc query mouse 2>nul | findstr /C:"RUNNING" >nul && set "LOADED=1"
echo %BOLD%  Driver status / Estado do driver:%RESET%
if "%REGD%%LOADED%"=="11" echo    %GREEN%Installed and working.%RESET%  %GRAY%/ Instalado e funcionando.%RESET%
if "%REGD%%LOADED%"=="10" echo    %YELLOW%Installed, not loaded yet: restart Windows.%RESET%  %GRAY%/ Instalado, ainda nao carregado: reinicie o Windows.%RESET%
if "%REGD%%LOADED%"=="01" echo    %YELLOW%Removed, still loaded until Windows restarts.%RESET%  %GRAY%/ Removido, ainda carregado ate reiniciar.%RESET%
if "%REGD%%LOADED%"=="00" echo    %RED%Not installed.%RESET%  %GRAY%/ Nao instalado.%RESET%
if exist "%INST%" (
    echo    %GRAY%Installer Drivers\Driver.exe: found / encontrado%RESET%
) else (
    echo    %RED%Installer Drivers\Driver.exe: missing / faltando%RESET%
)
exit /b 0

:WAIT
echo.
echo %GRAY%  Press any key to continue / Aperte uma tecla para continuar...%RESET%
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
