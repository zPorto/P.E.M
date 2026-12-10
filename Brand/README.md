# P.E.M brand guide

Everything needed to show P.E.M consistently: the logo in every variant, the app and
installer icons, the colors, type, and the rules for using them. Every file here is generated
from one vector by `tools/BrandKit`, so all of them match exactly.

![P.E.M](social/github-social-preview.png)

## 1. The logo

The logo is the word **PEM** built from three interlocking letters, each in its own brand color:
**P** in White, **E** in Signal Cyan, **M** in Drive Blue. The letters lock into each other with
narrow, even gaps: the E tucks under the P's bowl, and the M's bar runs along the P's top.

| File | Use it for |
|---|---|
| `svg/pem-logo.svg` | Default. Dark backgrounds, transparent. |
| `svg/pem-logo-on-ink.svg` | When you need the background included (with clear space). |
| `svg/pem-logo-for-light-bg.svg` | Light backgrounds: the P switches to Ink. |
| `svg/pem-logo-white.svg` | One color on photos or colored backgrounds. |
| `svg/pem-logo-ink.svg` | One color on light backgrounds, print, engraving. |
| `png/*-512/1024/2048.png` | The same variants as images, by width in pixels. |
| `source/pem-logo-original.jpg` | The original artwork the vector was traced from. Not for use. |

![Dark and light backgrounds](guide/dark-and-light.png)

### Construction

![Construction grid](guide/construction.png)

- The logo is drawn on a 512 × 273 grid. **1 unit = the stroke width = 51**, so the logo is
  about 10 units wide and 5.35 units tall.
- Every stroke (stems, bars, the V of the M) is exactly 1 unit thick.
- Every corner cut is 45°. The M's V and the slanted end of the E share one slope of 4:3.
- The gaps between letters are 31 grid steps wide along the axis.
- The vector matches the original artwork within the blur of its JPEG edges (overlap 99.2 %
  for the P, 98.4 % for the E, 96.7 % for the M; the M's remaining difference is spread evenly
  along its edges, not in any one place).

Path data (grid units), the single source used by the SVGs, the app and the installer:

```
P  M0,0 L154,0 L205,51 L205,111 L154,162 L51,162 L51,235 L13,273 L0,273 Z
   M51,51 L137,51 L153,67 L153,95 L137,111 L101,111 L51,161 Z        (counter, even-odd)
E  M226,112 L307,112 L307,162 L205,162 L205,222 L320,222 L358,273 L154,273 L154,184 L163,184 L226,121 Z
M  M185,0 L319,0 L390,95 L461,0 L512,0 L512,273 L499,273 L461,235 L461,84 L390,179 L294,51 L225,51 L225,40 Z
```

### Clear space and minimum size

![Clear space](guide/clear-space.png)

- Keep at least **1 unit** (one stroke width, about 10 % of the logo's width) empty on every side.
- Smallest size for the full logo: **48 px wide** on screen, **15 mm** in print. Below that,
  use the app icon.

### Don't

- Don't recolor single letters, swap their colors or use gradients on them.
- Don't stretch, skew, rotate, outline or add shadows or glows.
- Don't separate the letters or change the gaps.
- Don't put the full-color logo on a busy photo or a mid-tone background; use the one-color
  versions instead.
- Don't use the White P on a light background; use `pem-logo-for-light-bg`.
- Don't rebuild the logo from the JPEG; use the SVGs.

## 2. Icons

![Icon sizes](guide/icon-sizes.png)

| File | Use it for |
|---|---|
| `icon/pem.ico` | P.E.M itself: the program, its windows and the tray. Sizes 16–256. |
| `icon/pem-setup.ico` | The installer. Same icon with a green download badge. |
| `icon/pem-icon-*.png`, `icon/pem-setup-icon-*.png` | The same icons as images, 16 to 1024 px. |
| `svg/pem-icon.svg` | The app icon as a vector. |

The icon is the logo on a rounded Ink tile (corner radius 22 %). The logo takes 78 % of the
tile's width, and more at 48 px and below (86 %, then 94 %) so the letters stay readable.

## 3. Colors

![Palette](guide/palette.png)

| Name | Hex | RGB | Role |
|---|---|---|---|
| **Ink** | `#101218` | 16 18 24 | Backgrounds, the logo's P on light backgrounds |
| **White** | `#FFFFFF` | 255 255 255 | The P, headings and main text on dark |
| **Signal Cyan** | `#00E3FD` | 0 227 253 | The E; highlights, links, active states, the version tag |
| **Drive Blue** | `#0062FD` | 0 98 253 | The M; buttons, selection, focus |

Contrast (WCAG ratio):

| Pair | Ratio | Good for |
|---|---|---|
| White on Ink | 18.7 | Any text |
| Signal Cyan on Ink | 12.0 | Any text |
| Ink on Signal Cyan | 12.0 | Any text |
| White on Drive Blue | 5.0 | Button labels and any text (AA) |
| Drive Blue on Ink | 3.7 | Large text, icons, borders only |
| Drive Blue on light `#F2F5FA` | 4.6 | Any text (AA) |
| Signal Cyan on light | 1.4 | Never for text; decoration only |

The app adds neutral and status colors around these. They are not part of the logo:
dark surfaces `#07090E` `#0D1119` `#141925` `#1C2232`, text grays `#F2F5FA` `#AEB6C6` `#6F788C`,
divider `#222A3A`, and status Good `#5DD39E`, Warn `#FFB347`, Danger `#FF5A5A`.

**Tri-bar.** A thin bar split into thirds, White, Signal Cyan and Drive Blue, as on the social
preview. Use it as a divider or an edge accent, never as a replacement for the logo.

## 4. Type

- **Segoe UI Variable** (falls back to Segoe UI): every interface and document text. It ships
  with Windows 11, which is where P.E.M runs. Display cut for headings (SemiBold), Text cut for
  body (Regular).
- **Cascadia Mono** (falls back to Consolas): key names, values, file paths and code.
- The logo is drawn, not typed: never set "PEM" in a font in place of the logo. In running
  text write the name as **P.E.M**.

## 5. Voice

Plain and direct: say what something does and what the user should do, in short full
sentences. Name things the way the app names them. English and Brazilian Portuguese are equal;
every text exists in both.

## 6. Where the brand is used in this project

| Place | What |
|---|---|
| `Source/PEM-App/Themes/Logo.xaml` | Logo vector shown in the main window's sidebar |
| `Source/PEM-App/Assets/pem.ico` | Program, window and tray icon |
| `Source/PEM-App/Themes/Dark.xaml` | Accent colors (Drive Blue, Signal Cyan) |
| `Source/PEM-Setup/App.xaml` | Installer header logo and accent colors |
| `Source/PEM-Setup/Assets/pem-setup.ico` | Installer icon |
| `Source/PEM-App/Guide/*.html` | Logo in the user guide header, brand colors, page icon |
| `README.md` | `social/readme-banner.png` at the top |
| GitHub › Settings › Social preview | Upload `social/github-social-preview.png` (1280 × 640) |

## 7. Regenerating the files

Change the logo only in `tools/BrandKit/Program.cs` (class `Logo`), then run from the repo root:

```
dotnet run -c Release --project Brand\tools\BrandKit -- "%CD%\Brand" "%CD%\Brand\source\pem-logo-original.jpg"
```

It rewrites everything in `Brand/` and prints how closely the vector matches the original
artwork (exit code 2 if it drifts). Copy the two `.ico` files into `Source/PEM-App/Assets` and
`Source/PEM-Setup/Assets`, and the path data into the two XAML files listed above.
