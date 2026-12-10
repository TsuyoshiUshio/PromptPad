# PromptPad V1 functional design

This document condenses `REQUIREMENTS.md`, the source of truth, into the behavior that was actually built.

## Window

The main window has one plain-text editor. Below it is a horizontal strip of attachment chips, followed by a footer holding the status text, **Copy attachments** (shown only when attachments exist), and **Copy**. A toolbar offers **New**, **Attach**, **History**, and **Settings**. History is a 320 px side panel that opens and closes in place. The Fluent theme follows Windows light or dark mode.

| Key | Action |
|---|---|
| Ctrl+Alt+P (global, configurable) | Show and focus PromptPad. Pressing it again while focused minimizes the window. |
| Ctrl+Shift+C | Copy |
| Ctrl+N | New: archive the draft to history, then clear it |
| Ctrl+O | Attach files |
| Ctrl+H, Esc | Toggle history, close history |
| Ctrl+V | Paste text, a screenshot, or copied files |
| Ctrl+Click on a URL | Open the `http` or `https` URL in the default browser. The text stays plain and undecorated. |

Enter only inserts a newline. Key handling ignores `ImeProcessed` keys, so IME confirmation never triggers an action.

## Copy rules

These rules come from the spike in SPIKE.md.

| Draft | Copy puts on clipboard | Hint |
|---|---|---|
| Text only | Text | none |
| Text + exactly one image | Text + image (DIB + PNG) | none |
| Text + other attachments | Text | "Text copied. After pasting it, use Copy attachments for the files." |
| Attachments only | File list (same as Copy attachments) | none |

Every copy includes the three privacy formats. A successful copy records the draft in history. Copy never clears the editor.

## Attachments

Attachments come from paste (a bitmap, a PNG stream, or a file list), from drag-and-drop, or from the file picker. Folders are rejected. Each import is read once with a size bound, encrypted into `blobs\`, and given a thumbnail if it is a valid image. A rejected attachment produces a status message. The draft is never affected.

## Persistence

Edits save 500 ms after typing stops, on a background write chain. Closing the window flushes the draft synchronously. If saving fails, the user can keep the window open, so the content is not lost.

## History

History holds copied and archived prompts, newest first. The title is the first non-empty line, followed by the time and the attachment count. Search is an ordinal, case-insensitive substring match over the full text, so Japanese works. A selected entry shows a read-only preview with **Restore**, **Copy**, and **Delete**. **Clear all** asks for confirmation first.

Restore asks before replacing a non-empty draft that differs. It then archives that draft to history, so nothing is lost. Copying an unchanged prompt again moves the existing entry to the top. Identity is the text plus the SHA-256 of each attachment.

Retention defaults to 30 days, with a 500 MB quota. Enforcement runs at startup and after each history change. Expired entries go first, then the oldest entries until usage fits. Blobs still referenced by the draft, the history, or an in-flight import are never deleted. If the draft alone exceeds the quota, the user is warned and the draft is kept.

## Settings

Settings cover the global shortcut, retention (1–365 days), the storage limit (200–20,000 MB), and the language (System, English, or 日本語). A language change applies after a restart. If the shortcut cannot be registered, the status bar says so and the app keeps working.

## Localization

Strings come from `Strings.resx` (English, the neutral language) and `Strings.ja.resx`. The System option follows the Windows display language. Unsupported languages fall back to English. Dates use the current culture. User text and filenames pass through unchanged.
