# Pip Desktop

A standalone, local focus timer for **Windows and macOS**. The bird walks on the browser tab bar. No extension, browser restart or separate companion is needed. This repository contains the **desktop app only**, not the older browser extension.

**Development preview · not a public release.** The current source targets **0.4.4-dev**. Only desktop Brave and Google Chrome have adapters. They still need real-machine verification. Other browsers are on the [roadmap](ROADMAP.md), not in this build. See [privacy and permissions](PRIVACY.md) and [change history](CHANGELOG.md).

## First run

1. Quit any older desktop version and switch off the old Pip extension. Install and launch Pip. Pip asks once about local address checks if you have not saved a choice yet. Neither choice starts monitoring.
2. **Allow checks** remembers your choice locally. **Not now** is remembered too. If you decline, **Review privacy** takes you back to the controls. The main timer has no consent checkbox.
3. Select a feed, a limit and **Nudge only**. Press **Start Pip**, then focus the page rather than the address bar. Use disposable tabs in a normal horizontal strip. Pip counts focused time, not scrolling. The last eight seconds are part of the limit. macOS also requires separate system Accessibility approval.
4. Open **Privacy** from the app or tray/menu to pause and change permissions. **Turn off checks** stops access. Changing scope clears the current timer and returns to Nudge only. To continue, press **Start** or **Resume** yourself. Snooze clears progress for five minutes. Quit stops Pip.
5. **Close tab** can discard unsaved work. Select it separately each time you launch. Use only disposable content and keep another visible tab in that window. The selected limit includes the walk. Allow a short extra moment for safety checks at the end.

### Instagram Stories

On the same tab, switching from the feed or a profile to a Story, advancing to another account’s Story, and viewing a Highlight all use the same Instagram countdown. Opening another tab starts a separate timer. A recognized reply editor pauses timing and prevents an automatic close for that visit. Direct messages and Story creation are not viewing routes. If the browser hides its tab strip or Pip cannot verify the active controls, it will not guess where to click.

### When Pip waits or switches to a reminder

- A timer follows a tab, not the number of tabs. If the close button or a neighboring tab moves near the end, Pip requires a new visible warning. Repeated changes during the walk lead to a reminder, rather than a frozen counter or a guessed action. If the countdown cannot fit on screen, move the whole tab into view.
- A detected editor pauses timing. After focus leaves, the visit stays reminder-only, even across repeated walks and snoozing. A cancelled or uncertain close attempt also leaves that visit in reminder mode. A fresh visit after leaving the selected feed is separate. This is a safety measure, not a draft detector: save work first.
- Check the Windows tray tooltip or Mac menu for **Nudge: last tab**, **Nudge: draft protected**, **Nudge: no retry** or another short reason. In Close mode, Pip waits about 0.4 seconds at the end so a disappearing tab can leave the browser’s control tree. It then requires another distinct, stable tab and freshly verifies the exact selected tab, address, focus, and button. This does not make browser changes atomic.

### If a window is skipped

By default, Pip looks for a positive regular-window toolbar marker before requesting the active address. **This is best effort, not a guarantee.** Some private windows may look ordinary; some regular windows have no supported marker. A hidden Brave Rewards button, a different Chrome profile label, language or browser version can cause **Window skipped · see Privacy**. Pause or quit for sensitive browsing.

If you understand the wider access, enable **Privacy → Include private and unknown windows → Save choices**, then start or resume. This includes private and Incognito windows; it does not enable other browsers or bypass safety checks. See [Privacy](PRIVACY.md) for what is accessed.

## Original import and Git workflow

The starting archive is the desktop 0.4.0 source. Its SHA-256 is `2f905552f111d49c9ec83a80246534da02d66395ec6a878f15ebf23b5fde2b6e`. The original [build notes](Source.md) describe only that baseline. Build products, local settings, traces and signing material do not belong in history.

The initial import is tagged `v0.4.0`. Keep that tag unchanged. The `work/0.4.2` privacy preview builds on `work/0.4.1` while that earlier version awaits review. Use `git status --short` to review new files as well as edits. Test and commit reviewed changes before releasing; do not include installer output, local profiles or secrets.

**Every later version:** keep one repository, not duplicate directories. Start a branch from main, make small reviewable commits, update the changelog and version metadata, run the tests, merge reviewed changes, then make one annotated tag per release. Build a clean checkout of that tag. Never move an old tag. Keep private keys and distributable packages outside source control. Add a license and a security contact before sharing the repository publicly.

## Check or rebuild the development source

- **Windows:** Windows PowerShell, 64-bit Windows 10/11 and .NET Framework 4.8. From this directory, run `./BuildWindows.ps1 -CheckOnly` for a local compile, version-consistency check and offline tests. This does not install Pip, inspect a browser or require WiX. To package, provide `-WixBin` and the path to the WiX 3.14.1 binaries instead. Outputs are ignored by Git. Do not bypass organization execution policies.
- **Mac:** run `./BuildMac.sh` on a Mac with Apple Command Line Tools. This builds a universal app with a local ad-hoc signature, not an Apple-notarized public download. A successful cross-compile is not a substitute for native tests. The cross-reference declarations are only for the Windows-hosted link check; the Mac build uses Apple SDK headers.
- **Version bump:** keep the Windows assembly and product versions, installer product, and Mac short version aligned. Increment the Mac build number. Mark development builds explicitly; remove the development suffix only for a release after review. The check script rejects mismatched versions.

## Windows preview smoke test

- Decline onboarding, quit, and reopen. Confirm Pip is off, not asking again. In Privacy, allow checks and quit before starting. Reopen: the timer should be ready but not running, with private access off. Try Back after toggling the option: it must discard the edit. Turning off checks must cancel any walk and prevent Resume from timing a tab.
- Use an ordinary horizontal tab bar with two disposable tabs. Start in reminder mode first. Test a 15-second limit, including changing Instagram profiles with five seconds left. The counter must not go back to 15.
- Repeat with Instagram Stories. Open a Story after five seconds on the feed, advance to the next Story, switch accounts in the viewer, and go back. The elapsed time should still count. Also test Highlights, a reply field, a second Story tab, and a change during the final close check. Never close an unverified target.
- While a timer runs, open and close a neighboring disposable tab several times. The counter must not freeze at nine seconds. With two tabs, remove the other one as the walk finishes. Pip must not close the remaining tab. Also test moving a window off-screen, changing monitor scale, and leaving a contenteditable reply field focused or unfocused for several reminder cycles.
- Then test voluntary Close mode with saved work only. Switching to a message thread should cancel closing. A screenshot overlay that takes focus should interrupt the walk without spending the rest of the time. A late resume needs at least four seconds of visible warning.
- The compatibility path for older Windows Chrome builds requires an English address-bar label and stable IAccessible2 IDs. Embedded viewers also need unambiguous dialog and editing metadata; unfamiliar roles or localizations can pause the timer. A missing native close button, narrow/pinned tab or unsupported language can prevent closure. If the UI is unfamiliar, keep Nudge only. No browser flags are required.
- This preview is not publisher-signed. The universal Mac payload has only a development signature and has not been tested on Mac hardware. Keep OS security checks enabled.

## Project map

Shared feed expressions and artwork live in `source/Shared`. Native implementations are in `source/Windows` and `source/Mac`; offline regression checks are in `source/Tests`. Each OS owns its own input, timing and rendering code, so both need distinct release verification. The [roadmap](ROADMAP.md) defines required compatibility, performance and release tests.
