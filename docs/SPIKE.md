# Clipboard interoperability spike

Goal: find out whether PromptPad can move a prompt and several attachments into the GitHub Copilot desktop app with one paste. The method uses only documented Windows clipboard formats.

## Target

The GitHub Copilot desktop app (`github.exe` 1.6.2) hosts its UI in WebView2, which is Edge Chromium 158. Its chat input reads clipboard data through Chromium's standard `paste` event. Chromium's mapping from Windows clipboard formats to `clipboardData` decides what the app can receive.

## Method

`docs/spike/set-clip.ps1` places each scenario on the clipboard using standard formats: `CF_UNICODETEXT`, `CF_DIB` plus the registered `PNG` format, and `CF_HDROP`. `docs/spike/paste.mjs` opens a headed Edge page, presses Ctrl+V, and records `clipboardData.types`, the text, and `clipboardData.files`.

```powershell
cd docs\spike; npm install; node paste.mjs
```

## Observed results (Edge Chromium, 2026-12-09, run twice with identical results)

| Scenario | Clipboard formats | What the page received |
|---|---|---|
| Plain text, Japanese multiline | UnicodeText | Text, intact |
| One screenshot | DIB + PNG | One file `image.png` (the original name is lost) |
| Several images | HDROP | All files with real names |
| Several arbitrary files | HDROP | All files with real names and MIME types |
| Text + one image | UnicodeText + DIB + PNG | Text **and** `image.png` in one paste |
| Text + files | UnicodeText + HDROP | Files only. **Text dropped.** |
| Text + image + files | UnicodeText + DIB + PNG + HDROP | Files only. Text dropped. |
| Text + files + privacy formats | as above + 3 privacy formats | Files only. Text dropped. |

## Decision

- **Copy** (Ctrl+Shift+C or the Copy button) puts the text on the clipboard. When the draft has exactly one image attachment, Copy also adds that image. This is the only combination that arrives in one paste.
- **Copy attachments** puts every attachment on the clipboard as a file list (`CF_HDROP`). A second paste in the agent picks them up.
- Each attachment chip can also be dragged into the target.
- PromptPad never sends keystrokes, automates the target UI, or uses Copilot-specific APIs.

So with text plus several attachments, the transfer takes two pastes: one for the text and one for the files. PromptPad shows a hint when this happens.

## Security implications

`CF_HDROP` and drag-and-drop carry file paths, so the attachments must exist as plaintext files while the target reads them. PromptPad writes them to `%LOCALAPPDATA%\PromptPad\exports\<random>\`. That folder inherits the per-user ACL of local app data. Exports are deleted:

- when a newer export is made. Only the export just before it is kept, so a paste still in progress keeps working.
- 30 minutes after they were created, checked every 5 minutes while exports exist and at startup
- at shutdown, except the export whose files are still on the clipboard

Deleting a file does not erase it forensically. The text-and-image path writes nothing to disk.

## Pending

Pasting into the real GitHub Copilot app has **not** been verified, because driving its UI would need the fragile automation the requirements forbid. The table above shows what its Chromium engine accepts. A person must confirm each row in the app itself. See PLAN.md.
