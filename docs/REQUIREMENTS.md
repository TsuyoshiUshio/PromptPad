# PromptPad V1 — Product and Implementation Requirements

## 1. Objective

Build a minimal, lightweight, secure Windows desktop application for composing prompts for coding agents such as GitHub Copilot, Claude Code, and Codex.

Japanese users frequently encounter accidental prompt submission when pressing Enter to confirm Japanese IME conversion in coding agent applications. A common workaround is composing prompts in Notepad and then copying and pasting them into the coding agent.

PromptPad should replace that workflow with a lightweight editor that supports attachments, persistent drafts, and recent prompt history.

The application should be as immediate and intuitive as Notepad, with the attachment capabilities of a modern chat input box.

**This is a utility, not a prompt management platform.**

## 2. Product Principles

- Simplicity over extensibility.
- Performance over feature richness.
- Secure and private by default.
- Local-only and offline-first.
- Zero unnecessary user interaction.
- Minimal dependencies and abstractions.
- Native Windows user experience.
- Never automatically submit a prompt to a coding agent.

Every feature must contribute directly to the primary use case.

Do not introduce speculative abstractions, extensibility mechanisms, or infrastructure for hypothetical future requirements.

The primary product success criterion is whether users prefer PromptPad over Notepad for their daily prompt composition workflow.

## 3. Target Platform and Technology

- Windows 11.
- Windows x64 for the initial release.
- C# and the latest generally available .NET LTS release.
- Use the latest security-patched version of the selected LTS release.
- WPF with native Windows APIs.
- Pin the SDK version for reproducible builds.
- Prefer built-in .NET and Windows functionality.
- Minimize external dependencies. Explicitly justify any third-party dependency.
- Use encrypted local file-based persistence.
- Use GitHub Actions for CI and release automation.
- Distribute as a self-contained, single-file Windows executable.

Do not introduce a database, backend service, web framework, JavaScript runtime, or plugin architecture.

## 4. User Experience

The main window should contain only:

- A multiline plain-text editor.
- An attachment area.
- A Copy button.
- A New button.
- A History button or collapsible history panel.
- Minimal settings.

The typical workflow is:

1. Open PromptPad using a global keyboard shortcut.
2. Compose a prompt in Japanese or any other language.
3. Paste screenshots or attach files when necessary.
4. Copy the prompt and attachments.
5. Paste them into the coding agent.
6. Submit the prompt manually in the coding agent.

PromptPad automatically preserves drafts and recent prompts without requiring additional user actions.

Avoid dashboards, onboarding screens, account registration, project management, and complex navigation.

## 5. Functional Requirements

### FR-1: Prompt Editor

Provide a lightweight multiline plain-text editor using native WPF controls.

Requirements:

- Correctly support Japanese IME and Unicode text.
- Enter must never trigger a copy or submission action.
- Support standard editing operations, including undo, redo, cut, copy, paste, and selection.
- Focus the editor when the application opens or is activated.
- Support standard Windows keyboard shortcuts.
- Support Windows light and dark themes.
- Provide a configurable global keyboard shortcut to open or focus the application.
- Use the documented Windows global hotkey mechanism instead of a global keyboard hook.
- Handle global shortcut conflicts gracefully.
- Prefer a single running application instance.

Do not implement rich-text editing, Markdown rendering, syntax highlighting, or a custom editor engine.

### FR-2: Attachments

Support multiple image and file attachments.

Users must be able to add attachments through:

- Clipboard paste.
- Drag and drop.
- A file picker.

Display attachments below the editor with:

- Filename.
- Image thumbnail where supported.
- Remove action.

Support common screenshot and image formats.

Support arbitrary local files as opaque attachments.

Imported attachments must remain available even if the original source file is modified or deleted.

Treat all attachments as untrusted, inert data.

Never execute attachments, render active content, or automatically open attachments in external applications.

Enforce reasonable limits on attachment count, individual file size, total attachment size, and decoded image dimensions.

Clearly communicate rejected or unsupported attachments without losing existing draft contents.

### FR-3: Clipboard and Coding Agent Integration

Provide a prominent Copy action.

The preferred experience is transferring the entire prompt, including multiple attachments, to a coding agent in a single paste operation.

Use documented Windows clipboard formats and mechanisms.

Before designing the final transfer mechanism, perform a focused technical spike against the actual GitHub Copilot desktop application.

Test the following scenarios:

- Plain text.
- Japanese multiline text.
- A single screenshot.
- Multiple images.
- Multiple arbitrary files.
- Text and one image.
- Text and multiple attachments.

Investigate supported clipboard formats, including Unicode text, bitmap formats, file-drop lists, and other documented formats where relevant.

Document which formats and combinations the target application actually accepts.

If combined text and attachment transfer is not supported, provide the simplest reliable fallback:

- Copy prompt text.
- Copy an individual image.
- Copy multiple attachments as files.
- Drag attachments directly into the target application where supported.

Do not claim successful attachment transfer unless verified against the receiving application.

Do not introduce undocumented Copilot APIs, process injection, simulated keystrokes, fragile UI automation, or agent-specific hacks.

Never automatically submit a prompt.

### FR-4: Draft Persistence

Automatically preserve the current draft, including text and attachments.

Requirements:

- Closing or restarting the application must preserve the active draft.
- Use atomic, crash-resistant persistence.
- Debounce writes to avoid unnecessary disk activity.
- Preserve the latest successfully persisted state after unexpected termination.
- Flush pending changes during normal application shutdown.
- Do not automatically clear the editor after copying.
- Provide a New action that archives the current non-empty draft before clearing it.
- If persistence fails, notify the user and preserve the in-memory draft.
- Never silently discard user content.

### FR-5: Recent Prompt History

Maintain a bounded local history of copied and archived prompts.

Requirements:

- Display recent entries in reverse chronological order.
- Use the first non-empty line as the display title.
- Display the timestamp and attachment count.
- Support simple substring search, including Japanese text.
- Search the entire prompt text, not only the title.
- Allow users to view, restore, and copy previous prompts.
- Restore associated attachments.
- Do not silently overwrite an existing draft when restoring history.
- Allow individual history entries to be deleted.
- Allow users to clear all history.
- Avoid duplicate entries when an unchanged prompt with identical attachments is copied repeatedly.

Use a default history retention period of 30 days.

Provide a reasonable, configurable storage quota.

Automatically remove expired history entries and enforce storage limits.

Never automatically delete the active draft.

Do not implement AI-generated titles, tags, folders, semantic search, or prompt templates.

### FR-6: Settings

Provide only essential settings:

- Global keyboard shortcut.
- History retention period.
- Storage limit.
- UI language.

Use sensible defaults so that users can start using the application immediately without configuration.

Do not implement an extensive settings framework.

### FR-7: Internationalization and Localization

Support English and Japanese in V1.

Requirements:

- Use standard .NET resource files (.resx).
- Externalize all user-visible strings, including buttons, menus, tooltips, error messages, confirmation dialogs, and accessibility labels.
- Use the Windows display language by default.
- Fall back to English when the requested language is unsupported.
- Allow users to select System Default, English, or Japanese.
- Persist the language preference across restarts.
- Restarting the application to apply a language change is acceptable.
- Make additional languages introducible through resource files without changing application logic.
- Preserve user-entered text and attachment filenames without translation or unintended normalization.
- Use locale-aware date and time formatting.
- Accommodate longer translated strings without clipping.
- Provide natural, concise Japanese translations consistent with standard Windows terminology.

Do not introduce third-party localization frameworks, translation APIs, or network dependencies.

Ensure localization works correctly with the single-file deployment model.

## 6. Security Requirements

Security is a core product requirement.

Prompts and attachments may contain proprietary source code, credentials, internal infrastructure information, customer information, or sensitive screenshots.

### SEC-1: Local-Only Operation

The application must not implement:

- Outbound network communication.
- Telemetry or analytics.
- Remote content loading.
- Automatic update checks.
- Cloud storage or synchronization.
- External AI integration.

All application functionality must work offline.

Build-time dependency restoration and CI infrastructure are not runtime application features.

### SEC-2: Encryption at Rest

Encrypt all persisted user content, including:

- Prompt text.
- Active drafts.
- History entries.
- Attachments.
- Attachment filenames.
- Sensitive history metadata.

Use Windows DPAPI with CurrentUser scope.

Do not implement custom cryptography or custom encryption key management.

Store application data under the current user's local application data directory.

Do not write unencrypted user content to persistent storage except where explicitly required for native clipboard or drag-and-drop interoperability.

Document the encryption boundary and limitations of DPAPI.

Do not claim protection against malware running under the same Windows user account.

### SEC-3: Clipboard Privacy

Access the clipboard only in response to explicit user actions.

Do not continuously monitor or record clipboard contents.

Use documented Windows clipboard privacy formats to prevent outgoing content from being included in Windows clipboard history and cloud synchronization where supported.

Investigate and correctly implement the applicable documented formats, including:

- ExcludeClipboardContentFromMonitorProcessing
- CanIncludeInClipboardHistory
- CanUploadToCloudClipboard

Apply clipboard privacy protections to all application-controlled copy operations, including ordinary editor copy and cut operations where applicable.

Handle clipboard contention gracefully with bounded retries.

Do not automatically clear or overwrite the clipboard without user intent.

Document that clipboard privacy flags do not prevent other local applications from accessing clipboard data.

### SEC-4: Attachment Safety

Treat attachment bytes, filenames, paths, and metadata as untrusted input.

Protect against:

- Path traversal.
- Unsafe deserialization.
- Unexpected symbolic links and reparse points during storage operations.
- Malformed image files.
- Excessive image dimensions and decompression-related resource exhaustion.
- Unbounded memory and disk consumption.
- Filename collisions.

Use internally generated storage identifiers rather than trusting user-provided filenames as storage paths.

Validate storage paths and enforce storage boundaries.

Prefer native, maintained image decoding functionality.

Do not introduce embedded browsers, active document renderers, or executable previews.

### SEC-5: Temporary File Security

Avoid plaintext temporary files whenever possible.

Some Windows clipboard and drag-and-drop formats require actual filesystem paths.

If temporary plaintext files are unavoidable:

- Create them in a restricted per-user directory.
- Use safe, generated paths.
- Minimize their lifetime.
- Clean up stale files during startup and normal operation.
- Avoid invalidating active clipboard transfers prematurely.
- Include temporary files in storage quota calculations.
- Document the exposure and cleanup limitations.

Do not claim that deleting a temporary file guarantees forensic erasure.

### SEC-6: Least Privilege

- Do not require administrator privileges.
- Do not install background services or drivers.
- Do not install global keyboard hooks.
- Do not modify system security settings.
- Do not collect credentials.
- Do not write sensitive user content to logs or diagnostic output.
- Do not require access to coding agent configuration or credentials.

### SEC-7: Supply Chain Security

- Minimize dependencies.
- Pin dependency versions appropriately.
- Pin GitHub Actions dependencies using immutable commit references where practical.
- Use least-privilege GitHub Actions permissions.
- Enable dependency vulnerability scanning.
- Enable secret scanning and code security analysis where available.
- Do not commit credentials or signing secrets.
- Publish SHA-256 checksums alongside release artifacts.
- Prepare release artifacts for trusted code signing.
- Document the signing status of distributed executables.

Never instruct users to disable SmartScreen, antivirus, or other Windows security controls.

Because the application includes a self-contained .NET runtime, establish a simple process for rebuilding and publishing releases when applicable runtime security patches become available.

### SEC-8: Data Deletion

Allow users to delete individual history entries and clear all history.

Provide documented instructions for removing all application data.

Ensure deleted attachments are not unnecessarily retained by the application.

Respect shared attachment references if the implementation uses deduplication.

Do not claim cryptographically secure deletion unless it is actually implemented and verified.

## 7. Non-Functional Requirements

### NFR-1: Performance

The application must feel comparable to Notepad for normal prompt composition.

Initial performance targets on a documented reference Windows machine:

- Cold startup: within 1 second.
- Warm activation: within 200 milliseconds.
- Idle CPU usage: approximately zero.
- No perceptible typing latency.
- No unnecessary background processing.
- No unbounded memory or disk growth.

Keep expensive attachment processing and persistence operations off the UI thread where necessary.

Measure actual performance rather than assuming targets have been met.

Avoid adding optimization complexity without measured evidence of a problem.

### NFR-2: Reliability

Handle the following conditions gracefully:

- Clipboard contention.
- Corrupted persistence files.
- Interrupted writes.
- Disk-full conditions.
- Unsupported or oversized attachments.
- Failed image decoding.
- Unexpected application termination.
- Multiple application launches.
- Global shortcut conflicts.
- Encryption or decryption failures.

Avoid silent failures and silent data loss.

### NFR-3: Distribution

The desired installation experience is:

1. Download PromptPad.exe.
2. Launch PromptPad.exe.
3. Start composing prompts.

Requirements:

- Publish a self-contained, single-file executable.
- Do not require a separately installed .NET runtime.
- Do not require administrator privileges.
- Do not require an installer.
- Do not require account registration.
- Publish release artifacts through GitHub Releases.
- Publish checksums alongside release artifacts.
- Verify behavior on a clean, supported Windows 11 machine.

If the selected deployment configuration requires native library extraction, document and verify its behavior and security implications.

Do not introduce an automatic updater in V1.

### NFR-4: Maintainability

Keep the codebase small, readable, and easy to review.

Prefer straightforward implementations over elaborate architectural patterns.

Separate UI, persistence, clipboard interoperability, and attachment handling only where it provides clear practical value.

Avoid:

- Generic repositories.
- Unnecessary dependency injection frameworks.
- Custom event buses.
- Speculative extension points.
- Unnecessary interfaces and wrappers.
- Complex MVVM infrastructure.
- Premature performance optimizations.

Use the simplest design that satisfies the requirements and provides appropriate testability.

## 8. Explicitly Out of Scope

Do not implement any of the following in V1:

- AI integration.
- AI-generated titles or summaries.
- Cloud synchronization.
- User accounts.
- Authentication services.
- Backend APIs.
- Databases.
- Semantic search.
- Prompt optimization.
- Prompt templates.
- Tags and project management.
- Skill discovery or generation.
- Agent session analysis.
- MCP servers.
- Coding agent plugins.
- Plugin architecture.
- macOS or Linux support.
- Mobile applications.
- Rich-text editing.
- Markdown rendering.
- Automatic prompt submission.
- Automatic updates.
- Telemetry.

Do not add infrastructure in anticipation of these features.

## 9. Testing Strategy

Prioritize meaningful behavioral and security tests over test count.

### Automated Tests

Cover deterministic behavior, including:

- Draft persistence and recovery.
- Atomic file writes.
- Encryption and decryption.
- History creation and duplicate prevention.
- Japanese substring search.
- History retention.
- Storage quota enforcement.
- Attachment limits.
- Attachment filename and path validation.
- Temporary file cleanup.
- Corrupted data handling.
- Localization resource completeness.
- Language fallback.
- Security-sensitive error paths.

Test actual behaviors rather than relying exclusively on mocks of operating system functionality.

### Windows Integration Tests

Verify:

- Unicode clipboard round trips.
- Image clipboard round trips.
- Multiple file clipboard transfers.
- Clipboard privacy formats.
- Native drag and drop.
- DPAPI behavior.
- Multiple application instances.
- Global keyboard shortcuts.
- Single-file deployment.
- Startup and idle performance.

### Manual Acceptance Tests

The following require verification on an actual Windows environment:

- Japanese IME conversion and confirmation.
- Japanese multiline prompt composition.
- GitHub Copilot App text transfer.
- GitHub Copilot App image and attachment transfer.
- Multiple attachment transfer behavior.
- Windows clipboard history and cloud synchronization privacy behavior.
- English and Japanese UI layout.
- Windows light and dark themes.
- Launching the executable on a clean Windows machine.

Do not mark an acceptance criterion as passed based solely on reasoning or mocked tests.

If a required environment or target application is unavailable, explicitly report the corresponding verification as pending.

## 10. Acceptance Criteria

V1 is complete when:

1. Users can compose Japanese prompts without accidental submission or copy actions during IME conversion.
2. Users can immediately access the editor through a global keyboard shortcut.
3. Users can paste screenshots and attach multiple local files.
4. Users can remove attachments without losing prompt text.
5. Users can transfer Japanese multiline prompts to GitHub Copilot App.
6. Combined text and attachment transfer capabilities and limitations are verified and documented.
7. Closing and reopening the application preserves the active draft and attachments.
8. Recent prompts can be searched, viewed, restored, copied, and deleted.
9. History retention and storage quotas work without deleting the active draft.
10. Persisted user content is encrypted using Windows DPAPI.
11. Outgoing clipboard operations apply documented privacy protections.
12. The application works offline without administrator privileges.
13. The application supports English and Japanese with correct fallback behavior.
14. The executable runs without a separately installed .NET runtime.
15. Performance has been measured against the stated targets.
16. Security-sensitive failure paths have meaningful regression tests.
17. Known security and interoperability limitations are documented.
18. The implementation passes independent security and simplicity reviews.

## 11. Implementation Process

Do not immediately implement the entire application.

### Step 1: Technical Spike

Investigate clipboard interoperability with the actual GitHub Copilot desktop application.

Build the smallest possible disposable proof of concept.

Determine whether text and multiple attachments can be transferred in a single paste operation.

Investigate the security implications of any required temporary plaintext files.

Document:

- Observed behavior.
- Supported clipboard formats.
- Unsupported scenarios.
- Recommended transfer mechanism.
- Simplest reliable fallback.
- Security limitations.

Do not include unnecessary experimental code in the production application.

If the target application is unavailable, document the blocker, implement a standards-based fallback, and keep target-specific verification pending.

### Step 2: Design and Planning

Create concise documents:

- FRD.md
- THREAT-MODEL.md
- PLAN.md

The threat model should identify sensitive assets, trust boundaries, realistic threats, mitigations, and residual risks.

PLAN.md should include a progress checklist and verification status.

Keep documentation proportional to the size of the application.

### Step 3: Incremental Implementation

Implement in small, independently reviewable increments:

1. Native editor, localization foundation, and Japanese IME support.
2. Clipboard operations and attachment handling.
3. Encrypted draft persistence.
4. Recent history, search, retention, and deletion.
5. Global shortcut, settings, and UI refinement.
6. Packaging, performance measurement, and security verification.

Each increment must include relevant tests and verification results.

Prefer small, focused pull requests.

Do not combine unrelated refactoring with feature implementation.

### Step 4: Independent Review

Conduct independent reviews focusing on:

- Functional correctness.
- Security and privacy.
- Data loss and corruption.
- Resource exhaustion.
- Clipboard interoperability.
- Dependency and supply chain security.
- Unnecessary complexity.
- Actual user experience.

Fix confirmed issues.

Do not add speculative functionality or perform unrelated refactoring merely because a reviewer proposes it.

### Step 5: Release

Deliver:

- Working application.
- Source code.
- Automated tests.
- GitHub Actions CI configuration.
- Release automation.
- Self-contained Windows executable.
- SHA-256 release checksums.
- English and Japanese README files.
- Build, run, test, and installation instructions.
- Data removal instructions.
- Security model and known limitations.
- Measured performance results.
- Acceptance criteria verification report.

Clearly distinguish verified results from unverified assumptions.

## 12. Final Engineering Guidance

Build the smallest product that solves the actual problem.

Do not turn this application into a platform.

Do not introduce complexity merely because it might be useful in the future.

Do not sacrifice security to implement convenience features that are not reliably supported by Windows or the target coding agent.

Prefer deleting unnecessary code over introducing additional abstractions.

When requirements are ambiguous, choose the simplest secure behavior consistent with the product objective, and document material decisions.

The application should ultimately combine three qualities:

- The immediacy of Notepad.
- The convenience of a modern chat input box.
- Strong local privacy and security defaults.

Start with the clipboard interoperability spike, then proceed with the smallest viable implementation.
