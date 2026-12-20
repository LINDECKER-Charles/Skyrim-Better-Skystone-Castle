# Architecture

Decisions taken at the start of the project, with their justification, trade-offs and the alternatives considered.
Each one can be revisited by a pull request that updates this file.

## 1. Legal boundary: a patch with Skystone Castle as master

**Decision.** The repository never contains `SkystoneCastle.esp`, `SkystoneCastle.bsa` or any third-party asset or
extracted file. `BetterSkystoneCastle.esp` lists `SkystoneCastle.esp` as a master (plus `Skyrim.esm`, `Update.esm`,
`Dawnguard.esm`, `HearthFires.esm`, `Dragonborn.esm`) and carries only our own records, scripts and assets. Every
integrated third-party mod is required or patched, never bundled, unless its permissions explicitly allow it.

**Owner decision (2026-12-20).** Better Skystone Castle is a **patch** on Skystone Castle SE: a separate plugin that
requires `SkystoneCastle.esp` (and its BSA) as a master. Lazz's permissions (verified on Nexus 2323, see
[`docs/research/skystone-castle.md`](research/skystone-castle.md)) forbid upload and require his permission for
modification, asset use and "forks / parallel versions", meaning a duplicate or alternate copy of his mod. A patch is none of
these: it contains no file of his mod. Therefore his written permission does **not** gate publishing the repository or a
Nexus patch page. A message to him is an optional courtesy notice
([`docs/nexus/permission-request-lazz.md`](nexus/permission-request-lazz.md)); the ledger is
[`docs/nexus/permissions.md`](nexus/permissions.md). The hard rule is unchanged: no file or asset of Skystone Castle, and
no third-party file whose permissions forbid it, is ever committed or shipped. The GPL covers only our files; it cannot
transfer rights over Lazz's or the embedded authors' assets.

**Trade-offs.** Users must install Skystone Castle themselves; we cannot fix its meshes or textures in place, only
override or replace references. Embedded third-party assets are reachable only through the master. Like any Nexus patch,
override records in our plugin carry copies of the overridden record data (positions, for example); this is standard
practice for master-dependent patches. If Lazz objects, the project complies.

**Alternatives.** A full fork or duplicate of the ESP (rejected: it is exactly what his permissions forbid, and it would
need his permission); a convert-and-merge approach (rejected: same); waiting for his written permission before publishing
(rejected by the owner: not required for a patch).

## 2. Plugin source of truth: Spriggit text serialization

**Decision.** The plugin is versioned as Spriggit YAML under `plugins/BetterSkystoneCastle/`. Binary `.esp`, `.esl`,
`.bsa` and `.pex` are build products and git-ignored; CI rejects them. ESL-flagging is an open question (see below).

**Why.** A binary plugin gives opaque diffs, unreviewable pull requests and unmergeable conflicts. Spriggit
(Mutagen-based) produces one YAML file per record, grouped by record type, which supports review, blame and merge.
`spriggit-meta.json` pins the serialization package and version, so a plugin can always be rebuilt.

**Trade-offs.**
- **The round trip is not byte-stable.** Measured on Skystone Castle itself: esp -> yaml -> esp -> yaml is
  content-equivalent but not textually idempotent: 27 of 983 files differ, only by float `-0` versus `0` and by the order
  of some list entries (for instance package data). The rebuilt `.esp` is not byte-identical (+4.7 KB). Expect
  re-serialization noise in diffs; review per record; never treat the YAML as byte-stable.
- Spriggit's serialization package version must be pinned (`spriggitPackageVersion`, currently 0.41.0).
- The CLI needs network access the first time it downloads its serialization package.

**Alternatives considered.**
- *Commit the binary `.esp`*: simplest, and what `mod-skyshard-marker` does for its generated patch. Rejected here: the
  plugin is hand-edited in the Creation Kit, not generated, so no code regenerates it and diffs would carry no information.
- *xEdit scripts (`.pas`) that rebuild the plugin*: reviewable, but every edit made in the CK would need a script
  written by hand; no round trip.
- *A Mutagen patcher in C#* (as `mod-skyshard-marker` does): ideal for generated patches (rules over records). Kept as a
  later option for rule-based work such as per-mod patches; it does not suit placing hundreds of objects by hand.

**Open question: ESL flag.** An ESL needs at most 4096 new records and a FormID range that must be compacted. Decide once
the record count is known; flagging is a cheap late step, un-flagging a plugin in use is not.

## 3. Dev loop: an MO2 directory junction into the repository

**Decision.** The mod folder `<dev instance mods>\Better Skystone Castle [dev]`, in a **separate MO2 instance dedicated to development**, is a directory **junction** to the
repository's `work/Data` (git-ignored). The Creation Kit, launched through that dev instance (CKPE loader),
therefore saves `BetterSkystoneCastle.esp` in place inside the repository workspace, and `tools/sync.ps1` serializes it
to `plugins/`.

**Why a separate instance.** The player's own MO2 instance and profiles stay untouched, and both instances can be open
at the same time (`--multiple`, see [`SDK.md`](SDK.md#mod-organizer-2)). Skystone Castle SE is shared with the main
instance by a directory junction, so nothing is duplicated.

**Why not the copy-based deploy of `mod-skyshard-marker`.** That repository only *produces* a plugin and copies it into
MO2: data flows one way. Here the CK must **write back**: a copied folder would lose every edit as soon as it is
redeployed, and a manual copy-back step is error-prone. A junction makes MO2's virtual file system and the repository
the same bytes.

**Trade-offs.**
- The junction is created once (`tools/setup-dev.ps1`), by a script that refuses to touch an existing folder and never
  deletes anything.
- Never point MO2's *overwrite* folder at the repository, and never delete `work/Data` through the junction from the
  MO2 side without checking: files appear in both places.
- Windows only (NTFS junction), which matches the toolchain (CK, MO2).
- A brand-new plugin's first save lands in MO2's overwrite; move it once into `work/Data` (see [`SDK.md`](SDK.md)).

**Alternatives.** Symlink (needs elevation or developer mode; the junction does not); a file-watcher copy (race
conditions, still two copies); saving into the real Data folder (pollutes the game install, breaks the "never touch
Default" rule).

## 4. Papyrus and assets layout

Papyrus sources live in `scripts/Source/*.psc`; `tools/build.ps1` compiles them with the Creation Kit's
`PapyrusCompiler.exe`, flags file `TESV_Papyrus_Flags.flg`, imports = the repository sources plus the vanilla sources
(extracted once from `<game>\Data\Scripts.zip` into `work/vanilla-scripts`). Compiled `.pex` go to `work/Data/Scripts` and
are never committed. Our own meshes and textures will go under `assets/`; none exist yet.

**Trade-off.** The Bethesda compiler is not deterministic, so `.pex` are not reproducible; they are therefore not
versioned and will be built locally at packaging time. Caprica is installed as an alternative
compiler but is not wired in.

## 5. No plugin build in CI

**Decision.** `.github/workflows/ci.yml` runs a lightweight guard only: no tracked `*.esp *.esm *.esl *.bsa *.ba2 *.pex
*.nif *.dds` (and other binaries) outside `.github/binary-allowlist.txt`, no tracked `local.settings.json`, JSON files
parse. Actions are pinned by commit SHA, `permissions: contents: read`, Dependabot tracks the actions.

**Why.** Rebuilding the plugin needs Spriggit's downloaded package, the game masters and Bethesda's script sources, none of
which can legally sit on a CI runner. The guard enforces decision 1 mechanically instead.

**Trade-off.** A broken serialization is only caught locally (`tools/build.ps1`). Revisit if a rule-based generator (the
Mutagen option above) appears: it could be tested on synthetic plugins without game data, as `mod-skyshard-marker` does.

## Known limitations

- Spriggit round trip noise (decision 2). `tools/sync.ps1` does not normalize `-0`; a normalization is only worth adding
  if it proves trivially safe in numeric fields.
- Header version: the CKPE configuration saves plugins with header 1.71 (`bSupportFormat171=true`), which requires game
  1.6.1130 or later. Fine on 1.7.104; revisit if 1.5.97 support is wanted.
- Skystone Castle is a large, interior-heavy mod with dark interiors and no navmesh addons: lighting and performance work
  are expected (see the roadmap).
