# AI-Assisted Productivity Official Assembly Verification

## Verdict: VERIFIED OFFICIAL INSTALLATION

Mad Games Tycoon 2 is now present as a Steam-registered installation at the configured `GameDir`. Steam's AppID 1342330 manifest names that installation directory, reports build 20855306 and `StateFlags` 4, and the physical installation contains the executable, `Assembly-CSharp.dll`, and the Unity managed assemblies referenced by the project.

The official installation's `Assembly-CSharp.dll` has the same SHA-256 and MVID as both previously discovered local copies. The candidate assembly is therefore verified as byte-identical to the assembly currently installed by Steam. This verifies the assembly file's provenance/identity for the current installation; it does not itself verify Harmony patch behavior or runtime integration.

## 1. Steam manifest and installation path

Steam's registered library list in `C:\Program Files (x86)\Steam\steamapps\libraryfolders.vdf` includes `F:\SteamLibrary`. The matching manifest is:

`F:\SteamLibrary\steamapps\appmanifest_1342330.acf`

| Manifest field | Value |
|---|---|
| `appid` | `1342330` |
| `name` | `Mad Games Tycoon 2` |
| `installdir` | `Mad Games Tycoon 2` |
| `buildid` | `20855306` |
| `StateFlags` | `4` |
| `LastUpdated` | `1797111429` |
| `SizeOnDisk` | `1316014906` bytes |
| Installed depot | AppID `1342331`, manifest `1964633095512151868` |

The manifest-backed installation path is:

`F:\SteamLibrary\steamapps\common\Mad Games Tycoon 2`

The Steam manifest exists at this library path and its `installdir` matches the physical directory. The `libraryfolders.vdf` `apps` list did not show AppID 1342330 during inspection, despite the matching app manifest being present. This metadata inconsistency is noted, but the manifest and physical files together identify the current Steam installation.

## 2. Executable and game assembly identity

| File | Full path | Size | File version | Product version | SHA-256 |
|---|---|---:|---|---|---|
| Game executable | `F:\SteamLibrary\steamapps\common\Mad Games Tycoon 2\Mad Games Tycoon 2.exe` | 820,440 bytes | `2022.3.2.14108471` | `2022.3.2f1 (d74737c6db50)` | `F6667407D0C521853DD21763A1FFFAC9E6775B2DD8173CEB3F8A39C814C74760` |
| `Assembly-CSharp.dll` | `F:\SteamLibrary\steamapps\common\Mad Games Tycoon 2\Mad Games Tycoon 2_Data\Managed\Assembly-CSharp.dll` | 3,034,624 bytes | `0.0.0.0` | `0.0.0.0` | `38E32C3372F9D8D9F1CC472C43B62168F3D4003007ECD13E6A854108D076EA17` |

`Assembly-CSharp.dll` managed identity:

- Assembly full name: `Assembly-CSharp, Version=0.0.0.0, Culture=neutral, PublicKeyToken=null`
- Assembly version: `0.0.0.0`
- MVID: `540f0e40-727e-4ed5-a8b6-1d988c4ec8e4`

The assembly version `0.0.0.0` is not a useful build discriminator by itself; the Steam manifest/build identity, physical installation path, SHA-256, and MVID provide the evidence recorded here.

## 3. Required managed files

All game-managed references listed in [Mgt2Mod.csproj](../Mgt2Mod.csproj) were present under the verified installation:

| File | Present | Size |
|---|---:|---:|
| `Mad Games Tycoon 2_Data\Managed\UnityEngine.dll` | Yes | 125,464 bytes |
| `Mad Games Tycoon 2_Data\Managed\UnityEngine.CoreModule.dll` | Yes | 1,371,672 bytes |
| `Mad Games Tycoon 2_Data\Managed\UnityEngine.UIModule.dll` | Yes | 36,376 bytes |
| `Mad Games Tycoon 2_Data\Managed\UnityEngine.UI.dll` | Yes | 264,192 bytes |
| `Mad Games Tycoon 2_Data\Managed\UnityEngine.TextRenderingModule.dll` | Yes | 38,936 bytes |
| `Mad Games Tycoon 2_Data\Managed\Newtonsoft.Json.dll` | Yes | 691,712 bytes |
| `Mad Games Tycoon 2_Data\Managed\Assembly-CSharp.dll` | Yes | 3,034,624 bytes |

The executable and `Mad Games Tycoon 2_Data`/`MonoBleedingEdge` directories are present at the manifest-backed root.

## 4. Comparison with previous local copies

The two earlier copies were:

- Repository-nested copy: `F:\Games-Mood\MGT2_OverhaulMod\Mad Games Tycoon 2`
- RoomProbe test copy: `F:\Games-Mood\MGT2-RoomProbe-Test`

Both previous copies match the Steam installation:

| Compared file | Official Steam installation | Repository-nested copy | RoomProbe test copy |
|---|---|---|---|
| `Mad Games Tycoon 2.exe` SHA-256 | `F6667407D0C521853DD21763A1FFFAC9E6775B2DD8173CEB3F8A39C814C74760` | Same | Same |
| `Assembly-CSharp.dll` SHA-256 | `38E32C3372F9D8D9F1CC472C43B62168F3D4003007ECD13E6A854108D076EA17` | Same | Same |
| `Assembly-CSharp.dll` MVID | `540f0e40-727e-4ed5-a8b6-1d988c4ec8e4` | Same | Same |
| `Assembly-CSharp.dll` assembly version | `0.0.0.0` | Same | Same |

The hashes establish byte equality with the now-manifest-backed Steam installation. Steam provenance is established by the official path/manifest evidence above, not by hash equality alone.

## 5. `GameDir` correctness

[Mgt2Mod.csproj](../Mgt2Mod.csproj) currently sets:

```text
GameDir = F:\SteamLibrary\steamapps\common\Mad Games Tycoon 2
```

**This value already points to the verified installation. No project configuration change is needed.**

## 6. Remaining blockers and recommended next step

No blocker remains for identifying the current supported game assembly and its exact file identity.

The installation does not contain `BepInEx\core\BepInEx.dll` or `BepInEx\core\0Harmony.dll`, which the project also references. These are mod-loader/Harmony dependencies, not Unity/game-managed assemblies, and their absence does not make the Steam game installation incomplete. Build readiness was not tested; if a later build requires these references, verify the intended mod-loader setup separately.

Recommended next step: use this manifest-backed `Assembly-CSharp.dll` for the previously deferred source-level employee-work and office-identity API verification. Do not infer a safe productivity Harmony patch point from assembly identity alone.

No game was launched. No source, tests, configuration, or assembly files were modified, copied, replaced, or overwritten. No build or test was run.
