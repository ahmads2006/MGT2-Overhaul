# AI-Assisted Productivity Target Assembly Verification

## Verdict: NOT VERIFIED

No complete, Steam-registered Mad Games Tycoon 2 installation was verified on the available local drives. The configured `GameDir` points to a same-named directory in the registered `F:\SteamLibrary`, but that directory does not contain the game executable or `Assembly-CSharp.dll`. Two complete-looking local game trees were found under `F:\Games-Mood`; their executable and assembly hashes match each other, but neither tree is inside a Steam-registered game installation or accompanied by a matching Steam app manifest/build record. Their origin and supported-build status remain unverified.

The local candidate therefore cannot yet be labeled as the supported game assembly. No project configuration was changed.

## 1. Project configuration

[Mgt2Mod.csproj](../Mgt2Mod.csproj) currently sets:

```text
GameDir = F:\SteamLibrary\steamapps\common\Mad Games Tycoon 2
```

Its `Assembly-CSharp` reference resolves to:

```text
F:\SteamLibrary\steamapps\common\Mad Games Tycoon 2\Mad Games Tycoon 2_Data\Managed\Assembly-CSharp.dll
```

That assembly path does not exist. The configured directory exists, but is incomplete as a game installation.

## 2. Search scope and Steam evidence

Available local file-system drives are `C:\` and `F:\`. Steam registry entries identify `C:\Program Files (x86)\Steam` as the Steam client location. Its `steamapps\libraryfolders.vdf` registers these libraries:

- `C:\Program Files (x86)\Steam`
- `F:\SteamLibrary`

The registered library app list and manifests do not include AppID `1342330`, the value found in the local copies' `steam_appid.txt`. No `appmanifest_1342330.acf` was present in either registered Steam library. Consequently, no MGT2 Steam build ID, install-state record, or manifest `installdir` is available locally.

The same-named `F:\SteamLibrary\steamapps\common\Mad Games Tycoon 2` directory contains mod/bootstrap files and folders (including `.doorstop_version`, `doorstop_config.ini`, `winhttp.dll`, `HolyExpansion...`, and `RealismMod`). It has no `Mad Games Tycoon 2.exe`, `Mad Games Tycoon 2_Data` directory, or `Assembly-CSharp.dll`. The `C:\Program Files (x86)\Steam\steamapps\common` directory has no MGT2 installation.

Searches covered the registered Steam common directories, `F:\Games`, `F:\games-2`, `F:\Games-Mood`, `C:\Users`, and `C:\XboxGames`. A recursive scan of the entire `C:\` and `F:\` roots was started but stopped after it remained in progress for more than four minutes. Therefore, this report does not claim an exhaustive file-by-file scan of every drive location.

## 3. Discovered MGT2 paths

| Path | Observed contents | Assessment |
|---|---|---|
| `F:\SteamLibrary\steamapps\common\Mad Games Tycoon 2` | Mod/bootstrap files only; no executable, game data directory, or managed assembly; no `appmanifest_1342330.acf`. | Registered-library directory, but not a complete or verified game installation. |
| `F:\Games-Mood\MGT2_OverhaulMod\Mad Games Tycoon 2` | Full-looking Unity game tree, including executable, `Mad Games Tycoon 2_Data`, `MonoBleedingEdge`, BepInEx, and `steam_appid.txt`. Files are nested inside the mod repository. | Existing candidate; a local staged/copy tree, not established as the Steam-managed installation. |
| `F:\Games-Mood\MGT2-RoomProbe-Test` | Full-looking Unity game tree, `DeploymentBackups`, BepInEx, executable, game data, and `steam_appid.txt`. Directory name and contents identify it as a test/probe tree. | Separate local test copy, not established as the Steam-managed installation. |

No other MGT2-named executable or `Assembly-CSharp.dll` was found in the searched standard game, user, and registered Steam locations. The incomplete whole-drive search is the scope limitation stated above.

## 4. Executable and assembly identity

Both complete-looking local trees report the same executable and assembly metadata:

| File | File version / identity | SHA-256 | Additional metadata |
|---|---|---|---|
| `Mad Games Tycoon 2.exe` | File version `2022.3.2.14108471`; product version `2022.3.2f1 (d74737c6db50)` | `F6667407D0C521853DD21763A1FFFAC9E6775B2DD8173CEB3F8A39C814C74760` | Length: 820,440 bytes |
| `Mad Games Tycoon 2_Data\Managed\Assembly-CSharp.dll` | Assembly name `Assembly-CSharp`, version `0.0.0.0`; file/product version `0.0.0.0` | `38E32C3372F9D8D9F1CC472C43B62168F3D4003007ECD13E6A854108D076EA17` | Length: 3,034,624 bytes; MVID `540f0e40-727e-4ed5-a8b6-1d988c4ec8e4` |
| `steam_appid.txt` | Contains `1342330` | `7596178140EBF67DFB2F833015C86778F3835E6817AE9E2DB9A5AFCC4B3E23F0` | Not a Steam install manifest or build record |

The executable and assembly in `MGT2-RoomProbe-Test` are byte-for-byte identical to those in the repository-nested candidate by SHA-256. The assembly MVIDs are also identical. Thus, the two local copies are the same build/file set; comparing them does not independently establish provenance or compatibility.

The local copy files have last-write timestamps of November 3, 2026. The RoomProbe copy's filesystem creation times are November 4, 2026, while the repository-nested copy's are November 3, 2026. These timestamps and paths are consistent with local copies, but are not proof of their original source.

## 5. Steam/build provenance

Available evidence:

- The local copies' `steam_appid.txt` says `1342330`.
- Steam's registered library list points to `F:\SteamLibrary` but does not list AppID `1342330`.
- The Steam common directory with the expected game name is missing the executable and managed data.
- `appmanifest_1342330.acf` is absent from both registered libraries.
- No MGT2 manifest/build ID or matching Steam installation record was found.

A matching filename, Unity executable version, assembly version `0.0.0.0`, matching local hashes, or `steam_appid.txt` alone does not establish that the assembly belongs to the supported installed game build.

## 6. Candidate verification and `GameDir`

**Existing candidate:** Not verified. It is physically located under `F:\Games-Mood\MGT2_OverhaulMod`, not under the registered Steam library path. It has no accompanying Steam app manifest/build identity. A second identical copy exists in the `MGT2-RoomProbe-Test` tree. The candidate may have originated from a game installation, but local evidence does not establish which installation or build.

**Exact `GameDir` to use:** No verified value can be recommended. The current configured value,

```text
F:\SteamLibrary\steamapps\common\Mad Games Tycoon 2
```

is not currently usable as a game assembly path because its executable and `Assembly-CSharp.dll` are absent. Leave project configuration unchanged until a complete supported installation is verified; do not substitute either local copy based only on matching metadata.

## 7. Recommended next step

Install or repair Mad Games Tycoon 2 through the intended Steam account/library. Then record the resulting install directory, matching `appmanifest_1342330.acf` fields (including `buildid` and `installdir`), executable version/hash, and `Assembly-CSharp.dll` version/hash/MVID. Verify that the assembly is physically inside that manifest-backed installation before changing `GameDir` or treating its APIs as supported.

No game was launched. No source, tests, project configuration, or assemblies were modified, copied, replaced, or overwritten. No tests were run.
