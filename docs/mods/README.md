# Integrated mods

One file per mod that Better Skystone Castle requires, patches or draws on: `docs/mods/<slug>.md`. We aggregate rather than
reinvent, and this is where each author is credited. A mod is never bundled unless its permissions explicitly allow it
(see [`../nexus/permissions.md`](../nexus/permissions.md), where each page needs a matching row).

## Index

| Mod | Author | Role | Status |
|---|---|---|---|
| [Skystone Castle SE](skystone-castle.md) | Lazz | Base mod, required master | required |
| [General Stores](general-stores.md) | Harvey2112, Draco1122 | Auto-sorting storage, candidate | candidate |

## Template

```markdown
# <Mod name>

| Field | Value |
|---|---|
| Author | <name> (<uploader account> if different) |
| Nexus | SSE <id> - <URL> |
| Version | <version checked> |
| Permissions | <quoted from the page, with the date checked>; ledger row: <link> |
| Role | required master / required runtime dependency / INI preset only / patch plugin |
| What we use | <features, records, scripts; "nothing of its files is shipped"> |
| Patch strategy | <require only / INI preset / our plugin overrides these records: FormKeys> |
| Compatibility | <game version, SKSE, conflicts, load order> |
| Credit text | <exact line for README and Nexus credits> |
| Status | candidate / decided / integrated / dropped, with the reason |

## Notes
<FormIDs, test results, open questions>
```
