# P.E.M — Changelog

All notable changes to this project are kept in this file. The format is based on
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and this project follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

**Version numbers.** From 0.1.4 to 0.1.7 every build was a test build numbered 0.1.N BETA,
where N counts the builds released so far. 0.2.0 is the first stable version. The three
earliest builds were first published as 0.1.0, 0.2.0 and 0.2.1; they are listed below under
their new numbers 0.1.1, 0.1.2 and 0.1.3, and have nothing to do with today's 0.2.0.
Settings files from any of them load unchanged.

## [0.2.0] — 2026-12-16

First stable version. Apart from the changes below, the app is the same as 0.1.7 BETA,
which has now been played in Call of Duty MW4 for several days and matches with no
problems found.

### Added
- **A+D Rotational Aim Assist macro**, one more built-in macro: while the right mouse button
  is held (aiming), the left stick moves 30% left and right in turn (40 ms each, 20 ms apart),
  a small strafe that keeps the game's rotational aim assist active. Updating from an earlier
  version adds it once to the macro folder (`DefaultMacrosVersion` in `config.json`); a
  deleted or renamed copy is not added again.

### Changed
- **Version 0.2.0**, the first stable number. Shown without BETA in the app, the installer
  and the zip names (`PEMSetup-v0.2.0-win-x64.zip`).

### Fixed
- **Macro inputs went blank after changing the language.** Switching the app's language (or
  the active profile's controller brand) emptied the macro editor's drop-downs: each step's
  controller input, the controller trigger and the condition showed nothing, so the macro on
  screen looked like it had lost its commands. The lists are now renamed in the new language
  instead of being rebuilt, so every macro, built-in, created or imported, keeps its steps,
  inputs and condition and shows them translated.

## [0.1.7-beta] — 2026-12-10

Builds with no errors or warnings. Nothing in this version has been tested in a game yet;
the new key logic, profile files and profile switching were checked outside the game.

### Added
- **Key combinations of any keys.** When choosing a key, hold one or two keys and press the
  last one: *Q + E*, *Q + E + R*, besides *Shift + F*. A combination of ordinary keys fires
  in whichever order its keys go down and ends as soon as any of them is released. The first
  key's own bind keeps working while it is held. Macros can be started by these combinations
  too.
- **One key, two controller inputs.** Each row of a key list has a second-input column: for
  example key X in LB's list with *+ RB* holds LB + RB together, in the row's mode (hold,
  long press, toggle, tap or rapid fire). The key is shown in both inputs' lists.
- **Profile folder.** Every profile is saved as its own `.json` file in
  `%LOCALAPPDATA%\PEM\Profiles` (next to `config.json`), so profiles can be backed up, shared
  and added by copying files. The Profiles page shows the folder and has *Open profile
  folder*; *Settings › Reload settings, profiles and macros* reads files added there.
  Renaming or deleting a profile renames or deletes its file; files P.E.M cannot read are
  listed in a warning and never changed. The profiles in `config.json` move to the folder on
  the first start; if the folder cannot be written they stay in `config.json`.

- **Sensitivity for every DPI.** Sensitivity now goes from 0.01 to 80 (was 0.5 to 80) with
  3 significant digits (was one decimal), so each step is at most 1% and any mouse DPI from
  100 to 32000 can reach the same aim speed (for example 800 DPI × 12 is 32000 DPI × 0.300).
  The sliders are logarithmic: equal slider distance is an equal percentage change; arrow
  keys change 1%, Page Up / Page Down 10%. Saved sensitivities load unchanged.
- **Mouse DPI in the profile.** The Aim page has a *Mouse DPI* field (as set in the mouse's
  software) and a line with DPI × sensitivity and the hand speed at which the stick is fully
  pushed.

### Fixed
- **Esc could not be bound**: pressing it in the key window closed the window. Esc is now
  captured like any other key; *Cancel* or the close button keeps the old key.
- **Profile switched back after Alt+Tab.** A profile picked by hand was replaced by the
  game's automatic profile (*Switch automatically for this program*, `cod.exe` in the
  built-in profile) as soon as the game came back to the front. A profile picked by hand now
  stays active when going back to the same game; another game with its own profile still
  switches automatically.

### Changed
- **DPI calculator** (Recommended game settings): starts from the active profile's
  sensitivity and mouse DPI, has one-click common DPIs (400 to 25600), keeps 3 significant
  digits, and *Use this sensitivity* now changes Sensitivity X and Y by the same factor (a
  different vertical speed keeps its proportion) and saves the new DPI in the profile.
- README banner is taller, so the Portuguese line no longer sits on the color bar.

## [0.1.6-beta] — 2026-12-10

Builds with no errors or warnings. Nothing in this version has been tested in a game yet.

### Added
- **Brand identity.** New `Brand/` folder with the P.E.M logo as exact vectors (SVG) and
  images (PNG) in every variant (dark and light backgrounds, one-color), app and installer
  icons, the GitHub social preview, a README banner and a brand guide (`Brand/README.md`:
  construction, clear space, colors, contrast, type, usage). `Brand/tools/BrandKit`
  regenerates every file from one vector.

### Changed
- **New logo** in the main window and the installer header, drawn from the same vector as
  the brand files.
- **New icons** for P.E.M (program, windows, tray) and the installer (with a download badge).
- **Brand colors** across the app and the installer: Drive Blue `#0062FD` replaces `#1E6BFF`,
  Signal Cyan `#00E3FD` replaces `#00D1FF`, including their lighter, darker and translucent
  versions.
- **User guide** shows the logo, a page icon and the brand colors.
- **README** starts with the P.E.M banner.

## [0.1.5-beta] — 2026-12-09

Builds with no errors or warnings. Nothing in this version has been tested in a game yet;
the MW4 numbers quoted in the guides were measured before this version, with 0.1.4.

### Added
- **Saved curves.** The Aim page's curve card has a *Saved curves* list: type a name and
  *Save current* to keep the active profile's curve, pick one and *Load* to copy it into
  the active profile. Saved curves are stored in `config.json` (`SavedCurves`, up to 100
  curves of up to 200 points), shared by every profile, and checked and repaired when the
  file loads. A built-in *Square root* curve is always listed and cannot be deleted.
- **Curve guide.** *How to choose a curve* (Aim page) explains how P.E.M's curve and the
  game's curve combine, a distance test that measures any game's curve exponent
  (e = 1 + log₂ of the fast-to-slow turn ratio), how to set P.E.M's curve from it, the
  values measured in Call of Duty MW4, and a checklist for the most responsive aim.
- **Arm / disarm sound.** A short rising beep when armed and a falling beep when disarmed,
  played on the toggle key so the state is known with the window hidden. On by default;
  *Settings › Toggle key › Sound when arming and disarming* switches it off.
- **Reload settings and macros.** *Settings › Your files* has a button that reads
  `config.json` and the macro folder again after they were edited outside P.E.M.
- **Change notices.** After a change is saved, a message at the bottom of the window says
  whether it already works (green) or what else is needed (amber): for example matching
  the game's deadzone, changing the mouse's DPI, or that a setting takes effect at the next
  start.
- **DPI guide.** *Recommended game settings* has a mouse DPI card, an explanation of how
  DPI, P.E.M's sensitivity and the in-game sensitivity combine, and a calculator that keeps
  DPI × sensitivity the same for a new DPI, shows the hand speed at which the stick is fully
  pushed, and can set the result in the active profile.

### Changed
- **Exponential curve points.** The Exponential preset now has extra points near zero
  (spaced by √2 from 0.0015 up to 1/16, then every 1/16), so exponents below 1 follow the
  curve closely for slow aim instead of a straight first segment.
- **Recommended aim response curve.** Now "the most linear one", with the note that some
  games' *Linear* is not linear (MW4's turns at the square of the stick push) and that
  P.E.M's curve can cancel it.

### Fixed
- **Curve editor crash** when dragging a point whose neighbours were closer together than
  the editor's minimum gap (possible with dense curves such as the new Exponential points).

## [0.1.4-beta] — 2026-12-09

Builds with no errors or warnings. Nothing in this version has been tested in a game yet.

### Fixed
- **Mouse list showed the wrong names.** Two USB receivers of the same model (for example
  a Logitech LIGHTSPEED mouse receiver and a G915 X LIGHTSPEED keyboard receiver) report
  the same hardware ID, so both were listed with both names joined together and could not
  be told apart. P.E.M now asks each input device to report itself once (an empty mouse
  packet that moves nothing) and reads which Windows device answered, so every entry
  carries its own name, for example "Logitech LIGHTSPEED Receiver" and "Logitech G915 X
  LIGHTSPEED". Two answers must agree before a name is trusted; the check takes about
  0.2 s and runs when the list is loaded and when P.E.M turns on.
- **Wrong mouse captured after a restart.** The saved mouse was matched by Interception's
  device number, which can change after a reboot or when devices are replugged. The
  saved mouse is now matched by its exact Windows device; if the receiver moved to another
  USB port and it is the only one of its kind, P.E.M follows it and saves the new device.
- **A missing saved mouse showed "All mice"** while nothing was actually captured. The
  list now shows "(not connected)" or "(cannot tell which one)" for the saved mouse and an
  orange note under it explains what to do (plug it in, or use Find my mouse).
- **Installer header showed "v0.2 BETA"** instead of the full version; it now shows
  major.minor.patch ("v0.1.4 BETA"), and so does the P.E.M window title.

### Changed
- Identical device names in the mouse list get the USB port they are plugged into
  (" · USB port 3"), or " · receiver 1/2" when Windows does not report a port.
- Version numbering (see the note at the top). The version is set in one place,
  `Source/Directory.Build.props`, for P.E.M, the installer and Preflight;
  `2-BUILD.cmd` reads it from there for the zip names and warns when the guides,
  README or START-HERE still name a different version.
- Developer scripts `0`–`5` use colors (titles cyan, OK green, warnings yellow, errors
  red) and clearer prompts. `0-INSTALL-INTERCEPTION.cmd` asks for administrator rights by
  itself and has a menu: install, uninstall (with a confirmation), show status, quit;
  it shows the driver installer's result and offers a restart.

## [0.1.3-beta] — 2026-12-09

Builds with no errors or warnings. Nothing in this version has been tested in a game yet.

### Added
- **User guide** in English and Portuguese (`Guide\PEM-Guide.*.html`), opened from
  Settings › Guides and from a Start menu shortcut in the language chosen in setup.
- **Turn on / Turn off.** P.E.M can stay open with no virtual controller and no input
  filtering (state OFF). Button at the top left, in Settings and in the tray menu;
  "Turn on when P.E.M opens" option. A failed start shows the reason and keeps the app open.
- **Unbound keys option.** While armed, keys and mouse buttons with no bind and no macro
  are either ignored (default) or sent to Windows as normal keys.
- **Custom movement angles** (replaces "double movement"): forward diagonal, strafe and
  back diagonal angles plus how far the stick is pushed, quick presets 45/90/135,
  65/90/135, 75/90/135, and a diagram of where the stick points for every key combination.
- **Curve presets.** Linear, Exponential (exponent 0.20–5.00 with slider and box) and
  Custom, with plain explanations.
- **Smoothing on/off.** With smoothing off the right stick follows only the last 8–32 ms
  of mouse movement, scaled so sensitivity matches the default return speed.
- **Mouse polling and controller update rate.** Polling rate choice (Auto measures it,
  or 125–8000 Hz) and controller update rate (Auto follows the mouse between 250 and
  1000, or 125/250/500/1000). P.E.M cannot change the mouse's own polling rate; the UI
  says so.
- **Find my mouse.** Lists every mouse and picks the one you move. Identical names get
  "receiver 1", "receiver 2"; the saved mouse is matched by device and hardware ID.
- **Macro module.** One JSON file per macro in `C:\ProgramData\PEM\Macros` (folder can be
  opened, changed, reset, reloaded); new, duplicate, import, export, delete; started by a
  key or key combination, or by a controller input; while held / press to start and stop /
  once per press; repeat count; conditions; steps with wait, hold, %, "same time as the
  step above" and "hold until the macro stops"; plain-words summary and timeline;
  edit as JSON; copy an AI prompt. Macros work with every profile.
- **Parachute look macros** on the arrow keys (full right-stick push while held).
- **Default profile** (★), always loaded at start.
- **Settings file editor** (Advanced › Edit the settings file) with format and check
  before applying.
- **Debug mode** with a live log page (input, mouse reports per second and measured
  polling, controller updates and worst delay, binds, macros); pause, copy, save.
- **Close behavior.** Keep running in the tray (with a notice that can be turned off) or
  exit after a confirmation.
- **Tooltips** on every control.
- **Setup:** language is the first step; uninstall has "Also delete my settings, profiles
  and macros"; Start menu shortcut to the user guide.
- **One part at a time.** Every installer card (.NET 8, ViGEmBus, Interception, P.E.M) has
  "Install only this" / "Remove only this" (and "Repair / update" for P.E.M), each removal
  with a warning about what stops working. The installer kept with P.E.M now carries both
  driver installers, so it can install them too. Command line: `/only=dotnet,vigem,
  interception,app` with `/install` or `/uninstall`.
- **Requirements check in P.E.M.** Checked at start, when the window comes back to the
  front and after every change: ViGEmBus, Interception (installed / restart needed /
  removed but still loaded) and interception.dll. An orange "not ready" bar names what is
  missing and P.E.M stays off instead of failing to turn on. Settings › Requirements
  installs or removes each driver through the kept installer, and opens it.
- **Recommended game settings:** Steam Input, V-Sync and frame cap, mouse polling,
  special sensitivities, input switching.

### Changed
- Macros moved out of profiles into the macro folder; old profile macros and macro keys
  are migrated on first start.
- "Once per press" macros release "hold until stopped" inputs at the end of the steps;
  with repeat 0 they stop on the next press.

### Fixed
- The curve table could be read half-updated while it was being edited.

## [0.1.2-beta] — 2026-12-09

Tested on Windows 11 with a game that reads XInput directly: aim, movement and fire
work, and the right stick returns to center when the mouse stops. Installing and
removing the drivers on a PC that never had them has not been tested yet.

### Added
- **Controller page.** Real Xbox and PlayStation (DualSense) pictures in the middle of
  the window; every button, trigger and stick lights up on hover and opens its bind list
  on click. Button names follow the chosen brand (A/B/X/Y or Cross/Circle/Square/Triangle).
- **Bind priority lists.** Each controller input holds a list of keys. The top row wins
  when the same key is used in more than one place; rows move up and down.
- **Hold or long press per key.** Long press holds the input only after the key has been
  down for a set time (default 300 ms, 100–3000 ms). A quick tap still fires the normal
  bind on the same key.
- **Double movement.** Movement keys move the left stick and are also passed to the game
  as normal keyboard keys.
- **Separate X and Y sensitivity**, with an optional link that keeps them equal.
- **Deadzone page.** Minimum and maximum deadzone, circular or square shape, and a live
  diagram of the result.
- **Custom curve switch.** The response curve can be turned off (straight line) without
  losing the drawn points.
- **Mouse list with hardware names** instead of device IDs.
- **Recommended game settings window** with the core in-game controller settings, showing
  the deadzone of the active profile.
- **Profiles page**: new, duplicate, rename, import, export and delete; optional automatic
  switching by game window.
- **Tooltips on every setting.**
- **Single instance.** A second P.E.M or installer shows a warning; the P.E.M warning
  points to the system tray. Closing the window keeps P.E.M in the tray (a one-time hint
  says so).
- **Tray menu**: open, arm / disarm, recommended settings, exit.
- **Installer**: English / Português switch, install folder choice, its own logo,
  Start menu and desktop shortcuts, and a clean uninstall that removes only the files it
  copied. Starts without .NET installed. The installer language becomes the default
  language of P.E.M; both languages are always installed.
- `Docs/CREDITS.md` and `Drivers/README.txt`.
- `README.txt` in the installer zip: install steps, the Windows warnings for an unsigned
  program (SmartScreen, unknown publisher, Smart App Control, antivirus) and how to
  uninstall, in English and Portuguese.
- **Installed apps entry.** P.E.M is listed in Windows Settings > Installed apps and in
  Control Panel > Programs and Features. Uninstall there opens the installer window
  (a copy kept in `<install folder>\Uninstall`), which runs from a temporary copy so it
  can remove itself.
- **Installer command line**: `/quiet`, `/uninstall`, `/keepdrivers`, `/dir=`, `/lang=`.

### Changed
- The window title and the installer show only "P.E.M" and the version (no subtitle).
- Pages are now Controller, Aim, Binds, Macros, Profiles, Monitor and Settings. The old
  Home, Curve and Advanced tabs are gone; their settings moved to Controller and Aim.
- Macros are numbered by position (Macro 1–4) and can be moved up and down; imported
  macro files are size- and value-checked.
- Settings from v0.1.1 (`%LOCALAPPDATA%\PEM\config.json`) are converted automatically.
- Logs moved to `C:\ProgramData\PEM\Logs`.
- The Interception installer is bundled as `Driver.exe`.
- `2-BUILD.cmd` deletes older zips in `Release` before making the new ones.
- Project folder reorganized: `Source` (app, installer, diagnostic tool), `Drivers`,
  `Docs`. The unused Inno Setup script, the x86 `interception_x86.dll` and the unused
  dependency manifest were removed.

### Fixed
- **Aim drift after the mouse stops.** The leftover mouse movement decayed but never
  reached zero, so the deadzone remap held the right stick at the deadzone minimum
  for about half a second after every movement. It now returns exactly to center.
- **Stick drift when P.E.M starts.** A new virtual pad reported random stick values
  (measured about 10 % on both sticks) until the first real movement; it is now
  zeroed on connect.
- **ViGEmBus was never uninstalled.** Its Windows entry is named "ViGEm Bus Driver";
  the installer looked for "ViGEmBus". It now finds it and runs the MSI uninstall
  with a progress bar only.
- **Release zips used `\` inside the archive paths** (a Windows PowerShell 5.1
  `Compress-Archive` issue), which other unzip tools reject or extract as odd file
  names. Paths now use `/` and the zips open with any unzip tool.
- Startup crash caused by a XAML resource error.
- All tabs were drawn on top of each other.
- Dialogs and the installer body rendered white.
- The curve editor had a fixed size; it now fills its panel.

### Known limitations
- The ViGEmBus installer opens its own window; it is not run silently.
- The installer and P.E.M are not code-signed, so SmartScreen and the administrator
  prompt warn about an unknown publisher (see `README.txt` in the zip).
- The diagnostic tool (`Preflight.exe`) prints English only.

## [0.1.1-beta] — 2026-12-08

First public beta. Everything in this release should be considered experimental;
nothing here has been field-validated inside Call of Duty yet.

### Added
- **Virtual controller bridge.** Captures keyboard and mouse through the
  Interception driver and routes the input to a virtual Xbox 360 pad through
  ViGEmBus. Arm / disarm with the HOME key by default.
- **P.E.M branded WPF front end.** New side-nav (Home, Binds, Macros, Curve,
  Profiles, Advanced, Monitor) and a vector Xbox/PS controller on the Home tab
  with clickable hot-zones that open the bind-capture dialog.
- **Sectorized Binds tab.** Movement, Combat / Aim, Weapon, Equipment, Menus
  and Macros are rendered as separate cards instead of one flat list.
- **Simple macro system.** The user writes a natural-language description, the
  app generates an AI prompt containing the JSON schema, the user feeds it to
  any LLM and imports the returned JSON file.
- **Optimal-settings helper.** A separate modal with the recommended in-game
  (CoD), controller, Windows and P.E.M settings to minimise input delay.
- **Bilingual UI.** English and Portuguese-BR, switched at runtime from the
  side-nav dropdown. The language choice is persisted.
- **PEMSetup.exe installer.** A standalone WPF installer that explains every
  dependency in plain language and can both install and uninstall P.E.M, the
  Interception driver and ViGEmBus. Refuses to uninstall ViGEmBus if
  DS4Windows is detected on the machine.
- **Build scripts.** `0-INSTALL-INTERCEPTION.cmd`, `1-CHECK.cmd`,
  `2-BUILD.cmd`, `3-RUN.cmd`, `4-PREFLIGHT.cmd`, `5-CLEAN.cmd`.
- **Config path** moved to `%LOCALAPPDATA%\PEM\config.json`.

### Known limitations
- Nothing in here has been validated against a running Call of Duty build.
  No aim-assist calibration has been measured; all curve, sensitivity and
  anti-deadzone defaults should be treated as starting points, not final
  values.
- The Interception driver only installs cleanly on Windows 10 / 11 x64.
- The installer does not yet code-sign its own binary; SmartScreen may warn.
- No telemetry, no auto-update.

### Internal / developer-facing
- `AssemblyName` changed from `CodKbmBridge` to `PEM`.
- `Version=0.1.0`, `InformationalVersion=0.1.0-beta` (now 0.1.1) stamped into all three
  assemblies (PEM, Preflight, PEMSetup).
