# Release notes

## 1.1.0

### New

- **Split markdown view.** View → Open split markdown view (Ctrl+Shift+M) puts the editor
  beside a live preview of the same document: type `**bold**`, a list, a table or a fenced
  code block and the right pane updates as you go. The divider can be dragged.
- **Editor style.** View → Editor style switches a tab between *Notepad style* (plain text,
  no markdown toolbar), *Markdown style* (the toolbar, one pane) and *Split screen*. Each tab
  remembers its own style, and Ctrl+Shift+M toggles the split.
- **Settings menu.** Theme and the rendering options moved out of View into a new Settings
  menu, together with rendering diagnostics.
- **Configurable web search.** Settings → Search engine offers Google, DuckDuckGo, Bing,
  Brave, Startpage and Mojeek (Google by default). The Edit menu items follow your choice —
  they read "Search with DuckDuckGo" after you switch — and both the search and the
  define-word action open the selected site with the current selection.
- **Markdown files.** Save As now offers *Markdown document (*.md)* and preselects it for a
  markdown tab; Open reads `.md` as well as `.txt`. New Markdown tabs save as `.md` by
  default.
- **Safer preview links.** The preview only turns `http`/`https` (and `mailto:` for links)
  into clickable links, so a document cannot launch a script or a local path. Preview images
  are labelled, never downloaded.

### Fixed

- Dropdown menus were unreadable in the dark theme: the popup background stayed light while
  the text went pale. Menus, submenus, separators, check marks and submenu arrows are now
  drawn from the theme, in both light and dark.
- The window title said "- Notepad"; it now says "- QuaziNote" so the two editors are
  distinguishable in the taskbar and Alt+Tab.

### Notes

- Nothing to change on your side. Settings files from 1.0.0 load unchanged; the new
  preferences (search engine, per-tab editor style) are added on the next save.
- QuaziNote deliberately differs from Notepad in these places: the title text, the extra
  Settings menu, the search engine choice, the `.md` save type and the editor styles.
  Everything else still matches the Notepad behaviour recorded in `docs/NOTEPAD-SPEC.md`.

## 1.0.0

First release: a Notepad-compatible editor for Windows — tabs, recent files, find and
replace with regular expressions, go to line, word wrap, font, zoom, status-bar encoding and
line-ending controls, page setup and printing with `/p` and `/pt`, light/dark/system theme,
and a self-contained installer. Text renders through the GPU with a CPU fallback you can
force (Settings → Rendering, or `--render-diag` to see what is active).
