<p align="center"><img src="Brand/social/readme-banner.png" alt="P.E.M: mouse and keyboard as a virtual Xbox controller" width="100%"></p>

# P.E.M

P.E.M turns your mouse and keyboard into a virtual Xbox controller. The game sees a
controller, while you play with mouse and keyboard.

> Português logo abaixo.

## For players

1. Get `PEMSetup-v0.1.7-BETA-win-x64.zip`, unzip it and run `PEMSetup.exe`.
2. Pick your language and install folder, then click **Install**. The installer adds
   the .NET 8 runtime, the ViGEmBus driver (virtual controller) and the Interception
   driver (mouse and keyboard reader) when they are missing.
3. Restart the PC if the installer asks (needed after the first Interception install).
4. Open P.E.M from the Start menu. It runs as administrator and lives in the system tray.
5. Press **Home** to turn it on or off (you can change the key in Settings).
6. In the game, open the **Recommended game settings** window in P.E.M and copy those
   controller settings.

Run the new `PEMSetup.exe` to update or repair P.E.M.

**"Windows protected your PC" / "Unknown publisher":** P.E.M is not code-signed yet, so
Windows warns about it on every new version. This is expected.

- SmartScreen's blue "Windows protected your PC" window: click **More info**, then **Run anyway**.
- The administrator prompt shows "Verified publisher: Unknown": click **Yes**. The installer and
  P.E.M need administrator rights to install the drivers and read the mouse and keyboard.
- Smart App Control (Windows 11) may block it with no "Run anyway" button. The only way through is
  turning Smart App Control off in Windows Security > App & browser control; read Windows' warning
  there before deciding.
- Some antivirus programs flag tools that install input drivers or remap the mouse and keyboard.
  Only use files from the page where you got P.E.M.

The same notes are in the `README.txt` inside the installer zip.

**To uninstall:** Windows Settings > Apps > Installed apps (or Control Panel > Programs and
Features) > **P.E.M** > Uninstall. The P.E.M installer window opens and asks to confirm.
Running the downloaded `PEMSetup.exe` and clicking **Uninstall everything** does the same.

Installer options for scripted installs (run as administrator):

| Option | What it does |
|---|---|
| `/quiet` | No window and no questions. Exit code 0 = done, 3010 = done, restart Windows, 1 = error, 2 = nothing done. |
| `/uninstall` | Uninstall instead of install. |
| `/keepdrivers` | With `/uninstall`: keep ViGEmBus and Interception. |
| `/dir="C:\Games\PEM"` | Install folder. |
| `/lang=en` or `/lang=pt-BR` | Installer language, also P.E.M's first language. |

## Folder map (for whoever builds it)

| Folder or file | What it is |
|---|---|
| `0-INSTALL-INTERCEPTION.cmd` | Installs only the Interception driver (run as administrator). Not needed if you use the installer. |
| `1-CHECK.cmd` | Checks that this PC can build P.E.M and that the files in `Drivers` are present. |
| `2-BUILD.cmd` | Builds everything into `Build` and makes the zips in `Release`. |
| `3-RUN.cmd` | Starts the built P.E.M without installing it. |
| `4-PREFLIGHT.cmd` | Runs the diagnostic tool (Secure Boot, Core Isolation, drivers, DS4Windows, pending restarts). |
| `5-CLEAN.cmd` | Deletes `Build` and the temporary build folders. |
| `Source/PEM-App` | The P.E.M program itself (`PEM.exe`). |
| `Source/PEM-Setup` | The installer (`PEMSetup.exe`). |
| `Source/Preflight` | The diagnostic tool (`Preflight.exe`). |
| `Drivers` | Files from other projects that get bundled. See `Drivers/README.txt`. |
| `Docs` | Change history (`CHANGELOG.md`), picture/software credits (`CREDITS.md`) and the player readme that goes into the installer zip (`README-USER.txt`). |
| `Build` | Created by `2-BUILD.cmd`. Safe to delete. |
| `Release` | The zips to share. Created by `2-BUILD.cmd`, which deletes the older zips first. |

To build: install the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0),
put the driver files in `Drivers`, then double-click `1-CHECK.cmd` and `2-BUILD.cmd`.

## Where P.E.M keeps things

| What | Where |
|---|---|
| Program | The folder chosen in the installer (default `C:\Program Files\PEM`); a copy of the installer for uninstalling is in its `Uninstall` folder |
| Your settings | `%LOCALAPPDATA%\PEM\config.json` |
| Your profiles (one file each) | `%LOCALAPPDATA%\PEM\Profiles` |
| Installer and diagnostic logs | `C:\ProgramData\PEM\Logs` |

Uninstalling keeps your profiles and settings.

## License

P.E.M's source code is under the [MIT License](LICENSE). The bundled drivers, libraries and
the controller pictures keep their own authors and licenses; see
[Docs/CREDITS.md](Docs/CREDITS.md) and `Drivers/README.txt`.

---

# P.E.M (Português)

O P.E.M transforma seu mouse e teclado em um controle de Xbox virtual. O jogo enxerga
um controle, enquanto você joga com mouse e teclado.

## Para quem vai jogar

1. Pegue o `PEMSetup-v0.1.7-BETA-win-x64.zip`, descompacte e rode o `PEMSetup.exe`.
2. Escolha o idioma e a pasta de instalação e clique em **Instalar**. O instalador
   coloca o runtime do .NET 8, o driver ViGEmBus (controle virtual) e o driver
   Interception (leitor de mouse e teclado) quando estiverem faltando.
3. Reinicie o PC se o instalador pedir (necessário depois da primeira instalação do Interception).
4. Abra o P.E.M pelo menu Iniciar. Ele roda como administrador e fica na bandeja do sistema.
5. Aperte **Home** para ligar ou desligar (dá para trocar a tecla em Configurações).
6. No jogo, abra a janela **Ajustes recomendados do jogo** no P.E.M e copie esses
   ajustes de controle.

Rode o `PEMSetup.exe` novo para atualizar ou reparar o P.E.M.

**"O Windows protegeu o computador" / "Fornecedor desconhecido":** o P.E.M ainda não tem
assinatura digital, então o Windows avisa a cada versão nova. Isso é esperado.

- Janela azul do SmartScreen "O Windows protegeu o computador": clique em **Mais informações** e
  depois em **Executar assim mesmo**.
- O pedido de administrador mostra "Fornecedor verificado: Desconhecido": clique em **Sim**. O
  instalador e o P.E.M precisam de administrador para instalar os drivers e ler o mouse e o teclado.
- O Controle Inteligente de Aplicativos (Windows 11) pode bloquear sem o botão "Executar assim
  mesmo". Só dá para liberar desligando-o em Segurança do Windows > Controle de aplicativos e do
  navegador; leia o aviso do Windows ali antes de decidir.
- Alguns antivírus marcam programas que instalam drivers de entrada ou remapeiam mouse e teclado.
  Use só arquivos da página onde você pegou o P.E.M.

As mesmas instruções estão no `README.txt` dentro do zip do instalador.

**Para desinstalar:** Configurações do Windows > Aplicativos > Aplicativos instalados (ou Painel
de Controle > Programas e Recursos) > **P.E.M** > Desinstalar. A janela do instalador do P.E.M
abre e pede confirmação. Rodar o `PEMSetup.exe` baixado e clicar em **Desinstalar tudo** faz o mesmo.

Opções do instalador para instalação por script (rodar como administrador):

| Opção | O que faz |
|---|---|
| `/quiet` | Sem janela e sem perguntas. Código de saída 0 = pronto, 3010 = pronto, reinicie o Windows, 1 = erro, 2 = nada feito. |
| `/uninstall` | Desinstala em vez de instalar. |
| `/keepdrivers` | Com `/uninstall`: mantém o ViGEmBus e o Interception. |
| `/dir="C:\Games\PEM"` | Pasta de instalação. |
| `/lang=en` ou `/lang=pt-BR` | Idioma do instalador, também o primeiro idioma do P.E.M. |

## Mapa das pastas (para quem for montar)

| Pasta ou arquivo | O que é |
|---|---|
| `0-INSTALL-INTERCEPTION.cmd` | Instala só o driver Interception (rodar como administrador). Não precisa se usar o instalador. |
| `1-CHECK.cmd` | Confere se este PC consegue montar o P.E.M e se os arquivos da pasta `Drivers` estão lá. |
| `2-BUILD.cmd` | Monta tudo em `Build` e cria os zips em `Release`. |
| `3-RUN.cmd` | Abre o P.E.M montado sem instalar. |
| `4-PREFLIGHT.cmd` | Roda a ferramenta de diagnóstico (Secure Boot, Isolamento de núcleo, drivers, DS4Windows, reinícios pendentes). |
| `5-CLEAN.cmd` | Apaga a pasta `Build` e as pastas temporárias de montagem. |
| `Source/PEM-App` | O programa P.E.M (`PEM.exe`). |
| `Source/PEM-Setup` | O instalador (`PEMSetup.exe`). |
| `Source/Preflight` | A ferramenta de diagnóstico (`Preflight.exe`). |
| `Drivers` | Arquivos de outros projetos que vão junto. Veja `Drivers/README.txt`. |
| `Docs` | Histórico de mudanças (`CHANGELOG.md`), créditos de imagens e programas (`CREDITS.md`) e o leia-me do jogador que vai no zip do instalador (`README-USER.txt`). |
| `Build` | Criada pelo `2-BUILD.cmd`. Pode apagar. |
| `Release` | Os zips para compartilhar. Criada pelo `2-BUILD.cmd`, que apaga os zips antigos antes. |

Para montar: instale o [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0),
coloque os arquivos dos drivers em `Drivers` e dê dois cliques em `1-CHECK.cmd` e `2-BUILD.cmd`.

## Onde o P.E.M guarda as coisas

| O quê | Onde |
|---|---|
| Programa | A pasta escolhida no instalador (padrão `C:\Program Files\PEM`); uma cópia do instalador para desinstalar fica na pasta `Uninstall` dela |
| Seus ajustes | `%LOCALAPPDATA%\PEM\config.json` |
| Seus perfis (um arquivo cada) | `%LOCALAPPDATA%\PEM\Profiles` |
| Registros do instalador e do diagnóstico | `C:\ProgramData\PEM\Logs` |

Desinstalar mantém seus perfis e ajustes.

## Licença

O código do P.E.M está sob a [Licença MIT](LICENSE). Os drivers, bibliotecas e as imagens de
controle incluídos mantêm seus próprios autores e licenças; veja
[Docs/CREDITS.md](Docs/CREDITS.md) e `Drivers/README.txt`.
