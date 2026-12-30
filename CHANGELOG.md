# Pip Desktop changes

## Unreleased · 0.4.1-dev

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
