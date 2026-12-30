# Pip Desktop

A standalone, local focus timer for **Windows and macOS**. The bird walks on the browser tab bar. No extension, browser restart or separate companion is needed. This repository contains the **desktop app only**, not the older browser extension.

**Development preview · not a public release.** The current source targets **0.4.1-dev**. Only desktop Brave and Google Chrome have adapters. They still need real-machine verification. Other browsers are on the [roadmap](ROADMAP.md), not in this build. See [privacy and permissions](PRIVACY.md) and [change history](CHANGELOG.md).

## First run

1. If you used the older Pip extension, switch it off to avoid two timers. Start Pip explicitly. Use a normal horizontal tab bar and a disposable feed for testing.
2. Choose a feed, a limit and **Nudge only**. Click **Start Pip**. The last eight seconds are part of the time limit. This app counts focused time, not scrolling. Focus the page, not the address bar.
3. On Windows, use the notification-area icon; on macOS, use the Pip menu. Settings pauses monitoring. Snooze clears progress for five minutes. Quit stops the app. The Mac version needs Accessibility approval.
4. **Close tab** can discard unsaved work. In the development version you must select it again after quitting. Choose it only for disposable content, keep another tab in the window, and verify the walk before relying on closing. Private windows can be included.

## Original import and Git workflow

The starting archive is the desktop 0.4.0 source. Its SHA-256 is `2f905552f111d49c9ec83a80246534da02d66395ec6a878f15ebf23b5fde2b6e`. The original [build notes](Source.md) describe only that baseline. Build products, local settings, traces and signing material do not belong in history.

**One-time initial checkout only:** if Git still says **No commits yet** and the original import is staged, use the commands below from the repository root. Do **not** stage all, use `-a`, or discard the unstaged work first. The original 25 files plus two Git configuration files form the initial snapshot. The revised application and these notes are separate, uncommitted work.

```sh
git status --short
git diff --cached --stat
git write-tree
```

The original staged tree is `2cd0287af8c2269b741553638851d6a5543b7e94`. Only if the staged snapshot is the one you intend to record:

```sh
git commit -m "Import Pip Desktop v0.4.0"
git tag -a v0.4.0 -m "Original standalone preview"
git status --short
```

Review the development changes with `git diff` and the new documentation separately. You can then create a work branch (`git switch -c work/0.4.1`), stage the changes you approve and commit them. Do not tag v0.4.1 until the release checks pass. Nothing here creates a remote or pushes a commit.

**Every later version:** keep one repository, not duplicate directories. Start a branch from main, make small reviewable commits, update the changelog and version metadata, run the tests, merge reviewed changes, then make one annotated tag per release. Build a clean checkout of that tag. Never move an old tag. Keep private keys and distributable packages outside source control. Add a license and a security contact before sharing the repository publicly.

## Check or rebuild the development source

- **Windows:** Windows PowerShell, 64-bit Windows 10/11 and .NET Framework 4.8. From this directory, run `./BuildWindows.ps1 -CheckOnly` for a local compile, version-consistency check and offline tests. This does not install Pip, inspect a browser or require WiX. To package, provide `-WixBin` and the path to the WiX 3.14.1 binaries instead. Outputs are ignored by Git. Do not bypass organization execution policies.
- **Mac:** run `./BuildMac.sh` on a Mac with Apple Command Line Tools. This builds a universal app with a local ad-hoc signature, not an Apple-notarized public download. A successful cross-compile is not a substitute for native tests. The cross-reference declarations are only for the Windows-hosted link check; the Mac build uses Apple SDK headers.
- **Version bump:** keep the Windows assembly and product versions, installer product, and Mac short version aligned. Increment the Mac build number. Mark development builds explicitly; remove the development suffix only for a release after review. The check script rejects mismatched versions.

## Project map

Shared feed expressions and artwork live in `source/Shared`. Native implementations are in `source/Windows` and `source/Mac`; offline regression checks are in `source/Tests`. Each OS owns its own input, timing and rendering code, so both need distinct release verification. The [roadmap](ROADMAP.md) defines required compatibility, performance and release tests.
