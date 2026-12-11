<p align="center"><img src="docs/banner.svg" alt="PromptPad" width="100%"></p>

<p align="center"><b>Windows 11 (x64) only</b> · <a href="README.md">日本語</a></p>

PromptPad is a small Windows editor for writing prompts before you paste them into a coding agent such as GitHub Copilot, Claude Code, or Codex.

In many coding agents, the Enter key that confirms a Japanese IME conversion also sends the prompt. PromptPad never sends anything. You write the prompt, attach screenshots or files, press **Copy**, and paste into the agent yourself.

- Plain-text editor with full IME support. Enter always inserts a new line.
- Attachments from paste, drag and drop, or a file picker.
- The draft is saved automatically and encrypted with Windows DPAPI.
- Recent prompts are kept for 30 days and are searchable.
- English and Japanese UI.
- No network access or telemetry.

## Install

### Microsoft Store (recommended)

[Install PromptPad from the Microsoft Store](https://apps.microsoft.com/detail/9P44V0BJPDGD). The Store signs the package and delivers updates.

### Standalone EXE from GitHub Releases

If you can't use the Microsoft Store, use the standalone EXE.

1. Download `PromptPad.exe` and `PromptPad.exe.sha256` from the [latest release](https://github.com/TsuyoshiUshio/PromptPad/releases/latest).
2. Check that the hash matches:

	```powershell
	(Get-FileHash .\PromptPad.exe -Algorithm SHA256).Hash
	Get-Content .\PromptPad.exe.sha256
	```

3. Run `PromptPad.exe`. It needs no .NET runtime and no administrator rights.

The standalone EXE is not code-signed, so Windows SmartScreen may show a warning. Keep SmartScreen and your antivirus on.

## Use

Press `Ctrl+Alt+P` from any app to open PromptPad. You can change the shortcut in **Settings**.

| Key | Action |
|---|---|
| `Enter` | New line. It never copies or sends. |
| `Ctrl+Shift+C` | Copy the prompt and attachments |
| `Ctrl+V` | Paste text, a screenshot, or files |
| `Ctrl+O` | Attach files |
| `Ctrl+N` | New prompt. The current prompt goes to history. |
| `Ctrl+H` | Show or hide history |
| `Ctrl+Click` | Open an `http` or `https` URL in the text in your default browser |
| `Esc` | Close history |

### What Copy puts on the clipboard

Chromium-based apps, such as the GitHub Copilot app, accept only some clipboard combinations. The tests are in [docs/SPIKE.md](docs/SPIKE.md).

| Prompt content | One paste gives you |
|---|---|
| Text only | The text |
| Text and one image | The text and the image |
| Images only, or files only | All attachments |
| Text and several attachments, or text and any file | The text. Then press **Copy attachments** and paste a second time. |

Copy never clears the editor. Use **New** when you are done.

### History

Each copied prompt and each prompt you clear with **New** goes to history. Search matches any part of the text, including Japanese. You can restore, copy, or delete one entry, or clear all entries. If restoring would replace a different draft, PromptPad asks first and saves the current draft to history.

### Settings

- Global shortcut. The default is `Ctrl+Alt+P`. If another app already uses the shortcut, PromptPad shows an error and keeps running.
- History retention. The default is 30 days.
- Storage limit. The default is 500 MB. Old history entries are deleted first. The current draft is never deleted.
- Language. The choices are System default, English, and Japanese. Restart PromptPad to apply the change.

## Security and privacy

- Prompts, attachments, and filenames are stored encrypted with DPAPI for the current Windows user.
- Copy adds the Windows formats that keep the content out of clipboard history (Win+V) and cloud clipboard sync. Other apps on your computer can still read the clipboard.
- To paste files, Windows needs real files. PromptPad writes unencrypted copies to `exports` in its data folder. It keeps at most the two newest exports and deletes each one after 30 minutes. When you close PromptPad, it deletes every export except the one on the clipboard.
- DPAPI does not protect against malware that runs as your Windows user.
- Deleted files are not securely wiped.

The [privacy policy](PRIVACY.md#english) explains how PromptPad handles data and how to delete it. The full threat model is in [docs/THREAT-MODEL.md](docs/THREAT-MODEL.md).

## Remove all data

For a Store install, uninstall PromptPad under **Settings** > **Apps** > **Installed apps**. Windows also removes its data in `%LOCALAPPDATA%\Packages\<PackageFamilyName>\LocalCache\PromptPad`. The Store version does not share data with the standalone EXE.

To remove the standalone EXE and its data:

1. Close PromptPad.
2. Delete these folders:

	```powershell
	Remove-Item "$env:LOCALAPPDATA\PromptPad" -Recurse -Force
	Remove-Item "$env:TEMP\.net\PromptPad" -Recurse -Force
	```

3. Delete `PromptPad.exe`.

The second folder holds the native WPF DLLs that the single-file executable extracts at startup. It contains no user content.

## Performance

These numbers come from the published single-file executable. The reference machine is an AMD EPYC 7763, 128 GB RAM, running Windows 11 Enterprise build 26300.

| Metric | Target | Measured |
|---|---|---|
| Cold start, first run after a build | 1 s | 1.46 s (not met) |
| Start, file cache warm | 1 s | 667–734 ms over 5 runs |
| Start, extraction cache deleted | 1 s | 673–779 ms |
| Activation by global shortcut | 200 ms | 3–19 ms over 8 runs |
| Second launch hands off and exits | | 379 ms |
| Idle CPU, minimized, 30 s | about 0 | 0 ms |
| Idle CPU, focused, 30 s | about 0 | 125 ms (Notepad 0 ms) |
| Working set | | 118 MB |
| Executable size | | 148 MB |

Two results miss the target. The first launch is slow because Windows reads the 148 MB file from disk (inferred). Focused idle CPU is likely the text caret blink (inferred).

## Build and test

You need the .NET SDK version in [global.json](global.json) on Windows x64.

```powershell
dotnet test PromptPad.slnx
dotnet publish src/PromptPad -c Release -r win-x64 -p:PublishSingleFile=true -o publish
```

`publish\PromptPad.exe` is the release artifact.

The logo is defined in [src/PromptPad/Logo.xaml](src/PromptPad/Logo.xaml). After you change it, run this command to rebuild `PromptPad.ico` and the PNGs in `packaging\Assets`. Update [docs/banner.svg](docs/banner.svg) by hand.

```powershell
pwsh -STA -File tools\make-icon.ps1
```

### Build an MSIX for the Microsoft Store

1. Install the Windows SDK.
2. Open **Product identity** in Partner Center. Replace the development values for `Name`, `Publisher`, and `PublisherDisplayName` in [`packaging\AppxManifest.xml`](packaging/AppxManifest.xml) with the values shown there.
3. Run `dotnet publish` as shown above, then build the MSIX. The package version is `1.0.0.0`.

	```powershell
	pwsh -File tools\make-msix.ps1 -Version 1.0.0
	```

4. Upload `artifacts\PromptPad-1.0.0-x64.msix` to your Partner Center submission. The Microsoft Store signs it.

Tag builds upload the unsigned MSIX to GitHub Actions as the `PromptPad-MSIX` artifact. GitHub Releases still publishes the EXE and its checksum. The Microsoft Store updates Store installs. PromptPad has no updater.

## Release

Push a tag such as `v1.0.1`. The [release workflow](.github/workflows/release.yml) runs the tests, publishes the executable, writes the SHA-256 file, and creates a GitHub release.

The executable includes the .NET runtime. When Microsoft ships a .NET 10 security patch, update `global.json` to the patched SDK and push a new tag. Dependabot opens a pull request for new SDK versions.

The standalone EXE on GitHub Releases is not code-signed yet. The workflow has a marked place for a signing step.

## Status

[docs/PLAN.md](docs/PLAN.md) lists each acceptance criterion as verified by tests, observed on a real machine, or pending a manual check. The GitHub Copilot app paste, real IME input, Win+V history, dark mode, and a clean-machine run are still pending.

Design notes are in [docs/FRD.md](docs/FRD.md). The full specification is in [docs/REQUIREMENTS.md](docs/REQUIREMENTS.md).

## License

[MIT](LICENSE)
