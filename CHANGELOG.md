# Pip Desktop changes

## Unreleased · 0.4.5-preview.1

- Licensed the project under GNU GPL version 3 only. Added a local About and license view, plus license and privacy notices in the Windows installer and Mac app. Reading the license does not require permission to check addresses.
- Added a Windows settings preview, contribution and private reporting guidance, and an explicit signing policy. Added native Mac matcher and timer tests and verification of the unpacked packages.
- Added version-checked Windows and universal Mac builds, Git source archives and SHA-256 manifests. CI can create a draft only on an explicit manual request for the matching annotated tag. No automatic publication or publisher signing.
- Local verification: 402 offline Windows checks and an extracted MSI payload comparison. Mac cross-compilation is not a native build or runtime test. GitHub-hosted runs, live browser behavior and clean installation/upgrade tests still need review.

## Previous development preview · 0.4.4-dev

- Fixed a stuck countdown: repeated tab-count or button changes no longer stop time on the same focused feed. A changed target requires another visible warning. Repeated changes during that warning downgrade the action to a reminder. Keep the warning on the target display; pause if the countdown band would be clipped.
- Preserve draft protection after subsequent nudges, a snooze or time-limit change. Do not keep retrying a close in the same visit. Detect more editable controls and distinguish supported single Instagram media dialogs from alerts, nested dialogs and native windows. Exclude additional account, upload, draft and compose paths.
- A second tab can linger in accessibility data for several frames after closure. Keep the walk visible for a short cancellable settling period; recheck another tab’s identity and bounds, the selected tab, exact address, button and focus before acting. This reduces but cannot eliminate OS and browser race conditions.
- Stop looking for close controls in Nudge mode. Defer button searches until a visit is near the warning. With no visit to clear, unrelated or disabled sites skip tab enumeration. Use half-second inspections during the early part of long timers and a faster cadence for the final 15 seconds. Surface fallback reasons in the tray/menu. No new account, telemetry or permission request.

### Development verification

- 398 offline Windows checks passed. The old clock stalled at nine seconds under repeated tab-strip changes and could authorize later closes after an edit. The replacement reached the 15-second deadline with a nudge under churn, and never armed in the three-cycle draft test.
- Disposable Windows Brave 159 and Chrome 139 profiles, intercepted local pages and controlled foreground/focus. In each browser 12 eligible and seven excluded examples across the five feed families matched expectations. No close lookups in Nudge mode; no tab scans on muted routes without tracked visits. Tested 21 control/route cases per browser and late tab switches, address changes, editing, pause, revocation and last-tab removal. Separate fixture checks showed zero address reads in the tested private windows at default scope.
- With the Windows dispatcher, visible-warning gate and native close path, five same-tab changes in a 15-second visit closed only the test feed at about 15.73 seconds in each browser. Removing the neighboring tab at the deadline prevented closing in both. These are individual controlled runs, not a latency distribution or live Instagram testing.
- Windows and the portable timing functions extracted from the Mac source matched on 50,000 simulated samples. The scheduled Windows poll count in an uninterrupted 60-second simulation fell from 268 to 158; the 15-minute case fell from 4,001 to 1,838. This is not a measurement of CPU, memory or battery life. OS focus, actual permissions and live Mac behavior still need hands-on tests.

## Previous development preview · 0.4.3-dev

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
