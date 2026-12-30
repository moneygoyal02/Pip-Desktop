# Pip Desktop: privacy and permissions

This note describes the **0.4.1 development source**, not an independent audit or a promise about future versions. It is not a browser extension.

## What the app reads

- Nothing is timed until you acknowledge local address checks and choose **Start Pip**. The acknowledgement is not persisted across launches. While running, Pip checks which application is in front. For a recognized, focused Brave or Chrome window it uses the operating system’s accessibility interfaces to find the displayed browser address, tab selection, control roles and screen positions. It must inspect an address to decide whether it matches a selected feed, even when it turns out not to match.
- **Private/incognito windows may be included.** The current interfaces do not reliably distinguish them. Pause or quit Pip before private browsing. Disabling one feed prevents timing on that feed; it does not shield the address bar from classification.
- Controls and focus roles are used to avoid acting while editing. The application does not deliberately collect page text, field contents, credentials, clipboard contents, screenshots, microphone input or keystrokes. It does not need Screen Recording, Input Monitoring, a browser debugging port or a browser extension.
- On Windows this uses UI Automation and, on some Chrome versions, Microsoft Active Accessibility and IAccessible2 at normal user privileges. The older Chrome compatibility path uses the address field label and close-button label, not page text or tab titles. On Mac, Accessibility is powerful: it allows reading and controlling interfaces beyond this use case. Approve it only for a build you trust. If permission is denied or revoked, use settings or quit; no simulated clicks substitute for the missing permission.

## What stays on the device

- The app saves the time limit and enabled feeds. Windows writes user-local preferences. Mac uses local application preferences. Closing is opt-in for this process, not restored on relaunch. The old Mac preference is removed on Start, and older Windows preferences are migrated to reminder mode when saved.
- Active addresses are used transiently for matching and final verification. Timer records use tab identities in memory, not a browsing-history file. There are at most 128 session records. Open settings to pause without discarding progress. Snooze or quit to clear timer progress. A previously requested inspection may finish during a pause; outdated results are ignored.
- The desktop runtime has no account, telemetry, advertising, analytics SDK, cloud sync, remote configuration or app-owned update service. It is designed to function offline. OS security checks, browser traffic and developer build downloads are separate. Do not attach unredacted system traces or screenshots to bug reports.

## What can change

**Nudge only** does not request a tab close. **Close tab** can press the selected tab’s own native close control after a visible warning, when the identity and safety checks agree. A missing or ambiguous close button is not permission to simulate a click. Pip does not use a keyboard shortcut, pointer movement or window-close button as a fallback.

No accessibility client can reliably identify every draft, private context, dialog or last-moment UI change. Unsaved text can be lost. Keep reminder mode for important work. If a wrong tab ever closes, quit Pip, stop using that build and report only the operating system, browser version and a reproduction using test pages.

## Stop and remove

Use the Windows tray icon or the Mac menu-bar item to pause, snooze or quit. There is no background service or automatic sign-in launch. For a packaged build, quit before uninstalling in Windows Settings. On Mac, revoke the app’s Accessibility permission in System Settings and remove the app. Local preferences can remain after a manual removal. The older extension and its optional helper are separate products, not installed by this desktop repo.
