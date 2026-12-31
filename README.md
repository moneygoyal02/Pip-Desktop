# Pip Desktop

Set a time limit for Instagram, TikTok, YouTube Shorts, Reddit or X in **Brave or Chrome**. When time’s up, Pip walks across the tab bar to remind you or close the feed. No extension needed.

| [**Download for Windows ↓**](https://github.com/moneygoyal02/Pip-Desktop/releases/download/v0.4.5-preview.1/Pip-Desktop-0.4.5-preview.1.msi) | [**Download for macOS ↓**](https://github.com/moneygoyal02/Pip-Desktop/releases/download/v0.4.5-preview.1/Pip-Desktop-0.4.5-preview.1-macOS.zip) |
| :---: | :---: |
| MSI · Windows 10/11 (64-bit) | ZIP · macOS 11+ (Intel & Apple silicon) |

[Release notes · v0.4.5-preview.1](https://github.com/moneygoyal02/Pip-Desktop/releases/tag/v0.4.5-preview.1) · [SHA-256 checksums](https://github.com/moneygoyal02/Pip-Desktop/releases/download/v0.4.5-preview.1/Pip-Desktop-0.4.5-preview.1-SHA256.txt) · [Source ZIP](https://github.com/moneygoyal02/Pip-Desktop/releases/download/v0.4.5-preview.1/Pip-Desktop-0.4.5-preview.1-source.zip)

**Preview builds:** Windows is unsigned. The Mac app is ad-hoc signed, not notarized. Keep OS protections on. [Code signing policy](SECURITY.md#code-signing-policy)

![Pip counts down, walks to the Instagram tab’s close button and taps it, leaving Project notes open.](docs/pip-walk.gif)

*Close tab mode, illustrated at double speed. The default, **Nudge only**, leaves your tab open.*

## Get started

[One-minute setup video (MP4)](https://raw.githubusercontent.com/moneygoyal02/Pip-Desktop/main/docs/pip-guide.mp4) · [Share preview feedback](https://github.com/moneygoyal02/Pip-Desktop/issues/new?template=preview-feedback.yml)

1. If your system blocks the preview, stop. Otherwise install on Windows (.NET Framework 4.8) or unzip on Mac. Allow local address checks in Pip. macOS also requires Accessibility permission.
2. Choose your feeds and time limit, then select **Start Pip**. Pip counts time on the focused tab, not scrolling. Keep the horizontal tab bar visible.
3. Pause, snooze or quit from the Windows tray or Mac menu bar. Save drafts before enabling **Close tab**. It resets on launch.

**Privacy:** While running, Pip checks the active address locally, including on other sites. No browsing history is saved or sent. Private-window detection isn’t perfect. Pause for sensitive browsing.

## Windows resource use

We ran a [v0.4.5-preview.1 test build](CONTRIBUTING.md#windows-resource-test) three times on one Windows 11 laptop with a simulated feed in Brave. The figures exclude Brave.

| What Pip was doing | Private RAM | RAM including shared pages | Average CPU |
| --- | ---: | ---: | ---: |
| Settings open, timer off | 22 MiB | 74 MiB | Not detected |
| Checking an unrelated tab | 24 MiB | 83 MiB | 0.05% |
| Animated nudge every 15 seconds | 26 MiB | 86 MiB | 0.35% |

**Battery:** Not measured. The laptop was plugged in. CPU use alone can’t tell us how much battery Pip drains.

[Settings preview](docs/preview.png) · [Privacy](PRIVACY.md) · [Security](SECURITY.md) · [Build from source](CONTRIBUTING.md#build-and-test) · [GPLv3 only](LICENSE)
