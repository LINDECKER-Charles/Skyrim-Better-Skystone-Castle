# SDK: development environment

Audited on 2026-12-20. Machine paths are never written in the repository: they live only in the git-ignored
`local.settings.json`. Placeholders used below: `<game>` (Skyrim SE folder), `<dev instance base>` (the dev MO2 instance's
base folder), `<dev instance mods>` (its `mods` folder), `<tools>` (where you unpack the tools).

## Game and engine

| Item | Value |
|---|---|
| Skyrim Special Edition | 1.7.104.0 (Steam), `<game>` |
| SKSE64 | 2.3.1 |
| Creation Kit | 1.6.1378.1, installed in the game folder |
| Papyrus compiler | `<game>\Papyrus Compiler\PapyrusCompiler.exe` (CK) |
| Vanilla Papyrus sources | `<game>\Data\Scripts.zip` (`Source\Scripts\*.psc` and `TESV_Papyrus_Flags.flg`); `build.ps1` extracts it once into `work/vanilla-scripts` |
| Skystone Castle SE | v1.6.0 by Lazz ([Nexus 2323](https://www.nexusmods.com/skyrimspecialedition/mods/2323)): `SkystoneCastle.esp` + `SkystoneCastle.bsa` |

### Creation Kit with CKPE

CKPE (Creation Kit Platform Extended, release `a2abacd8`, 2026-10-26) is installed in the game root. **Launch the CK
through `ckpe_loader.exe`** (MO2 executable "Creation Kit (CKPE)"), not `CreationKit.exe`. The shipped
`CreationKitPlatformExtended.toml` has:

- `bAllowMasterESP=true` and `bAllowSaveESM=true`: an ESP can be a master and masters are kept on save, which our plugin
  needs (`SkystoneCastle.esp` is an ESP master);
- `bSupportFormat171=true`: plugins are saved with header 1.71 (requires game 1.6.1130 or later, fine on 1.7.104).

`CreationKitCustom.ini` sets `bAllowMultipleMasterLoads=1`.

## Mod Organizer 2

- Your **main MO2 instance** (your own game setup, its profiles) is **never touched by this project**.
- A **separate dev instance** (suggested name "Better Skystone Castle Dev") has its own base directory (`mods\`,
  `profiles\`, `downloads\`, `overwrite\`) and a single profile, **Default**. It runs alongside the main instance. The
  profile enables only `Better Skystone Castle [dev]` and Skystone Castle SE on top of the base game, DLC and Creation
  Club content (unmanaged, as usual). `GSSkystoneCastlePatch.esp` and `dz_skystone.esp` (Skystone-specific plugins from
  other mods) are integration candidates, left out of it (see [`research/skystone-castle.md`](research/skystone-castle.md)).
  It is created by hand, outside this repository ([setup](#first-time-setup)).
- Dev mod folder: `<dev instance mods>\Better Skystone Castle [dev]`, a junction to `<repo>\work\Data` created by
  `tools/setup-dev.ps1` ([why](ARCHITECTURE.md#3-dev-loop-an-mo2-directory-junction-into-the-repository)).
- Skystone Castle SE in the dev instance is a directory junction to its mod folder in the main instance: nothing is
  duplicated. **Do not edit it through the dev instance** (MO2 may rewrite its `meta.ini`).
- Registered executables in the dev instance: SKSE, "Creation Kit (CKPE)", SSEEdit, NifSkope and LOOT.
- **Launching.** While the main MO2 is open, start the dev instance with
  `ModOrganizer.exe --multiple -i "<dev instance name>"` (a desktop shortcut with these arguments is convenient).
  MO2's own help text calls several MO processes "unsupported" and liable to "weird problems": since both instances
  manage the same game, **launch executables (game, SKSE, CK, xEdit, LOOT) from only one MO2 at a time**. Both may stay
  open for browsing. Close the extra MO2 when done.

## Installed tools

All unpacked under `<tools>`, except CKPE (game root). Hashes are of the downloaded archives; releases are unsigned.

| Tool | Version | Path under `<tools>` | Source | SHA-256 of the archive | Status |
|---|---|---|---|---|---|
| xEdit (SSEEdit via a copy of xTESEdit) | 4.1.5f | `xEdit\` (`SSEEdit64.exe` is a copy of `xTESEdit64.exe`) | [release](https://github.com/TES5Edit/TES5Edit/releases/tag/xedit-4.1.5f) | `54c014da621f83f06a64fd92ddb8e32ed3082d1c65f543dc1c4e432130dced08` (computed) | installed |
| BSArch | bundled with xEdit | `xEdit\BSArch64.exe` | same archive | same | installed |
| NifSkope | 2.0 Dev 9 (2023-09-29) | `NifSkope\NifSkope.exe` | [release](https://github.com/hexabits/nifskope/releases/tag/v2.0.dev9) | `8d608e558b2cdd32edb7e09acc26f491f8ec2faa11fac984682570df55330e0d` (computed) | installed |
| Spriggit CLI | 0.41.0 | `SpriggitCLI\Spriggit.CLI.exe` | [release](https://github.com/Mutagen-Modding/Spriggit/releases/tag/0.41.0) | `9b1088eed09f3b6b9d30a40b3b0545cea4c84c3f821b512590a60819f6916529` (matches the published digest) | installed |
| Champollion | 1.3.2 | `Champollion\Champollion.exe` | [release](https://github.com/Orvid/Champollion/releases/tag/v1.3.2) | `ea53054276ac8006ccd3b323286bfbc6e34a454fa419d08da9bd440cbd31b383` (computed) | installed |
| Caprica | 0.3.0 | `Caprica\Caprica.exe` | [release](https://github.com/Orvid/Caprica/releases/tag/v0.3.0) | `0037e54cf3a1021e976278d9a637e8ae541aaf9ebeb8d274b6c2cfe32f4ee559` (computed) | installed, not wired into the build |
| CKPE SSE | release `a2abacd8` | game root | [release](https://github.com/Perchik71/Creation-Kit-Platform-Extended/releases/tag/release) | `5873e932b7666f3183715261029260f3442dc8e402a6c858503bed2e3ef4e5e5` (matches the published digest) | installed (game root) |
| BodySlide / Outfit Studio | 6.0.0.0 | in the MO2 mods folder | Nexus | n/a | pre-existing |

Compatibility notes: xEdit 4.1.5f support for SSE 1.7.104 masters is not documented but the plugin format is unchanged
(unverified). Spriggit handles SSE 1.7 plugins (round trip tested on `SkystoneCastle.esp` and on a Creation Club plugin,
see the known limitation in [`ARCHITECTURE.md`](ARCHITECTURE.md#known-limitations)).

### Spriggit CLI syntax (verified on 0.41.0)

```
Spriggit.CLI.exe serialize   -i <plugin.esp> -o <folder> -g SkyrimSE -p Spriggit.Yaml -v 0.41.0
Spriggit.CLI.exe deserialize -i <folder> -o <plugin.esp>
```

`-v` is mandatory as soon as `-g` or `-p` is given. `deserialize` reads package and version from the folder's
`spriggit-meta.json`. The only place that builds these command lines is `Invoke-Spriggit` in `tools/lib/Common.ps1`.

## Manual installs still needed

- **Cathedral Assets Optimizer** (Nexus, id not verified): optional, for packaging meshes, textures and archives.
- **Papyrus sources of SKSE and of each framework mod** we call from scripts (from each mod's own "scripts source" file).
- **Address Library bin for CK 1.6.1378.1**: ships with the CKPE repository (`Database/SSE/CKPEBins`); see the CKPE docs
  if the CK reports a missing database.
- Not installed on purpose: Pyro (Python tool, no release).

## First-time setup

1. **Install the tools** listed above (xEdit, Spriggit CLI, NifSkope, Champollion, Caprica) under `<tools>`; BSArch comes
   with xEdit. Install Skystone Castle SE in MO2.
2. **Install CKPE** in the game root and check its toml and `CreationKitCustom.ini` as described
   [above](#creation-kit-with-ckpe).
3. Copy `local.settings.example.json` to `local.settings.json` and fill in `gamePath`, `mo2ModsPath` (the **dev
   instance's** mods folder, `<dev instance mods>`), `spriggitPath`, `papyrusCompilerPath`. `devModName` and `spriggitPackageVersion` have working defaults.
4. Run `.\tools\setup-dev.ps1`. It validates the paths, creates `work\Data` and the junction
   `Better Skystone Castle [dev]` in `<dev instance mods>`. It refuses if that folder exists and is not the expected junction,
   and deletes nothing.
5. **Create the dev MO2 instance**, either through MO2's instance manager (Create new instance > Global > Skyrim SE >
   custom base directory `<dev instance base>`), or by copying the main instance's ini and changing `base_directory`.
   Keep its single profile **Default**. Then junction Skystone Castle SE from the main instance's mods folder into
   `<dev instance mods>` (without copying), refresh, and enable only Skystone Castle SE and
   `Better Skystone Castle [dev]` (after Skystone Castle SE).
6. **Register executables** in the dev instance: SKSE, SSEEdit (`SSEEdit64.exe`), NifSkope, LOOT, and "Creation Kit
   (CKPE)" (binary `ckpe_loader.exe`, working directory = `<game>`). Create a desktop shortcut running
   `ModOrganizer.exe --multiple -i "<dev instance name>"` (see [Mod Organizer 2](#mod-organizer-2)).
7. **First CK launch**, through the dev instance: in Data, tick `SkystoneCastle.esp` and create a new active file
   (Set as Active File). Save it as `BetterSkystoneCastle.esp`. The file lands in MO2's *overwrite*: move it **once**
   into `<dev instance mods>\Better Skystone Castle [dev]` (that is, `work\Data`) and refresh MO2.
8. Run `.\tools\sync.ps1`, review `git status --short plugins`, and commit.

`.\tools\build.ps1` skips cleanly while there is no plugin or script.

### First-launch checks

- [ ] Castle meshes and textures render in the CK. This proves `SkystoneCastle.bsa` is loaded. If not, the fallback is
      `sResourceArchiveList2` in `CreationKitCustom.ini`, or a BSArch extraction into a **local MO2 mod**, never into the
      repository. For reference only, extract `SkystoneCastle.bsa` with BSArch into the git-ignored
      `local/extracted/skystone-castle/` (see [`local/README.md`](../local/README.md)).
- [ ] A second save lands in `work\Data`, not in the dev instance's overwrite.
- [ ] The main MO2 instance is untouched (its profiles and Skystone Castle SE `meta.ini` unchanged).
- [ ] xEdit (via the dev instance) shows `SkystoneCastle.esp` as a master in the `BetterSkystoneCastle.esp` header.
- [ ] No errors in `ckpe.log`.
- [ ] xEdit opens 1.7.104 masters without error (support is unconfirmed for 4.1.5f).

## Acceptance test

Done once after setup, then after any toolchain change.

1. In the dev MO2 instance (main instance not running executables), start "Creation Kit (CKPE)". Open the data dialog, tick `SkystoneCastle.esp` and
   `BetterSkystoneCastle.esp`, and **Set as Active File** on ours only. (The very first run, before the file exists, is
   step 7 of [First-time setup](#first-time-setup).)
2. Open the Skystone Castle exterior or interior cell (see [`WORKFLOW.md`](WORKFLOW.md#finding-skystone-cells-and-formids)),
   move one object, save.
3. Run `.\tools\sync.ps1`. `git status --short plugins` lists the new or changed files.
4. `git diff` shows a YAML diff of the moved reference only (plus possible `-0` noise, see the known limitation).
5. Open `BetterSkystoneCastle.esp` in xEdit (through MO2): `SkystoneCastle.esp` is listed in its masters, and the moved
   reference is an override of the original one.
6. `.\tools\build.ps1` rebuilds the same plugin from the YAML.
