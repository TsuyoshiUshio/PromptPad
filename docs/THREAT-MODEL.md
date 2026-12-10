# Threat model

PromptPad is a single-user Windows desktop editor. It has no network code, no server, no plugins, and no runtime NuGet dependencies.

## Sensitive assets

- Prompt text: the draft and history. It may contain source code, credentials, or customer data.
- Attachments: their bytes, filenames, and sizes. Screenshots often contain secrets.
- Clipboard contents produced by PromptPad.

## Where data lives

The standalone EXE stores data in `%LOCALAPPDATA%\PromptPad`. The Store version uses `%LOCALAPPDATA%\Packages\<PackageFamilyName>\LocalCache\PromptPad`. Writing directly to `LocalCache` gives the file-drop clipboard format and drag-out a real path that unpackaged apps can read. The two versions do not share data.

| Path | Content | Protection |
|---|---|---|
| `draft.dat` | Draft text and attachment metadata, including filenames | DPAPI CurrentUser, app entropy |
| `history.dat` | History entries | DPAPI CurrentUser |
| `blobs\<guid>.dat` | Attachment bytes | DPAPI CurrentUser |
| `exports\<guid>\<name>` | Plaintext attachment copies, only for file-list copy or drag-out | Per-user directory ACL only |
| `settings.json` | Hotkey, retention, quota, language | Plaintext. It holds no user content. |
| `*.corrupt-<time>` | Quarantined unreadable file. It is still DPAPI ciphertext. | As the original |

The .NET single-file host also extracts five native WPF DLLs to `%TEMP%\.net\PromptPad\<hash>\`. These are Microsoft code, not user data.

## Trust boundaries and mitigations

| Boundary | Threat | Mitigation | Test |
|---|---|---|---|
| Disk at rest | Disk theft, backups, other Windows users | DPAPI CurrentUser on every content file. Filenames live only inside encrypted metadata. Blob names are random GUIDs. | `Nothing_on_disk_contains_plaintext_content_or_filenames`, `Dpapi_rejects_tampered_ciphertext` |
| Disk integrity | Crash or power loss mid-write, corrupt files | Write to a temp file, flush with write-through, then rename. Leftover `.tmp` files are removed at startup. An undecryptable file is quarantined, the user is told, and the app keeps running. | `Atomic_write_*`, `Interrupted_write_*`, `Corrupted_draft_is_quarantined_not_deleted`, `Corrupted_blob_reads_as_missing` |
| Storage paths | Path traversal, junction redirection | Blob ids must parse as GUIDs, and the path must stay inside `blobs\`. Store directories and data files that are reparse points are refused. User filenames are never used as storage paths. | `Blob_ids_that_are_not_generated_guids_are_rejected`, `Junction_in_place_of_the_blob_directory_is_refused` |
| Incoming attachments | Malformed or huge images, decompression bombs, oversized files, memory pile-up | Limits of 20 files, 25 MB each, and 100 MB total. Imports run one batch at a time, so queued files are not read into memory together. A file that grows while it is read is rejected. An image must pass a signature check. Its dimensions are read from the header before decoding and are capped at 16384 px per side and 50 MP. A pasted DIB is checked the same way before it is decoded. Anything else stays an inert file. Thumbnails are decoded at small size with WPF/WIC. Attachments are never executed or opened. | `Header_claiming_huge_dimensions_*`, `DibFits_*`, `Malformed_or_non_image_bytes_*`, `Limits_reject_*` |
| Incoming paths | Network access during import | UNC paths, network drives, and symbolic links that lead to them are rejected before the file is touched. | `Network_paths_are_not_local` |
| Exported filenames | `..\`, device names, control characters | `SafeName` keeps only the last path segment, replaces invalid characters, prefixes reserved device names, caps the length, and makes collisions unique. | `SafeName_*`, `Exports_use_safe_unique_names_*` |
| Clipboard out | Clipboard history, cloud clipboard, clipboard monitors | Every copy made by the app, including editor Ctrl+C and Ctrl+X, adds `ExcludeClipboardContentFromMonitorProcessing`, `CanIncludeInClipboardHistory` = 0, and `CanUploadToCloudClipboard` = 0. | `*_round_trip_through_the_clipboard_with_privacy_formats` |
| Clipboard in | Silent capture | The app reads the clipboard only for a paste the user invoked. It never polls or listens. | Code review |
| Other processes | Activation spoofing, two sessions sharing one store | The `Global\` mutex includes the user SID and uses the package family name for Store installs. This keeps one instance per user and store across sessions. The `Local\` event uses the same identity and can only bring the window forward. | `Second_instance_is_refused_*` |
| Data loss | Clearing the editor before the archive is saved, deleting blobs after a corrupt load | New and Restore save history before they replace the draft, and abort with a message if that save fails. After a corrupt draft or history load, blob cleanup is disabled for the session. A store that cannot be read at startup stops the app instead of overwriting it. | `Blob_collection_can_be_disabled_after_a_corrupt_load` |
| Storage quota | Temporary exports pushing history out | Exports do not count toward history eviction. | `Temporary_exports_never_evict_history` |
| Network | Exfiltration | The code has no network calls, telemetry, or update checks. | Code review |
| Links out | A crafted link that runs a program or opens a local file | Only Ctrl+Click opens a link. Only an absolute `http` or `https` URL with a host is handed to the shell, which opens the default browser. `file:`, `javascript:`, and UNC paths are ignored. The browser, not PromptPad, makes the request. | `Ignores_non_http_text` |

## Residual risks

- **Same-user malware.** DPAPI CurrentUser does not stop code that runs as the same Windows user. Such code can decrypt everything and read the clipboard. PromptPad makes no claim to defend against it.
- **Clipboard flags are advisory.** They ask Windows clipboard history, cloud sync, and well-behaved monitors to skip the data. Any running app can still read the clipboard while the data is there.
- **Plaintext exports.** A file-list copy or a drag needs real files. They exist in plaintext for up to 30 minutes, and the export on the clipboard survives shutdown until the next startup sweep after 30 minutes. If PromptPad is killed, exports stay until that sweep. Deletion is a normal file delete, not a secure wipe, and the data may remain on the SSD or in backups and shadow copies.
- **Network path check is partial.** Junctions in parent folders and `subst` drives that map to a share are not resolved. The file picker itself can browse network locations.
- **Plaintext in memory and in the target app.** Once you paste, the target application owns the data.
- **Quarantined files** stay on disk as ciphertext until the user deletes the data folder.
- **Native DLL extraction** goes to the user's `%TEMP%`. Another process running as the same user could tamper with those DLLs, which is the same exposure as same-user malware.
- **Unsigned binaries.** Releases are not code-signed yet. Verify the SHA-256 checksum. SmartScreen may warn on first run.
- **Deletion** removes files. It is not cryptographic erasure.
