# PLAN

Status labels:

- **Verified (auto)**: an automated test in `tests/` covers it.
- **Observed**: the real app was run and the result was seen or measured on the reference machine.
- **Pending**: a person must check it in an environment this project cannot drive.

## Increments

- [x] 0. Clipboard spike (docs/SPIKE.md)
- [x] 1. Native editor, localization foundation, IME-safe keys
- [x] 2. Clipboard operations and attachments
- [x] 3. Encrypted draft persistence
- [x] 4. History, search, retention, quota, deletion
- [x] 5. Global shortcut, settings, UI
- [x] 6. Packaging, CI, release, measurements
- [ ] 7. Independent security and simplicity review (see Review below)

## Acceptance criteria

| # | Criterion | Status | Evidence |
|---|---|---|---|
| 1 | Japanese prompts without accidental submit or copy during IME | Observed (partial), **Pending** | Enter inserts newlines, and `ImeProcessed` keys are ignored. Japanese text pasted and edited fine. Real IME conversion needs a human. |
| 2 | Global shortcut | Observed | Ctrl+Alt+P via `RegisterHotKey` brought the minimized window forward in 3–19 ms. A conflict is reported (test `Global_hotkey_registration_reports_conflicts`). |
| 3 | Paste screenshots, attach multiple files | Observed | Pasted a bitmap and a file list into the running app. Chips appeared with a thumbnail. |
| 4 | Remove attachments without losing text | Observed | Driven through UI Automation. With two chips, invoking Remove left one chip and the editor text unchanged. |
| 5 | Japanese multiline prompt into GitHub Copilot app | Verified in Chromium, **Pending** in the app | The SPIKE text row matched. The Copilot app itself is untested. |
| 6 | Combined transfer capabilities documented | Observed in Chromium | docs/SPIKE.md |
| 7 | Restart preserves draft and attachments | Observed + Verified (auto) | Closed and reopened the exe, and both text and attachments came back. Test `Draft_round_trips_*`. |
| 8 | History search, view, restore, copy, delete | Verified (auto) for logic, Observed for panel | Japanese body search test. The panel listed copied entries. |
| 9 | Retention and quota never delete the draft | Verified (auto) | `Quota_*`, `Expired_entries_are_removed` |
| 10 | DPAPI encryption | Verified (auto) + Observed | A test scans all files for plaintext. The real `draft.dat` contained no Japanese text. |
| 11 | Clipboard privacy formats | Verified (auto) | The formats appear on the clipboard. Win+V exclusion is **Pending**. |
| 12 | Offline, no admin | Observed | The code has no network calls. The manifest sets `asInvoker`. It ran as a standard user. |
| 13 | English and Japanese with fallback | Verified (auto) + Observed | Resource completeness and fallback tests. Both UIs rendered without clipping. |
| 14 | No separate .NET runtime needed | Observed (partial), **Pending** | A self-contained single file was published. A clean-machine run is pending. |
| 15 | Performance measured | Observed | See README "Performance" |
| 16 | Security failure paths have regression tests | Verified (auto) | See THREAT-MODEL.md "Test" column |
| 17 | Limitations documented | Done | THREAT-MODEL.md, README |
| 18 | Independent security and simplicity review | Done | See Review. Two model families. |

## Pending manual checks

1. In the Japanese IME, type `へんかん`, press Space, then Enter. The text is confirmed and nothing is copied.
2. In the GitHub Copilot app, paste each item and check what arrives:
   - Copy with Japanese multiline text
   - Copy with text plus one screenshot
   - Copy attachments with three files
   - a chip dragged in
3. Copy, then press Win+V. The PromptPad entry must not appear in clipboard history.
4. Turn on Windows dark mode and check that the UI is readable.
5. Run the published exe on a clean Windows 11 x64 machine that has no .NET installed.

## Microsoft Store MSIX

- Observed: `tools\make-msix.ps1 -Version 1.0.0` produced an unsigned MSIX. The app ran after `Add-AppxPackage -Register` registered its unpacked layout in Developer Mode.
- Observed: Windows redirected the probe's conventional AppData writes. The file-drop clipboard path did not exist outside the package. With the explicit `LocalCache\PromptPad` root, an unpackaged process read both exported files and verified their bytes.
- Observed: the packaged app restored a DPAPI-encrypted draft after restart. A second launch brought the first window forward and exited. Ctrl+Alt+P reported a conflict while the standalone EXE was running. `Remove-AppxPackage` removed the test package and its local cache.
- Measured: 1,715 ms for the first launch after registration and 956 ms for the next process launch, from package activation to the visible editor. One run each on AMD EPYC 7763, Windows 11 Enterprise 26300.10185. The Windows file cache was not cleared.
- Pending: validate the package in Partner Center with the assigned product identity and test installation from the Store.

## Review

Three independent reviewers read the code. Two ran on Claude and one on GPT, so the security review spans two model families.

| Reviewer | Model family | Result |
|---|---|---|
| thermo-nuclear code quality | Claude | No blockers, 10 suggestions. The simplifications were applied. |
| thermo-nuclear security | Claude | 2 Medium, 6 Low. All fixed. |
| panel-1 security | GPT | 4 High, 4 Medium. Seven fixed, one rejected. |

Fixed:

- `release.yml` validated the tag and passed it through `env`, which closes script injection.
- New and Restore save history before they replace the draft.
- The close path read `Clipboard.IsCurrent`, which is always false after a flushed copy, so it deleted the export the user was about to paste. It now reads the clipboard's file list.
- Exports are bounded to two and do not evict history.
- Imports take the gate before reading files.
- Network paths are rejected before import.
- The single-instance mutex covers all sessions of a user.
- After a corrupt load, blob cleanup is disabled.
- Storage errors on load and copy are handled.
- A pasted DIB is checked before decoding.

Rejected: "blob cleanup runs before the attachment removal is saved". Only the removed blob is affected, and a missing blob already shows a message on load.

Verification: 72 automated tests pass, the Release build has 0 warnings, and the published exe starts and closes cleanly. The UI Automation run was not repeated after these fixes because the desktop was locked. It is pending.

## Links

Ctrl+Click on an `http` or `https` URL opens it in the default browser. The text is not changed or decorated.

- Verified (auto): `LinkTests` cover URLs next to Japanese text, trailing punctuation, parentheses, and rejected schemes. 87 tests pass.
- Observed: in the running app, driven by UI Automation and real mouse input, a plain click on a URL opened nothing. Ctrl+Click opened the page in Edge, and the editor text was unchanged.
- Not observed: the hand cursor while Ctrl is held over a URL.
