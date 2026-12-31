# Security and user safety

Pip can inspect parts of the foreground browser interface and, only when enabled, close a tab. Unexpected access, a wrong-tab close, a close without a warning, or a close after pause or revocation are **release blockers**. So are a package mismatch or a build that silently adds data collection.

## Report privately

1. **Stop using the affected build.** Quit Pip. If appropriate, turn off address checks in Privacy and withdraw Accessibility permission on macOS. Do not try to reproduce a destructive action with real drafts or accounts.
2. Use GitHub’s [private vulnerability report](https://github.com/moneygoyal02/Pip-Desktop/security/advisories/new) if available. If the form is unavailable, ask the repository owner to enable private reporting or provide a private channel. Do not put details in a public issue, pull request or discussion.
3. Include the Pip version or commit, OS and browser versions, the mode and permission choices, expected behavior and the smallest **synthetic** reproduction. For a package issue, include its filename, source revision if known and SHA-256. Do not send actual addresses, tab titles, account information, credentials, screenshots, crash dumps or browser profiles.

There is no established production support window yet. Review focuses on the latest development source. Earlier experiments and the separate browser extension are not maintained as security releases here. Do not assume any earlier version is safe because a report is pending.

## Maintainer response

Acknowledge reports privately. Reproduce only in isolated test profiles. Stop distribution of affected builds, document the scope, add a regression test, review the fix and coordinate disclosure before publishing details. If a package changes unexpectedly, preserve the original evidence and investigate before rebuilding. Never replace an existing version in place.

## Code signing policy

Preview downloads are for testing. Windows executables and installers are **unsigned**. The universal Mac app carries an **ad-hoc** signature, not an Apple Developer ID signature or notarization. Do not disable OS protections to run a preview. Only grant [Accessibility](PRIVACY.md) to builds you trust.

Each public preview needs a maintainer’s approval. Review the source, workflow, requested permissions and native test results. Builds do not have access to publisher signing keys. Use the source and SHA-256 manifest attached to the same release as the installer. A matching checksum shows that the file matches that manifest, not who built it. No signing service or platform vendor endorses these builds.

### Who reviews a release

Pip Desktop is maintained by [@moneygoyal02](https://github.com/moneygoyal02). This is a single-maintainer project. The roles below describe responsibility, not an independent audit or a verified publisher identity.

| Role | Responsible account | Responsibility |
| --- | --- | --- |
| Author and committer | @moneygoyal02 | Maintain source, build scripts and release tags. |
| Reviewer | @moneygoyal02 | Review outside contributions, including build and dependency changes. Do not count self-review as independent review. |
| Release approver | @moneygoyal02 | Check the exact commit, build results, packages and notices. Make an explicit decision for each release. A passing build is not approval. |

### Before the first publisher-signed release

- Require two-factor authentication for everyone with repository or signing access, protect release branches and tags, and arrange independent review of the maintainer’s own release changes. These are gates, not claims that account settings have been verified.
- Use only reviewed builds from the public repository. Keep signing separate from pull-request builds. Require a human to approve each signing request for an identified commit and artifact.
- On Windows, sign and timestamp the executable before packaging, then sign and timestamp the final installer. Verify the publisher on both. On macOS, Developer ID signing and notarization are separate requirements.
- Test the final downloads on clean systems, regenerate checksums from the distributed bytes and publish the corresponding source. Publish changed packages under a new version, never in place.

[SignPath Foundation](https://signpath.org/terms.html) is an option under consideration for Windows. **The project is not approved or signed by SignPath.** If accepted, identify the actual provider and certificate holder on the homepage and download pages for signed releases. Keep earlier unsigned releases clearly labeled.

[Privacy and permissions](PRIVACY.md) · [Release process](CONTRIBUTING.md#preparing-a-preview-maintainers) · [Public build history](https://github.com/moneygoyal02/Pip-Desktop/actions)
