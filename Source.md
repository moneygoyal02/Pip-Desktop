# Pip Desktop 0.4.0

This standalone desktop experiment is independent of the earlier browser extension.
Windows uses C# + .NET Framework 4.8, WPF, NotifyIcon, UI Automation and WiX 3.14.1.
The Mac build uses Objective-C/ARC, native AppKit and AXUIElement. Only the shared
asset and the feed expressions are needed at runtime. No native-messaging host,
application service, startup task, telemetry or keyboard monitor is installed.

## Rebuild
Extract the source bundle onto a writable disk. Use the included Windows PowerShell
build script with -WixBin pointing at the directory containing WiX 3.14.1 candle
and light. It compiles, runs the policy and settings suite, then creates the
per-user Windows Installer package. The per-user ICE91 notice is intentional.
The Mac script uses the Apple SDK on a Mac with Xcode Command Line Tools to build
a universal application and apply a local ad-hoc signature. It will not overwrite
a previous Mac bundle. None of these scripts install the app or configure a browser.

## Release notes and verification boundaries
Windows: 42 deterministic checks, real WPF startup/shutdown, MSI validation and
an extraction byte comparison. An independent disposable Brave fixture simulated
foreground selection and page focus for its registered test process, exercised
real UIA on local mock pages and invoked only that process's selected TabCloseButton.
The production build uses actual foreground and focus checks with no test override.
There has been no in-place install, live account or end-to-end production focus test.

Mac: built on Windows with Zig/Clang 0.13, a minimal local set of system ABI
declarations and install-name stubs. The resulting x86_64 and arm64 slices were
merged, given an ad-hoc signature using rcodesign 0.29, and checked for alignment,
bundle metadata and matching code page and resource digests. There is no CMS
publisher certificate. An ad-hoc signature is not notarization or proof of trust.
The supplied source builds against the actual macOS SDK on a Mac instead; use that
for release. The native macOS SDK build script, Accessibility controls, window
position and tab behavior must be tested on actual Mac hardware.

Before public distribution, test active-window transitions, modals, edits,
private browsing, tab changes, privilege differences, icon/overlay DPI and
removal on clean Windows and both Mac architectures. Use trusted signing identities,
including Developer ID and Apple notarization for Mac, and sign the Windows app
and MSI. Do not work around OS launch protections.
