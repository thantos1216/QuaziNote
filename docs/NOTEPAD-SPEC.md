# Windows Notepad — reverse-engineered behaviour spec (target: QuaziNote parity)

Analysis date: 2026-11-19. Machine: Windows 11 Pro Insider Preview 10.0.28020, AMD Radeon RX 7800 XT.

## 1. Shipped-artifact evidence (REA)

### Launcher stub
* `C:\Windows\System32\notepad.exe` — PE x64, 356,352 bytes, SHA-256
  `4600700f36871836d2f2c8b012969b18cdea6a4991eb837982d76144f2189197`, PDB `notepad.pdb`
  (GUID 47e22a21-631e-d412-261a-ecfda9323c9c), file version `10.0.28000.7`.
* Ghidra string inventory for the stub: 631 defined strings; searches for `notepad`,
  `wrap|encoding|zoom|status bar|tab` returned **zero** matches. The stub carries no editor,
  menu or encoding text — it is an app-execution-alias launcher.
* Launching it produced processes whose `Path` is
  `C:\Program Files\WindowsApps\Microsoft.WindowsNotepad_11.2609.11.0_x64__8wekyb3d8bbwe\Notepad\Notepad.exe`
  (window class `Notepad`, title `Untitled - Notepad`). So the real editor lives in the MSIX package.

### Real application package
`Microsoft.WindowsNotepad` version `11.2609.11.0` (x64), `EntryPoint="Windows.FullTrustApplication"`,
`CurrentDirectoryPath=$(env:USERPROFILE)`, dependency `Microsoft.WindowsAppRuntime.2 >= 2.3.1.0`,
`Microsoft.VCLibs.140.00`.

Package payload:

| File | Size | Role (inferred from imports/types) |
|---|---|---|
| `Notepad\Notepad.exe` | 3,212,128 | native C++ core (host, files, printing, shell) |
| `Notepad\NotepadXamlUI.dll` | 6,417,248 | WinUI 3 / XAML UI (menus, dialogs, tabs) |
| `Notepad\NotepadXamlUI.winmd` | 146,944 | WinRT metadata: 330 TypeDefs, 2,184 MethodDefs, 981 properties, 150 events |
| `Notepad\riched20.dll` | 4,046,176 | RichEdit control (Direct2D/DirectWrite text surface = GPU path) |
| `Notepad\msptls.dll` | 2,013,032 | TLS helper |
| `Notepad\Assets\NotepadIcons.ttf`, `NotepadColorfulIcons.ttf` | 22,072 / 3,020 | Segoe Fluent icon fonts for menu/toolbar glyphs |

* `Notepad.exe` import table (40 DLLs): `Microsoft.UI.Windowing.Core.dll`, `USER32`(120),
  `KERNEL32`(129), `GDI32`(30), `gdiplus`(13), `COMDLG32`(4), `WINSPOOL.DRV`(3), `dwmapi`(4),
  `UxTheme`(4), `elscore`(4, handwriting/ink), `icu`(1, Unicode/ICU collation), `urlmon`, `ole32`,
  `SHELL32`, `SHLWAPI`, `PROPSYS`, `api-ms-win-core-winrt-*`. No direct `d2d1.dll`/`dwrite.dll`
  import in the core: text rendering is delegated to the XAML/RichEdit surface (WindowsAppRuntime
  composites through Direct3D; the D3D device has a WARP/software fallback path).
* `Notepad.exe` icon group (RT_GROUP_ICON id 1) declares 7 images: 16, 24, 32, 40, 48, 64 px plus a
  14-byte vector (Fluent SVG) entry, 32 bpp.
* `NotepadXamlUI.winmd` type names recovered through REA confirm the modern feature set:
  `FindReplaceDialog`, `GotoDialogContent`, `FontSettingSection`, `FormatSettingSection`,
  `BasicFormatType`, `AutocorrectSettingSection`, `CloseTabOption`, `AutoTrimTextBlock`,
  `ContextMenu`, `CopyButton`, `FREButton` (first-run experience), and a `Cowriter*` family
  (AI suggestions, offline model) — the latter is out of scope for a clone.

## 2. Behaviour captured live (Windows UI Automation MCP)

Window class `Notepad`; menu bar exposes exactly three top-level menus.

**File**: New tab · New window · New Markdown tab · Open · Recent ▸ · Save · Save as · Save all ·
Page setup · Print · Close tab · Close window · Exit (13 items).

**Edit**: Undo · Cut · Copy · Paste · Delete · Clear formatting · Search with Bing · Define with Bing ·
Find · Find next · Find previous · Replace · Go to · Select all · Time/Date · Font (16 items).

**View**: Zoom ▸ (Zoom in / Zoom out / Restore default zoom) · Status bar (checkable) ·
Word wrap (checkable) · Markdown (checkable, per-tab mode).

**Status bar** (bottom, right-aligned groups, `ContentTextBlock` elements):
`Line 1,` / `Column 1` · `0 characters` · … · ` Windows (CRLF)` · ` UTF-8` · zoom percent.

**Save As** is the classic common dialog (`#32770`) opened by **Ctrl+Shift+S** (verified live) with:
* `Save as type:` = `Text documents (*.txt)`, `All files  (*.*)`
* `Encoding:` combo (UTF-8 / UTF-8 BOM / Unicode / ANSI)
* File name combo (`FileNameControlHost`).

**File-type associations** declared in `AppxManifest.xml`: `.txt` (with "New Text Document" shell-new),
`.log`, `.scp`, `.wtx` (`txtfile` verb Edit / Print `/p` / PrintTo `/pt`), plus `.ini`, `.inf`,
`.ps1`, `.psd1`, `.psm1` and markdown types in later sections of the manifest.

## 3. QuaziNote parity contract

Implement (with the same names, order and shortcuts):

| Area | Requirement |
|---|---|
| Windows/tabs | Multi-tab window (Ctrl+T / Ctrl+Shift+T, Ctrl+W), Ctrl+Shift+N new window, Ctrl+Shift+W close window, Alt+F4 exit; session restore; dirty marker; drag & drop files; `--print <file>` and `/pt` shell verbs |
| File | New tab/window/Open/Recent(10)/Save/Save as/Save all/Page setup/Print/Close tab/Close window/Exit |
| Edit | Undo, Cut, Copy, Paste, Delete, Clear formatting, Search with Bing, Define with Bing, Find (Ctrl+F), Find next (F3), Find previous (Shift+F3), Replace (Ctrl+H), Go to (Ctrl+G), Select all, Time/Date (F5), Font (standard font dialog) |
| View | Zoom in (Ctrl+Plus) / out (Ctrl+Minus) / restore (Ctrl+0), Ctrl+wheel zoom, Status bar, Word wrap (Ctrl+W? — Notepad exposes no accelerator; QuaziNote adds Alt+W), Markdown mode (Alt+M), Rendering mode (GPU/CPU/auto) |
| Mode | Insert/Overwrite via Insert key, status bar reflects it |
| Encoding | UTF-8, UTF-8 with BOM, Unicode (UTF-16 LE) with BOM, ANSI (system codepage); detection on open (BOM → strict UTF-8 → ANSI), conversion on save, status-bar label |
| Line endings | CRLF default; detect LF/CR on open; Convert to CRLF / LF; status-bar label |
| Find/Replace | In-window bar (bottom-right), match case toggle, wrap-around, match counter `n of m`, Find next/prev, Replace, Replace all |
| Status bar | `Ln n, Col n`, selection char count, EOL, encoding, zoom %, insert/overwrite, render tier |
| Markdown | File > New Markdown tab, View > Markdown toggle, formatting toolbar: heading, bold, italic, strike, code, quote, bullet/numbered list, link, image, table, clear formatting |
| Print | Page setup (orientation, margins, paper), paginated print of the plain text with header/footer-free layout |
| GPU | WPF renders through Direct3D; expose tier and honour a user override `Auto` (hardware, automatic WARP fallback) / `GPU` (force hardware, report if unavailable) / `CPU` (software-only). Diagnostics dialog shows tier, adapter, effective mode and measured frame cost |
| Installer | Inno Setup `QuaziNoteSetup-<ver>.exe`: per-user or per-machine, Start Menu shortcut, Add/Remove Programs entry, optional `.txt` association, `quazinote` command alias |

## 4. Explicitly out of scope

Cowriter AI (offline model + cloud), autocorrect/spell-check stack, Ink/emoji handwriting input
(`elscore`), Windows-notification/telemetry plumbing, and the Store-packaging/sandbox behaviour —
QuaziNote is a classic Win32 desktop app installed by an .exe installer.
