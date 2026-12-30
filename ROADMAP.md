# Pip Desktop | Browser, performance and trust roadmap

**Goal:** A small, local focus timer for Windows and macOS. No browser extension or account. If Pip cannot verify a tab, it must not close one. Reliability on Brave and Chrome comes before adding browsers.

**Scope:** Focused time on selected feeds, not inferred intent or scroll activity. Start with ordinary horizontal tab bars. Mobile, background tabs and fullscreen automation are out of scope. There is no promise that every browser will expose safe controls.

## 1. Release sequence

Each row is a proposed milestone, not a shipping claim. Keep each browser adapter and its regression tests in a separate change. Do not advance an adapter merely because it shares an engine with one that passed.

| Target | Deliverable | Go / no-go evidence |
|---|---|---|
| v0.4.0 | Freeze the original standalone preview, separate from the extension. | Compare the 25 archived files byte for byte. Tag the import, not the development tree. Keep old installers out of Git. |
| v0.4.1 | Reduce idle work and strengthen consent. Reproduce former timer bugs on Brave and Chrome first. | No periodic feed sampling while paused, no animation timer while hidden, at most one in-flight inspection, fresh opt-in before closing. Windows and Mac must pass their own tests. |
| v0.4.2 | Remember one-time address permission and move revocation to Privacy. Keep closing session-only. | No implicit grants during upgrades. Verify default skips before address reads, revocation, persistence and restricted coverage in each browser on both platforms. |
| v0.4.3 | Preserve the Instagram timer when moving from the feed to Stories and Highlights. | Test same-tab advances on both platforms, including the visible warning, safe handling of replies, separate tabs and last-second target changes. |
| v0.4.4 | Separate timekeeping from closure, protect edits and verify a second tab. Reduce native calls before warnings. | Exercise strip churn, failed closes, editor focus, repeated reminders, late removal of the other tab, multi-monitor bounds and missed wake-ups. Compare inspection counts separately from CPU/battery use. |
| v0.4.5-preview.1 | Prepare the GPLv3 project and reviewable native preview packages. | Inspect installer contents, source archive, notices and checksums. Review rights, reporting channel and both native CI runs before public distribution. |
| v0.5.0-alpha.1 | Separate native discovery from timer policy. Port Brave and Chrome to that interface. Add **Edge**, Windows first, then Mac. | First read-only detection, then reminder, then a verified close in disposable profiles. No regression in existing browsers. |
| v0.5.0-alpha.2 | Investigate **Firefox** independently on Windows and Mac and **Safari** on Mac. | Record field role, stable tab identity, selected state and close action per browser. No shortcut or guessed click when an action is unavailable. |
| v0.5.0-alpha.3 | Test **Opera, Opera GX, Vivaldi** and evaluate **Arc** and vertical layouts as independent cases. | Chromium lineage is not proof of compatibility. Ship only the demonstrated capability on each OS. Leave unsupported layouts off. |
| v0.5.0-beta.1 | Small opt-in pilot, battery measurements, accessibility and clean uninstall tests. | Publish the compatibility table, limitations, local privacy notice, regression results and a rollback procedure. Resolve every wrong-tab or unexpected-close defect before expansion. |
| v0.5.0 | Signed public release for the combinations that pass. | Verify publisher identity, clean installations, versioned releases, checksums and launch on clean machines. If a combination fails, withhold that feature, not its guardrails. |

### Preview checkpoint · 0.4.5-preview.1

The local Windows package includes the license and privacy notice. The Mac build adds native policy tests and archive checks. CI is designed to prepare a draft, not to publish a release. Run both native jobs, test the resulting apps and follow the [maintainer checklist](CONTRIBUTING.md) before distribution. Publisher signing and notarization remain separate milestones.

### Preview checkpoint · 0.4.4-dev

Synthetic Windows tests covered both a successful foreground-timer path with controlled focus and the case where a neighboring tab disappears at the deadline. A separate simulation compared the Windows and Mac timing policies. Still required: real focus and live feeds on both platforms, localized controls, guest windows, heavy loads, actual sleep/wake, multi-monitor layouts, longer resource traces, package upgrades and native Mac checks. The 0.4-second safety hold is included in the end-to-end timing target.

### Preview checkpoint · 0.4.3-dev

The Windows route and timer checks and isolated Story tests in Brave and Chrome passed. Test the real viewer on both platforms before release, including keyboard navigation, manual and automatic advances, reply focus and returning to the feed. Synthetic pages do not establish how Instagram exposes focus in a signed-in session.

### Preview checkpoint · 0.4.2-dev

The regular-window filter is a conservative heuristic, not a private-mode API. Isolated Windows fixtures covered regular and private contexts with synthetic pages. Before public release, test real private/Incognito and guest windows, signed-in and signed-out profiles, localized labels, hidden Brave Rewards, extensions, OS permission changes, failed saves, upgrade and removal on each platform. Do not infer privacy from the absence of an Incognito label. Keep unknown layouts out of default coverage.

### Preview checkpoint · 0.4.1-dev

Windows automation fixtures exercised both Brave and Chrome on synthetic pages, with simulated foreground and editing state. Manual production focus checks, real screenshot interruptions, private contexts, OS upgrade/removal and Mac hardware remain open. The original evidence below is retained for comparison. Edge and the other browsers are not enabled in this revision.

### Original browser baseline

| Browser | Windows v0.4.0 evidence | macOS v0.4.0 evidence |
|---|---|---|
| Brave | Native close control exercised on mock pages in a disposable browser; foreground checks simulated. Real-user session still needs testing. | Code present. No hardware validation. |
| Chrome | Code present. No verified end-to-end run. | Code present. No hardware validation. |
| Edge, Firefox, Opera, Opera GX, Vivaldi, Arc | Not implemented | Not implemented |
| Safari | Not targeted | Not implemented |

The desktop feed rules currently cover parts of Instagram, TikTok, YouTube Shorts, Reddit and X. Browser coverage and site coverage are separate dimensions. A tested Instagram route is not proof that every route or browser works.

## 2. Architecture and safety contract

Keep native Windows UI Automation and macOS Accessibility adapters. Avoid bundling a browser engine. Use common feed rules and the same clock test cases on both platforms. Prefer a narrow adapter per browser over adding process names to an allowlist.

1. **Off.** Ignore unsupported or unidentified browsers. No broad desktop scanning. If site, focused window or selected tab cannot be verified, stop the walk and do not count time.
2. **Observe (development only).** In an isolated test profile, verify the real address bar, window and tab identities, focus, geometry, editing state, tab count and available actions. Never dump actual browsing data. Bound tree traversal and bail on uncertain controls.
3. **Nudge.** An identified, eligible feed with a stable selected tab may get a visual reminder. This path cannot invoke a close. A disabled site or an unrelated tab never gets a reminder.
4. **Close, explicit opt-in.** Require an established tab identity, another tab in the same window, an unpinned tab, no edit or blocking dialog, a visible warning and the exact enabled native close control belonging to that selected tab. Re-read all evidence, including window, identity, address and selection immediately before acting. Reject a stale generation, ambiguous target, timeout or lost permission. One attempt only. No coordinates, keyboard shortcuts, whole-window close or blind retries.
5. **Trust boundary.** A URL is a short-lived match input, not a timer key or persistent identifier. A timer follows the native tab and eligible site. An authorization never follows a different tab. A focus interruption revokes authorization but preserves time. If actionable identity changes, revalidate and allow time to cancel again.

Before wider release, add a compatibility panel that explains why a timer is waiting (unsupported layout, missing permission, editor, last tab), a discoverable one-click pause/snooze control and reduced-motion mode. Keep visual warnings visible without covering window controls. Never add a countdown dialog over the page.

## 3. Efficiency budgets

These are targets for measurement, not results or guarantees. Prioritize safety over speed. Never cache the decision to close.

| Scenario | Acceptance target | Evidence |
|---|---|---|
| Settings open or paused | No scheduled feed polling, no frame timer, no new UIA/AX request. A pending result is ignored. | Instrument scheduling and count requests during a 10-minute idle run. |
| Snoozed | No browser checks; one wake at expiry. | Record planned wakes and verify cancellation, relaunch and sleep. |
| Unsupported app / unrelated site | Average below 0.5% of one CPU core, at most two normal discovery polls per second. | Compare 10-minute traces on the same hardware. Separate browser work from Pip. |
| Active, no walk | Average below 1% of one core; at most one inspection in flight. | Measure with 2, 20 and 100 tabs. Record median and p95 inspection durations. |
| Warning | No early close. Continuous focused 15-second test completes within 1 extra second at p95. | Run 30 trials per supported OS/browser. Exclude interrupted cases and report them separately. |
| Memory and startup | Under 100 MiB steady private memory; under 10 MiB growth over 1 hour after warm-up; settings ready within 2 seconds on reference machines. | Repeat cold launches, switches and warnings; check lifetime of accessibility objects, handles and timers. |

Record build commit, OS, browser version, display scale, device, power mode, trial count and raw **aggregate** results. Compare baseline and candidate on identical synthetic pages with at least three runs per load case. Use Windows Performance Recorder/Analyzer and Instruments Energy Log or Time Profiler. Do not commit machine traces or personal data. If a target is missed, profile first. Prefer native events with a bounded watchdog if they reduce wakeups without losing focus changes. Cache only stable container references; refresh target evidence at action time.

## 4. Required regression matrix

- **Timer:** At 5 seconds left, visit a profile, profile Reels, a post and Back in the same tab. The counter must not return to 15. Test pushState, full navigation and rapid links. Opening a separate tab must not inherit time. Leaving eligible routes must cancel any close.
- **Interruptions:** Print Screen, snipping overlay, permission prompt, address-bar focus, minimize, other app, other tab, sleep/wake, window move and monitor DPI change. Charge no time for interruptions. A late return gets at least 4 seconds of visible warning. No stuck 9-second counter.
- **Safety:** Change tab or URL during final verification, close or reorder tabs, pin a tab, leave one tab, start editing, open DMs/settings, show a dialog, revoke accessibility, disable a feed, pause, snooze and quit. Never close an unrelated or edited tab. Never try a second close after ambiguous feedback. Include denied permissions and duplicate control labels.
- **Privacy:** Run offline and inspect app-owned network activity, stored preferences, OS prompts and removal. Prove whether private mode is detectable on each browser. Until then, disclose that private windows may be included; do not claim exclusion. Require explicit consent for that scope before public release or disable unsupported cases.
- **Compatibility:** Exercise at least two browser versions per supported channel, non-English UI, normal/maximized, tab groups, vertical tabs and mixed-DPI displays. Unknown arrangements must downgrade safely. Cover Windows 10/11 and actual Intel/Apple-silicon Macs where claimed. Use disposable test tabs only.
- **Release blocker:** Any wrong tab, close in reminder mode, close without a visible warning, persistent URL, unexpected network traffic, orphaned background process or silent permission escalation blocks release. Disable the affected adapter or revert to the last verified tag, then add a regression test.

## 5. Distribution and trust

- Keep browser detection local; no sign-in, ad scripts, analytics SDKs, screen recording, keystroke logging or remote configuration. Provide an inspectable data-flow statement. If a diagnostic export is added, require a user action, local preview and redaction of addresses, titles, tab IDs and account data.
- No startup registration by default. Explain the scope of Accessibility before asking. Declining permissions must leave the app usable for settings and exit. Test pause, quit and uninstall with an active countdown.
- Use per-user install, no admin prompt by design. Sign and timestamp the Windows binary and installer with a trusted publisher certificate. Sign the universal Mac application with Developer ID, enable the hardened runtime, notarize and staple. Verify on clean machines, not only build hosts. Never advise disabling OS protections.
- Keep signing keys outside Git and build logs. Publish build provenance, SHA-256 checksums, a tested support matrix, version notes and an accountable security contact before launch. A checksum alone does not identify a publisher. Begin with explicit manual updates; accept only verified signed packages.
- Use short-lived branches for changes. Review the complete diff, run both native suites, record tested combinations, synchronize version metadata, tag the release and build from the tag. Retain earlier signed releases outside Git. Never overwrite an existing version tag or installer.

## Technical references

- [Microsoft: UI Automation threading](https://learn.microsoft.com/en-us/windows/win32/winauto/uiauto-threading) and [caching](https://learn.microsoft.com/en-us/windows/win32/winauto/uiauto-cachingforclients)
- [Apple: use timers efficiently](https://developer.apple.com/library/archive/documentation/Performance/Conceptual/power_efficiency_guidelines_osx/Timers.html)
- [Microsoft: SignTool](https://learn.microsoft.com/en-us/windows/win32/seccrypto/using-signtool-to-sign-a-file) and [Apple: notarization](https://developer.apple.com/documentation/security/notarizing-macos-software-before-distribution)
- [Git: tags](https://git-scm.com/docs/git-tag)
