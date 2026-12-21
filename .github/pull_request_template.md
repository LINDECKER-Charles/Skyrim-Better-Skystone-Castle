## What and why

<!-- Describe the change and its motivation. -->

## Checklist

- [ ] No binary, plugin, archive or third-party file committed (`tools/check-repo.ps1` passes)
- [ ] `tools/test.ps1` passes (`-WithoutGame` when the plugins did not change)
- [ ] Plugin change: `tools/sync.ps1` run, YAML diff reviewed per record, only intended records changed
- [ ] Nothing saved into `SkystoneCastle.esp`; edits are overrides in `BetterSkystoneCastle.esp`
- [ ] New upstream mod: entry in `docs/mods/` and row in `docs/nexus/permissions.md`
- [ ] Documentation and `.github/CHANGELOG.md` updated
