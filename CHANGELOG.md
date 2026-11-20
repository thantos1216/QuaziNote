# Release notes

## 1.2.0

### New

- **Formatted page view.** View → Open formatted page view (Ctrl+Alt+P) shows the document the
  way a word processor does: a grey desk, a sheet of letter-size paper in the middle with real
  one-inch margins and a soft shadow, and your markdown typeset on it — headings sized and
  ruled, lists with proper sub-lists, quotes, tables and code blocks. It is a reading view:
  the text you write stays the only copy, and Escape or *Edit source* puts the tab back into
  whichever style it was in. Zoom (Ctrl+Plus / Ctrl+Minus) scales the paper and the type
  together, so the line breaks you see are the ones the page would make.
- **Fourth editor style.** View → Editor style now offers *Formatted page* next to Notepad
  style, Markdown style and Split screen. It is remembered per tab like the others, and a tab
  opened in page view comes back in page view.

### Fixed

- Indented sub-lists in the markdown preview now render as sub-lists instead of sitting at the
  same level as their parent, in both the split preview and the page view.

### Notes

- Nothing to change on your side. Settings from 1.0.0 and 1.1.0 load unchanged; a tab's page
  view is stored with its other per-tab settings.
- In page view the caret and find/replace highlighting are not shown, since the pane is a
  rendered document rather than the editor; switch back with Escape to edit or search.
- Page view is a presentation of the markdown, not a document format: nothing about saving
  changes, and a page-view tab still saves as `.md`.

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
