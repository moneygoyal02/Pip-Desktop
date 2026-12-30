# Pip Desktop

A standalone, local focus timer for **Windows and macOS**. The bird walks on the browser tab bar. No extension, browser restart or separate companion is needed. This repository contains the **desktop app only**, not the older browser extension.

**Development preview · not a public release.** The current source targets **0.4.1-dev**. Only desktop Brave and Google Chrome have adapters. They still need real-machine verification. Other browsers are on the [roadmap](ROADMAP.md), not in this build. See [privacy and permissions](PRIVACY.md) and [change history](CHANGELOG.md).

## First run

1. If you used the older Pip extension, switch it off to avoid two timers. Start Pip explicitly. Use a normal horizontal tab bar and a disposable feed for testing.
2. Choose a feed, a limit and **Nudge only**. Review the address-check scope, including private windows. If you agree, check the box and click **Start Pip**. The last eight seconds are part of the time limit. This app counts focused time, not scrolling. Focus the page, not the address bar.
3. On Windows, use the notification-area icon; on macOS, use the Pip menu. Settings pauses monitoring. Snooze clears progress for five minutes. Quit stops the app. The Mac version needs Accessibility approval.
4. **Close tab** can discard unsaved work. In the development version you must select it again after quitting. Choose it only for disposable content, keep another tab in the window, and verify the walk before relying on closing. Private windows can be included.

## Original import and Git workflow

The starting archive is the desktop 0.4.0 source. Its SHA-256 is `2f905552f111d49c9ec83a80246534da02d66395ec6a878f15ebf23b5fde2b6e`. The original [build notes](Source.md) describe only that baseline. Build products, local settings, traces and signing material do not belong in history.

The initial import is tagged `v0.4.0`. Keep that tag unchanged. The current development branch is `work/0.4.1`. Use `git status --short` to review new files as well as edits. Test and commit reviewed changes before releasing; do not include installer output, local profiles or secrets.

**Every later version:** keep one repository, not duplicate directories. Start a branch from main, make small reviewable commits, update the changelog and version metadata, run the tests, merge reviewed changes, then make one annotated tag per release. Build a clean checkout of that tag. Never move an old tag. Keep private keys and distributable packages outside source control. Add a license and a security contact before sharing the repository publicly.

## Check or rebuild the development source

- **Windows:** Windows PowerShell, 64-bit Windows 10/11 and .NET Framework 4.8. From this directory, run `./BuildWindows.ps1 -CheckOnly` for a local compile, version-consistency check and offline tests. This does not install Pip, inspect a browser or require WiX. To package, provide `-WixBin` and the path to the WiX 3.14.1 binaries instead. Outputs are ignored by Git. Do not bypass organization execution policies.
- **Mac:** run `./BuildMac.sh` on a Mac with Apple Command Line Tools. This builds a universal app with a local ad-hoc signature, not an Apple-notarized public download. A successful cross-compile is not a substitute for native tests. The cross-reference declarations are only for the Windows-hosted link check; the Mac build uses Apple SDK headers.
- **Version bump:** keep the Windows assembly and product versions, installer product, and Mac short version aligned. Increment the Mac build number. Mark development builds explicitly; remove the development suffix only for a release after review. The check script rejects mismatched versions.

## Windows preview smoke test

- Use an ordinary horizontal tab bar with two disposable tabs. Start in reminder mode first. Test a 15-second limit, including changing Instagram profiles with five seconds left. The counter must not go back to 15.
- Then test voluntary Close mode with saved work only. Switching to a message thread should cancel closing. A screenshot overlay that takes focus should interrupt the walk without spending the rest of the time. A late resume needs at least four seconds of visible warning.
- The compatibility path for older Windows Chrome builds requires an English address-bar label and stable IAccessible2 IDs. A missing native close button, narrow/pinned tab or unsupported language can prevent closure. If the UI is unfamiliar, keep Nudge only. No browser flags are required.
- This preview is not publisher-signed. The universal Mac payload has only a development signature and has not been tested on Mac hardware. Keep OS security checks enabled.

## Project map

Shared feed expressions and artwork live in `source/Shared`. Native implementations are in `source/Windows` and `source/Mac`; offline regression checks are in `source/Tests`. Each OS owns its own input, timing and rendering code, so both need distinct release verification. The [roadmap](ROADMAP.md) defines required compatibility, performance and release tests.
