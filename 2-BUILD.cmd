@echo off
setlocal EnableExtensions
title P.E.M - 2. Build
call :COLORS

cd /d "%~dp0"
set "SRC=%~dp0Source"
set "DRV=%~dp0Drivers"
set "OUT=%~dp0Build"
set "REL=%~dp0Release"

where dotnet >nul 2>nul
if errorlevel 1 goto NO_DOTNET

rem The version is set once, in Source\Directory.Build.props (PemVersion / PemStage).
set "IV="
for /f "usebackq delims=" %%V in (`dotnet msbuild "%SRC%\PEM-App\PEM.csproj" -nologo -getProperty:InformationalVersion`) do set "IV=%%V"
if not defined IV goto NO_VERSION
for /f "delims=-" %%A in ("%IV%") do set "NUM=%%A"
set "VER=v%IV:-beta=-BETA%"

echo.
echo %CYAN%============================================================%RESET%
echo %CYAN%%BOLD%  STEP 2 - Building P.E.M %VER%%RESET%
echo %CYAN%  Passo 2 - Montando o P.E.M %VER%%RESET%
echo %CYAN%============================================================%RESET%
echo %GRAY%  Version from / Versao de: Source\Directory.Build.props%RESET%
echo.

call :DOC_CHECK

if exist "%OUT%" rmdir /s /q "%OUT%"
if exist "%OUT%" goto OUT_LOCKED
mkdir "%OUT%\PEM"
mkdir "%OUT%\PEMSetup\payload"
mkdir "%OUT%\PEMSetup\assets"
if not exist "%REL%" mkdir "%REL%"

echo %CYAN%%BOLD%[1/4] P.E.M app (PEM.exe)...%RESET%
dotnet publish "%SRC%\PEM-App\PEM.csproj" -c Release -r win-x64 --self-contained false -o "%OUT%\PEM" --nologo || goto FAIL

echo.
echo %CYAN%%BOLD%[2/4] Preflight diagnostic tool (Preflight.exe)...%RESET%
dotnet publish "%SRC%\Preflight\Preflight.csproj" -c Release -r win-x64 --self-contained false -o "%OUT%\PEM" --nologo || goto FAIL

echo.
echo %CYAN%%BOLD%[3/4] Installer (PEMSetup.exe, runs even without .NET installed)...%RESET%
dotnet publish "%SRC%\PEM-Setup\PEMSetup.csproj" -c Release -r win-x64 --self-contained true ^
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true ^
    -o "%OUT%\PEMSetup" --nologo || goto FAIL

echo.
echo %CYAN%  Copying drivers / Copiando drivers...%RESET%
if not exist "%DRV%\interception.dll" goto NO_DLL
copy /Y "%DRV%\interception.dll" "%OUT%\PEM\" >nul
copy /Y "%~dp0Docs\CREDITS.md" "%OUT%\PEM\" >nul
del /q "%OUT%\PEM\*.pdb" 2>nul
del /q "%OUT%\PEMSetup\*.pdb" 2>nul
xcopy /E /I /Y /Q "%OUT%\PEM\*" "%OUT%\PEMSetup\payload\" >nul
for %%F in (Driver.exe ViGEmBus_1.22.0_x64_x86_arm64.exe) do (
    if exist "%DRV%\%%F" (
        copy /Y "%DRV%\%%F" "%OUT%\PEMSetup\assets\" >nul
    ) else (
        echo %YELLOW%  WARNING: Drivers\%%F is missing - the installer cannot install it.%RESET%
        echo %YELLOW%  AVISO: Drivers\%%F esta faltando - o instalador nao vai conseguir instalar.%RESET%
    )
)

echo.
echo %CYAN%%BOLD%[4/4] Release zips...%RESET%
copy /Y "%~dp0Docs\README-USER.txt" "%OUT%\PEMSetup\README.txt" >nul || goto FAIL
del /q "%REL%\PEM-*-win-x64.zip" "%REL%\PEMSetup-*-win-x64.zip" 2>nul
call :ZIP "%OUT%\PEM" "%REL%\PEM-%VER%-win-x64.zip" || goto FAIL
call :ZIP "%OUT%\PEMSetup" "%REL%\PEMSetup-%VER%-win-x64.zip" || goto FAIL

echo.
echo %GREEN%============================================================%RESET%
echo %GREEN%%BOLD%  BUILD DONE - P.E.M %VER%%RESET%
echo %GREEN%  MONTAGEM PRONTA - P.E.M %VER%%RESET%
echo %GREEN%============================================================%RESET%
echo.
echo   Installer to share / Instalador para compartilhar:
echo     %BOLD%Release\PEMSetup-%VER%-win-x64.zip%RESET%
echo.
echo   Run without installing / Rodar sem instalar:
echo     %BOLD%3-RUN.cmd%RESET%
if "%DOCS_OK%"=="0" (
    echo.
    echo %YELLOW%  Reminder: some documents still name another version - see the warnings above.%RESET%
    echo %YELLOW%  Lembrete: alguns documentos ainda citam outra versao - veja os avisos acima.%RESET%
)
call :WAIT
exit /b 0

rem Warns (does not stop the build) when a document does not mention this version.
:DOC_CHECK
set DOCS_OK=1
for %%D in ("Source\PEM-App\Guide\PEM-Guide.en.html" "Source\PEM-App\Guide\PEM-Guide.pt-BR.html" "README.md" "START-HERE.txt" "Docs\CHANGELOG.md") do (
    findstr /L /C:"%NUM%" "%%~D" >nul 2>nul || (
        echo %YELLOW%  WARNING: %%~D does not mention version %NUM%.%RESET%
        echo %YELLOW%  AVISO: %%~D nao cita a versao %NUM%.%RESET%
        set DOCS_OK=0
    )
)
if "%DOCS_OK%"=="1" echo %GREEN%  Guides, README, START-HERE and CHANGELOG mention %NUM%.%RESET%
echo.
exit /b 0

:ZIP
rem Compress-Archive in Windows PowerShell 5.1 writes "\" inside zip paths, which other
rem unzip tools reject or turn into odd file names. Zip entries must use "/".
powershell -NoProfile -ExecutionPolicy Bypass -Command "$ErrorActionPreference='Stop'; Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem; $src=(Resolve-Path -LiteralPath '%~1').Path.TrimEnd('\'); $zip=[IO.Compression.ZipFile]::Open('%~2','Create'); try { Get-ChildItem -LiteralPath $src -Recurse -File | ForEach-Object { $name=$_.FullName.Substring($src.Length+1).Replace('\','/'); [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$_.FullName,$name,'Optimal') } } finally { $zip.Dispose() }"
exit /b %errorlevel%

:NO_DOTNET
echo.
echo %RED%%BOLD%  .NET is not installed. Run 1-CHECK.cmd first.%RESET%
echo %RED%  .NET nao esta instalado. Rode 1-CHECK.cmd primeiro.%RESET%
call :WAIT
exit /b 1

:NO_VERSION
echo.
echo %RED%%BOLD%  Could not read the version from Source\Directory.Build.props.%RESET%
echo %RED%  Nao foi possivel ler a versao em Source\Directory.Build.props.%RESET%
call :WAIT
exit /b 1

:OUT_LOCKED
echo.
echo %RED%%BOLD%  The Build folder could not be deleted: close P.E.M and Preflight, then try again.%RESET%
echo %RED%  A pasta Build nao foi apagada: feche o P.E.M e o Preflight e tente de novo.%RESET%
call :WAIT
exit /b 2

:NO_DLL
echo.
echo %RED%%BOLD%  Drivers\interception.dll is missing. Run 1-CHECK.cmd.%RESET%
echo %RED%  Drivers\interception.dll esta faltando. Rode 1-CHECK.cmd.%RESET%
call :WAIT
exit /b 3

:FAIL
echo.
echo %RED%============================================================%RESET%
echo %RED%%BOLD%  BUILD FAILED. Scroll up for the red error text.%RESET%
echo %RED%  A MONTAGEM FALHOU. Role para cima e veja o texto de erro.%RESET%
echo %RED%============================================================%RESET%
call :WAIT
exit /b 2

:WAIT
rem Set PEM_NO_PAUSE=1 to build without the final key press (automation).
if defined PEM_NO_PAUSE exit /b 0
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
