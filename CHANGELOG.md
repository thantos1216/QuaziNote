# Release notes

## 1.3.3

### New

- Double-click empty tab-bar space to create a new untitled Text tab and start typing.
  Existing tab-name double-clicks still open a new window; document word selection is unchanged.
- Click the Text/Markdown status-bar selector to switch the active tab between Text,
  Markdown, Markdown (Split screen), and Markdown (Formatted page). The selector follows tab
  changes and the View menu. Text and unsaved state are preserved, and the chosen view is
  retained by session recovery. Existing files keep their names/extensions; Save As offers
  `.txt` or `.md` according to the selected style.

### Validation

- 268 xUnit tests pass. The WPF regression exercises empty tab-strip hit testing and
  double-click handling, checks content clicks do not add tabs, and uses the status-bar
  menu to switch through all four views while preserving draft text and session mode.
- Release self-contained application and Inno Setup installer rebuilt. All 103 shipped
  self-tests pass. Existing installed app was left running; installer upgrade and physical
  mouse gestures were not exercised for this release.

## 1.3.2

### Fixed

- Installer registers QuaziNote as an Open with option for text, Markdown, configuration
  and supported source files without changing Windows default applications.
- File launches restore existing tabs first and reuse the running application, avoiding
  independent processes overwriting session state. Explicit new windows share session storage.
- Named and untitled unsaved drafts, including empty text and missing-file drafts, survive
  restart. Session checkpoints run after 500 ms of inactivity and on window close; original
  files are only written by save commands. Individual tab closure still prompts for changes.

### Validation

- 268 xUnit tests pass, including a WPF session regression covering file launches,
  saved-file drafts, untitled drafts, empty missing-file drafts and duplicate-file activation.
- Published binary: 103 self-tests pass. Process-level regression verifies cold file launches,
  file/direct/new-window forwarding, forced-kill recovery, normal close and unchanged originals.
- Inno Setup 6 build and temporary per-user installation pass; registry command quoting,
  text Open with registration and installed DLL hash verified. Installed process regression
  passes; temporary installation removed. Machine-wide upgrade and Explorer menu UI were not
  exercised; the existing Program Files installation must be upgraded with the new installer.

## 1.3.1

### Fixed

- **Enter really does start a new line.** The 1.3.0 fix stopped the line end from being selected,
  but the caret was left sitting in front of a one-character selection over the newline that had
  just been written, so the *next* Enter rewrote that character instead of adding a line. The
  selection is now collapsed and the caret placed at the end of what Enter wrote, so every Enter
  adds exactly one line break and moves the cursor down one line — in plain text, in the markdown
  styles, and with list continuation. Verified on the installed build: two Enters in a row take the
  caret from Ln 1 to Ln 2 to Ln 3, the document grows by one character each time, and no selection
  is reported.
- **Double-clicking a tab's name starts a new window again.** The new Enter handling moved the
  gesture guard onto an element test that never matched, so the double-click was swallowed by the
  tab control and no window was launched. The gesture is now recognised by the elements that make
  up a tab's own chrome — its name and the unsaved-changes dot — instead of by element identity at
  the event level. A double click inside the open document still selects a word (verified: a
  double click on "alpha" selected 5 characters and opened no window), and a tab's close button
  keeps its own meaning.

### Notes

- 267 xUnit tests and 103 in-app self-test checks pass; the installed build reports 1.3.1.

## 1.3.0

### New

- **Syntax colouring.** Markdown, Python, JavaScript, HTML and C# documents are tinted while you
  type — keywords, strings, comments, numbers, decorators and decorators, tags and attributes,
  function names, headings, list markers and quotes each get their own colour, taken from the
  theme so light and dark both stay readable. The language comes from the file's extension
  (`.md`, `.py`, `.js`, `.html`, `.cs`; plus `.mjs`, `.cjs`, `.jsx`, `.htm`, `.xhtml`, `.mdown`,
  `.mkd`, `.pyw`), and an unsaved markdown tab colours itself as soon as it is in a markdown
  style. Settings → *Colour markdown and code* turns the whole feature off. It is colour only:
  no parser judgement, no error squiggles, and nothing in your text changes.
- **Double-click the tab strip to start another window.** Double-clicking a tab's name opens a
  fresh QuaziNote window, the way a browser tab strip does. A tab's close button keeps its own
  meaning, and a double click inside the open document still selects a word.
- **Lists keep going.** Pressing Enter at the end of a bullet (`-`, `*`, `+`), a numbered item
  (`1.` or `1)`) or a task item (`- [ ]`) writes the next marker, increasing the number, and a
  task item carries `[ ] ` over. Pressing Enter on an empty item finishes the list instead.

### Fixed

- Pressing Enter no longer left the last character of the line selected, and the cursor lands
  where you would expect with word wrap and indentation.
- Formatting nests: *italic inside **bold**, and `~~struck~~` text now renders struck through
  rather than showing the tildes.
- The Search with… / Define with… items follow the configured engine (Google by default) instead
  of showing Bing, and the window title reads "- QuaziNote".
- Inserting a link no longer selects and deletes the whole document; the link is written at the
  caret, or wraps the current selection.
- The popups that did not follow the theme now do: the status-bar dropdowns for line endings,
  encoding and zoom, the combo boxes, and the hover tooltips over the markdown toolbar all draw
  from the theme's palette in light and dark.

### Notes

- Colouring is paint only. The buffer, its line endings and your encoding are untouched, and the
  text is still read by screen readers and UI Automation from the editor itself.
- A document longer than 250 000 characters is left uncoloured, and colouring is off in the
  formatted page view, which is a typeset reading surface rather than an editor.
- Fenced code blocks are coloured as one block rather than re-parsed in the block's own language,
  and the `---` lines of front matter render plain while the text between them is grey. PascalCase
  names that are not calls are coloured as types, the same way an editor colours a class name.
- A selected run is drawn with a softened selection brush so coloured text stays legible under
  the selection.
- 267 xUnit tests and 103 in-app self-test checks pass; the installed build reports 1.3.0,
  searches with Google, and shows the themed dropdowns in dark.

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
