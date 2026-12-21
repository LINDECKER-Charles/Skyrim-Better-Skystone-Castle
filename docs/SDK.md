# SDK: development environment

Audited on 2026-12-20. Machine paths are never written in the repository: they live only in the git-ignored
`local.settings.json`. Placeholders used below: `<game>` (Skyrim SE folder), `<mods>` (the `mods` folder of your MO2
instance), `<tools>` (where you unpack the tools).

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

- Development happens in the **MO2 instance you play with** (owner decision, 2026-12-21; an earlier separate dev instance is
  no longer needed). The mods to display are already installed there.
- The project only adds one mod folder to it: `<mods>\Better Skystone Castle [dev]`, a junction to `<repo>\work\Data` created by
  `tools/setup-dev.ps1` ([why](ARCHITECTURE.md#3-dev-loop-an-mo2-directory-junction-into-the-repository)). **No script edits a
  profile, `modlist.txt`, `plugins.txt` or MO2's ini**: you tick the mod and its plugins yourself.
- MO2 keeps its settings in memory: never edit its files while it runs.
- Registered executables: SKSE, "Creation Kit (CKPE)", SSEEdit, NifSkope and LOOT. Close the game before starting the CK.

## Installed tools

All unpacked under `<tools>`, except CKPE (game root). Hashes are of the downloaded archives; releases are unsigned.

| Tool | Version | Path under `<tools>` | Source | SHA-256 of the archive | Status |
|---|---|---|---|---|---|
| xEdit (SSEEdit via a copy of xTESEdit) | 4.1.5f | `xEdit\` (`SSEEdit64.exe` is a copy of `xTESEdit64.exe`) | [release](https://github.com/TES5Edit/TES5Edit/releases/tag/xedit-4.1.5f) | `54c014da621f83f06a64fd92ddb8e32ed3082d1c65f543dc1c4e432130dced08` (computed) | installed |
| BSArch | bundled with xEdit | `xEdit\BSArch64.exe` | same archive | same | installed |
| xDump | bundled with xEdit | `xEdit\xDump64.exe` | same archive | same | installed; `tools/test.ps1` runs its error check |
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
- Papyrus sources of **SKSE** are needed in `<game>\Data\Scripts\Source` (they come with the SKSE64 archive): SKSE extends the vanilla
  scripts themselves, which a stub cannot do. `build.ps1` imports them before the vanilla ones.
- Papyrus sources of SkyUI and of Papyrus Extender are **not** needed: `scripts/Stubs/` declares the few members of other mods' scripts that we call. A stub is only imported: never put a compiled one in `Data`, it would replace the real script.
- **Address Library bin for CK 1.6.1378.1**: ships with the CKPE repository (`Database/SSE/CKPEBins`); see the CKPE docs
  if the CK reports a missing database.
- Not installed on purpose: Pyro (Python tool, no release).

## First-time setup

1. **Install the tools** listed above (xEdit, Spriggit CLI, NifSkope, Champollion, Caprica) under `<tools>`; BSArch comes
   with xEdit. Install Skystone Castle SE in MO2.
2. **Install CKPE** in the game root and check its toml and `CreationKitCustom.ini` as described
   [above](#creation-kit-with-ckpe).
3. Copy `local.settings.example.json` to `local.settings.json` and fill in `gamePath`, `mo2ModsPath` (`<mods>`),
   `spriggitPath`, `papyrusCompilerPath`. `devModName` and `spriggitPackageVersion` have working defaults.
   [`tools/works.ps1`](../tools/works/README.md) and [`tools/test.ps1`](WORKFLOW.md#tests) also need the .NET 9 SDK and `castlePluginPath`.
   `masterMods` names the MO2 mod to read when two of them hold the same master. `xDumpPath` (`<tools>\xEdit\xDump64.exe`) is optional: remove it to go
   without the xEdit check.
4. Run `.\tools\setup-dev.ps1`. It validates the paths, creates `work\Data` and the junction
   `Better Skystone Castle [dev]` in `<mods>`. It refuses if that folder exists and is not the expected junction,
   and deletes nothing.
5. Run `.\tools\build.ps1`: it rebuilds the plugins and compiles the scripts into `work\Data`.
6. **In MO2**: refresh (F5), enable `Better Skystone Castle [dev]`, and place it after Skystone Castle SE. In the plugin list, tick
   `BetterSkystoneCastle.esp` and the [collection patches](mods/collections.md) of the mods you have. A patch whose mod
   is missing must stay unticked: the game does not start with a missing master. `BetterSkystoneCastle.esp` loads after
   `SkystoneCastle.esp` and **before** its patches (MO2 may list the patches first: drag it above them).
7. **Register the executables**: SKSE, SSEEdit (`SSEEdit64.exe`), NifSkope, LOOT, and "Creation Kit (CKPE)" (binary
   `ckpe_loader.exe`, not `CreationKit.exe`; working directory `<game>`).
8. Follow the [beginner's guide](CREATION-KIT-GUIDE.md) for a first edit, then run `.\tools\sync.ps1`.

`.\tools\build.ps1` skips cleanly while there is no plugin or script.

### First-launch checks

- [ ] Castle meshes and textures render in the CK. This proves `SkystoneCastle.bsa` is loaded. If not, the fallback is
      `sResourceArchiveList2` in `CreationKitCustom.ini`, or a BSArch extraction into a **local MO2 mod**, never into the
      repository. For reference only, extract `SkystoneCastle.bsa` with BSArch into the git-ignored
      `local/extracted/skystone-castle/` (see [`local/README.md`](../local/README.md)).
- [ ] A second save lands in `work\Data`, not in MO2's overwrite.
- [ ] xEdit (through MO2) shows `SkystoneCastle.esp` as a master in the `BetterSkystoneCastle.esp` header.
- [ ] No errors in `ckpe.log`.
- [ ] xEdit opens 1.7.104 masters without error (support is unconfirmed for 4.1.5f).

## Acceptance test

Done once after setup, then after any toolchain change.

1. In MO2, start "Creation Kit (CKPE)". Open the data dialog, tick `BetterSkystoneCastle.esp` and **Set as Active File** on it
   (its masters load by themselves).
2. Open the Skystone Castle exterior or interior cell (see [`WORKFLOW.md`](WORKFLOW.md#finding-skystone-cells-and-formids)),
   move one object, save.
3. Run `.\tools\sync.ps1`. `git status --short plugins` lists the new or changed files.
4. `git diff` shows a YAML diff of the moved reference only (plus possible `-0` noise, see the known limitation).
5. Open `BetterSkystoneCastle.esp` in xEdit (through MO2): `SkystoneCastle.esp` is listed in its masters, and the moved
   reference is an override of the original one.
6. `.\tools\build.ps1` rebuilds the same plugin from the YAML.
