# Security and user safety

Pip can inspect parts of the foreground browser interface and, only when enabled, close a tab. Unexpected access, a wrong-tab close, a close without a warning, or a close after pause or revocation are **release blockers**. So are a package mismatch or a build that silently adds data collection.

## Report privately

1. **Stop using the affected build.** Quit Pip. If appropriate, turn off address checks in Privacy and withdraw Accessibility permission on macOS. Do not try to reproduce a destructive action with real drafts or accounts.
2. Use GitHub’s [private vulnerability report](https://github.com/moneygoyal02/Pip-Desktop/security/advisories/new) if available. If the form is unavailable, ask the repository owner to enable private reporting or provide a private channel. Do not put details in a public issue, pull request or discussion.
3. Include the Pip version or commit, OS and browser versions, the mode and permission choices, expected behavior and the smallest **synthetic** reproduction. For a package issue, include its filename, source revision if known and SHA-256. Do not send actual addresses, tab titles, account information, credentials, screenshots, crash dumps or browser profiles.

There is no established production support window yet. Review focuses on the latest development source. Earlier experiments and the separate browser extension are not maintained as security releases here. Do not assume any earlier version is safe because a report is pending.

## Maintainer response

Acknowledge reports privately. Reproduce only in isolated test profiles. Stop distribution of affected builds, document the scope, add a regression test, review the fix and coordinate disclosure before publishing details. If a package changes unexpectedly, preserve the original evidence and investigate before rebuilding. Never replace an existing version in place.

## Before installing

The Windows build is unsigned. The Mac build has an ad-hoc signature only, without Apple notarization. Check the [signing policy](README.md#code-signing-policy) and [permissions](PRIVACY.md). Keep OS protections on. A matching checksum does not establish who built an app. Only grant Accessibility to software you trust.
