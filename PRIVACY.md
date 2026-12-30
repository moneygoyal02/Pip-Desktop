# Pip Desktop: privacy and permissions

This note describes the **0.4.5-preview.1 desktop build**, not an independent audit or a promise about future versions. It is not a browser extension.

## Your choice

- Pip asks once about local address checks on first use or when upgrading from a version without a saved choice. Only **Allow checks** grants permission. **Not now** leaves checks off. Both are saved locally. Nothing is monitored until you explicitly start Pip, even with a remembered choice.
- Open **Privacy** from the timer or tray/menu to review access. Opening settings pauses checks; **Back** discards unsaved edits. **Turn off checks** revokes the saved choice. Changing scope cancels pending work, clears progress and switches to Nudge only. If a save error appears, checks remain off for that session; retry to replace the prior saved choice. macOS Accessibility is a separate operating-system permission.
- **Include private and unknown windows** starts off. Pip looks for native toolbar indicators of a regular window before asking for the address. Missing markers or recognized private indicators cause a skip. This preview looks for the Brave Rewards control or an English Chrome profile marker. Private mode has no uniform, guaranteed signal. Some normal windows may be missed and some private windows might look ordinary. **Pause or quit Pip for sensitive browsing.** No private-mode guarantee is made.
- Turning that option on and saving permits address checks in all otherwise supported windows, including private and Incognito windows. This is not permission to close tabs. Switch it off and save to narrow coverage again.

## What the app reads

- While running, Pip checks which app is in front. For supported Brave or Chrome windows it examines window and toolbar controls using OS accessibility interfaces. Depending on scope, it can request the displayed address, tab selection, control roles and positions. It has to classify the address even when it turns out not to match. Disabling a feed prevents timing that feed, not address classification.
- Controls and focus roles are used to avoid acting while editing. For eligible Instagram Stories, Highlights, posts and Reels, Pip can recognize a viewer embedded in the page using its address and the roles of the focused control and its parents. For rich-text controls, Pip checks editing or read-only capabilities, not text ranges or their values. It does not need media or replies. The application does not deliberately collect page text, field contents, credentials, clipboard contents, screenshots, microphone input or keystrokes. It does not need Screen Recording, Input Monitoring, a browser debugging port or a browser extension.
- On Windows this uses UI Automation and, on some Chrome versions, Microsoft Active Accessibility and IAccessible2 at normal user privileges. The older Chrome compatibility path uses the address field label, close-button label, control IDs, editability flags and the dialog’s semantic role where available, not page text or tab titles. On Mac, Accessibility is powerful: it allows reading and controlling interfaces beyond this use case. Approve it only for a build you trust. If permission is denied or revoked, use settings or quit; no simulated clicks substitute for the missing permission.

## What stays on the device

- The app saves the time limit, enabled feeds and your versioned address-check choice (off, regular by default, or all supported windows). Windows writes user-local preferences. Mac uses local application preferences. Closing is opt-in for this process, not restored on relaunch. The old Mac preference is removed on Start, and older Windows preferences are migrated to reminder mode when saved.
- Active addresses are used transiently for matching and final verification. Timer records use tab identities in memory, not a browsing-history file. There are at most 128 visit records. They can include a reminder-only flag after Pip detects editing or attempts a close. A snooze or change of timer settings resets elapsed time, not that protection. Leaving the selected feed, changing permission scope, quitting or eviction at the record limit can remove a visit. Open settings to pause without discarding progress. A previously requested inspection may finish during a pause; outdated results are ignored.
- The desktop runtime has no account, telemetry, advertising, analytics SDK, cloud sync, remote configuration or app-owned update service. It is designed to function offline. OS security checks, browser traffic and developer build downloads are separate. Do not attach unredacted system traces or screenshots to bug reports.

## What can change

**Nudge only** does not look up the close button or request a tab close. In Close mode, Pip checks the identity and position of another tab without reading its address or title. This is an extra check against closing the last tab, not permission to interact with the other tab. **Close tab** can press the selected tab’s own native close control after a visible warning, when the identity and safety checks agree. A missing or ambiguous close button is not permission to simulate a click. Pip does not use a keyboard shortcut, pointer movement or window-close button as a fallback.

No accessibility client can reliably identify every draft, private context, dialog or last-moment UI change. Unsaved text can be lost. Keep reminder mode for important work. If a wrong tab ever closes, quit Pip and stop using that build. Use the [private reporting instructions](SECURITY.md) in the project security policy. Describe the operating system, browser version and a reproduction using test pages only.

## Building and downloading

The packaged license and privacy text are local. Opening **About Pip and license** pauses a running timer and does not open a website. If you download a build or report an issue on GitHub, GitHub processes that interaction under its own policies. GitHub Actions builds the preview from the repository, not from your browser profile. Maintainers should publish only the reviewed packages, corresponding source and checksums, never private test profiles or raw traces.

## Stop and remove

Use **Privacy → Turn off checks** to withdraw consent, or use the Windows tray icon or the Mac menu-bar item to pause, snooze or quit. There is no background service or automatic sign-in launch. For a packaged build, quit before uninstalling in Windows Settings. On Mac, revoke the app’s Accessibility permission in System Settings and remove the app. Local preferences can remain after a manual removal. The older extension and its optional helper are separate products, not installed by this desktop repo.
