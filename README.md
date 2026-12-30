# Pip Desktop

**A little bird that walks across your browser tabs when it’s time for a break.**

Pick a feed and a time limit. Pip counts time on that feed while the tab is in front, not how often you scroll. By default, the bird takes a walk and leaves the tab open. If you choose **Close tab**, Pip can press the selected tab’s own close button after a visible warning.

**Development preview · 0.4.5-preview.1** · [GPLv3 only](LICENSE) · [Privacy](PRIVACY.md) · [Security](SECURITY.md) · [Changes](CHANGELOG.md)

![Pip Desktop on Windows: first-run permission, a 15-second reminder for Instagram and the privacy controls](docs/preview.png)

*Windows settings, rendered from the native app with example choices. No browser profile or account needed.*

## What works in this preview

| | Scope |
|---|---|
| Desktop | Windows 10/11 (64-bit, .NET Framework 4.8) and a universal macOS target (11+, Intel and Apple silicon). Native Mac verification is still pending. |
| Browsers | Brave and Google Chrome with a visible, horizontal tab bar. Not every browser version, layout or language exposes the controls Pip needs. [Other browsers are planned](ROADMAP.md), not supported today. |
| Feeds | Selected viewing pages on Instagram, TikTok, YouTube Shorts, Reddit and X. This is not a block on whole domains. |
| Runtime | No browser extension, sign-in, telemetry, startup service or screenshot capture. Settings stay on your device. The app does not save browsing history. |

This is source for testing, **not a publisher-signed release**. Keep OS protections enabled. Start with disposable tabs, not important work.

## Try a reminder

1. Quit any previous Pip app and switch off the earlier browser extension. Build from source below. Open Pip and read the one-time request for local address checks. **Allow checks** and **Not now** are both remembered. Neither starts the timer. macOS also requires separate Accessibility permission.
2. Enable Instagram, choose **15 seconds** and **Nudge only**, then press **Start Pip**. Return focus to the feed, not the address bar. On a supported tab, the walk uses the final eight seconds of the limit.
3. Open a profile, Story or Highlight in the same Instagram tab. The countdown should continue. A second tab has a separate visit. Messages, Story creation and unrecognized pages are not timed as viewing a feed.
4. Use the tray or menu bar to pause, snooze for five minutes, review **Privacy** or quit. **Turn off checks** withdraws the saved permission. Changing access clears the countdown and restores reminder mode.

**Before allowing a close:** save drafts and keep another visible tab in that window. Closing is opt-in on each launch. A detected editor, a missing button or an unstable tab can turn the walk into a reminder. Final checks can add a short delay. They cannot eliminate every race or detect every draft. Pip does not send a close shortcut or click guessed coordinates.

## Privacy and troubleshooting

While running, Pip uses OS accessibility interfaces to classify the active address in supported windows, **even on sites that aren’t on your list**. It keeps visit progress in memory. The default looks for evidence of a regular window; private-window detection is imperfect. **Pause or quit for sensitive browsing.** [What Pip can read and how to remove it](PRIVACY.md).

- **Window skipped?** Check the tray or menu. A hidden Brave Rewards button, a different Chrome profile label or an unfamiliar language can hide the regular-window marker. The optional **Include private and unknown windows** broadens access to Incognito and private windows too. It is not required for normal use.
- **Walk paused?** Bring the whole tab strip into view, dismiss overlays and return focus to the page. A new visible warning is required after an interruption. A detected edit can keep the visit reminder-only after you leave the field.
- **Unexpected close or access?** Quit the build and [report it privately](SECURITY.md). Do not post real addresses, screenshots or browser logs.

## Build and test

Use a clean source checkout. The scripts build locally; they do not install Pip, launch a browser or prompt for browser access.

**Windows** — Windows PowerShell and .NET Framework 4.8. To compile the local app and run the offline checks without packaging:

```powershell
.\BuildWindows.ps1 -CheckOnly
```

Run the resulting `Pip.exe` if you want to test it. To also make and inspect a per-user MSI, use the [WiX 3.14.1 binaries](https://github.com/wixtoolset/wix3/releases/tag/wix3141rtm) and point `-WixBin` at the extracted tools outside the checkout. The example uses a sibling directory. The [workflow](.github/workflows/preview.yml) pins the archive checksum.

```powershell
.\BuildWindows.ps1 -WixBin (Resolve-Path ..\wix314).Path
```

**macOS** — use a Mac with Apple Command Line Tools. This runs the native policy checks, builds for both architectures and checks the archived app. A cross-compile is not a native test.

```bash
bash ./BuildMac.sh
```

Packages go into `release/`. See [Contributing](CONTRIBUTING.md) for browser tests, how to generate the matching source ZIP and checksums, and the review required before release.

## Code signing policy

The Windows executable and MSI are **unsigned**. The Mac build uses a local **ad-hoc** signature, not Developer ID or Apple notarization. A SHA-256 checksum can detect a file change; it does not identify the publisher. Never disable OS protections to run a preview.

Contributors propose changes. The repository owner or designated maintainers review the source, build inputs, permissions and test results before any distribution. CI does not hold publisher keys, sign as a publisher or publish releases. A maintainer can request an **unpublished draft** for a matching, existing annotated tag. Future trusted signing requires separate approval and verification on clean machines. No signing service or platform vendor endorses this preview.

## License

Copyright © 2026 Pip Desktop contributors. Unless noted otherwise, the project’s code, original artwork and documentation are available under the **GNU General Public License, version 3 only** (`GPL-3.0-only`), without warranty. See [the full terms](LICENSE) or **About Pip and license** in the app. You may use, modify and redistribute Pip under those terms. When distributing binaries, make the corresponding source available as required by the GPL. Third-party trademarks, operating systems and build tools belong to their respective owners.
