# Contributing

Issues and pull requests are welcome: bug reports, compatibility reports, mod-integration ideas. Use the
[issue templates](https://github.com/LINDECKER-Charles/Skyrim-Better-Skystone-Castle/issues/new/choose). The design is
described in [`docs/ARCHITECTURE.md`](../docs/ARCHITECTURE.md), the environment in [`docs/SDK.md`](../docs/SDK.md) and
the daily loop in [`docs/WORKFLOW.md`](../docs/WORKFLOW.md).

## Ground rules

- **No mod or game file, ever.** Do not commit, attach or paste `SkystoneCastle.esp`, `SkystoneCastle.bsa`, any other
  plugin, archive, mesh, texture, compiled script or game file. They belong to their authors. CI (`tools/check-repo.ps1`)
  rejects `*.esp *.esm *.esl *.bsa *.ba2 *.pex *.nif *.dds` and other binaries.
- **Non-publishable material goes in `local/`.** Downloaded archives and BSA extractions live in the git-ignored
  [`local/`](../local/README.md); only its README is tracked.
- **The plugin is versioned as text.** Our plugin is committed as Spriggit YAML under `plugins/BetterSkystoneCastle/`;
  the binary `.esp` is a build product in the git-ignored `work/`.
- **Edits are overrides in our plugin.** Never save into `SkystoneCastle.esp`. In the Creation Kit, set only
  `BetterSkystoneCastle.esp` as the active file.
- **A new upstream mod needs a permissions row** in [`docs/nexus/permissions.md`](../docs/nexus/permissions.md) and a
  page in `docs/mods/` before any code depends on it. "Ask first" means ask first.
- **Security issues are reported privately**: see [SECURITY.md](../SECURITY.md).

## Prerequisites

Windows, Skyrim Special Edition, Mod Organizer 2, the Creation Kit, and the tools listed in
[`docs/SDK.md`](../docs/SDK.md). Copy `local.settings.example.json` to `local.settings.json` (git-ignored) and run
`tools/setup-dev.ps1` once.

## Plugin changes

1. `tools/build.ps1`: Spriggit text to `work/Data/BetterSkystoneCastle*.esp`, Papyrus to `work/Data/Scripts`.
2. Edit in the Creation Kit or xEdit through MO2, save.
3. `tools/sync.ps1`: serializes the saved plugin back to `plugins/`. **Run it before every commit that touches the
   plugin**, then review the YAML diff record by record.
4. Spriggit output is content-equivalent but not byte-stable across a round trip (`-0` versus `0`, some list order):
   do not commit noise-only files you did not mean to change.
5. `tools/test.ps1` must pass ([what it checks](../docs/WORKFLOW.md#tests)). Without the game, or for a change that leaves the plugins
   alone: `tools/test.ps1 -WithoutGame`, as in CI.
6. A new rule of the audit or of `check-repo` comes with a test that breaks it (`tools/tests`).

## Commits and branches

[Conventional Commits](https://www.conventionalcommits.org/): `type(scope): description`, one coherent change per
commit. The history is written in French, with the description in the infinitive, lower case, no final period, and a
subject of 72 characters at most; English is accepted from outside contributors.

- Types: `feat`, `fix`, `docs`, `refactor`, `perf`, `test`, `style`, `build`, `ci`, `chore`, `revert`.
- Scopes, by path (also in `CLAUDE.md`):

| Path | Scope |
|---|---|
| `plugins/**` | `plugin` |
| `scripts/**` | `papyrus` |
| `assets/**` | `assets` |
| `tools/**` | `tools` |
| `docs/research/**` | `docs(recherche)` |
| `docs/nexus/**` | `docs(nexus)` |
| `docs/mods/**` | `docs(mods)` |
| `docs/ROADMAP.md` | `docs(roadmap)` |
| `README*.md`, `SECURITY.md`, `CLAUDE.md`, `.github/*.md`, other `docs/**` | `docs` |
| `.github/workflows/`, `.github/dependabot.yml` | `ci`, no scope |
| `.gitignore`, `.gitattributes`, `LICENSE`, `local.settings.example.json`, issue and PR templates | `chore`, no scope |

- Branches: `type/short-kebab-description` (`feat/`, `fix/`, `docs/`, `refactor/`, `chore/`...), 2 to 5 words, created
  from `main`, one subject per branch, merged by pull request.
- A `CHANGELOG.md` entry goes in the commit that it documents. Dependabot commits (`ci: Bump ...`) are an accepted
  English exception.

## Reporting a bug

Use the issue template and include the game version, the Skystone Castle version, the other mods touching the castle
and the relevant Papyrus log lines.
