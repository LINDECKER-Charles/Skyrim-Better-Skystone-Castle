# Security policy

## Reporting a vulnerability

Report it privately through GitHub:
**[Report a vulnerability](https://github.com/LINDECKER-Charles/Skyrim-Better-Skystone-Castle/security/advisories/new)**
(Security tab of the repository). Do not open a public issue, pull request or Nexus Mods post.

Include the version or commit, what happened and how to reproduce it. **Never attach `SkystoneCastle.esp` or other mod
or game files**: they belong to their authors. Describe them instead (file name, size, SHA-256).

You will get an answer within 7 days. Please keep the issue private until a fixed version is published, or for 90
days after that answer, whichever comes first. You will be credited in the advisory unless you prefer otherwise.

## Scope

The mod is a plugin (`BetterSkystoneCastle.esp`) and Papyrus scripts, executed by the game's own script engine, plus
PowerShell development tooling (`tools/`).

In scope:

- The scripts (`scripts/Source/`) and the plugin: for instance a script that does something other than its documented
  feature, or a plugin record that changes anything unrelated to the castle.
- The tooling (`tools/`): for instance a file written or deleted outside the repository (only `setup-dev.ps1` creates
  one junction in the MO2 mods folder; nothing is ever deleted), or a command built from untrusted input.
- The pipeline (`.github/workflows/`): anything that could leak a token or run untrusted code with write access.

Out of scope: Skyrim, Skystone Castle, other mods and tools (report to their authors), and bugs that are not security
issues (use the [issue template](https://github.com/LINDECKER-Charles/Skyrim-Better-Skystone-Castle/issues/new/choose)).

## Supported versions

Only the latest release gets fixes. There are no backports. The releases so far are pre-releases.

## How the repository protects itself

- **Dependencies**: Dependabot weekly updates for GitHub Actions (`.github/dependabot.yml`).
- **Pipeline**: actions are pinned by commit SHA, tokens are read-only (`contents: read`), checkout keeps no
  credentials, and the repository holds no secret.
- **Content guard**: CI fails when a mod binary or third-party file, or `local.settings.json`, is tracked
  (`tools/check-repo.ps1`).
- **Tooling**: the scripts never delete anything and read machine paths from the git-ignored `local.settings.json`.
