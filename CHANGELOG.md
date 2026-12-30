# Pip Desktop changes

## Unreleased · 0.4.1-dev

- Start in reminder mode after every launch, even when older preferences requested automatic closure. Preserve the chosen limit and feeds. Retain an explicit close choice during that process only.
- Stop polling while settings are open. Schedule a single wake after snooze. Slow checks when no eligible feed is in focus and retain the faster cadence for active feeds. Reopening the Windows app no longer relies on the monitoring timer.
- Start Mac animation updates only for a walk and return. Serialize accessibility inspections on an operation queue instead of explicitly creating a new thread per sample.
- Reject incomplete Windows target identities and recheck the exact eligible address before any native close. Add 21 offline regression checks. Add a Windows compile-and-check path without a packaging dependency and guard against version drift.
- Browser coverage has not changed. No installer was issued for this development revision.

### Evidence so far

All 63 Windows checks passed. A short Windows scheduling comparison used an isolated test harness: no real browser, no saved preferences, the native browser reader replaced by a counted no-match result. The two runs used approximately four seconds per state. Counts refer only to the monitoring timer, not all system wakeups.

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
