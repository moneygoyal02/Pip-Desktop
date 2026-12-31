# Contributing to Pip Desktop

Small fixes, test cases and documentation are welcome. Read [Privacy](PRIVACY.md) before changing what the app reads. If a change concerns unauthorized access or a wrong-tab close, use the [private reporting process](SECURITY.md), not a public pull request.

## A reviewable change

- Work on a short-lived branch from the reviewed base. Keep an adapter, behavior change and corresponding tests together. Explain what a user will notice and how to verify it. Note untested platforms explicitly.
- Keep normal use offline. No analytics, account, startup service, page-content capture or silent expansion of permissions. Inspect a browser only after consent and an explicit start. If an action cannot be verified, pause or remind. Never close via pointer coordinates, a window control or a keyboard shortcut.
- Use synthetic test addresses and disposable tabs. Never commit user settings, real browsing data, raw traces, screenshots of accounts, build products, signing material or credentials. Review untracked files as well as the diff. Submit only work you can license under [GPL-3.0-only](LICENSE); retain notices and identify third-party sources and terms.
- Keep shared feed expressions and artwork in `source/Shared`, the C# / WPF app in `source/Windows`, the Objective-C / AppKit app in `source/Mac`, and offline tests in `source/Tests`. The declarations in `cross-reference` are for link checks only. Native Mac builds use the Apple SDK.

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

Packages go into `release/`. Use separate clean build directories for each revision.

## Tests

Windows `-CheckOnly` compiles the app and runs offline checks without WiX. The packaging path runs those tests too, then extracts the MSI and compares the program, license and privacy text byte for byte. The per-user ICE91 notice is expected. The Mac script runs the Objective-C tests on the host, builds Intel and Apple silicon slices, verifies the local signature and rechecks the unpacked archive. Do not treat one OS as evidence for the other.

For a browser or permissions change, report OS and browser versions, language, layout, display scale, tested modes and any missing coverage. Use disposable profiles on both platforms. These are manual checks, not claims about the current build:

- **Consent:** decline, quit and reopen. Allow checks, quit before starting, and reopen again. Neither choice should start monitoring. Test Back, save failures, scope changes, revocation during a walk, denied system access and About while paused. No stale action should survive revocation.
- **Windows and feeds:** try Brave and Chrome in regular, private, guest and unrecognized windows. Check hidden toolbar indicators and unfamiliar languages. Test the default and explicitly widened scope separately. Switch between enabled, disabled and unrelated feeds; test two windows and a background tab.
- **Continuity:** use 15-second reminders first. Switch from the Instagram feed to a profile, Story and Highlight, advance Stories and return. Test the same transitions near the deadline. A second tab should have its own timer. A screenshot overlay, focus loss or sleep should interrupt, not spend unattended time. Check that repeated tab changes do not stall the clock at nine seconds.
- **Closing:** save all work. In a disposable profile, explicitly opt in for one launch. Test moving, narrowing, pinning or removing another tab during the walk. Test the last tab, a draft/reply, a dialog, a changed address, lost focus during the final check and a failed close. Expect no guessed action or retry. Test multiple reminder cycles, snooze, pause, resume and relaunch.
- **Displays and lifecycle:** check clipping, multiple monitors, scale changes, minimizing, full screen, CPU while paused, long sessions, upgrades, clean uninstall and rollback. Verify a fresh warning after an interruption. Use the [full regression and efficiency matrix](ROADMAP.md) before broadening browser support.

### Windows resource test

The [README figures](README.md#windows-resource-use) come from three fresh starts of an instrumented build of [v0.4.5-preview.1](https://github.com/moneygoyal02/Pip-Desktop/releases/tag/v0.4.5-preview.1), not the installed app. The test laptop ran Windows 11 x64 with 16 logical processors and 125% display scaling.

- **Workload:** A disposable Brave profile had two local tabs. The test simulated focus and feed addresses, but used Pip’s real toolbar and tab reads, timer and animation. Settings stayed in memory and tab closing was disabled.
- **Timing:** After warm-up in each state, we sampled about 15 seconds with settings open, 17 seconds on an unrelated tab and 31 seconds with **Nudge only** set to 15 seconds. Each final interval included two complete reminders.
- **RAM:** An external sampler checked Pip’s Windows working set about every 430 ms. Each figure is the median of the three run medians. The total includes private RAM and shared pages, so don’t add the columns.
- **CPU:** We divided Pip’s accumulated processor time by the total elapsed time for each state across runs and normalized to all 16 logical processors. “Not detected” means no measurable change in that counter, not zero power use.

For a battery estimate, repeat matched unplugged runs with Pip off and on. Keep the workload, brightness and power settings the same. Report the difference in discharge rates and the variation across runs, not the laptop’s total drain as Pip’s usage.

### Website and feedback

The static project site publishes from `main` → `/docs` in GitHub Pages. Serve that folder over local HTTP for a browser check. The illustrated tab demo is self-contained; it must never connect to a real browser tab, install an extension or send analytics. Site hosting and download requests are handled by GitHub, separately from the desktop app.

- For a new public preview, update the homepage and README links only after checking the published release assets and signing status. Do not silently point users at a workflow artifact. Keep the previous public links until the new release is available.
- Check both demo modes, replay, reduced motion and narrow screens. Keep the readable guide in sync with the video. The guide uses the project’s own art, product panels, an illustrated install and tab sequence, and original instrumental music.
- [Public preview feedback](https://github.com/moneygoyal02/Pip-Desktop/issues/new?template=preview-feedback.yml) is for nonsensitive feedback only. Never ask for browsing history, an account screenshot or a raw trace. Use the [private reporting process](SECURITY.md#report-privately) for safety issues.

## Preparing a preview (maintainers)

1. Before public access, review rights to all code and artwork, the **full Git history** for private material, notices and author attribution. Enable and test GitHub private vulnerability reporting and verify the link in the security policy. Require MFA for maintainers, protect the default branch and version tags, and require independent review of workflow and build changes. Keep action references pinned to full upstream commit IDs. Verify tool hashes against the official release when updating them.
2. Choose a new `MAJOR.MINOR.PATCH-preview.N` in `VERSION`. Align Windows assembly, file and informational versions, the WiX product version, and Mac `PipVersion` and `CFBundleShortVersionString`. Increment `CFBundleVersion`. **Every newly distributed MSI needs a higher numeric product version**; a suffix alone does not distinguish upgrades. Update the changelog, privacy scope, documentation and any screenshots. Commit the reviewed changes before packaging.
3. In a clean checkout, run the native builds. The [Preview builds workflow](.github/workflows/preview.yml) runs on pushes, pull requests and manual dispatch. Ordinary runs have read-only repository access. The native packages are intermediates, not public releases. The assembly job requires both platforms and bundles corresponding source from Git and a SHA-256 manifest. Download and check the combined `preview-<commit>` artifact; do not distribute loose build intermediates.
4. For local review, use Git and Python 3.10+ with only the standard library. Put the same revision’s native packages in `release/`, then run `python3 tools/prepare_preview.py`. With only an inspected Windows MSI, use `python tools/prepare_preview.py --windows-only` instead. That is a separate local check, **not** a release. Use fresh build folders for separate runs. The tool never overwrites an archive or checksum file. It checks the source ZIP against the checkout; it cannot establish the origin of an arbitrary installer.
5. After review and a merge to the default branch, an authorized maintainer may create and push a new **annotated** tag named `v` followed by the full `VERSION` at the approved commit. Never move tags. The workflow must already be on the default branch. For a draft only, manually dispatch **Preview builds** at that tag with `draft` set to true. With GitHub CLI, use `gh workflow run preview.yml --ref <existing-annotated-tag> -f draft=true`, replacing the placeholder. A push, including a tag push, cannot create a release. Only the manual draft job gets repository write access; it does not run checked-out code.
6. Inspect the unpublished draft, tag target, source, tests, platform limitations and notes. Verify each file against the manifest. On Linux use `sha256sum --check` with the manifest, on Mac `shasum -a 256 -c`, or compare each Windows `Get-FileHash -Algorithm SHA256` result. Keep the reviewed source, license, build scripts and checksum manifest available alongside the exact binaries. A hash is not proof of authorship. Publication is a separate human decision.

### Signing is a separate gate

This workflow does **not** use signing credentials. Do not call these packages trusted or notarized. Follow the [code signing policy](SECURITY.md#code-signing-policy). Before using a publisher identity, confirm the listed roles, require MFA and manual authorization, and test clean installations. Consider the [SignPath Foundation terms](https://signpath.org/terms.html) only after the project has a public track record and meets its requirements. Do not claim participation or display attribution before acceptance. Apple Developer ID signing and notarization require a separate process. If any bytes change during signing or stapling, validate the final packages and generate **new checksums from those final bytes** before distribution.

### History

The `v0.4.0` import is historical. Its original source archive had SHA-256 `2f905552f111d49c9ec83a80246534da02d66395ec6a878f15ebf23b5fde2b6e`. [Original notes](Source.md) apply to that baseline, not the latest preview.
