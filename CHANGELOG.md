# Pip Desktop changes

## Unreleased · 0.4.3-dev

- Count Instagram Stories and Highlights as Instagram viewing. Keep the same timer when the selected tab moves between the feed, a profile and successive Stories. Ignore links to Stories in other pages’ queries and continue to exclude direct messages, upload and edit routes.
- Recognize a Story viewer that the browser exposes as a dialog inside the page. Keep the native window and editing checks, and compare the dialog state as well as the address and tab before closing. No new permissions or saved data.

### Development verification

- 216 Windows checks passed. The previous rules failed the Story regression. The executable extracted from the per-user installer matched the compiled build; no installation or upgrade was run.
- In disposable Windows Brave 159 and Chrome 139 profiles with local test pages, the countdown survived five same-tab navigation steps including a Highlight. The selected test tab closed at 15.25 s and 15.30 s respectively; the other tab remained. A separate focused reply check blocked closing. The harness supplied the test window and focused UI elements. Live Instagram, actual foreground behavior and overlay visibility still require manual testing.
- Cross-compiled for Intel and Apple silicon and checked local ad-hoc code and resource hashes. No native Mac runtime test, publisher signature or notarization.

## Previous development preview · 0.4.2-dev

- Ask once for local address checks and remember both acceptance and refusal. Removed the repeating checkbox from the timer. Added Privacy to the timer and tray/menu with revocation, an optional broader scope and a way back without saving. Start is always explicit. Upgrading from older preferences does not grant consent.
- Check native toolbar markers before requesting a window’s address. Skip unknown windows by default and explain the possibility of both missed and misidentified windows. The broader option explicitly includes private windows. No new browser family.
- Discard queued work, timer state and the session close choice on scope changes. Check the session generation before requesting an address and before invoking a native close. Write Windows settings by replacement; schedule the previous installer’s removal after installation of shared components.

### Development verification

- 139 Windows checks passed, including migration, consent, remembered decline, revocation, failed saves, no implicit Start, editing, timers and panel layout. The executable extracted from the Windows package matched the compiled file. Installation and upgrades have not been exercised on this PC.
- Tested disposable Brave 159 and Chrome 139 profiles on Windows using local mock pages. Instrumented reads: both normal test feeds were recognized; the private test contexts had zero address reads at default scope. Wider opt-in, re-narrowing and cancellation passed. The isolated harness substituted window/focus state and did not click anything. Real foreground, localization and other private-window variants remain unverified.
- Cross-compiled Intel and Apple silicon. Verified ad-hoc code-page hashes and resource seals locally; the cross-platform signature verifier reported a missing CMS value on both slices. This is not an Apple publisher signature. Native codesign, launch, Accessibility behavior and real Mac layouts still need testing. No notarization.

## Previous development preview · 0.4.1-dev

- Start in reminder mode after every launch, even when older preferences requested automatic closure. Preserve the chosen limit and feeds. Retain an explicit close choice during that process only.
- Stop polling while settings are open. Schedule a single wake after snooze. Slow checks when no eligible feed is in focus and retain the faster cadence for active feeds. Reopening the Windows app no longer relies on the monitoring timer.
- Start Mac animation updates only for a walk and return. Serialize accessibility inspections on an operation queue instead of explicitly creating a new thread per sample.
- Reject incomplete Windows target identities and recheck the exact eligible address before any native close. Add 21 offline regression checks. Add a Windows compile-and-check path without a packaging dependency and guard against version drift.
- Require affirmative per-launch consent for local address inspection including private windows. Automatic closing is a distinct choice. Previous preferences do not turn it on.
- Pause and revalidate on clock discontinuities, interrupted walks or tab-count changes. Reject missing keys and incomplete confirmation. Recheck focus and the current address before invoking a verified control.
- Use native selection on modern Windows strips and add an older Chrome adapter with a restricted MSAA toolbar scan and IAccessible2 tab and button IDs. The compatibility path is English-only. Unsupported controls fail closed.
- Use lightweight software rendering for the small Windows overlay. On macOS use the selected-child hint when available but recheck the full selection at confirmation. No new supported browser family.
- Built a Windows per-user development installer and an Intel/Apple silicon Mac preview. Not a stable release. No publisher signature or notarization.

### Development verification

- 95 offline Windows checks passed. The packaged executable was byte-compared with the compiled output. The settings window opened and quit cleanly without starting monitoring. The MSI was not installed.
- 10 isolated scenarios passed: Brave 159 and Chrome 139 on Windows, with two disposable tabs each. Default close, brief focus interruption, Direct Messages, Nudge only and detected editing were tested in each browser. At five seconds remaining the automation navigated to a local test profile or the protected message path. The intended tab closed only in the first two scenarios, never the control tab. The regular close runs measured 15.73 and 15.94 seconds from the harness start. These are individual observations, not a latency percentile.
- The disposable harness used real browser accessibility nodes and native close actions on local mock pages. It supplied focus and editor state explicitly because the automation host could not take foreground focus. Neither real accounts nor installed user profiles were involved. Production code does not override focus. This is not an end-to-end test of production focus detection or of the real Print Screen key.
- Windows harness private memory at the end of the ten short runs was 68–72 MiB, compared with about 206–214 MiB in earlier hardware-rendered runs. This is a development observation, not a long-running memory or battery benchmark. Browser enumeration results varied with tab count and system load.
- Cross-compiled and linked the two Mac architectures, and checked the ad-hoc bundle metadata, resource hashes and code page hashes. Actual macOS launch and Accessibility require on-device verification.

### Earlier 0.4.1 scheduling comparison

All 63 checks in the earlier Windows suite passed. A short Windows scheduling comparison used an isolated test harness: no real browser, no saved preferences, the native browser reader replaced by a counted no-match result. The two runs used approximately four seconds per state. Counts refer only to the monitoring timer, not all system wakeups.

| State | v0.4.0 timer callbacks | Candidate timer callbacks | v0.4.0 / candidate simulated checks |
|---|---:|---:|---:|
| Settings open | 16 | 0 | 0 / 0 |
| Other app in front | 17 | 5 | 17 / 5 |
| Snooze | 17 | 0 | 0 / 0 |

This is a scheduling smoke test, not a CPU, memory or battery benchmark. The development code compiled and linked for both macOS architectures on Windows with local API declarations. Real Mac and live-browser tests, long performance runs, signing, notarization and installation/upgrade checks are still open. See the [release plan](ROADMAP.md).

## 0.4.0 · original desktop preview

- Standalone local timer, tab-bar animation, notification-area/menu controls and optional close for Brave and Chrome. Focused time, not scroll detection.
- 42 Windows policy/settings tests and an isolated Brave test with controlled focus. The original MSI was inspected, not installed. The ad-hoc universal Mac bundle was not run on Mac hardware.
- No signed public release. The earlier extension is a separate product line.
