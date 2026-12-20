# local/

Working folder for material that is needed on a developer machine but **may not be published**: downloaded mod
archives, content extracted from a BSA for reference, other authors' files.

**Nothing in this folder is ever committed.** `.gitignore` ignores everything under `local/` except this file, and
`tools/check-repo.ps1` rejects third-party binaries anywhere in the tree.

Suggested layout:

- `local/downloads/`: mod archives downloaded from Nexus.
- `local/extracted/<mod>/`: reference extractions, for example `local/extracted/skystone-castle/` from
  `SkystoneCastle.bsa` using BSArch (see [`docs/WORKFLOW.md`](../docs/WORKFLOW.md)).

Never point MO2's overwrite or a plugin load path at this folder.
