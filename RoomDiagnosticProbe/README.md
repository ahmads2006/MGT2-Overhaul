# MGT2 Room Diagnostic Probe

This temporary BepInEx 5 plugin observes room menu, construction, furniture,
staffing, work dispatch, save/load, and room lifecycle methods. By default it
does not change game behavior or vanilla save data. An opt-in, disposable
prototype adds a separate AI Research Department choice to the room-type
dropdown and routes successful construction into the main mod's persistent
department identity manager.

## Compatibility and dependencies

The plugin targets .NET Framework 4.7.2 and was compiled against the installed
game's:

- BepInEx `5.4.23.6`
- Harmony `2.9.0.0` (`0Harmony.dll`)
- Unity managed assemblies and `Assembly-CSharp.dll`

BepInEx and Harmony are supplied by the test profile; Unity/game assemblies are
supplied by the matching game installation. The prototype also requires the
main `MGT2_OverhaulMod` plugin, which owns sidecar persistence.

## Manual isolated-profile installation

Do not install this in the main game directory. Create/use a disposable game
copy with its own BepInEx 5.4.23.6 installation. For example, if the separate
test copy is at `F:\MGT2-RoomProbe-Test`, install both the main mod and probe
plugins in that copy:

`F:\MGT2-RoomProbe-Test\BepInEx\plugins\MGT2_RoomDiagnosticProbe.dll`

`F:\MGT2-RoomProbe-Test\BepInEx\plugins\MGT2_OverhaulMod.dll`

The source build output is:

`F:\Games-Mood\MGT2_OverhaulMod\RoomDiagnosticProbe\bin\Debug\MGT2_RoomDiagnosticProbe.dll`

The adjacent `.pdb` is not required. Launch the executable from the test copy,
not the main installation, and use only a disposable campaign.

## Enable, logs, and disable

The plugin is enabled by default. On its first launch, BepInEx creates:

`F:\MGT2-RoomProbe-Test\BepInEx\config\com.ahmad.mgt2.roomdiagnosticprobe.cfg`

To disable observations, edit that file and set:

```ini
[RoomDiagnosticProbe]
Enabled = false
```

Restart the game after changing the setting. The BepInEx log is:

`F:\MGT2-RoomProbe-Test\BepInEx\LogOutput.log`

Filter for `[RoomProbe]`. Typical records look like:

```text
[Info   : MGT2 Room Diagnostic Probe] [RoomProbe] RoomSelected: argumentType=2, selectedType=2
[Info   : MGT2 Room Diagnostic Probe] [RoomProbe] RoomConstructionPrefix: type=2, price=..., prefab='...'
[Info   : MGT2 Room Diagnostic Probe] [RoomProbe] RoomInitialized: roomId=..., type=2, name='...', gameObject='...', employees=..., workstations=...
[Info   : MGT2 Room Diagnostic Probe] [RoomProbe] EmployeeRoomAssignment: employeeId=..., roomId=..., resolvedRoomId=..., roomType=...
[Info   : MGT2 Room Diagnostic Probe] [RoomProbe] LoadRoomsPostfix: roomId=..., type=..., ...
```

These are format examples, not captured game output. The probe bounds menu
hierarchy logging and deduplicates frequent furniture/employee-work observations.
It does not record employee names.

The prototype is disabled by default. To enable it in the disposable test
installation, set:

```ini
[RoomDiagnosticProbe]
EnableAIDepartmentBuildPrototype = true
```

Restart the game after changing the setting. When enabled, the prototype inserts
an `AI Research Department` row after the vanilla `Option3` Research Room row.
It replaces the cloned row's button with a fresh button that has no persistent
UnityEvent listeners, then routes its single runtime handler through the
verified vanilla `GUI_Main.DROPDOWN_BuildRoom(2)` callback. It only marks a new
type-2 room created during that selection through the main mod's
`AIResearchDepartments` manager. Department IDs and schema-versioned records
are written to the existing per-save sidecar under `AIResearchDepartments`,
then reconciled against loaded physical type-2 rooms. Selection/cancellation
state remains transient. Copy and move operations preserve identity only when
the probe can identify one corresponding room; ambiguous copies are left
unmarked. The original Research Room row is not modified.

At startup, the probe resolves each observation target by its declaring type and
full parameter signature. Missing or incompatible methods are skipped with one
warning each, followed by a `[RoomProbe] Patch startup summary` with resolved,
skipped, and failed target counts. For example, the vanilla research work target
is `characterScript.WORK_Forschung(roomScript rS_)`.

## Removal

1. Exit the test game.
2. Delete `F:\MGT2-RoomProbe-Test\BepInEx\plugins\MGT2_RoomDiagnosticProbe.dll`.
3. Optionally delete `F:\MGT2-RoomProbe-Test\BepInEx\config\com.ahmad.mgt2.roomdiagnosticprobe.cfg`.
4. Restart the test profile; BepInEx/Harmony hooks are removed when the plugin
   unloads. The main game installation remains untouched.
