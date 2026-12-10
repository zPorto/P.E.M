===========================================================
  Drivers folder / Pasta Drivers
===========================================================

These files are NOT written by this project. They come from other
people and are copied into the build by 2-BUILD.cmd.
Estes arquivos NAO sao feitos por este projeto. Eles vem de outros
autores e sao copiados para a montagem pelo 2-BUILD.cmd.

File / Arquivo                          Used by / Usado por
-----------------------------------------------------------
interception.dll                        PEM.exe (reads mouse + keyboard)
Driver.exe                              PEMSetup.exe and 0-INSTALL-INTERCEPTION.cmd
                                        (the Interception installer, renamed)
ViGEmBus_1.22.0_x64_x86_arm64.exe       PEMSetup.exe (virtual controller driver)

Where to get them / Onde baixar
-----------------------------------------------------------
Interception (interception.dll + Driver.exe)
  https://github.com/oblitum/Interception/releases   (Interception.zip)
  Inside the zip / Dentro do zip:
    library\x64\interception.dll
    command line installer\install-interception.exe  -> rename to Driver.exe
                                                        -> renomeie para Driver.exe

ViGEmBus 1.22.0 (the last release; the project is retired)
  https://github.com/nefarius/ViGEmBus/releases/tag/setup-v1.22.0
  File / Arquivo: ViGEmBus_1.22.0_x64_x86_arm64.exe
  DS4Windows uses the same driver. If DS4Windows is installed,
  "Uninstall everything" in the installer keeps ViGEmBus.
  O DS4Windows usa o mesmo driver. Se o DS4Windows estiver instalado,
  o "Desinstalar tudo" do instalador mantem o ViGEmBus.

.NET 8 Desktop Runtime
  Not stored here. The installer downloads it with winget:
  Nao fica aqui. O instalador baixa pelo winget:
    winget install -e --id Microsoft.DotNet.DesktopRuntime.8

The two .exe files are kept out of git (see .gitignore).
Run 1-CHECK.cmd to see which files are missing.
Os dois .exe ficam fora do git (veja o .gitignore).
Rode o 1-CHECK.cmd para ver quais arquivos estao faltando.
