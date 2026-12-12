# MGT2-Overhaul

Source code, tests, and development documentation for the Mad Games Tycoon 2 overhaul mod.

The repository intentionally excludes the installed game, game data and saves, build output, and machine-specific IDE settings. Building the mod requires a local Mad Games Tycoon 2/BepInEx installation; project files currently contain local game-directory references.

## Repository contents

- `Core/`, `Systems/`, `Patches/`, and `Plugin.cs`: mod source
- `Tests/`: test runner and tests
- `RoomDiagnosticProbe/`: diagnostic project
- `docs/` and root Markdown files: design and development reports
- `lib/Newtonsoft.Json.dll`: dependency used by the test project; see its license notice

