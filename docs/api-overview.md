# API reference

Everything a plugin reads hangs off the static `OriathHub.Core` object. The host runs the memory-reading pipeline and exposes parsed results as managed objects — you read those; you do not write to game memory.

**Contents**

- Game data: [Core entry points](#core-entry-points) · [Process and window state](#process-and-window-state) · [Game state guard](#game-state-guard) · [Area instance](#area-instance) · [Kill tracking](#kill-tracking) · [World data](#world-data) · [Entity](#entity) · [Components](#components) · [Server data and inventories](#server-data-and-inventories)
- League content: [Expedition](#expedition) · [Conquerors of Wraeclast](#conquerors-of-wraeclast) · [Sanctum floor map](#sanctum-floor-map)
- UI and prices: [UI panels](#ui-panels) · [Shared item prices](#shared-item-prices)
- Host services: [Coroutine events](#coroutine-events) · [Preloaded files](#preloaded-files) · [Drawing](#drawing) · [Logging](#logging) · [Focus helpers](#focus-helpers) · [Input](#input) · [Settings helpers](#settings-helpers) · [Profiling](#profiling)
- Low level: [Raw memory reads](#raw-memory-reads) · [Custom remote objects](#custom-remote-objects) · [Reading `.dat` tables](#reading-datdatc64-tables-by-name)

A version in brackets, such as *(SDK 0.36.0)*, is the first SDK that has the member.

---

## Core entry points

| Member | Type | Description |
|---|---|---|
| `Core.Process` | `GameProcess` | Process/window state and the raw memory-read facade. |
| `Core.States` | `GameStates` | The state machine — `GameCurrentState`, `InGameStateObject`, `AreaLoading`. |
| `Core.Overlay` | `OriathOverlay` | The ImGui overlay — texture loading and window area. |
| `Core.OHSettings` | `State` | The host's own settings, shared with the host settings window. Treat as read-only: its members are public fields, so a write changes live host behaviour for every plugin and is saved to the user's config. `WindowLayout` says which [window layout](settings-page.md#the-two-window-layouts) the player chose (SDK 0.38.0). |
| `Core.CurrentAreaLoadedFiles` | `LoadedFiles` | All game files preloaded for the current area. |
| `Core.Prices` | `PriceService` | Shared, cache-backed item prices. Price against the global `Core.Prices.League`. |
| `Core.CoroutinesRegistrar` | `List<ActiveCoroutine>` | Host-owned diagnostics list for long-lived coroutines. **Not thread-safe — touch it only from the render thread** (`DrawUI`, coroutines). Prefer `StartCoroutine(...)` on `PluginBase`, which cancels your coroutine automatically on disable/reload/unload. Adding a coroutine here only makes it visible in host diagnostics; you must still keep its handle and cancel it in `OnDisable`. |
| `Core.IsControllerMode` | `bool` | `true` while the game uses its gamepad UI. Detected every frame. See [Controller mode](#controller-mode). |
| `Core.GetVersion()` | `string` | OriathHub version string. |

---

## Process and window state

`Core.Process` (`GameProcess`) exposes the current game process state and the raw memory-read facade.

| Member | Type | Description |
|---|---|---|
| `Pid` | `uint` | Game process ID, or `0` when the game is detached. |
| `Foreground` | `bool` | `true` when the game window is the foreground window. Sampled about once per second, so it can lag; use `FocusHelper.IsGameForeground()` to gate hotkeys and automation. |
| `WindowArea` | `Rectangle` | Game client rectangle in monitor/screen coordinates. |

For focus checks see [Focus helpers](#focus-helpers). For memory access see [Raw memory reads](#raw-memory-reads).

---

## Game state guard

Most data only exists while in-game. Always check before reading:

```csharp
using OriathHub.RemoteEnums;

if (Core.States.GameCurrentState != GameStateTypes.InGameState)
    return;

var inGame = Core.States.InGameStateObject;
var area   = inGame.CurrentAreaInstance;   // entities, player, terrain
var world  = inGame.CurrentWorldInstance;  // world-to-screen matrix, area metadata
var ui     = inGame.GameUi;               // in-game UI panels
```

The current area name is always available, even on the loading screen:

```csharp
string areaName = Core.States.AreaLoading.CurrentAreaName;
```

**`AreaLoadingState` members:**

| Member | Type | Description |
|---|---|---|
| `CurrentAreaName` | `string` | Display name of the current area; updated when an area change completes. |
| `IsLoading` | `bool` | `true` while the area loading screen is shown. Updated every frame; `false` while the game is not attached. |
| `TotalLoadingScreenTimeMs` | `uint` | The game's cumulative loading-screen time for the session, in milliseconds. Advances only while loading and never resets — subtract two readings to time a load. |

```csharp
// Skip work (and noisy logs) while the loading screen is up.
if (Core.States.AreaLoading.IsLoading)
    return;
```

To react once per zone change, subscribe to `RemoteEvents.AreaChanged` (raised shortly after loading finishes) instead of polling `IsLoading`.

**`GameStates` members:**

| Member | Type | Description |
|---|---|---|
| `GameCurrentState` | `GameStateTypes` | Current game state, such as `InGameState` or `GameNotLoaded`. The Esc (pause) menu does not switch it to `EscapeState`; use `GameUi.IsEscapeMenuOpen`. |
| `InGameStateObject` | `InGameState` | In-game data root. Valid only while the in-game state exists. |
| `AreaLoading` | `AreaLoadingState` | Loading-screen state, including `CurrentAreaName`. |
| `AllStates` | `Dictionary<IntPtr, GameStateTypes>` | Known game-state addresses resolved by the host. Mostly useful for diagnostics. |

---

## Area instance

`inGame.CurrentAreaInstance` (`AreaInstance`) is the top-level source of in-game data.

| Member | Type | Description |
|---|---|---|
| `Player` | `Entity` | The local player entity. |
| `AwakeEntities` | `ConcurrentDictionary<EntityKey, Entity>` | All awake (interactive) entities — monsters, chests, players, NPCs, shrines. |
| `EntitiesAddedThisFrame` | `IReadOnlyList<Entity>` | Entities that appeared this frame. Empty on zone-change frames. |
| `EntitiesRemovedThisFrame` | `IReadOnlyList<Entity>` | Entities removed this frame (last-known state). Empty on zone-change frames. |
| `GetAwakeEntitiesSnapshot()` | `IReadOnlyList<Entity>` | Point-in-time copy of `AwakeEntities`. Use it to discover entities that already exist when your plugin starts observing — present at zone-in, or already awake when the plugin is enabled/reloaded mid-area — which the per-frame delta lists never report. |
| `KillTracker` | `KillTracker` | The player's kills, only while a lease from `AreaInstance.RequestKillTracking()` is held. See [Kill tracking](#kill-tracking) *(SDK 0.40.0)*. |
| `ServerDataObject` | `ServerData` | Player progression and inventory pointers. |
| `CurrentAreaLevel` | `int` | Monster level of the current area. |
| `AreaHash` | `string` | Unique hex hash for this area instance. |
| `NetworkBubbleEntityCount` | `int` | Total entity count inside the network bubble. |
| `UselessAwakeEntities` | `int` | Count of awake entities currently classified as no longer useful. |
| `EntityCaches` | `List<DisappearingEntity>` | Obsolete and always empty since SDK 0.44.0. The host removes disappeared entities itself, so use `AwakeEntities`. |
| `TerrainMetadata` | `TerrainInfo` | Raw terrain metadata wrapper for the current area. |
| `GridHeightData` | `float[][]` | Per-grid-cell terrain height, indexed `[y][x]`. |
| `GridWalkableData` | `byte[]` | Raw walkability bitfield for the current area. |
| `TgtTilesLocations` | `Dictionary<string, List<Vector2>>` | Grid positions of named map tiles (useful for detecting league-mechanic spawn tiles). |
| `Rooms` | `List<AreaRoom>` | The rooms the area was generated from, read from its terrain graph. Each has the room asset `Name` (e.g. `Metadata/Terrain/Gallows/Act1/1_2/Rooms/Unique/campsite_02.arm`), its tile-space `MinTile`/`MaxTile` bounds, the same bounds in grid space as `MinGrid`/`MaxGrid`, and `ContainsGridPosition(Vector2)`. Use it to scope a position to a named room. Empty when the area exposes no graph. |
| `WorldToGridConvertor` | `float` | Divide a world-space coordinate by this to obtain a grid coordinate. |
| `TryGetAreaStat(stat, out int value)` | `bool` | Value of one modifier stat applied to the whole area (a map mod, a league mod). Pass a `GameStats` (SDK 0.44.0 or later). The older overload takes the raw `int` id of the running game; those ids move with game patches, so do not cast a `GameStats` to `int` for it. Binary search over the area's sorted stat block; reads on call, so cache the result if you need it every frame. |
| `GetAreaStats()` | `IReadOnlyList<AreaStat>` | Every modifier stat on the area as `(Id, Value)` pairs, in the game's order. `Id` is the raw id of the running game, not a `GameStats` number. Reads the whole block — prefer `TryGetAreaStat` for a single stat. |

```csharp
// Find the grid positions of a named tile that sit inside a particular room,
// e.g. only the chests that are actually in the campsite.
var campsites = area.Rooms
    .Where(room => room.Name.Contains("campsite", StringComparison.OrdinalIgnoreCase))
    .ToList();

foreach (var (tileName, positions) in area.TgtTilesLocations)
{
    foreach (var position in positions)
    {
        if (campsites.Any(room => room.ContainsGridPosition(position)))
        {
            Log.Info($"{tileName} at {position} is inside the campsite");
        }
    }
}
```

```csharp
// Iterate every awake entity
foreach (var (key, entity) in area.AwakeEntities)
{
    if (!entity.IsValid) continue;
    // use entity
}

// React to entities appearing this frame
foreach (var entity in area.EntitiesAddedThisFrame)
    Log.Info($"appeared: {entity.Path}", Name);

// React to entities leaving this frame
foreach (var entity in area.EntitiesRemovedThisFrame)
    Log.Info($"removed: {entity.Path}", Name);
```

> Both delta lists are empty on the zone-change frame — a transition is a bulk reset, not per-entity churn, so use `RemoteEvents.AreaChanged` to react to zone changes. They are also pure per-frame deltas: on their own they never report entities that were already alive before your plugin started observing (present at zone-in, or already awake when the plugin is enabled or reloaded mid-area). Seed that initial set once from `GetAwakeEntitiesSnapshot()` — in `OnEnable` and on `RemoteEvents.AreaChanged` — then follow later arrivals through `EntitiesAddedThisFrame`.

**`TerrainInfo` properties:**

| Member | Type | Description |
|---|---|---|
| `TotalTiles` | `StdTuple2D<long>` | Total tile dimensions. |
| `TileDetailsPtr` | `StdVector` | Native vector pointer for tile details. |
| `GridWalkableData` | `StdVector` | Native vector for walkability data. The parsed byte array is available on `AreaInstance.GridWalkableData`. |
| `GridLandscapeData` | `StdVector` | Native vector for landscape data. |
| `BytesPerRow` | `int` | Number of bytes per terrain-data row. |
| `TileHeightMultiplier` | `short` | Height multiplier used by terrain data. |

---

## Kill tracking

*(SDK 0.40.0)* `area.KillTracker` counts the monsters the player kills and lists each kill as it happens. The host does this only while a plugin asks for it. Request a lease in `OnEnable` and dispose it in `OnDisable`:

```csharp
private IDisposable killLease;

public override void OnEnable(bool isGameOpened) =>
    this.killLease = AreaInstance.RequestKillTracking();

public override void OnDisable()
{
    this.killLease?.Dispose();
    this.killLease = null;
}
```

**`KillTracker` members:**

| Member | Type | Description |
|---|---|---|
| `IsActive` | `bool` | `true` while kills are counted. `false` without a lease, and for a moment after entering an area. |
| `CharacterKills` | `int` | All monsters the character has ever killed, from the game's own counter. |
| `Area` | `KillTotals` | Kills since the player entered the area. Entering it again starts over. |
| `Session` | `KillTotals` | Kills since the first lease was requested. Starts over when the player changes character, and when no plugin holds a lease any more. |
| `KillsThisFrame` | `IReadOnlyList<MonsterKill>` | Kills identified this frame. Rebuilt every frame, so read it once per frame. |

`Area` is a new object in every area, and `Session` in every session. Read them through `KillTracker` each time instead of keeping them.

**`KillTotals` members:**

| Member | Type | Description |
|---|---|---|
| `Total` | `int` | Number of kills, from the game's own counter. |
| `Identified` | `int` | How many of them were matched to a monster. |
| `GetByRarity(rarity)` | `int` | Identified kills of one rarity. |
| `ByMonster` | `IReadOnlyDictionary<string, int>` | Identified kills for each monster, by `MonsterKill.MonsterPath`. |

**`MonsterKill` members:**

| Member | Type | Description |
|---|---|---|
| `EntityId` | `uint` | Id of the monster, the same as `Entity.Id`. |
| `Path` | `string` | Path of the monster, the same as `Entity.Path`. |
| `MonsterPath` | `string` | `Path` without the level at its end (`@17`), so it is the same in every area. |
| `Rarity` | `Rarity` | Rarity of the monster. |
| `GridPosition` | `Vector2` | Where it died, in grid units. |
| `TimeUtc` | `DateTime` | When it died, in UTC. |
| `KillerIsPlayer` | `bool` | `true` when the game names the player as the killer. The game stores this for deaths by damage over time. When it is `false`, the kill was matched only by its time. |

```csharp
// In DrawUI or a per-frame coroutine
var kills = Core.States.InGameStateObject.CurrentAreaInstance.KillTracker;
foreach (var kill in kills.KillsThisFrame)
{
    if (kill.Rarity == Rarity.Unique)
    {
        Log.Info($"Killed {kill.MonsterPath}", Name);
    }
}

ImGui.Text($"This map: {kills.Area.Total}, rares: {kills.Area.GetByRarity(Rarity.Rare)}");
```

The game's counter says that there was a kill, but not of what. The host finds the monster that died at that moment, so keep in mind:

- `Total` is exact. `Identified` can be lower, for example when a monster was gone before the host saw it die, or while a kill of the last 0.15 seconds is still being matched.
- The game does not count everything that dies. In a test, summoned objects and a monster that came back to life and died again were not counted.
- When another player kills a monster next to you at the same moment as your own kill, the wrong one of the two can be listed. `KillerIsPlayer` tells you which kills are certain. `Total` is not affected.

---

## World data

`inGame.CurrentWorldInstance` (`WorldData`).

| Member | Type | Description |
|---|---|---|
| `AreaDetails` | `WorldAreaDat` | Metadata row from WorldArea.dat for the current area. |
| `WorldToScreen(worldPos)` | `Vector2` | Converts a `StdTuple3D<float>` world position to 2D screen coordinates. |
| `WorldToScreen(worldPos, height)` | `Vector2` | Same, but with an explicit height override (e.g. `render.TerrainHeight`). |
| `WorldToScreen(Vector2, height)` | `Vector2` | 2D world position overload. |
| `TryWorldToScreen(…, out screen)` | `bool` | Same three overloads. Returns `false`, with `screen` set to zero, when the position is behind the camera. `WorldToScreen` gives a mirrored point there, so use this one for lines and shapes that reach far from the player. SDK 0.44.0 or later. |

**`WorldAreaDat` properties:**

| Member | Type | Description |
|---|---|---|
| `Id` | `string` | Area identifier string (e.g. `"1_1_1"`). |
| `Name` | `string` | Display name (e.g. `"The Twilight Strand"`). |
| `Act` | `int` | Act number. |
| `IsTown` | `bool` | True if the area is a town. |
| `IsHideout` | `bool` | True if the area is a hideout. |
| `HasWaypoint` | `bool` | True if the area has a waypoint. |
| `IsBattleRoyale` | `bool` | True if the area is an Exile Royale area. |
| `VariantId32` | `int` | Wide numeric variant id on the row. League content uses it to tell variants of one area apart (e.g. a larger version of an encounter). |
| `VariantId16` | `short` | Narrow numeric variant id on the row; see `VariantId32`. |

```csharp
var details = world.AreaDetails;
if (details.IsTown || details.IsHideout)
    return; // skip overlay in safe zones

// Convert world position to screen
if (entity.TryGetComponent<Render>(out var render) &&
    world.TryWorldToScreen(render.WorldPosition, out var screen))
{
    ImGui.GetBackgroundDrawList().AddCircleFilled(screen, 5f, 0xFF00FF00);
}
```

---

## Entity

### Properties

| Member | Type | Description |
|---|---|---|
| `Path` | `string` | Asset path (e.g. `"Metadata/Monsters/Mercenaries/..."`). |
| `TypeHash` | `uint` | Hash of the entity's type, shared by every entity of one kind. The game compares it to tell entity kinds apart. |
| `Id` | `uint` | Unique ID within the current area instance. |
| `IsValid` | `bool` | Whether the entity is present in game memory this frame. |
| `EntityType` | `EntityTypes` | Broad classification. |
| `EntitySubtype` | `EntitySubtypes` | Narrower classification. |
| `EntityState` | `EntityStates` | Current lifecycle state. |
| `Zones` | `NearbyZones` | Flags: `None`, `InnerCircle`, `OuterCircle`. Whether the entity is inside the player's inner/outer radius; an entity in the inner circle has both flags. |
| `EntityCustomGroup` | `int` | User-defined group number for POI monsters and special objects. |
| `CanExplodeOrRemovedFromGame` | `bool` | Host cleanup hint: `true` for entities that can disappear from memory while inside the network bubble. |
| `ConsecutiveInvalidFrames` | `int` | How many frames in a row this entity has been invalid. |
| `ComponentNames` | `IReadOnlyCollection<string>` | Snapshot of every game component currently present on the entity, including components with no registered wrapper. |

### Wrapping an entity or item address

`Entity` and `Item` have public constructors that take a raw address, for entities the host does not hand you directly — e.g. an item pointer read from a plugin-specific UI element, or `Sockets.SocketedItemAddresses`. No offsets needed: the host resolves the path and component map.

| Constructor | Use for |
|---|---|
| `new Item(address)` | Inventory, stash, socketed, and reward items (anything that is not a world entity). Exposes `Path` and `TryGetComponent<T>`, with `EntityType = Item` and `EntitySubtype = InventoryItem` after a successful base read. Check `IsValid`: it is `false` when the base read or component-map initialization fails. |
| `new Entity(address)` | World entities (monsters, chests, players, …). Runs the host's classification; `IsValid` is `false` when the address is not a live world entity. |

```csharp
using OriathHub.RemoteObjects.Components;               // Stack
using OriathHub.RemoteObjects.States.InGameStateObjects; // Item

var item = new Item(itemAddress);
if (!item.IsValid)
    return; // unavailable or unreadable item; try again on a later update

var count = item.TryGetComponent<Stack>(out var stack) ? stack.Count : 1;
Log.Info($"{item.Path} x{count}", Name);
```

Construction reads the component map immediately, so avoid constructing many instances per frame when you can keep one. Reassigning the same address re-reads already-loaded components but does not rebuild the component map — construct a new instance when the address may now hold a different item. For world entities the host already tracks, use the instances from `AreaInstance.AwakeEntities`; a separately constructed `Entity` is not part of the host's entity pipeline.

### EntityTypes

| Value | Meaning |
|---|---|
| `Monster` | Hostile or neutral creature. |
| `Player` | A player character (self or party member). |
| `Chest` | Chest, strongbox, or league chest. |
| `Shrine` | A shrine entity. |
| `NPC` | Non-player character. |
| `Renderable` | Positioned object with no other classification (opt-in, disabled by default). |
| `DeliriumSpawner` | Delirium ShardPack spawner. |
| `DeliriumBomb` | Delirium volatile bomb. |
| `OtherImportantObjects` | Objects matching the `SpecialMiscObjPaths` host setting. |
| `Item` | Item entity — ground drop (`WorldItem`) or inventory item (`InventoryItem`). |
| `Unidentified` | Not yet classified. |

### EntitySubtypes (selection)

**Players:** `PlayerSelf`, `PlayerOther`  
**Chests:** `Strongbox`, `ExpeditionChest`, `BreachChest`, `ChestWithMagicRarity`, `ChestWithRareRarity`  
**Monsters:** `POIMonster`, `PinnacleBoss`  
**NPCs:** `SpecialNPC`  
**Items:** `WorldItem`, `InventoryItem`

### EntityStates

| Value | Meaning |
|---|---|
| `None` | Normal, active. |
| `Useless` | Dead, opened, or otherwise no longer relevant. The host stops updating the entity for the rest of the area, so skip it. |
| `MonsterFriendly` | Monster is friendly to the player. |
| `PinnacleBossHidden` | Pinnacle boss is in its hidden/invulnerable phase. |
| `PlayerLeader` | This player entity is the designated party leader. |

### Methods

```csharp
// Get a component — always use TryGetComponent; presence is not guaranteed
if (entity.TryGetComponent<Life>(out var life)) { /* ... */ }

// Pass shouldCache: false to avoid adding a new instance to the entity's cache.
// An already-cached instance is still reused.
if (entity.TryGetComponent<Life>(out var uncachedLife, shouldCache: false)) { /* ... */ }

// Get the address of a component that has no SDK class, to read it with your own struct.
// MyBeam stands for a struct in your plugin.
if (entity.TryGetComponentAddress("Beam", out var address) &&
    Core.Process.ReadMemory<MyBeam>(address, out var beam)) { /* ... */ }

// Grid-space distance between two entities; 0 when either has no Render component
int dist = entity.DistanceFrom(area.Player);  // in grid units

// Check whether a monster was (or currently is) a specific subtype
// Returns true even if the entity was later re-classified to POIMonster
if (entity.IsOrWasMonsterSubType(EntitySubtypes.PinnacleBoss)) { /* ... */ }

// Discover unsupported components before writing a custom wrapper.
foreach (var componentName in entity.ComponentNames) { /* inspect name */ }
if (entity.HasComponent("Life")) { /* present, whether or not it has been materialized */ }
```

---

## Server data and inventories

`area.ServerDataObject` (`ServerData`) exposes player server-side data wrappers, including access to every loaded inventory — equipment, the main inventory, and any open stash tabs.

| Member | Type | Description |
|---|---|---|
| `FlaskInventory` | `Inventory` | Inventory wrapper for the flask slots (`InventoryName.Flask1`). |
| `AvailableInventories` | `IReadOnlyCollection<InventoryName>` | Inventory names currently present on the player's server data. Stash tabs carry dynamic ids beyond the named `InventoryName` values and appear here as unnamed `InventoryName` casts. |
| `GetInventory(name)` | `Inventory` | Returns a cached, self-updating wrapper for the given inventory. Safe to call every frame — the host keeps its address and items current (~5×/sec). When the inventory is not present the wrapper has a zero address and empty `Items`, filling in automatically once it appears. Pass any value from `AvailableInventories` (including stash-tab casts). |
| `SanctumState` | `SanctumState` | The player's Sanctum resources (Sacred Water, honour lost, keys). Only populated while a lease from `ImportantUiElements.RequestSanctumData()` is held; refreshed ~5×/sec. See [Sanctum floor map](#sanctum-floor-map). |
| `Expedition` | `ClientExpedition` | The Expedition league controller for the current area. See [Expedition](#expedition). |

```csharp
// Price/inspect every loaded inventory, including open stash tabs.
var serverData = area.ServerDataObject;
foreach (var name in serverData.AvailableInventories)
{
    var inv = serverData.GetInventory(name);
    foreach (var item in inv.Items.Values)
    {
        if (!item.IsValid) continue;
        var count = item.TryGetComponent<Stack>(out var stack) ? stack.Count : 1;
        Log.Info($"{name}: {item.Path} x{count}", Name);
    }
}
```

**`Inventory` members:**

| Member | Type | Description |
|---|---|---|
| `TotalBoxes` | `StdTuple2D<int>` | Inventory dimensions in slots (`X` columns, `Y` rows). |
| `ServerRequestCounter` | `int` | Server request counter for this inventory. Useful for detecting inventory refreshes. |
| `Items` | `ConcurrentDictionary<IntPtr, Item>` | Items keyed by inventory item pointer. |
| `Entries` | `IReadOnlyList<InventoryEntry>` | Distinct items with authoritative `X`, `Y`, `Width`, and `Height`. |
| `TryGetEntryAtSlot(x, y, out entry)` | `bool` | Resolves the occupied entry at a logical inventory slot. |
| `this[y, x]` | `Item` | Item at a zero-based row/column slot. Returns an invalid zero-address item when the slot is empty or out of range. |

`Item` derives from `Entity`. Inventory items use `EntityTypes.Item` and `EntitySubtypes.InventoryItem`, so component access works the same way:

```csharp
var flasks = area.ServerDataObject.FlaskInventory;
for (var y = 0; y < flasks.TotalBoxes.Y; y++)
{
    for (var x = 0; x < flasks.TotalBoxes.X; x++)
    {
        var item = flasks[y, x];
        if (!item.IsValid)
            continue;

        if (item.TryGetComponent<Mods>(out var mods))
            Log.Info($"{item.Path}: {mods.Rarity}", Name);
    }
}
```

---

## Expedition

`area.ServerDataObject.Expedition` (`ClientExpedition`) is the Expedition league controller. It is
present only while the player is in an area running an Expedition encounter; everywhere else its
address is zero, `IsAvailable` is `false` and its lists are empty. It refreshes with the rest of the
server data (~5x/sec).

| Member | Type | Description |
|---|---|---|
| `IsAvailable` | `bool` | `true` while the player is in an area that runs an Expedition encounter. |
| `InstanceModifier` | `int` | Per-instance modifier the game feeds into its explosion radius formula. |
| `TrackedEntities` | `IReadOnlyList<IntPtr>` | Addresses of everything the encounter tracks: markers, rune forges and detonators. Match them against the area's entities. |
| `Chains` | `IReadOnlyList<ExpeditionChain>` | One chain per detonator, in the game's order. |
| `Refresh()` | `void` | Re-reads the controller now. Explosives are placed faster than the server data refreshes, so call this when following a placement in progress. Call it from the render thread, like the rest of the host's updates. |
| `ClientExpedition.TryGetRuneForge(entity, out RuneForgeState, out string failure)` | `static bool` | Reads a rune forge entity's selector. `failure` says what was missing when it returns `false`. |
| `IsGreatExpedition` | `bool` | The game treats this expedition as a great one, which raises the base radius and fuse. Decided by the area's variant ids: regular map expeditions carry it too. |
| `IsTreasureVariant` | `bool` | The area variant where an explosive's radius grows with the targets it covers. Use `GetPlacementRadius` there. |
| `ExplosionRadiusPct` / `ExplosionAreaPct` / `FuseLengthPct` | `int` | The area's explosive radius, explosive area and maximum placement distance +%. These come from map, waystone and atlas-node modifiers. `0` when the area has none. |
| `ExplosionRadius` | `int` | Explosion radius in grid units, as the game computes it. Multiply by `area.WorldToGridConvertor` for world units. |
| `FuseLimit` | `int` | Longest fuse, in grid units of path length, from the previous explosive (or the detonator) to the next. |
| `GetExplosionRadius(int extra)` | `int` | The radius for extra modifier points; `ExplosionRadius` is this with `0`. |
| `ClientExpedition.GetEntityBlastRadius(entity, explosionRadius)` | `static int` | The radius an explosion uses against one entity: plus the entity's `Positioned.ExplosionRadiusBonus` when the game can detonate it. |
| `ClientExpedition.IsInBlast(entity, point, explosionRadius)` | `static bool` | Whether an explosive at grid `point` hits `entity`, by the game's own test (whole-unit grid, squared distance). |
| `ClientExpedition.BlockedSpacingSquared` | `static int` | The game refuses an explosive whose squared grid distance to any placed one, of any chain, is this or less (SDK 0.37.0). |
| `ClientExpedition.IsOilDerrick(entity)` | `static bool` | Whether an entity is an oil derrick, the target that widens an explosion on the treasure variant (SDK 0.37.0). |
| `GetPlacementRadius(point, trackedEntities)` | `int` | The radius an explosive placed at `point` would get. Differs from `ExplosionRadius` only on the treasure variant, where each target it would be the first to cover adds to it. Pass the entities behind `TrackedEntities`. |

Stat ids and base values are read from the game's own code at each patch, so these stay right
without a plugin update. `ExplosionRadius`, `FuseLimit` and the percentages refresh with the
controller (and with `Refresh()`).

**`ExpeditionChain` properties:**

| Member | Type | Description |
|---|---|---|
| `Origin` | `StdTuple2D<int>` | Grid point of the detonator the chain starts at. |
| `MaxExplosives` | `int` | How many explosives the chain may hold in total. |
| `PlacedPoints` | `IReadOnlyList<StdTuple2D<int>>` | Grid points of the explosives placed so far, in placement order. |

**`RuneForgeState` properties:**

| Member | Type | Description |
|---|---|---|
| `RuneSlotCount` | `int` | Number of rune slots the forge has. |
| `LockedRuneSlotIndex` | `int` | Zero-based slot holding the pre-locked rune. |
| `LockedRuneIndex` | `int` | Rune table index of the pre-locked rune. |
| `LockedRuneName` | `string` | Display name of that rune; empty when it could not be named. |
| `SelectedRecipeIndex` | `int` | Recipe table index the player picked, or `-1` while none is picked. |
| `PropagationSlotIndexes` | `IReadOnlyList<int>` | Zero-based gold-framed slots; independent of the locked slot and possibly more than one. |
| `CanPropagate` | `bool` | Selector mode and area modifiers permit carryover. |
| `GetPropagationRuneIndexes(recipe)` | `IReadOnlyList<int>` | Distinct rune indexes from that recipe's framed slots. Shorter recipes leave absent slots empty; disabled carryover returns no runes. |
| `AcceptsAnyRune` | `bool` | The forge offers recipes whatever its locked rune is (SDK 0.37.0). `LockedRuneIndex` can be `-1` on such a forge. |
| `Fits(recipe, areaLevel)` | `bool` | Whether the forge's slots and locked rune allow a recipe at that area level (SDK 0.37.0). Prefer `ExpeditionRecipes.GetOffered`, which applies the whole rule. |

The locked rune is not necessarily the rune that propagates. Before recipe selection, evaluate the
candidate recipe's runes at the propagation slots; after selection, honor `SelectedRecipeIndex` even
when its reward has no market quote. To tell which remnant and recipe
an open reward panel belongs to, see [Rune-forge reward panel](#rune-forge-reward-panel).

```csharp
var expedition = area.ServerDataObject.Expedition;
if (expedition.IsAvailable && expedition.Chains.Count > 0)
{
    expedition.Refresh();                      // following a placement in progress
    foreach (var chain in expedition.Chains)    // maps can contain several detonators
        Log.Info($"{chain.PlacedPoints.Count}/{chain.MaxExplosives} placed from {chain.Origin}", Name);
    Log.Info($"radius {expedition.ExplosionRadius} grid " +
             $"({expedition.ExplosionRadius * area.WorldToGridConvertor:0} world), fuse {expedition.FuseLimit}", Name);
}

// Which tracked entities would an explosive at grid `point` (a StdTuple2D<int>) hit?
var trackedAddresses = new HashSet<IntPtr>(expedition.TrackedEntities);
var tracked = area.GetAwakeEntitiesSnapshot().Where(e => trackedAddresses.Contains(e.Address)).ToList();
var radius = expedition.GetPlacementRadius(point, tracked);
foreach (var entity in tracked)
{
    if (ClientExpedition.IsInBlast(entity, point, radius))
    {
        // ...
    }
}
```

### Expedition recipes

`ExpeditionRecipes` (namespace `OriathHub.RemoteObjects.FilesStructures`) parses the rune-forge tables
and keeps the result for as long as the game holds them at the same address. It is cleared on area
change, so read it through these members rather than caching rows yourself.

| Member | Type | Description |
|---|---|---|
| `All` | `IReadOnlyList<ExpeditionRecipe>` | Every recipe, in table order. Empty when the table is not loaded in this area. |
| `IsRuneTableLoaded` | `bool` | `false` when the rune table is not in this area's files - then no rune or recipe row resolves. |
| `TryGetRuneIndex(rowAddress, out int)` | `bool` | Resolves a rune row address to its index. |
| `TryGetRecipeIndex(rowAddress, out int)` | `bool` | Resolves a recipe row address to its index. |
| `TryGetRuneName(runeIndex, out string)` | `bool` | Display name of a rune by index. |
| `GetOffered(forge)` | `IReadOnlyList<ExpeditionRecipe>` | The recipes the game offers on a forge of the current area (SDK 0.37.0). Also leaves out recipes limited to other areas and one-time recipes the player already used. |
| `IsRareRune(runeIndex)` | `bool` | Whether the game shows the rune as a rare one: the purple runes, Power and Bait (SDK 0.37.0). |

**`ExpeditionRecipe` properties:** `Index`, `RewardName`, `RewardPath`, `RewardArtPath`, `RewardCount`,
`RuneCount`, `MinAreaLevel`, `MaxAreaLevel`, `RuneIndexes` (rune table indexes in slot order, `-1`
where one did not resolve) and `RuneWeights`.

**`ExpeditionRuneWeight` properties:** `SlotCount`, `RuneSlotIndex` (zero-based), `RuneIndex`,
`MinAreaLevel` - the condition under which a recipe that uses fewer runes than the forge has slots is
still offered.

```csharp
// Price the best reward a rune forge can still produce.
if (ClientExpedition.TryGetRuneForge(entity, out var forge, out var failure))
{
    foreach (var recipe in ExpeditionRecipes.GetOffered(forge))
    {
        var query = new PriceQuery { Path = recipe.RewardPath, ArtPath = recipe.RewardArtPath, StackCount = 1 };
        if (Core.Prices.TryGetPrice(in query, Core.Prices.League, out var quote))
            Log.Info($"{recipe.RewardCount}x {recipe.RewardName}: {quote.ExaltedValue * recipe.RewardCount:0.0} ex", Name);
    }
}
else
{
    Log.Info($"not a rune forge: {failure}", Name);
}
```

### Rune-forge reward panel

`RuneshapeRewardPanel` (namespace `OriathHub.RemoteObjects.UiElement`) finds the scrolling reward list
a rune forge opens. The host follows the game's own pointers from the game UI to the rune forge window
and its reward list, so the lookup is cheap enough to run every frame. `TryLocate` returns `false` while
the rune forge window is closed and while its list has no rows yet.

| Member | Type | Description |
|---|---|---|
| `TryLocate(out IntPtr panel, out IntPtr viewport)` | `static bool` | The panel's children are the reward rows; `viewport` is the scroll area a row has to be clipped against. |
| `TryReadRowLabel(rowAddress, out string label)` | `static bool` | The row's label, e.g. a reward name and its count. |
| `TryReadRowRecipe(rowAddress, out ExpeditionRecipe recipe, out IReadOnlyList<int> propagationSlots)` | `static bool` | The exact recipe and propagation slots of a reward row, independent of its label. |
| `TryGetCurrentRemnantId(out uint entityId)` | `static bool` | `Entity.Id` of the remnant the open panel belongs to. Use it instead of picking the nearest forge, since several forges can offer identical recipes. |

All of them return `false` when the UI data they need is unavailable.

Wrap the returned addresses in your own `UiElementBase` subclass (see
[Custom remote objects](#custom-remote-objects)) to get each row's position, size and visibility.

---

## Conquerors of Wraeclast

`ConquerorsUi` (namespace `OriathHub.RemoteObjects.UiElement`, SDK 0.26.0 or later) finds the Conquerors panels on the world
map and the endgame atlas, and reads the enemy army of the open mission or clicked atlas node and the
player's army. Call `TryRead` once per frame; the host
caches the panels and searches the UI again at most every 2 seconds while one is missing.

| Member | Type | Description |
|---|---|---|
| `TryRead(out ConquerorsUiState state)` | `static bool` | `false` when no Conquerors panel is visible or the troop table is not loaded. |
| `SlotsPerRow` / `SlotCount` | `const int` | The army has 2 rows of 4 slots. |

**`ConquerorsUiState` properties:**

| Property | Type | Description |
|---|---|---|
| `MissionModal` | `UiElementBase` | The mission modal; `null` when closed. |
| `AtlasNodePanel` | `UiElementBase` | The panel of a clicked Conquerors node on the endgame atlas; `null` when closed or when the node has no enemy army. |
| `OpenMission` | `ConquerorsMission` | The mission in the modal, or else the atlas node's mission (named after the node's map, 4 columns); `null` when neither is open. |
| `ArmyWindow` | `UiElementBase` | The army management window; `null` when closed. |
| `Battlefield` | `UiElementBase` | The battlefield preparation screen; `null` when closed. |
| `IsArmyBarVisible` | `bool` | The army bar at the bottom of the world map is visible. |
| `CatapultSlot` | `int` | In a siege battle (fortresses and strongholds), the slot the catapult must take, indexed like `Placements`; no troop stack can stand there. `-1` when the battle has no catapult or `Battlefield` is closed. SDK 0.27.0 or later. |
| `IsCatapultPlaced` | `bool` | The catapult already stands in `CatapultSlot`. SDK 0.41.0 or later. |
| `CatapultTile` | `UiElementBase` | The catapult's tile next to the army slots on the battlefield screen; `null` when the battle has no catapult. SDK 0.41.0 or later. |
| `PlacedSquads` | `ConquerorsPlacedSquad?[]` | The squads standing on the battlefield, by zone (indexed like `CatapultSlot`); `null` where a zone is empty. Only while `Battlefield` is open. SDK 0.41.0 or later. |
| `Zones` | `ConquerorsZone[]` | The player's battlefield zones on screen, indexed like `PlacedSquads`: `Center` and 4 `Corners`, ready to draw. They follow the battlefield's own camera, which `WorldToScreen` does not. Only while `Battlefield` is open. SDK 0.41.0 or later. |
| `HoveredZone` | `int` | The zone under the mouse on the battlefield, indexed like `PlacedSquads`; `-1` when there is none. SDK 0.41.0 or later. |
| `HeldSquad` | `ConquerorsHeldSquad?` | The squad on the cursor in the army window or on the battlefield screen; `null` when there is none. SDK 0.41.0 or later. |
| `Split` | `ConquerorsSplit` | The split window while it is open on a troop stack; otherwise `null`. SDK 0.41.0 or later. |
| `Placements` | `ConquerorsArmyStack?[]` | The 8 army slots, index `row * 4 + column`, row 0 = front; `null` where empty. |
| `Reserve` | `List<ConquerorsArmyStack>` | Reserve stacks with troops left, in the reserve grid's order. |
| `SlotTiles` | `UiElementBase[]` | The army slot elements, indexed like `Placements`: the army window's, or else those of the army bar on the battlefield screen (SDK 0.41.0 or later). Only while one of them is open. |
| `ReserveTiles` | `List<UiElementBase>` | One reserve tile per `Reserve` entry. Only while the window is open. |
| `ReserveViewport` | `UiElementBase` | The reserve grid's scroll area; a tile outside it is scrolled out of view. |

**`ConquerorsMission`:** `Name`, `Columns` (battlefield columns per army, 2 to 4) and `EnemyStacks`.
Each `ConquerorsEnemyStack` has `Troop`, `Row` (1 = front, 0 = back), `Column` and `Count`. Enemy column `c`
faces the player's column `Columns - 1 - c`. **`ConquerorsArmyStack`:** `Troop` (`null` when its row did not
resolve) and `Count`.

**`ConquerorsPlacedSquad`** and **`ConquerorsHeldSquad`:** `Troop`, `Count` and `ArmySlot`, the slot the squad
came from (`-1` when unknown, or when it was picked up from the reserve). `ConquerorsHeldSquad.IsCatapult` is
`true` for the catapult, which has no `Troop`. **`ConquerorsSplit`:** `Window`, `Slider`, `Confirm`, `Troop`,
`Count` (the count chosen now) and `Maximum`.

`ConquerorsTroopTypes` (namespace `OriathHub.RemoteObjects.FilesStructures`) reads the troop table:

| Member | Type | Description |
|---|---|---|
| `All` | `IReadOnlyList<ConquerorsTroopType>` | Every troop type, in table order. Empty outside the Conquerors areas. |
| `TryGetById(id, out ConquerorsTroopType)` | `static bool` | Looks a troop up by its Id, e.g. to restore a saved army. |

**`ConquerorsTroopType` properties:** `Index`, `Id`, `Name`, `Key`, `UnitPower`, `Properties`
(`ConquerorsTroopProperty`: `Id`, `Name`, and `TagId`, the tag an `Effective*` property doubles damage
against), `Tags` and `Resistances` (Ids such as `Ranged`, `Beast`, `FireResistant`).

```csharp
if (ConquerorsUi.TryRead(out var conquerors) && conquerors.OpenMission is { } mission)
{
    foreach (var enemy in mission.EnemyStacks)
        Log.Info($"{mission.Name}: {enemy.Count}x {enemy.Troop.Name} in column {enemy.Column}", Name);
}
```

---

## Shared item prices

`Core.Prices` owns provider downloads and the per-league disk cache. The economy league is a **global
host setting** chosen in *App settings → Prices* (*App Settings → Basic → poe.ninja Prices* in the side list layout); the host keeps that league's
catalogue warm. Plugins should price against `Core.Prices.League` and do **not** need to acquire a lease
for it:

```csharp
var league = Core.Prices.League;   // the global league the user selected
if (Core.Prices.TryGetPrice(item, league, out var quote))
    ImGui.Text($"{quote.DisplayName}: {quote.ExaltedValue:0.##} ex ({quote.Source})");
```

Use `GetStatus(league)`, `GetExaltedRate(unit, league)`, and `RequestRefresh(league)` for status,
conversion, and manual refresh. The initial provider is poe.ninja; callers depend on the host contract,
not provider JSON.

The provider, refresh interval, auto-refresh toggle, and on-disk cache location are also global host
settings in the same place (with a *Clear cache* action). Plugins don't
manage these — they only read prices for `Core.Prices.League`.

### Pricing without an `Item`

When you don't have a live `Item` entity — items you describe yourself, custom windows, non-inventory
mechanics — price from a `PriceQuery` instead. Supply the base-item `Path`, `Rarity`, the unique's art
path (`RenderItem.ResourcePath`, empty if none), and optional stack sizes:

```csharp
var query = new PriceQuery(
    Path: "Metadata/Items/Currency/CurrencyRerollRare",
    Rarity: Rarity.Normal,
    ArtPath: "",
    StackCount: 7);

if (Core.Prices.TryGetPrice(in query, Core.Prices.League, out var quote))
    ImGui.Text($"{quote.DisplayName}: {quote.ExaltedValue:0.##} ex");
```

| `PriceQuery` field | Notes |
|---|---|
| `Path` | Base-item metadata path. |
| `Rarity` / `ArtPath` | Uniques and tower augments are matched by art path, so it is required for them. |
| `StackCount` | Defaults to `1`. The quote covers the whole stack. |
| `MaxStackCount` | Defaults to `0`. Used to price shards as a fraction of the full item; when `0`, 20 is assumed. |

`TryGetPrice` returns `false` while the league's catalogue has not loaded and when the item is unknown.
`TryGetPrice(Item, …)` is a convenience wrapper that builds a `PriceQuery` from the item's components.

### Display currency

Quotes are always in Exalted Orbs. To show them in another currency, store a `PriceUnit` (`Exalted`,
`Divine`, `Chaos`) in your settings and divide by `GetExaltedRate(unit, league)`, the number of Exalted
Orbs one unit is worth. It is always 1 for `Exalted` and zero until the league's catalogue has loaded,
so fall back to Exalted on zero:

```csharp
public PriceUnit Unit = PriceUnit.Exalted;   // a settings field

// Settings: offer every unit, or pass your own array to limit the choice.
ImGuiHelper.IEnumerableComboBox("Display unit", PriceService.Units, ref settings.Unit);
// ImGuiHelper.IEnumerableComboBox("Display unit", new[] { PriceUnit.Exalted, PriceUnit.Chaos }, ref settings.Unit);

// Drawing: convert the quote.
var unit = settings.Unit;
var rate = Core.Prices.GetExaltedRate(unit, Core.Prices.League);
if (rate <= 0) { unit = PriceUnit.Exalted; rate = 1; }
ImGui.Text($"{quote.ExaltedValue / rate:0.##} {PriceService.GetUnitSuffix(unit)}");
```

| Member | Description |
|---|---|
| `PriceService.Units` | Every `PriceUnit`, in display order. |
| `PriceService.GetUnitSuffix(unit)` | Short label: `ex`, `div` or `c`. |
| `GetExaltedRate(unit, league)` | Exalted Orbs per one `unit`; 1 for `Exalted`, 0 before data. |
| `GetDivineToExaltedRate(league)` | Same as `GetExaltedRate(PriceUnit.Divine, league)`; kept for older plugins. |

For a "custom window" — one the host has no `ImportantUiElements` accessor for — see **Resolving a window
found via Game UiExplorer** under [UI panels](#ui-panels) for how to relocate it, then price each slot with
either of the two approaches above depending on whether you can resolve a live `Item`.

### Pricing a different league (advanced)

To price against a league other than the global one, acquire a lease for it (so its catalogue loads and
stays cached) and release it in `OnDisable`:

```csharp
private IDisposable? priceLease;

public override void OnEnable(bool isGameOpened) => priceLease = Core.Prices.Acquire("Hardcore");
public override void OnDisable() { priceLease?.Dispose(); priceLease = null; }
```

`Core.Prices.KnownLeagues` lists the leagues the provider offers. It holds only `Standard` and `Hardcore`
until `RequestLeagues()` has fetched the real list. Do not call `UseLeague` or `ClearCache`: they change the
global league and cache for the host and every other plugin.

**`ItemPrice` result:**

| Member | Type | Description |
|---|---|---|
| `DisplayName` | `string` | Provider-resolved display name, including a matched unique name when available. |
| `ExaltedValue` | `double` | Total stack value normalized to Exalted Orbs. |
| `Source` | `string` | Provider that produced the quote. |
| `UpdatedUtc` | `DateTime` | Timestamp of the immutable catalogue snapshot used for the quote. |

**`PriceServiceStatus` result:**

| Member | Type | Description |
|---|---|---|
| `IsLoading` | `bool` | A cache/provider refresh is currently running. |
| `HasData` | `bool` | At least one usable catalogue snapshot is available. |
| `UpdatedUtc` | `DateTime` | Timestamp of the available snapshot, or `default` before first load. |
| `Error` | `string` | Last refresh error; empty when the latest refresh succeeded. Cached data can remain usable after an error. |

See the complete [`SampleStashPricing`](../samples/SampleStashPricing) package consumer for lease cleanup,
data-phase pricing, status display, and drawing from visible cell geometry.

---

## Components

Retrieve any component with `TryGetComponent<T>`. Components live in `OriathHub.RemoteObjects.Components`. The entity caches the component object. While `IsValid` is `true`, **each call refreshes a cached component from game memory**, including repeated calls in the same frame; the string-name overload behaves the same way. Call it once per component, entity and frame, and pass the result around instead of asking again. The component object is shared and can be updated by another caller; copy the values you need if you want to keep a snapshot.

- When the entity is no longer valid (`IsValid` is `false`), an already-cached component is returned with its last known values instead of being refreshed. This does not make the entity live again; check `IsValid` before drawing moving entities. Setting the entity's address to zero clears its component cache and marks it invalid.
- A successful `TryGetComponent` means a wrapper exists, not that every memory read succeeded. Components can expose defaults or previous values after a failed read; handle missing or incomplete data and retry on a later update.
- Collections on `Actor`, `Buffs` and `Stats` are replaced with new instances on each update rather than cleared and refilled, so a reference you hold or are enumerating stays a consistent snapshot. `Mods` and `ObjectMagicProperties` refill the same lists, but only when the component's address changes.

```csharp
using OriathHub.RemoteObjects.Components;

if (entity.TryGetComponent<Life>(out var life))
{
    // The Life wrapper exists; use its current values.
}
```

All component classes inherit from `ComponentBase`, which exposes the remote `Address` inherited from `RemoteObjectBase`.

| Member | Type | Description |
|---|---|---|
| `Address` | `IntPtr` | Remote address of the component wrapper's backing memory. |
| `IsParentValid(parentEntityAddress)` | `bool` | Returns `true` if the component still belongs to the supplied entity address. Mostly useful for defensive raw-memory reads; `TryGetComponent<T>` handles normal plugin use. |

```csharp
if (entity.TryGetComponent<Life>(out var life) && !life.IsParentValid(entity.Address))
    return; // stale component from a torn frame; skip this entity
```

### Plugin-provided components and the registry

A component wrapper is just a `ComponentBase` subclass whose **type name matches the game's component name**. You can ship your own for a component the host does not model — give it a `public (IntPtr)` constructor and override `UpdateData`:

```csharp
using OriathHub.RemoteObjects.Components;

// Rename "ExampleComponent" to the real component name as the game reports it (visible in the
// entity inspector), and read your own offsets struct for its layout.
public sealed class ExampleComponent : ComponentBase
{
    public ExampleComponent(IntPtr address) : base(address) { }
    public int Value { get; private set; }

    protected override void UpdateData(bool hasAddressChanged)
    {
        if (Core.Process.ReadMemory<ExampleLayout>(this.Address, out var data))
            this.Value = data.Value;
    }
}

// Read it from any entity — the generic overload works across plugins with no host change:
if (entity.TryGetComponent<ExampleComponent>(out var c)) { /* c.Value */ }
```

See [examples — Provide a custom component](examples.md) for the full offsets-struct version.

When a plugin loads, the host reflects over its assembly and registers every such type in **`ComponentRegistry`**, a `name -> Type` map seeded with the host components. This lets a component be resolved by name when the concrete type is not known at compile time — for the entity inspector, or for one plugin to reach a component another plugin defined.

| Member | Description |
|---|---|
| `ComponentRegistry.TryResolve(name, out Type)` | Resolve a component name to its registered wrapper type. |
| `ComponentRegistry.TryCreate(name, address, out ComponentBase)` | Raw factory: resolve and construct a wrapper at an address (does not consult an entity's component list). |
| `ComponentRegistry.RegisteredNames` | Names that currently have a managed wrapper registered by the host or a plugin. This is not an entity's component list. |
| `entity.TryGetComponent(string name, out ComponentBase, shouldCache = true)` | Entity-scoped, name-based component access (the string counterpart of `TryGetComponent<T>`). |
| `entity.ComponentNames` | Names actually present on this entity, including unsupported components. Use this for discovery. |

```csharp
// Resolve and inspect a component by name (e.g. supplied at runtime):
if (entity.TryGetComponent("ExampleComponent", out var comp))
{
    // comp is ComponentBase; cast to the concrete type if you reference it, or read raw memory
}
```

Names already registered by the host (or an earlier plugin) win — a plugin cannot shadow a host component; the collision is logged and ignored. Registrations are dropped when a plugin is reloaded from disk, so the wrapper type does not pin the old assembly in memory.

---

### `Life`

Vitals for any living entity — monsters, players, some NPCs.

| Member | Type | Description |
|---|---|---|
| `IsAlive` | `bool` | `true` if current health > 0. |
| `Health` | `VitalInfo` | Health resource. |
| `Mana` | `VitalInfo` | Mana resource. |
| `EnergyShield` | `VitalInfo` | Energy shield resource. |
| `Ward` | `VitalInfo` | Ward resource. |

**`VitalInfo` properties:**

| Member | Type | Description |
|---|---|---|
| `Current` | `int` | Current amount. |
| `Total` | `int` | Maximum amount. |
| `PtrToLifeComponent` | `IntPtr` | Pointer to the underlying Life component vital block. Mostly useful for raw-memory diagnostics. |
| `Unreserved` | `int` | Maximum minus reserved. |
| `ReservedFlat` | `int` | Flat-reserved amount (e.g. from aura skills). |
| `ReservedPercent` | `int` | Percent reservation × 100 (2023 → 20.23 %). |
| `ReservedTotal` | `int` | Calculated total reservation. |
| `Regeneration` | `float` | Regen rate (positive while regenerating). |
| `CurrentInPercent()` | `int` | `Current` as a percentage of `Unreserved`. |
| `ReservedInPercent()` | `int` | `ReservedTotal` as a percentage of `Total`. |

```csharp
if (entity.TryGetComponent<Life>(out var life) && life.IsAlive)
{
    int hpPct = life.Health.CurrentInPercent();   // 0–100
    int maPct = life.Mana.CurrentInPercent();
    int esPct = life.EnergyShield.CurrentInPercent();

    bool lowLife = hpPct < 35;
}
```

---

### `Actor`

Animation state and active skill data for monsters and players.

| Member | Type | Description |
|---|---|---|
| `AnimationId` | `int` | Current `Animation.dat` row id. This is the stable value to compare in plugins. |
| `AnimationName` | `string` | Current animation name resolved from the game's loaded `Animation.dat`, with enum fallback when unavailable. |
| `Animation` | `Animation` (enum) | `[Obsolete]` (emits a build warning) compatibility fallback for older plugins. Prefer `AnimationId` or `AnimationName`; the enum can become stale when `Animation.dat` rows shift. |
| `ActiveSkills` | `Dictionary<string, ActiveSkillInfo>` | All known active skills, keyed by skill name. |
| `IsSkillUsable` | `HashSet<string>` | Names of skills currently off cooldown and usable. For most use-cases this is all you need; for per-skill cooldown details see `ActiveSkillCooldowns`. |
| `ActiveSkillCooldowns` | `Dictionary<uint, ActiveSkillCooldownInfo>` | Per-skill cooldown records, keyed by the packed skill/equipment id (`ActiveSkillCooldownInfo.SkillKey`). Matches the `UnknownIdAndEquipmentInfo` key in `ActiveSkillInfo`. |
| `DeployedEntities` | `int[256]` | Per-type count of deployed objects (totems, mines, minions …). Index is the deployed-object type ID. |

**`ActiveSkillInfo` properties:**

| Member | Type | Description |
|---|---|---|
| `ActiveSkillsDatId` | `uint` | Row ID in ActiveSkills.dat. |
| `TotalCooldownTimeInMs` | `int` | Cooldown duration in milliseconds. |
| `TotalUses` | `int` | Total number of times the skill has been used this session. |
| `UnknownIdAndEquipmentInfo` | `uint` | Packed gem socket / equipment info. Use as the key into `Actor.ActiveSkillCooldowns`. |
| `ActionTypesDatRow` | `IntPtr` | Pointer to the ActionTypes.dat row; its first field is the skill Id string. |
| `GrantedEffectsPerLevelDatRow` | `IntPtr` | Pointer to the GrantedEffectsPerLevel.dat row. |
| `GrantedEffectStatSetsPerLevelDatRow` | `IntPtr` | Pointer to the GrantedEffectStatSetsPerLevel.dat row. |

**`ActiveSkillCooldownInfo` properties:**

| Member | Type | Description |
|---|---|---|
| `SkillKey` | `uint` | Packed skill/equipment id — matches `ActiveSkillInfo.UnknownIdAndEquipmentInfo`. |
| `ActiveSkillsDatId` | `int` | Row ID in ActiveSkills.dat for this cooldown record. |
| `MaxUses` | `int` | Maximum simultaneous uses before the skill enters cooldown. |
| `TotalCooldownTimeInMs` | `int` | Full cooldown duration in milliseconds. |
| `TotalActiveCooldowns` | `int` | Number of currently active (unexpired) cooldown instances. |
| `CannotBeUsed` | `bool` | `true` when all uses are on cooldown (`TotalActiveCooldowns >= MaxUses`). Equivalent to the logic behind `IsSkillUsable`. |

```csharp
if (entity.TryGetComponent<Actor>(out var actor))
{
    bool isRunning = actor.AnimationName == "Run";
    int animationId = actor.AnimationId;

    if (actor.ActiveSkills.TryGetValue("Ice Strike", out var skill))
        Log.Info($"cooldown: {skill.TotalCooldownTimeInMs} ms", Name);

    bool canUse = actor.IsSkillUsable.Contains("Ice Strike");

    // Per-skill cooldown detail
    if (actor.ActiveSkills.TryGetValue("Ice Strike", out var iceStrike) &&
        actor.ActiveSkillCooldowns.TryGetValue(iceStrike.UnknownIdAndEquipmentInfo, out var cd))
    {
        Log.Info($"active cooldowns: {cd.TotalActiveCooldowns}/{cd.MaxUses}", Name);
    }
}
```

---

### `Buffs`

Active buffs and debuffs on an entity.

| Member | Type | Description |
|---|---|---|
| `StatusEffects` | `ConcurrentDictionary<string, StatusEffectInfo>` | All active effects, keyed by buff name. |
| `FlaskActive` | `bool[5]` | Whether each flask slot (0–4) is currently active. Only meaningful on the local player entity. |

**`StatusEffectInfo` properties:**

| Member | Type | Description |
|---|---|---|
| `BuffDefinationPtr` | `IntPtr` | Pointer to the buff definition row. The spelling matches the public API. |
| `BuffType` | `byte` | Raw buff type from the buff definition row; `4` is a flask effect. Cached per definition, so free to read. |
| `TotalTime` | `float` | Full duration in seconds (`float.MaxValue` for permanent effects). |
| `TimeLeft` | `float` | Remaining time in seconds. |
| `Charges` | `short` | Stack count. |
| `SourceEntityId` | `uint` | ID of the entity that applied the effect. |
| `FlaskSlot` | `short` | Source flask slot (0–4); -1 if not from a flask. |
| `Effectiveness` | `short` | Raw effectiveness modifier (display value = 100 + this). |

```csharp
if (entity.TryGetComponent<Buffs>(out var buffs))
{
    // Check for a specific debuff
    if (buffs.StatusEffects.TryGetValue("ignited", out var burn))
        Log.Info($"burning, {burn.TimeLeft:0.0}s left", Name);

    // Check the player's flask slots (local player only)
    bool flask1Active = buffs.FlaskActive[0];
    bool flask2Active = buffs.FlaskActive[1];
}
```

---

### `Render`

World-space and grid-space position.

| Member | Type | Description |
|---|---|---|
| `WorldPosition` | `StdTuple3D<float>` | 3D world position (X, Y, Z). Z points toward the entity's healthbar. Pass directly to `TryWorldToScreen`. |
| `GridPosition` | `StdTuple3D<float>` | 2D grid (map) position derived from world position. Z is always 0. |
| `TerrainHeight` | `float` | Height of the terrain tile the entity stands on. |
| `ModelBounds` | `StdTuple3D<float>` | Model bounding-box extents. |

```csharp
if (entity.TryGetComponent<Render>(out var render))
{
    // Draw text at the entity's screen position
    if (world.TryWorldToScreen(render.WorldPosition, out var screen))
    {
        ImGui.GetBackgroundDrawList().AddText(screen, 0xFFFFFFFF, entity.Path);
    }

    // Grid position — useful for minimap overlays
    float gx = render.GridPosition.X;
    float gy = render.GridPosition.Y;
}
```

---

### `Pathfinding`

Live navigation state — where an entity is moving and the path it is following. Present on entities that
navigate the area (monsters, minions, the player).

| Member | Type | Description |
|---|---|---|
| `IsMoving` | `bool` | `true` while the entity is actively following a path. |
| `PathWorldPositions` | `Vector2[]` | The computed path as world-space X/Y points, **destination-first**: index `0` is the destination it is heading toward, higher indices trace back toward where it came from (the entity sits near index `1`). Empty when idle. Pass each point to `TryWorldToScreen` (using the entity's world Z as the height) to draw the route. |
| `MoveDirection` | `StdTuple2D<float>` | Normalized 2-D heading (unit vector) the entity is moving toward. Zero-length when idle. |
| `CurrentNodeIndex` | `int` | Current waypoint node index, or `-1` when idle. |
| `TargetNodeIndex` | `int` | Target waypoint node index, or `-1` when idle. |

```csharp
if (entity.TryGetComponent<Pathfinding>(out var pf) && pf.IsMoving &&
    pf.PathWorldPositions.Length > 0 &&
    entity.TryGetComponent<Render>(out var render))
{
    var height = render.WorldPosition.Z;
    if (world.TryWorldToScreen(render.WorldPosition, height, out var from) &&
        world.TryWorldToScreen(pf.PathWorldPositions[0], height, out var destination)) // [0] = destination
    {
        ImGui.GetBackgroundDrawList().AddLine(from, destination, 0xFF00FFFF, 2f);
    }
}
```

The waypoint node indices point into an area-wide navigation graph the SDK does not expose — use
`PathWorldPositions` (already converted to world space) to draw the route, not the raw indices.

---

### `Positioned`

Faction and alignment.

| Member | Type | Description |
|---|---|---|
| `IsFriendly` | `bool` | `true` if the entity is on the player's side. |
| `Flags` | `byte` | Raw reaction flags byte. |
| `Rotation` | `float` | The entity's facing, in radians. Read from the game on access rather than refreshed for every entity — read it once per frame, not repeatedly. |
| `ExplosionRadiusBonus` | `int` | Extra hit radius, in grid units, of an explosion centred on this entity; `0` for entities the game never blows up. Read on access, like `Rotation`. |
| `TryGetGridPosition(out StdTuple2D<int> grid)` | `bool` | The entity's grid cell in whole units, the position the game measures Expedition ranges against. `false` until the game has placed the entity. Read on call, like `Rotation`. |

```csharp
if (entity.TryGetComponent<Positioned>(out var pos) && !pos.IsFriendly)
{
    // hostile
}
```

---

### `ObjectMagicProperties`

Rarity and mod data for monsters and chests.

| Member | Type | Description |
|---|---|---|
| `Rarity` | `Rarity` (enum) | `Normal`, `Magic`, `Rare`, `Unique`. |
| `Mods` | `List<(string name, (float value0, float value1) values)>` | All mods with numeric ranges. Value is `float.NaN` if the mod has no numeric value. |
| `ModNames` | `HashSet<string>` | All mod names for fast lookup. |
| `ModStats` | `Dictionary<GameStats, int>` | Stats granted by the entity's mods. |

```csharp
if (entity.TryGetComponent<ObjectMagicProperties>(out var omp))
{
    bool isRare    = omp.Rarity == Rarity.Rare;
    bool isBeyond  = omp.ModNames.Contains("MonsterConvertsOnDeath");
    bool isEnraged = omp.ModNames.Contains("MonsterEnraged");
}
```

---

### `Mods`

Like `ObjectMagicProperties` but for items (ground drops, inventory items). Mods are only read once when the address first changes, so this is safe to call on every frame.

| Member | Type | Description |
|---|---|---|
| `Rarity` | `Rarity` | `Normal`, `Magic`, `Rare`, `Unique`. |
| `ItemLevel` | `int` | Item level of the owning item (SDK 0.34.0). Mod tiers whose required level is above it cannot roll on the item. |
| `ImplicitMods` | `List<(string, (float, float))>` | Implicit mods. |
| `ExplicitMods` | `List<(string, (float, float))>` | Explicit (rolled) mods. |
| `EnchantMods` | `List<(string, (float, float))>` | Enchantment mods. |
| `HellscapeMods` | `List<(string, (float, float))>` | Hellscape mods. |
| `ModStats` | `Dictionary<GameStats, int>` | Stats granted by the item's mods (same shape as `ObjectMagicProperties.ModStats`). Only populated when the component address first changes (i.e. when the item is first seen). |

```csharp
if (entity.TryGetComponent<Mods>(out var mods))
{
    foreach (var (name, (v0, v1)) in mods.ExplicitMods)
        Log.Info($"{name}: {v0}–{v1}", Name);
}
```

---

### `Stats`

Numeric stat values, split by source.

| Member | Type | Description |
|---|---|---|
| `StatsChangedByItems` | `Dictionary<GameStats, int>` | Stats from equipped items. |
| `StatsChangedByBuffAndActions` | `Dictionary<GameStats, int>` | Stats from buffs and skills. |
| `TryGetStat(stat, out value)` | `bool` | Gets the value the game uses for a stat, or returns `false` when the entity does not have it. Added in SDK 0.44.0. |
| `CurrentWeaponIndex` | `int` | Active weapon set (0 = weapon I, 1 = weapon II). |
| `IsInShapeshiftedForm` | `bool` | `true` if the entity is currently in a shapeshifted form. |
| `ShapeshiftFormsDatRow` | `IntPtr` | Pointer to the active `ShapeshiftForms.dat` row, or `IntPtr.Zero` when not shapeshifted. Use this to identify which form is active via a raw read. |

Use `TryGetStat` unless you need to know where a stat comes from. When both dictionaries hold the same stat, the game uses the value in `StatsChangedByItems`, and so does `TryGetStat`.

`Stats` members are public fields (kept for compatibility with compiled plugins) — treat them as read-only; writing to them corrupts what the host and other plugins see. The two dictionaries are replaced with new instances on each update.

`GameStats` is a large enum in `OriathHub.RemoteEnums`. Browse it in your IDE for the full list of stats.

Since SDK 0.44.0 the host finds every stat in the running game by its name, and the numbers of `GameStats` never change again. A game patch that moves stat ids therefore no longer breaks a compiled plugin. A stat that is too new for `GameStats` shows up as a number above 1,000,000 that no enum member uses. Never compare a `GameStats` with a raw stat id that you read from game memory yourself.

```csharp
if (entity.TryGetComponent<Stats>(out var stats))
{
    // Check whether the entity is dead (stat-driven classification)
    if (stats.TryGetStat(GameStats.is_dead, out var dead) && dead > 0)
        return;

    // Check active weapon set
    bool dualWield = stats.CurrentWeaponIndex == 1;
}
```

---

### `Player`

Player-specific data. Present only on player entities.

| Member | Type | Description |
|---|---|---|
| `Name` | `string` | Character name. Updated only when the address first changes. |
| `Level` | `int` | Character level. |
| `Xp` | `uint` | Current experience points. |

```csharp
if (area.Player.TryGetComponent<Player>(out var playerComp))
{
    ImGui.Text($"{playerComp.Name}  Lv.{playerComp.Level}");
}
```

---

### `Chest`

State of a chest entity.

| Member | Type | Description |
|---|---|---|
| `IsOpened` | `bool` | `true` if the chest has been opened. |
| `IsStrongbox` | `bool` | `true` if this is a strongbox. |
| `StrongboxDatRow` | `IntPtr` | Pointer to the `StrongboxTypes.dat` row for this chest, or `IntPtr.Zero` when it is not a strongbox. Use this for a raw read of strongbox-type metadata. |
| `IsLabelVisible` | `bool` | `true` if the chest label is visible (breach/legion/normal chests). |

```csharp
if (entity.TryGetComponent<Chest>(out var chest) && !chest.IsOpened)
{
    // highlight unopened chest
}
```

---

### `Shrine`

| Member | Type | Description |
|---|---|---|
| `IsUsed` | `bool` | `true` if the shrine has been activated. |

```csharp
if (entity.TryGetComponent<Shrine>(out var shrine) && !shrine.IsUsed)
{
    // draw shrine indicator
}
```

---

### `MinimapIcon`

| Member | Type | Description |
|---|---|---|
| `IconName` | `string?` | Icon key from MinimapIcons.dat (e.g. `"RewardChestExpedition"`). `null` if not set. |

```csharp
if (entity.TryGetComponent<MinimapIcon>(out var icon) && icon.IconName != null)
    Log.Info($"minimap icon: {icon.IconName}", Name);
```

---

### `Targetable`

| Member | Type | Description |
|---|---|---|
| `IsTargetable` | `bool` | `true` if the entity is attackable and passes the game's own targetable rule. |
| `IsHighlightable` | `bool` | The game's own targetable flag. It must be `true` for the entity to be targetable, except for the few entity types the game always lets you target. |
| `IsTargettedByPlayer` | `bool` | `true` while the player's cursor is actively targeting this entity. |
| `HiddenfromPlayer` | `bool` | `true` when the entity is hidden from the player (contributes `false` to the combined `IsTargetable`). |
| `NeedsTrue` | `bool` | Internal flag that must be `true` for the entity to be targetable. |
| `MeetsQuestState` | `bool` | `true` when the entity's quest-state requirement is satisfied. |
| `NeedsFalse` | `bool` | `true` when the game tracks the entity's item requirement. The game does not use it to decide whether the entity is targetable, and since SDK 0.44.0 neither does `IsTargetable`. |

`IsTargetable` follows the rule the game uses when it picks a target. Besides the flags above, the rule uses a few that the SDK does not expose, so do not rebuild it from the individual flags. They are useful for debugging why a specific entity is not selectable.

```csharp
if (entity.TryGetComponent<Targetable>(out var targetable) && targetable.IsTargetable)
{
    // entity is interactable
}

// Debug why an entity is not targetable
if (entity.TryGetComponent<Targetable>(out var t) && !t.IsTargetable)
{
    Log.Info($"highlightable={t.IsHighlightable} hidden={t.HiddenfromPlayer} " +
             $"needsTrue={t.NeedsTrue} questOk={t.MeetsQuestState}", Name);
}
```

---

### `Transitionable`

For doors, levers, and similar interactive objects.

| Member | Type | Description |
|---|---|---|
| `CurrentState` | `int` | Transition state index (0 = closed/default, 1 = open; varies by object type). |

```csharp
if (entity.TryGetComponent<Transitionable>(out var door))
    Log.Info($"door state: {door.CurrentState}", Name);
```

---

### `TriggerableBlockage`

| Member | Type | Description |
|---|---|---|
| `IsBlocked` | `bool` | `true` if the blockage is currently closed/active. |

```csharp
if (entity.TryGetComponent<TriggerableBlockage>(out var blockage) && blockage.IsBlocked)
    Log.Info($"blocked: {entity.Path}", Name);
```

---

### `Charges`

Flask or skill charges.

| Member | Type | Description |
|---|---|---|
| `Current` | `int` | Current number of charges. |
| `PerUseCharge` | `int` | Charges consumed per use. |
| `MaxCharges` | `int` | Maximum charges the item can hold. Read once per component address, like `PerUseCharge`. |

```csharp
// PerUseCharge is 0 for items without a per-use cost (and before the component is read), so guard the division.
if (entity.TryGetComponent<Charges>(out var charges) && charges.PerUseCharge > 0)
{
    int uses = charges.Current / charges.PerUseCharge;
    ImGui.Text($"uses available: {uses}");
}
```

---

### `Stack`

Item stack size.

| Member | Type | Description |
|---|---|---|
| `Count` | `int` | Current stack size. |
| `MaxCount` | `int` | Maximum stack size for this item's base type; `0` when unavailable. |

```csharp
if (item.TryGetComponent<Stack>(out var stack))
    ImGui.Text($"stack: {stack.Count}/{stack.MaxCount}");
```

---

### `Quality`

Item quality. Present on items that can have quality.

| Member | Type | Description |
|---|---|---|
| `ItemQuality` | `int` | Quality in percent (e.g. `20` for 20%). |

```csharp
if (item.TryGetComponent<Quality>(out var quality))
    ImGui.Text($"quality: {quality.ItemQuality}%");
```

---

### `SkillGem`

Present on skill/support gem items.

| Member | Type | Description |
|---|---|---|
| `Level` | `int` | Gem level. |

```csharp
if (item.TryGetComponent<SkillGem>(out var gem))
    ImGui.Text($"gem level: {gem.Level}");
```

---

### `RenderItem`

Inventory-icon art path. Uniquely identifies an item's base/unique visual.

| Member | Type | Description |
|---|---|---|
| `ResourcePath` | `string` | Art path of the item's inventory icon, e.g. `Art/2DItems/.../AmorMandragora.dds`. Empty when unavailable. |

```csharp
if (item.TryGetComponent<RenderItem>(out var render))
    Log.Info($"art: {render.ResourcePath}", Name);
```

---

### `Sockets`

Present on items with gem / jewel / soul-core sockets. Exposes each socket's type, the address of the item socketed into it, and that item's metadata path. All three arrays are index-aligned (one entry per socket, in slot order).

| Member | Type | Description |
|---|---|---|
| `SocketTypes` | `SocketType[]` | Type of each socket: `None`, `Gem`, `Jewel`, `SoulCore`, `Delve` (`OriathHub.RemoteEnums.SocketType`). |
| `SocketedItemAddresses` | `IntPtr[]` | Entity address of the item socketed into each slot; `IntPtr.Zero` when empty. Socketed items are **not** valid world entities — wrap one with `new Item(address)` (see [Wrapping an entity or item address](#wrapping-an-entity-or-item-address)) to read its components. |
| `SocketedItemPaths` | `string[]` | Metadata path of the socketed item, e.g. `Metadata/Items/SoulCores/TalismanSpecial7`; empty string when the socket is empty. |

```csharp
using OriathHub.RemoteEnums;                             // SocketType
using OriathHub.RemoteObjects.States.InGameStateObjects; // Item

if (item.TryGetComponent<Sockets>(out var sockets))
{
    for (var i = 0; i < sockets.SocketTypes.Length; i++)
    {
        var path = sockets.SocketedItemPaths[i];
        var occupant = string.IsNullOrEmpty(path) ? "(empty)" : path;
        Log.Info($"Socket {i}: {sockets.SocketTypes[i]} -> {occupant}", Name);

        // Need the socketed item's own components (e.g. its Quality)? Wrap the address:
        var address = sockets.SocketedItemAddresses[i];
        if (address != IntPtr.Zero && new Item(address).TryGetComponent<Quality>(out var quality))
            Log.Info($"  quality {quality.ItemQuality}", Name);
    }
}
```

---

### `Animated`

Animated entity (projectile, summoned object). Only updated when the address first changes.

| Member | Type | Description |
|---|---|---|
| `Path` | `string` | Asset path of the animated entity. |
| `Id` | `uint` | ID of the animated entity. |

```csharp
if (entity.TryGetComponent<Animated>(out var animated))
    Log.Info($"animated {animated.Id}: {animated.Path}", Name);
```

---

### `StateMachine`

Multi-state objects such as bosses and interactive objects.

| Member | Type | Description |
|---|---|---|
| `States` | `IReadOnlyList<StateMachineState>` | All states in the machine. |
| `GetListenerObjects(maxListeners = 64)` | `IReadOnlyList<IntPtr>` | Addresses of the objects listening to this machine — the scripted behaviours the game attaches to an entity, such as an encounter's own controller. Read on demand; returns empty when the machine reports more than `maxListeners`. You supply the layout of whatever object you expect there. |

**`StateMachineState` properties:**

| Member | Type | Description |
|---|---|---|
| `Name` | `string` | State name. |
| `Value` | `long` | Current state value (0 often means inactive). |

```csharp
if (entity.TryGetComponent<StateMachine>(out var sm))
{
    foreach (var state in sm.States)
    {
        if (state.Value != 0)
            Log.Info($"{state.Name} = {state.Value}", Name);
    }
}
```

---

### `NPC` / `DiesAfterTime`

Marker components with no public properties. Their presence drives entity classification:

- `NPC` — the entity is an NPC.
- `DiesAfterTime` — the entity is a temporary hostile (timed death).

```csharp
if (entity.TryGetComponent<NPC>(out _))
    Log.Info($"npc: {entity.Path}", Name);

if (entity.TryGetComponent<DiesAfterTime>(out _))
    Log.Info($"temporary entity: {entity.Path}", Name);
```

---

## UI panels

`inGame.GameUi` (`ImportantUiElements`) exposes the in-game UI elements tracked by the host.

| Member | Type | Description |
|---|---|---|
| `IsAnyLargePanelOpen` | `bool` | `true` if any blocking panel is open: left/right side panel, skill tree, checkpoint-travel panel, atlas map, or Esc menu. Use this to hide world-space overlays while the player is in a menu. |
| `IsSkillTreeOpen` | `bool` | `true` if a passive or atlas skill-tree graph view is visible. |
| `IsPassiveSkillTreeOpen` | `bool` | `true` if the passive skill tree is visible. |
| `IsAtlasSkillTreeOpen` | `bool` | `true` if the atlas skill tree is visible. |
| `IsAtlasMapOpen` | `bool` | `true` if the endgame atlas map screen is visible. |
| `AtlasPanel` | `UiElementBase` | The endgame atlas map panel. Visible only while open; equivalent to `IsAtlasMapOpen` plus the panel's address. |
| `LeftPanel` | `UiElementBase` | The currently open left panel. Visible only while open. |
| `RightPanel` | `UiElementBase` | The currently open right panel. Visible only while open. |
| `CheckpointTravelPanel` | `UiElementBase` | The checkpoint-travel screen. Visible only while open. |
| `EscapeMenu` | `UiElementBase` | The Esc (pause) menu. Visible only while open. (SDK 0.28.0) |
| `IsEscapeMenuOpen` | `bool` | `true` while the Esc menu is open, which pauses solo play. Use this to detect the pause; `GameCurrentState` stays `InGameState`. (SDK 0.28.0) |
| `WorldMapPanel` | `UiElementBase` | `[Obsolete]` alias of `CheckpointTravelPanel`. |
| `LargeMap` | `LargeMapUiElement` | The in-area large map. |
| `MiniMap` | `MapUiElement` | The minimap. |
| `ChatParent` | `ChatParentUiElement` | The chat UI element. |
| `AtlasMapsNodesUiElements` | `List<AtlasMapsNodeUiElement>` | Atlas map node controls currently present on the endgame atlas map screen. **Only populated while a lease from `ImportantUiElements.RequestAtlasMapNodes()` is held** — see below. Each node exposes UI-element basics plus map name/id, description, biome id, raw status flags, derived status state, completion, and current runnable state. |
| `AtlasMapConnections` | `IReadOnlyList<AtlasMapNodeConnection>` | Connections (edges) between revealed atlas map nodes on the endgame atlas map. Each entry exposes `From` and `To` (`AtlasMapsNodeUiElement`); draw a routing line between `From.Position` and `To.Position`. Edges are deduplicated (one per undirected pair) and only include endpoints that have an on-screen control — connections involving fogged/unrevealed nodes are omitted. **Only populated while a lease from `ImportantUiElements.RequestAtlasMapNodes()` is held.** Enumerate during `DrawUI`, do not mutate or cache across frames. |
| `AtlasShips` | `IReadOnlyList<AtlasShipUiElement>` | Ships on the endgame atlas map (SDK 0.36.0): the buttons that use a logbook to reveal an ocean region. Includes ships the game currently hides, so check `IsVisible` before drawing on one. **Only populated while a lease from `ImportantUiElements.RequestAtlasMapNodes()` is held.** Enumerate during `DrawUI`, do not cache across frames. |
| `SanctumFloorWindow` | `UiElementBase` | The Sanctum floor map window. Visible only while open. |
| `IsSanctumFloorWindowOpen` | `bool` | `true` while the Sanctum floor map is open. |
| `SanctumRoomsByLayer` | `IReadOnlyList<IReadOnlyList<SanctumRoomUiElement>>` | Sanctum rooms grouped by layer, indexed `[layer][room]` (matches each room's `Layer`/`RoomIndex`). **Only populated while the floor map is open and a lease from `ImportantUiElements.RequestSanctumData()` is held** — see [Sanctum floor map](#sanctum-floor-map). |
| `SanctumRoomConnections` | `IReadOnlyList<SanctumRoomConnection>` | Connections between Sanctum rooms, each with `From`, `To` (next layer) and `State`. Same availability as `SanctumRoomsByLayer`. |
| `SanctumCurrentRoom` | `SanctumRoomUiElement` | The player's current Sanctum room (deepest room on the taken path), or `null` when unknown. Same availability as `SanctumRoomsByLayer`. |
| `VisibleStashItems` | `IReadOnlyList<VisibleStashItem>` | Occupied cells of the open stash tab. **Requires a lease** — see [Visible stash and inventory cells](#visible-stash-and-inventory-cells). |
| `VisibleStashSlots` | `IReadOnlyList<VisibleStashSlot>` | Item slots of the open special stash tab, including empty ones. Same lease as `VisibleStashItems`. (SDK 0.34.0) |
| `VisibleInventoryItems` | `IReadOnlyList<VisibleStashItem>` | Occupied cells of the open main inventory grid. **Requires its own lease.** |

Everything in this table except the two maps is resolved in keyboard/mouse mode only; see [Controller mode](#controller-mode).

**`UiElementBase` common members:**

| Member | Type | Description |
|---|---|---|
| `IsVisible` | `bool` | Whether the element is currently shown. |
| `IsValidElement` | `bool` | `false` after a `Refresh` (or address change) where the self-pointer sanity check failed — meaning the address no longer points to a UiElement (e.g. a vendor inventory panel sharing address space with the stash tree, or a torn-frame transient). Check this after calling `Refresh` if you intend to iterate children or read the element's data. The child indexer already returns `null` for cached elements where this is `false`, so most traversal code is naturally protected without an explicit check. |
| `Position` | `Vector2` | Screen position (top-left corner). |
| `Size` | `Vector2` | Element size in pixels. |
| `Scale` | `float` | Effective UI scale for this element: its window scale (width-based for scale index 1, height-based otherwise) multiplied by its local scale multiplier. |
| `Flags` | `uint` | Raw UI element flags read from the game. Useful for traversal predicates and diagnostics. |
| `BackgroundColor` | `Vector4` | Background color (RGBA, 0..1) as last read. Useful as a state signal, e.g. a panel that fades its background when inactive. No extra read. |
| `UnscaledSize` | `Vector2` | Size before UI scaling, in the game's base-resolution units; `Size` is this times the element's scale. No extra read. |
| `StringId` | `string` | The element's game-assigned name (e.g. `"ritual_reward"`), when it has one. Empty for plain layout/container elements. Stable across sessions, unlike the address. Computed lazily — the first read after an update does a cross-process memory read, cached until the element's next `UpdateData`. Cheap to read once per element per frame; avoid re-reading it many times per frame for the same element. |
| `VtableRva` | `long` | The element's vtable address, expressed as an offset from the game module's base (mod+0xRVA). Every element sharing a C++ class shares this value, so it identifies the element's *type* rather than its position in the tree — it survives a relayout that reorders, adds, or removes siblings, unlike a hardcoded child-index path. Not unique by itself (every element of that type has it); pair it with `StringId` and/or a tightly-scoped search anchor. 0 when the vtable isn't inside the game module. Computed lazily, same caching as `StringId` (cheaper — no memory read, just a comparison). See **Resolving a window found via Game UiExplorer** below for the recommended way to use it. |
| `TotalChildrens` | `int` | Number of child UI elements. The spelling matches the public API. |
| `TryGetParent(out parent)` | `bool` | Returns the cached parent element if one is available. During transitions this can return `false`. |
| `this[index]` | `UiElementBase?` | Lazily materializes and caches a child element by index, or returns `null` when the index is out of range or when a previously-cached child has `IsValidElement == false`. Always returns the base type. |
| `GetChildAddress(index)` | `IntPtr` | Address of the child at `index` without materializing it, or `IntPtr.Zero` if the index is invalid. Uses the already-cached child addresses, so no extra memory read. |
| `Refresh(reloadChildren = false)` | `void` | Re-reads the element. Pass `true` when a dynamic UI reuses the same child-vector allocation but replaces its pointers in place, such as folder stash subtabs. After a failed Refresh `IsValidElement` will be `false` and `TotalChildrens` will be `0`. |

To wrap a UI element the host does **not** already expose, construct it directly from its raw address. Derive a type only when you want to add your own fields:

```csharp
var panel = new UiElementBase(address);
if (panel.IsVisible)
    ImGui.GetForegroundDrawList().AddRect(panel.Position, panel.Position + panel.Size, 0xFF00FF00);

public sealed class CustomPanelElement : UiElementBase
{
    public CustomPanelElement(IntPtr address) : base(address) { }
}
```

The constructor parses the element immediately and resolves its parent chain via a shared internal cache, so `Position`/`Size` are correct. Reassign `.Address` to refresh it on a later frame.

Each construction reads the whole element. When you only need to scan many elements per frame — e.g. matching flag fingerprints across a panel's children — use the static readers, which do not construct wrappers, and construct only the element you keep:

| Member | Description |
|---|---|
| `UiElementBase.TryReadFlags(address, out uint flags)` | One small read of the element's raw `Flags`. |
| `UiElementBase.TryReadChildAddresses(address, out IntPtr[] children, maxChildren = 4096)` | Reads the child addresses (vector header + pointer array). Returns `false` without reading the array when the count exceeds `maxChildren`, which guards against non-UI addresses. |

Neither reader validates that the address is a UI element. Never hardcode UI element layout offsets in your plugin — they move between game patches, and these readers track them for you.

Use `UiElementTraversal` when you need to find descendants by a structural signature rather than fixed child indexes:

```csharp
var visibleLargeChild = UiElementTraversal.FindFirst(
    panel,
    element => element.IsVisible && element.Size.X > 500f,
    maxDepth: 4);
```

| Method | Returns |
|---|---|
| `FindFirst(root, predicate, maxDepth = 8, includeRoot = true)` | The first match in breadth-first order, or `null`. |
| `FindAll(root, predicate, maxDepth = 8, includeRoot = true)` | Every match, lazily. |
| `BreadthFirst(root, maxDepth = 8, includeRoot = true)` | Every element with its depth (`Element`, `Depth`), lazily. |

A target deeper than `maxDepth` levels is not found. Traversal uses the currently materialized child collection. For stable trees, the host refresh is enough.
For a plugin-owned dynamic tree, call `element.Refresh(reloadChildren: true)` before traversing when the UI
can replace child pointers without reallocating the vector. Do not force-reload large trees unless needed.

When iterating with explicit `Refresh` calls, guard against addresses that are no longer valid UiElements
(e.g. vendor panels that momentarily share an address with stash UI):

```csharp
element.Refresh(reloadChildren: true);
if (!element.IsValidElement)
    continue; // skip element and its subtree; children are already cleared
```

The `this[index]` indexer automatically returns `null` for any cached child whose `IsValidElement` is
`false`, so `UiElementTraversal.BreadthFirst` / `FindFirst` / `FindAll` are safe without an extra check.

**Don't call `FindFirst`/`FindAll` unconditionally from `DrawUI`.** A tree search is cheap when it
succeeds quickly, but it's most expensive exactly when it keeps failing — and "the panel I'm looking
for is closed" is the *common* case for most in-game windows, not the exception. A plugin that
re-searches from a broad root (e.g. `GameUi`) every single frame while its target panel stays closed
pays the full cost of that search 60-140+ times a second for nothing. Gate the search behind
`ChangeGate<T>` so it only runs when something cheap-to-check has actually changed:

```csharp
private readonly ChangeGate<(IntPtr Ptr, bool Visible)> rewardWindowGate = new();
private IntPtr cachedRewardWindow = IntPtr.Zero;

public override void DrawUI()
{
    // Cheap every frame: one pointer read, one flag read — no tree walk.
    var raw = Core.Process.ReadMemory<IntPtr>(gameUiAddress + RewardWindowOffset, out var ptr) ? ptr : IntPtr.Zero;
    var visible = raw != IntPtr.Zero && IsVisibleFlag(raw);

    if (rewardWindowGate.HasChanged((raw, visible)))
    {
        // Expensive: only runs on the frame something actually changed (window opened,
        // closed, or was replaced) — not every frame while it stays closed.
        cachedRewardWindow = visible
            ? UiElementTraversal.FindFirst(gameUiElement, e => e.VtableRva == RewardWindowVtableRva)?.Address ?? IntPtr.Zero
            : IntPtr.Zero;
    }

    if (cachedRewardWindow == IntPtr.Zero)
        return;

    // ... draw using cachedRewardWindow
}
```

`ChangeGate<T>.HasChanged` returns `true` on the first call and whenever the value you pass differs
from the one passed last time; otherwise `false`. It has no idea what `T` means — it just remembers
the last value and compares — so it works for any cheap signal: a single `IntPtr`, a `bool`, or a
value tuple of several signals that must *all* match to skip work, as above. Call `.Reset()` on area
change (or similar) if a stale "nothing changed" verdict from before the transition would otherwise
suppress a check that should now run fresh.

This is the same discipline the host itself uses everywhere on the per-frame path — `UiElementBase`
skips re-reading its children when the underlying vector's bounds haven't moved, `ImportantUiElements`
only re-resolves a panel when its cached address changes — `ChangeGate<T>` just factors that pattern
out so you don't have to hand-roll the caching fields and comparison logic yourself.

When you need child elements as your own derived type, use `GetChildAddress` instead of `this[index]`:

```csharp
for (var i = 0; i < panel.TotalChildrens; i++)
{
    var child = new CustomPanelElement(panel.GetChildAddress(i));
    // ... use child.Position, child.Size, etc.
}
```

**`MapUiElement` members (`LargeMap` and `MiniMap`):**

| Member | Type | Description |
|---|---|---|
| `Shift` | `Vector2` | Current map pan offset. |
| `DefaultShift` | `Vector2` | Map pan offset at rest. |
| `Zoom` | `float` | Current map zoom; normal values are usually around `0.5f` to `1.5f`. |

**Specialized UI element members:**

| Member | Type | Description |
|---|---|---|
| `LargeMap.Center` | `Vector2` | Center point of the large map before shift/default-shift adjustments. |
| `ChatParent.IsChatActive` | `bool` | `true` when the chat parent background alpha indicates the chat input is active. |
| `AtlasMapsNodeUiElement.MapAreaId` | `string` | `WorldAreas.dat` id for the map node, such as `MapVaalFactory`. |
| `AtlasMapsNodeUiElement.MapName` | `string` | Display map name, such as `The Assembly`. |
| `AtlasMapsNodeUiElement.Description` | `string` | Atlas node flavour/description text. |
| `AtlasMapsNodeUiElement.AtlasNodeId` | `int` | Raw atlas node id/coordinate value from the UI node. |
| `AtlasMapsNodeUiElement.EndgameMapBiomeId` | `byte` | `EndgameMapBiomes.dat` row id. |
| `AtlasMapsNodeUiElement.StatusFlags` | `byte` | Raw packed node status flags. The low two bits encode `StatusState`; keep the full byte available when validating higher-bit semantics. |
| `AtlasMapsNodeUiElement.StatusState` | `byte` | Derived low two-bit node state. Known live states: `0` unavailable, `1` runnable, `3` completed. State `2` exists in memory but its gameplay meaning is not confirmed yet. |
| `AtlasMapsNodeUiElement.NodeIndex` | `int` | Index inside the current atlas map node collection. |
| `AtlasMapsNodeUiElement.IsCompleted` | `bool` | `true` when `StatusState == 3`. |
| `AtlasMapsNodeUiElement.CanRun` | `bool` | `true` when `StatusState == 1`. |
| `AtlasMapsNodeUiElement.Content` | `IReadOnlyList<string>` | Canonical display names of the content rolled on the node (e.g. `Powerful Map Boss`, `Breach`, `Expedition`), read from the node's nested content elements. These match the names in `EndgameMapContent` verbatim. Empty when the node has no rolled content. |
| `AtlasMapsNodeUiElement.IsPlayerHideout` | `bool` | `true` when the node is a hideout another player submitted to the atlas. |
| `AtlasMapsNodeUiElement.PlayerHideoutOwner` | `string` | Account name of the player who submitted the hideout, such as `Name#1234`. Empty on other nodes. |
| `AtlasMapsNodeUiElement.PlayerHideoutModifier` | `string` | Modifier the hideout applies to 3 to 5 nearby maps, such as `Powerful Map Boss Modifiers (3 to 5 Maps)`, with game text tags removed. Set on the hideout node and on each map it modifies; empty otherwise. |
| `AtlasMapsNodeUiElement.PlayerHideoutReward` | `string` | Reward for completing all the maps the hideout modifies, such as `20x Orb of Alchemy`. Set on the hideout node and on each map it modifies; empty otherwise. |
| `AtlasMapsNodeUiElement.GridPosition` | `StdTuple2D<int>` | Cell of the node on the atlas grid (SDK 0.36.0). |
| `AtlasMapsNodeUiElement.IsOceanRevealed` | `bool` | Whether an ocean map has been revealed (SDK 0.36.0). Only meaningful for maps in a region that has a ship; see **Atlas ships** below. |
| `AtlasMapsNodeUiElement.Rumour` | `string` | Rumour text of an island that a logbook can reveal, in the game's language (SDK 0.36.0). Empty on every other map, so a non-empty rumour identifies an island. |
| `AtlasMapsNodeUiElement.IsRecruitmentOutpost` | `bool` | `true` when the node is a Conquerors recruitment outpost. |
| `AtlasMapsNodeUiElement.RecruitableUnit` | `ConquerorsTroopType` | The unit the outpost offers, read without opening a tooltip. `null` on other nodes and while the offer is unavailable. Use `Name` for display and `Id` to tell apart variants that share a name. |
| `AtlasShipUiElement.RegionX` / `RegionY` | `int` | The atlas region the ship reveals. |
| `AtlasShipUiElement.GridPosition` | `StdTuple2D<int>` | Cell of the map the ship sits on. |

`EndgameMapBiomeId` maps to the `_rid` field in `EndgameMapBiomes.dat`:

| `_rid` | `Id` | `Name` |
|---:|---|---|
| `0` | `Water` | `Water` |
| `1` | `Mountain` | `Mountain` |
| `2` | `Grass` | `Grass` |
| `3` | `Forest` | `Forest` |
| `4` | `Swamp` | `Swamp` |
| `5` | `Desert` | `Desert` |
| `6` | `EzomyteCity` | `Ezomyte City` |
| `7` | `FaridunCity` | `Faridun City` |
| `8` | `VaalCity` | `Vaal City` |
| `9` | `BreachCity` | `Breach Stronghold` |
| `10` | `Ocean` | `Ocean` |
| `11` | `Island` | `Island` |
| `12` | `OriathCity` | `Oriath` |

**Player hideouts** (SDK 0.24.0 or later). A player hideout node has `IsPlayerHideout == true` and a non-empty `PlayerHideoutOwner`.
The maps it modifies have `IsPlayerHideout == false` but carry the same `PlayerHideoutModifier` and
`PlayerHideoutReward`, so test those strings to find them. The game can add the modifier to nearby maps while
the atlas is open, and the host refreshes these properties every frame. `MapName` on a hideout node may be empty
or a hideout area name, so do not rely on it to find hideouts.

**Atlas ships** (SDK 0.36.0 or later). An atlas region is 16x16 grid cells. A map belongs to a ship's region when
both coordinates of its `GridPosition` divided by 16 and rounded down equal `RegionX` and `RegionY`. Cells can be
negative, so use `>> 4` rather than `/ 16`, which rounds toward zero. A region has up to four ships, one per side,
and they all reveal the same maps. A revealed region has no ships.
The game does not move a ship while it hides it, so `Position` is only right while `IsVisible` is `true`. A ship
stands centred above the map at its `GridPosition`; use that map's position to mark a hidden one.

```csharp
foreach (var ship in gameUi.AtlasShips)
{
    if (!ship.IsVisible)
        continue;

    var hidden = 0;
    foreach (var node in gameUi.AtlasMapsNodesUiElements)
    {
        if (node.GridPosition.X >> 4 == ship.RegionX &&
            node.GridPosition.Y >> 4 == ship.RegionY &&
            !node.IsOceanRevealed)
        {
            hidden++;
        }
    }

    ImGui.GetForegroundDrawList().AddText(ship.Position, 0xFFFFFFFF, $"{hidden} hidden maps");
}
```

Use `IsSkillTreeOpen` when a plugin only needs to know that either tree is open. Use
`IsPassiveSkillTreeOpen` or `IsAtlasSkillTreeOpen` when passive and atlas behavior should differ.

`AtlasMapsNodesUiElements`, `AtlasMapConnections` and `AtlasShips` are **opt-in**: the host skips atlas node enumeration
by default and only computes it while at least one lease is active. Call
`ImportantUiElements.RequestAtlasMapNodes()` in `OnEnable` and dispose the returned lease in `OnDisable`.
Multiple plugins can each hold their own lease — the host uses a reference count internally. The four leases and
the request/dispose pattern are in [Gotchas](gotchas.md#some-data-requires-an-opt-in-lease).

### Sanctum floor map

Sanctum data is **opt-in** like atlas nodes: hold a lease from `ImportantUiElements.RequestSanctumData()` while
the plugin is enabled. The lease enables `SanctumRoomsByLayer`, `SanctumRoomConnections`, `SanctumCurrentRoom`
(while the floor map is open, updated every frame) and `ServerData.SanctumState` (any time in the Sanctum,
refreshed about 5 times a second).

The game re-creates room elements whenever the floor state changes (for example after entering a room), so
read the lists fresh each frame and do not keep room references.

**`SanctumRoomUiElement` members** (derives from `UiElementBase`, so `Position`/`Size` are the on-screen rect):

| Member | Type | Description |
|---|---|---|
| `Layer` | `int` | Layer (column) index: 0 is the start room, the last layer is the boss. |
| `RoomIndex` | `int` | Room index within the layer. |
| `FightRoomId` | `string` | `SanctumRooms.dat` Id of the fight room, e.g. `Caverns_Ritual_06`. Empty while unrevealed. |
| `RewardRoomId` | `string` | `SanctumRooms.dat` Id of the reward room, e.g. `Caverns_TreasureWaterMinor`. Empty when unrevealed or rewardless. |
| `AfflictionId` | `string` | `SanctumPersistentEffects.dat` Id, e.g. `AfflictionTrapSpeed`. Empty when none. |
| `AfflictionName` | `string` | Affliction display name, e.g. `Rapid Quicksand`. Empty when none. |
| `IsOnTakenPath` | `bool` | Room is on the path already walked. |
| `IsNextChoice` | `bool` | Room can be chosen next. |
| `IsReachable` | `bool` | Room can still be reached later. |
| `IsBoss` | `bool` | Boss room. |
| `IsAnchor` | `bool` | Fixed start or boss room. |
| `IsRevealed` | `bool` | Room is shown on the map; cleared on rooms cut off by the chosen path. |

**`SanctumRoomConnection` members:** `From` (`SanctumRoomUiElement`), `To` (`SanctumRoomUiElement`, always in
the next layer) and `State` (`SanctumConnectionState`):

| `SanctumConnectionState` | Meaning |
|---|---|
| `NotReachable` | The connection can no longer be walked. |
| `FromCurrentRoom` | Leaves the player's current room — a choice available now. |
| `Ahead` | Reachable further ahead. |
| `Taken` | Already walked. |

**`SanctumState` members** (`area.ServerDataObject.SanctumState`):

| Member | Type | Description |
|---|---|---|
| `IsAvailable` | `bool` | `true` while Sanctum state is readable (lease held and state present). |
| `SacredWater` | `int` | Sacred Water total. |
| `SacredWaterGained` | `int` | Sacred Water gained, shown as `+N` next to the total. |
| `HonourLost` | `int` | Honour lost. Current honour = player stat `GameStats.total_sanctum_honour` − `HonourLost`. |
| `BronzeKeys` / `SilverKeys` / `GoldKeys` | `int` | Key counts. |

```csharp
private IDisposable? sanctumLease;

public override void OnEnable(bool isGameOpened) => this.sanctumLease = ImportantUiElements.RequestSanctumData();

public override void OnDisable()
{
    this.sanctumLease?.Dispose();
    this.sanctumLease = null;
}

public override void DrawUI()
{
    var inGame = Core.States.InGameStateObject;
    if (Core.States.GameCurrentState != GameStateTypes.InGameState || !inGame.GameUi.IsSanctumFloorWindowOpen)
        return;

    var drawList = ImGui.GetBackgroundDrawList();
    foreach (var layer in inGame.GameUi.SanctumRoomsByLayer)
    {
        foreach (var room in layer)
        {
            if (room.IsNextChoice)
                drawList.AddRect(room.Position, room.Position + room.Size, 0xFF00FFFF, 0f, ImDrawFlags.None, 3f);
        }
    }

    var state = inGame.CurrentAreaInstance.ServerDataObject.SanctumState;
    if (state.IsAvailable)
        ImGui.Text($"Sacred Water: {state.SacredWater}, keys {state.BronzeKeys}/{state.SilverKeys}/{state.GoldKeys}");
}
```

### Working with UI elements

**Common UI element traversal:**

```csharp
var ui = Core.States.InGameStateObject.GameUi;
var panel = ui.RightPanel;
if (panel.IsVisible)
{
    ImGui.Text($"panel at {panel.Position}, size {panel.Size}");

    var firstChild = panel[0];
    if (firstChild != null && firstChild.TryGetParent(out var parent))
        ImGui.Text($"child count: {parent.TotalChildrens}");
}
```

**Resolving a window found via Game UiExplorer:**

When the host doesn't already expose a window you need (no `ImportantUiElements` lease covers it — e.g. a
one-off reward/mechanic screen), find it once with Game UiExplorer: `Explore` some element you can reach
in code, use "Go to child" to drill down to the window, then grab one of its two "copy" buttons. They
trade off differently, so prefer identity and fall back to path:

- **"copy identity"** — the element's `VtableRva` (+ `StringId` when it has one). This identifies the
  element's *type*, not its position, so it keeps working across a relayout that reorders, adds, or
  removes siblings. **Prefer this.**
- **"copy path"** — the child-index chain from the explored root (`root[i0][i1]...`). Exact, but breaks
  the moment the game changes how many children something has upstream of your target.

*Identity (preferred):* "copy identity" always gives you the element's `VtableRva`, and appends its
`StringId` too when it has one (most plain layout/list/container elements don't — that's normal, not a
sign anything's wrong). Two shapes you'll see:

```
mod+0xRVA  (type-identity: UiElementTraversal.FindFirst(anchor, e => e.VtableRva == 0xRVA) — pick 'anchor' as close to this element as you can reliably re-obtain.)

mod+0xRVA  StringId 'some_id'  (type-identity: UiElementTraversal.FindFirst(anchor, e => e.VtableRva == 0xRVA && e.StringId == "some_id") — pick 'anchor' as close to this element as you can reliably re-obtain.)
```

Prefer the second shape when it's available — the `StringId` clause makes the search strictly more
selective. Either way, `VtableRva` by itself only says "an element built from this C++ class" — every
element sharing that class (every row in a generic list, say) shares the same value — so **verify it's
actually unique under the anchor you intend to use** before hardcoding it, rather than assuming:

```csharp
// Temporary — run once, check the count, then delete. Anchor as tight as you can re-obtain reliably —
// e.g. the target's immediate parent, found via Game UiExplorer's ancestry chips.
var anchor = ...;
var matches = UiElementTraversal.FindAll(anchor, e => e.VtableRva == 0xRVA).Count();
Log.Info($"matches under anchor: {matches}", Name); // 1 == safe to hardcode; >1 == tighten anchor or add StringId
```

The check is only as good as the anchor scope you run it at: under a tight anchor (the target's immediate
parent) it will usually come back `1`; under something broad like the HUD root, the same generic widget
class can easily appear more than once elsewhere in the tree. Always verify under the same anchor your
real code will use.

Once verified, drop the check and keep the `FindFirst` call:

```csharp
// From Game UiExplorer's "copy identity" — verified unique under its immediate parent, see above.
private const long MyWindowVtableRva = 0xRVA;

public override void DrawUI()
{
    var anchor = ...; // the same tight anchor the uniqueness check above was run against
    if (!anchor.IsVisible)
        return;

    var target = UiElementTraversal.FindFirst(anchor, e => e.VtableRva == MyWindowVtableRva);
    if (target == null)
        return; // not found this frame — window closed, or the identity changed after a patch

    for (var i = 0; i < target.TotalChildrens; i++)
    {
        var slot = target[i];
        if (slot == null || !slot.IsVisible)
            continue;

        // slot is the child UiElement itself — resolving its underlying Item entity (or the base
        // Path/Rarity/ArtPath to build a PriceQuery from) is specific to this window and still needs
        // its own RE, the same as any other item-bearing UI. Once you have either, price it the usual
        // way: Core.Prices.TryGetPrice(item, Core.Prices.League, out var quote), or build a PriceQuery
        // (see "Pricing without an Item" above) when you only have the item's data, not a live entity.
    }
}
```

*Path (fallback, when identity search can't be scoped tightly enough):* "copy path" instead produces
something like:

```
0xROOT_ADDR[3][12] -> 0xTARGET_ADDR  (walk from the root via the UiElementBase indexer: root[i0][i1]...)
```

The leading address is only valid for the session it was captured in — addresses change every run. What
you actually hardcode is the **index chain**, `[3, 12]`, replayed against a root you can reliably
re-obtain the same way as the anchor above:

```csharp
// From Game UiExplorer's "copy path": "0xROOT_ADDR[3][12] -> 0xTARGET_ADDR"
private static readonly int[] MyWindowPath = { 3, 12 };

private static UiElementBase? Walk(UiElementBase root, IReadOnlyList<int> path)
{
    var current = root;
    foreach (var index in path)
    {
        current = current?[index];
        if (current == null)
            return null; // path didn't resolve — the panel likely relayouted; re-copy the path
    }

    return current;
}
```

`Walk` drops straight into the `DrawUI` loop above in place of `UiElementTraversal.FindFirst(...)`.

**Map UI elements:**

```csharp
var largeMap = Core.States.InGameStateObject.GameUi.LargeMap;
if (largeMap.IsVisible)
{
    var center = largeMap.Center + largeMap.Shift;
    ImGui.GetBackgroundDrawList().AddCircle(center, 6f, 0xFFFFFFFF);
}

var minimap = Core.States.InGameStateObject.GameUi.MiniMap;
if (minimap.IsVisible)
    ImGui.Text($"minimap zoom: {minimap.Zoom:0.00}");
```

**Projecting entities onto the large/mini map — `LargeMapHelper`:**

The game draws the LargeMap and the MiniMap with one projection.
`OriathHub.RemoteObjects.UiElement.LargeMapHelper` uses the same one, so your markers stay on the
right spot at every zoom level, window size and slope. Pass the `Zoom` of the map you draw on.
The three-argument overload uses the host's current viewport height. Do not multiply its zoom by
`ComputeAutoScale` or a saved manual scale correction. If your plugin already offers manual calibration,
keep that setting on an explicit compatibility path using the four-argument overload; silently dropping
it would change existing users' saved behaviour.

| Member | Description |
|---|---|
| `GridDeltaToMapPixels(Vector2 gridDelta, float terrainHeightDelta, float zoom)` | Converts an entity-to-player grid delta into a pixel delta from the map center. SDK 0.44.0 or later. |
| `MapHeightToGridFactor` | Terrain height that moves a point on the map as far as one unit of grid X + Y. For plugins that bake terrain height into a map texture. SDK 0.44.0 or later. |
| `GridDeltaToMapPixels(Vector2 gridDelta, float terrainHeightDelta, double diagonalLength, float scale)` | Obsolete. An approximation that is off by up to 6%. |
| `ComputeAutoScale(int width, int height, float uiScale = 1f)` | Scale correction for the obsolete overload. Do not combine it with the new one. It is still fine for sizing icons and text. |
| `CameraAngle` / `WorldToGridHeightFactor` / `MapScaleDivisor` | The constants behind the obsolete overload. |

```csharp
var largeMap = Core.States.InGameStateObject.GameUi.LargeMap;
if (largeMap.IsVisible)
{
    var center = largeMap.Center + largeMap.Shift + largeMap.DefaultShift;

    var player = Core.States.InGameStateObject.CurrentAreaInstance.Player;
    if (player.TryGetComponent<Render>(out var pRender))
    {
        foreach (var e in /* entities to draw */)
        {
            if (!e.TryGetComponent<Render>(out var eRender))
                continue;

            // GridPosition is a StdTuple3D<float> (no Vector2 conversion / operator-), so build the
            // 2D grid delta from its X/Y components explicitly.
            var pg = pRender.GridPosition;
            var eg = eRender.GridPosition;
            var gridDelta = new Vector2(eg.X - pg.X, eg.Y - pg.Y);

            var delta = LargeMapHelper.GridDeltaToMapPixels(
                gridDelta,
                eRender.TerrainHeight - pRender.TerrainHeight,
                largeMap.Zoom);
            ImGui.GetWindowDrawList().AddCircleFilled(center + delta, 4f, 0xFF00FF00);
        }
    }
}
```

**Chat element:**

```csharp
var gameUi = Core.States.InGameStateObject.GameUi;
if (gameUi.ChatParent.IsChatActive)
    return; // avoid drawing or handling hotkeys while typing
```

**Atlas map nodes** (requires a lease — see above):

```csharp
public override void DrawUI()
{
    var gameUi = Core.States.InGameStateObject.GameUi;
    if (!gameUi.IsAtlasMapOpen)
        return;

    foreach (var node in gameUi.AtlasMapsNodesUiElements)
    {
        ImGui.GetForegroundDrawList().AddText(node.Position, 0xFFFFFFFF, node.MapName);
    }
}
```

### Visible stash and inventory cells

Stash and inventory cells are opt-in. Hold a lease while the plugin is enabled and draw using each cell's own
`Element.Position` and `Element.Size`. Both leases are reference-counted; request only the ones you need.

| Lease | Populates |
|---|---|
| `ImportantUiElements.RequestVisibleStashItems()` | `VisibleStashItems` and `VisibleStashSlots`. Normal grids and special/folder subtabs are resolved by the host. |
| `ImportantUiElements.RequestVisibleInventoryItems()` | `VisibleInventoryItems`: the main inventory grid only, without equipment slots. |

**`VisibleStashItem`:** `Inventory` (`InventoryName`), `Element` (`UiElementBase`, the cell) and `Entry`
(`InventoryEntry`, the item with its `X`, `Y`, `Width` and `Height`).

**`VisibleStashSlot`:** `Inventory`, `Element`, the slot's logical rectangle (`X`, `Y`, `Width`, `Height`),
`IsAvailable` and a nullable `Entry`. Check `IsAvailable` first: `false` means the inventory read is incomplete
or unresolved, not that the slot is empty. When it is `true`, a `null` `Entry` means empty. A slot can be larger
than its item, as with the currency tab's 2-by-4 crafting slot holding a 2-by-1 belt. Normal grids have no
slots; use `VisibleStashItems` for them.

```csharp
private IDisposable? stashLease;

public override void OnEnable(bool isGameOpened) => stashLease = ImportantUiElements.RequestVisibleStashItems();

public override void OnDisable()
{
    stashLease?.Dispose();
    stashLease = null;
}

public override void DrawUI()
{
    if (Core.States.GameCurrentState != GameStateTypes.InGameState)
        return;

    foreach (var cell in Core.States.InGameStateObject.GameUi.VisibleStashItems)
        ImGui.GetBackgroundDrawList().AddRect(cell.Element.Position,
            cell.Element.Position + cell.Element.Size, 0xFFFFFFFF);
}
```

### Controller mode

The host detects the game's gamepad UI every frame and reports it as `Core.IsControllerMode`. **Reading the
gamepad UI is not supported yet.** While it is active, the side panels, checkpoint travel, Esc menu, chat,
skill trees, atlas, Sanctum map and visible stash/inventory cells stay empty or hidden. This also means
`IsAnyLargePanelOpen` stays `false`, so it cannot hide your overlay behind an open menu. `LargeMap` and
`MiniMap` are read but unverified. Entities, components, server inventories and world data do not depend on the UI mode.

---

## Coroutine events

Subscribe in a coroutine started from `OnEnable`. Start it with `StartCoroutine(...)` (on `PluginBase`) so the host force-cancels it on disable/reload/unload even if `OnDisable` is skipped or throws; you may also cancel your own handle in `OnDisable` for immediate teardown. These are the events a plugin can wait on (all in `OriathHub.CoroutineEvents`):

| Event | Class | When it fires |
|---|---|---|
| `RemoteEvents.AreaChanged` | `RemoteEvents` | ~100 ms after zone-transition detection (loading screen finished). Preloads may not be ready yet. |
| `HybridEvents.PreloadsUpdated` | `HybridEvents` | After `Core.CurrentAreaLoadedFiles` finishes scanning the new area's files. |
| `OriathEvents.OnMoved` | `OriathEvents` | Game window moved or resized. |
| `OriathEvents.OnForegroundChanged` | `OriathEvents` | Game window gained or lost foreground. |
| `OriathEvents.OnClose` | `OriathEvents` | Game process is closing. |
| `OriathEvents.PerFrameDataUpdate` | `OriathEvents` | Once per frame, before rendering. Wait on this to refresh your own data ahead of `DrawUI`. |
| `OriathEvents.PostPerFrameDataUpdate` | `OriathEvents` | After `PerFrameDataUpdate`, as close to render as possible — for the freshest reads. |

> For most per-frame work you don't need these: `DrawUI` runs while the overlay renders and the host's parsed data (entities, player, deltas) is already refreshed by the time it's called. Use `PerFrameDataUpdate`/`PostPerFrameDataUpdate` only when you must do data work in a coroutine *before* drawing (e.g. to feed another coroutine).

```csharp
using Coroutine;
using OriathHub.CoroutineEvents;

private ActiveCoroutine? areaCoroutine;

public override void OnEnable(bool isGameOpened)
{
    areaCoroutine = StartCoroutine(OnAreaChange(), "MyPlugin.AreaChange");
}

public override void OnDisable()
{
    areaCoroutine?.Cancel();
    areaCoroutine = null;
}

private IEnumerator<Wait> OnAreaChange()
{
    while (true)
    {
        yield return new Wait(RemoteEvents.AreaChanged);
        // If the plugin is enabled after the current area has already loaded,
        // this event will not fire once just for plugin startup.
        // clear per-area caches here
    }
}
```

---

## Preloaded files

`Core.CurrentAreaLoadedFiles.PathNames` is a `ConcurrentDictionary<string, int>` of all game files loaded for the current area. Populated after `HybridEvents.PreloadsUpdated` fires.

```csharp
bool isDelirium = Core.CurrentAreaLoadedFiles.PathNames
    .ContainsKey("Metadata/Monsters/LeagueDelirium/DoodadDaemons/DoodadDaemon");
```

---

## Drawing

`DrawUI()` runs inside an ImGui frame — use `ImGuiNET` directly.

```csharp
// ImGui window
ImGui.SetNextWindowBgAlpha(0.7f);
if (ImGui.Begin("My Plugin"))
{
    ImGui.Text("Hello!");
    ImGui.SliderFloat("value", ref myValue, 0f, 100f);
}
ImGui.End();

// World-space overlay (background draw list)
var draw = ImGui.GetBackgroundDrawList();
draw.AddCircleFilled(screenPos, 6f, 0xFF00FF00);
draw.AddText(screenPos, 0xFFFFFFFF, "Label");

// Colors are packed ABGR: 0xAABBGGRR
uint red   = 0xFF0000FF;
uint green = 0xFF00FF00;
uint white = 0xFFFFFFFF;
```

### Textures

Texture loading is provided by the overlay itself (inherited from `ClickableTransparentOverlay`). `Core.Overlay` exposes three methods — each call after the first with the same key just returns the cached handle:

| Method | Loads from | Out params |
|---|---|---|
| `AddOrGetImagePointer(string filePath, bool srgb, out IntPtr handle, out uint width, out uint height)` | a file on disk (the path doubles as the cache key) | handle + pixel dimensions |
| `AddOrGetImagePointer(string name, Image<Rgba32> image, bool srgb, out IntPtr handle)` | an in-memory `SixLabors.ImageSharp` image (you supply the key) | handle only |
| `RemoveImage(string key)` → `bool` | — | returns `true` if a cached texture was removed |

Call these on the render thread (from `DrawUI`, `OnEnable`, or a coroutine). Free every texture you loaded when your plugin is disabled.

```csharp
// From disk — the path is both the source and the cache key.
Core.Overlay.AddOrGetImagePointer("path/to/icon.png", false, out var ptr, out var w, out var h);
ImGui.Image(ptr, new Vector2(w, h));

// From memory — supply your own key, e.g. a procedurally generated image.
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
Image<Rgba32> image = /* build or decode an image */;
Core.Overlay.AddOrGetImagePointer("my-generated-texture", image, false, out var genPtr);

// Free in OnDisable, using the same key you loaded with:
Core.Overlay.RemoveImage("path/to/icon.png");
Core.Overlay.RemoveImage("my-generated-texture");
```

---

## Logging

Use `OriathHub.Utils.Log` — the console is absent in Release builds, but `Log` writes to `oriathhub.log` next to the executable. It is safe to call from any thread, collapses consecutive duplicate messages, and moves the file to `oriathhub.log.old` at 5 MB.

```csharp
using OriathHub.Utils;

Log.Info("plugin started", this.Name);
Log.Warning("config not found, using defaults", this.Name);
Log.Error($"exception: {ex}", this.Name);
```

---

## Math helpers

```csharp
using OriathHub.Utils;

float   v = MathHelper.Lerp(0f, 1f, 0.5f);           // 0.5
Vector2 p = MathHelper.Lerp(vecA, vecB, t);           // interpolated Vector2
```

## Focus helpers

```csharp
using OriathHub.Utils;

bool gameFocused      = FocusHelper.IsGameForeground();
bool gameOrHubFocused = FocusHelper.IsGameOrOverlayForeground();
```

| Method | Use for |
|---|---|
| `IsGameForeground()` | Hotkeys, gameplay actions and automation safety gates. Checked live on each call, unlike `Core.Process.Foreground`. |
| `IsGameOrOverlayForeground()` | Overlays that should hide in the background but stay visible while the user edits settings, so changes can be previewed live. |
| `ShouldDrawGameOverlayVisuals()` | The host's own gate: `false` only when the user turned on *Hide when game is in background* and neither window is focused. The host applies it before calling `DrawUI`, so you need it only when drawing from a coroutine. |

---

## Input

**Global hotkeys** — fire even while the game window is focused:

```csharp
using ClickableTransparentOverlay.Win32;
using OriathHub.Utils;

private bool f5WasDown;

if (FocusHelper.IsGameForeground() && HotkeyHelper.IsPressedOnce(VK.F5, ref f5WasDown))
    settings.Show = !settings.Show;
```

Use `HotkeyHelper.IsPressedOnce` for toggles and other one-shot actions. Use `HotkeyHelper.IsPressed` only for behavior that should intentionally continue while the key is held, or `IsPressedAndNotTimeout(key, timeout = 100)` to repeat at most once per `timeout` milliseconds. None of them checks focus, so add your own gate as above.

**Sending key-up messages** — available through `OriathHub.Utils.MiscHelper`, but use it only for plugins whose explicit purpose is automation:

```csharp
using ClickableTransparentOverlay.Win32;
using OriathHub.Utils;

bool sent = MiscHelper.KeyUp(VK.F1);
```

`MiscHelper.KeyUp` is rate-limited by the host settings and returns `false` in controller mode.

**Moving and clicking the mouse** — see [Mouse control](#mouse-control).

**Overlay-focused input** — only when your ImGui window has focus:

```csharp
ImGui.IsKeyPressed(ImGuiKey.F5)
ImGui.GetIO().MousePos
```

**Configurable hotkey** — store a `VK` in settings and render a picker in `DrawSettings`:

```csharp
public VK Hotkey;   // a settings field; default(VK) means "no hotkey"

ImGuiHelper.HotkeyComboBox("Hotkey", ref settings.Hotkey);   // offers None and a clear action
```

`HotkeyHelper.IsUnset(key)` tells whether a hotkey is assigned, and `HotkeyHelper.DisplayName(key)` returns its label.

---

## Mouse control

*(SDK 0.42.0)* `StartMouse(...)` on `PluginBase` lets your plugin move the mouse, click, drag, scroll and press keys. It sends ordinary Windows input and never touches the game process.

> Automated input can break the game's rules and put the user's account at risk. Keep it off until the user turns it on, and say so on your settings page.

```csharp
using OriathHub.Utils;

public sealed class MySettings
{
    public MouseSettings Mouse = new();   // saved with the rest of your settings
}

private void StartSorting()
{
    if (StartMouse(settings.Mouse, out var problem) is not { } mouse)
    {
        status = problem;   // e.g. "Release the mouse buttons first."
        return;
    }

    StartCoroutine(Sort(mouse), "MyPlugin.Sort");
}

private IEnumerator<Wait> Sort(MouseSession mouse)
{
    using (mouse)
    {
        foreach (var item in itemsToMove)
        {
            foreach (var wait in mouse.Click(item.Position + (item.Size / 2f), modifier: VK.CONTROL))
                yield return wait;

            if (!mouse.IsActive)
            {
                status = mouse.StopReason;   // e.g. "Stopped by Esc."
                yield break;
            }
        }
    }

    status = "Done.";
}
```

Points are overlay coordinates, the same as ImGui's and `UiElementBase.Position`.

### Choosing how the mouse moves

| `MouseMovement` | What it does |
|---|---|
| `Jump` | Straight to the target in one step. The fastest, and the default. |
| `Natural` | Along a slightly curved path that starts and ends slowly. Easier to follow with the eyes. |

Set it in code with `settings.Mouse.Movement = MouseMovement.Natural`, pass it for a single step with `mouse.MoveTo(point, MouseMovement.Natural)`, or let the user choose:

```csharp
// Only the list with the two movements
ImGuiHelper.EnumComboBox("Mouse movement", ref settings.Mouse.Movement);

// Or the list and every other mouse setting
settings.Mouse.Draw();
```

| `MouseSettings` | Default | Meaning |
|---|---|---|
| `Movement` | `Jump` | How the cursor moves. |
| `Speed` | `1500` | Average speed of `Natural`, in pixels per second. |
| `SpeedVariationPercent` | `5` | Random range above and below `Speed`, sampled once per natural movement. |
| `Curve` | `15` | How far a `Natural` path may bow to a side, in percent of its length. `0` is a straight line. |
| `SettleMs` | `100` | Wait after the cursor arrives. The game clicks where it last saw the cursor move to, so a click that follows too soon lands on the old place. |
| `SettleVariationPercent` | `5` | Random range above and below `SettleMs`, sampled after each arrival. |
| `PressMs` | `50` | How long a button or key is held, and the wait after a click. |
| `PressVariationPercent` | `5` | Random range above and below `PressMs`, sampled separately for each hold or wait, including modifiers and scroll notches. |
| `LockPlayerMouse` | `false` | Block the player's own mouse while the session runs. Esc still stops it. |

The three variation fields were added in **SDK 0.43.0**. Each accepts 0 to 100 percent; values outside that range are clamped when used. Set one to `0` to keep that parameter fixed. `MouseSettings.Draw()` includes sliders for all three.

For example, `PressMs = 50` with `PressVariationPercent = 5` samples whole milliseconds from `48` to `52`: the ±2.5 ms range is rounded inward. The defaults sample speed from `1425` to `1575` px/s and settling time from `95` to `105` ms. Speed stays at least 1 px/s and waits stay nonnegative. Waits resume on frames, so actual elapsed time may be longer and small variations may take the same number of frames. Explicit `Pause(milliseconds)` calls keep their requested duration.

### What a session can do

The members in the first table take time. They return waits, and **do nothing until you hand the waits on** from a coroutine as above.

| Member | Description |
|---|---|
| `MoveTo(point, movement)` | Move to a point and wait `SettleMs`. |
| `Click(point, button, modifier)` | Move, then click, with a key held down if you give one. |
| `Press(button)` | Click where the cursor is. |
| `Drag(from, to, button, movement)` | Press at one point and release at another. |
| `Scroll(notches)` | Turn the wheel: above 0 scrolls up, below 0 scrolls down. |
| `PressKey(key)` | Press and release a key. |
| `Pause(milliseconds)` | Wait. Ends early when the session does. |

| Member | Description |
|---|---|
| `ButtonDown` / `ButtonUp` | Hold and release a button yourself. |
| `KeyDown` / `KeyUp` | Hold and release a key yourself, for example Shift over several clicks. |
| `IsActive` | `false` once the session ended. Every further step then does nothing. |
| `StopReason` | Why it ended by itself, ready to show to the user; otherwise `null`. |
| `Dispose()` | End it and let go of everything it holds. |

### When it stops

- Only one plugin can use the mouse at a time. `StartMouse` returns `null` with the reason when another one does, when a mouse button is down, when the game is in controller mode, or when neither the game nor OriathHub is in front.
- A session ends when the user presses Esc or moves the mouse, when the game loses focus, when a target is outside the game window, when another window covers the place to press or scroll (your own ImGui windows count), when your plugin is turned off or reloaded, and when it runs no step for 10 seconds. While you wait for the game, wait with `Pause`.
- It cannot know whether a click worked. Check the result in the game's own state before the next step, and stop when it is not what you expected.

---

## Settings helpers

`OriathHub.Utils.ImGuiHelper` also provides:

```csharp
// Packed ABGR color helper
uint green = ImGuiHelper.Color(0, 255, 0, 255);

// Foreground rectangle and world-space text helpers
ImGuiHelper.DrawRect(position, size, 255, 255, 0);
ImGuiHelper.DrawText(worldPosition, "Label");

// Enum combo-box; returns true when the user picks a value
ImGuiHelper.EnumComboBox("Mode", ref settings.Mode);

// The same for enums whose values have gaps or duplicates; items show as "value:name"
ImGuiHelper.NonContinuousEnumComboBox("Animation", ref settings.Animation);

// Combo-box over any list
ImGuiHelper.IEnumerableComboBox("League", Core.Prices.KnownLeagues, ref settings.League);

// Tooltip on the previous widget
ImGuiHelper.ToolTip("This is what the setting does.");

// Small text helpers
ImGuiHelper.HelpInline("Shown when hovering the (?) marker.");
ImGuiHelper.Info("Disabled informational text.");

// Collapsible section; call TreePop only when it returns true
if (ImGuiHelper.SectionHeader("Colors", defaultOpen: true))
{
    ImGui.TextColored(ImGuiHelper.WarningTextColor(), "Warning text in the theme's color.");
    ImGui.TreePop();
}

// Titled card around a group of controls
using (new ImGuiHelper.CardScope("Appearance"))
    ImGui.Checkbox("Show", ref settings.Show);

// Text that copies to the clipboard when clicked
ImGuiHelper.DisplayTextAndCopyOnClick("Copy path", entity.Path);

// UI scale: convert a size designed at 100% to the user's current UI scale
ImGui.SetNextItemWidth(ImGuiHelper.Scaled(150f));
ImGui.Button("Apply", ImGuiHelper.Scaled(new Vector2(90, 22)));
```

Wrap every hard-coded pixel size in your windows (widths, button sizes, child heights) in `ImGuiHelper.Scaled`, so your UI grows with the host's UI-scale setting instead of looking cramped at high scales. Sizes that come from the font or the ImGui style are already scaled. Do not use it for world-space or map-space drawing.

To unpack a color, use `ImGui.ColorConvertU32ToFloat4(color)`. `ImGuiHelper.Color(uint)` reads the value as ARGB (`0xAARRGGBB`), so it swaps red and blue on a color packed for ImGui.

`OriathHub.Utils.JsonHelper`:

```csharp
// Load or create settings (creates the file with defaults if absent)
settings = JsonHelper.CreateOrLoadJsonFile<MySettings>(new FileInfo(path));

// Save settings
JsonHelper.SaveToFile(settings, new FileInfo(path));
```

Loading falls back to default settings if the file is unreadable or invalid. Creating the directory and
persisting defaults is best-effort: an I/O or permission failure is logged and the in-memory defaults
are still returned. An existing file that cannot be read because of an I/O or permission error is left
untouched. `SaveToFile` is an explicit write and can throw; handle save failures in your plugin.

---

## Profiling

The host already times each plugin's `DrawUI` in its Performance Profiler window. To time a section of your own, wrap it with `PerformanceProfiler.Profile` (namespace `OriathHub.Ui`). It returns `null` and records nothing while the window is hidden, so it is cheap to leave in.

```csharp
using (PerformanceProfiler.Profile(Name, "BuildPath"))
{
    // measured work
}
```

---

## Raw memory reads

When the host wrappers do not expose what you need, read raw game memory through `Core.Process`. Define your own `[StructLayout]` struct with the relevant offsets — the host's internal layout structs are not visible to plugins. [Memory Lab](memory-lab.md#when-the-sdk-does-not-have-it) helps you find the offsets and writes the struct.

```csharp
using System.Runtime.InteropServices;
using GameOffsets.Natives;   // StdVector, StdWString, StdMap, StdList, etc.

[StructLayout(LayoutKind.Explicit, Pack = 1)]
struct MyCustomStruct
{
    [FieldOffset(0x10)] public StdVector Items;
    [FieldOffset(0x28)] public StdWString Name;
}

// Every RemoteObject exposes a public Address property:
IntPtr addr = someComponent.Address;

// Error-safe read (prefer this on hot paths):
if (Core.Process.ReadMemory<MyCustomStruct>(addr, out var raw))
{
    int[]  items = Core.Process.ReadStdVector<int>(raw.Items);
    string name  = Core.Process.ReadStdWString(raw.Name);
}
// else: read failed (torn frame, bad address) — handle or skip
```

### Custom remote objects

For data the host does not track, wrap the address in your own `RemoteObjectBase` subclass. Use `forceUpdate: true` when the same address should be refreshed every frame, and use `skipFirstUpdate: true` so the base constructor does not call your override before your derived fields are initialized.

`RemoteObjectBase`, `UiElementBase`, and `ComponentBase` expose their constructor/update/cleanup/diagnostic hooks to derived plugin types. Override `UpdateData` and `CleanUpData` for the memory lifecycle, and override `ToImGui` only if you want host-style diagnostics for your custom wrapper.

```csharp
using OriathHub.RemoteObjects;
using System;
using System.Runtime.InteropServices;

[StructLayout(LayoutKind.Explicit, Pack = 1)]
private struct CustomTrackedStruct
{
    [FieldOffset(0x18)] public int Value;
}

private sealed class CustomTrackedObject : RemoteObjectBase
{
    public CustomTrackedObject(IntPtr address)
        : base(IntPtr.Zero, forceUpdate: true, skipFirstUpdate: true)
    {
        this.Address = address;
    }

    public int Value { get; private set; }

    protected override void UpdateData(bool hasAddressChanged)
    {
        if (Core.Process.ReadMemory<CustomTrackedStruct>(this.Address, out var raw))
        {
            this.Value = raw.Value;
        }
    }

    protected override void CleanUpData()
    {
        this.Value = 0;
    }
}
```

Refresh plugin-owned objects from a coroutine that waits on `OriathEvents.PerFrameDataUpdate`; this runs before the plugin render pass.

```csharp
using Coroutine;
using OriathHub.CoroutineEvents;
using System.Collections.Generic;

private ActiveCoroutine? refreshCoroutine;
private CustomTrackedObject? tracked;

public override void OnEnable(bool isGameOpened)
{
    tracked = new CustomTrackedObject(IntPtr.Zero);
    refreshCoroutine = StartCoroutine(RefreshCustomData(), "MyPlugin.CustomData");
}

public override void OnDisable()
{
    refreshCoroutine?.Cancel();
    refreshCoroutine = null;
    tracked = null;
}

private IEnumerator<Wait> RefreshCustomData()
{
    while (true)
    {
        yield return new Wait(OriathEvents.PerFrameDataUpdate);

        IntPtr address = FindCurrentCustomAddress();
        if (tracked != null)
        {
            tracked.Address = address;
        }
    }
}
```

All read methods on `Core.Process`:

| Method | Returns | Reads |
|---|---|---|
| `ReadMemory<T>(addr, out T value)` | `bool` | One unmanaged struct. `false` on failure. |
| `ReadMemoryArray<T>(addr, count, out T[] value)` | `bool` | `count` contiguous structs. `false` on failure. |
| `ReadMemoryRequired<T>(addr)` | `T` | One struct; throws `MemoryReadException` on failure. |
| `ReadMemoryArrayRequired<T>(addr, count)` | `T[]` | `count` contiguous structs; throws on failure. |
| `ReadStdVector<T>(stdVector)` | `T[]` | A `std::vector<T>`. |
| `ReadStdList<T>(stdList)` | `List<T>` | A `std::list<T>`. An unreadable head returns an empty list; an unreadable later node stops the walk and returns the successfully read prefix. |
| `ReadStdMap<TKey,TValue>(stdMap, maxSizeAllowed, enableCounting, onEach)` | `int` | Walks a `std::map`; calls `onEach(key, value)` once per readable, non-nil node address. **The callback can run concurrently on worker threads — make it thread-safe.** Its return value is ignored, so skip a node by doing no work for it. `maxSizeAllowed` caps the total nodes processed across all workers; a map reporting a larger size is not walked. Pass `enableCounting: true` for the total processed count; with `false`, worker counts are not aggregated and the return value is not a total. |
| `ReadStdWString(stdWString)` | `string` | A `std::wstring` (UTF-16). |
| `ReadUnicodeString(addr)` | `string` | Null-terminated UTF-16 string at a raw address. |

**Error-safe vs fast-fail:**

- `ReadMemory`/`ReadMemoryArray` return `false` and write `default`/empty on failure — they never log or throw. Use them everywhere except top-level startup reads.
- `*Required` variants throw `MemoryReadException`. Reserve them for one-shot sequential reads where failure indicates a real bug (e.g. a stale offset after a game patch). **Never use them on a hot path or inside a parallel loop** — a torn frame will throw, and in `Parallel.*` it becomes an `AggregateException` that crashes the host.
- `ReadStd*` helpers tolerate failed memory reads, but a live container can change during traversal. A list can return a partial prefix, and a map can skip unreadable nodes while still calling you for readable ones. Neither is an atomic snapshot. Exceptions thrown by your map callback still propagate.

### Reading `.dat`/`.datc64` tables by name

`DatFileReader.TryGetDatTable(path, out DatTable)` (namespace `OriathHub.RemoteObjects.FilesStructures`) resolves a loaded data file from the game's File Root by its in-game path and returns its row block.

```csharp
if (DatFileReader.TryGetDatTable("Data/Balance/EndgameMapBiomes.dat", out var table))
{
    int rowSize = 0xA0;                       // per-table; you supply it
    for (int i = 0; i < table.RowCount(rowSize); i++)
    {
        IntPtr row = table.Row(i, rowSize);   // row i base address
        Core.Process.ReadMemory<IntPtr>(row + 0x28, out var namePtr);
        string name = Core.Process.ReadUnicodeString(namePtr);
    }
}
```

`DatTable` exposes `RowsBegin`/`RowsEnd`, `IsValid`, `ByteLength`, `RowCount(rowSize)`, `Row(index, rowSize)` and `TryGetRowIndex(rowAddress, rowSize, out int)` (the inverse of `Row`, which also rejects an address belonging to another table). Row size and column offsets are table-specific and are not shipped in the SDK (its `GameOffsets` contains only `Natives`) — define them in your plugin and expect to update them when the game patches. `TryGetDatTable` returns `false` until the game is attached and the file is loaded. It walks the File Root on every call, so resolve a table once and read what you need from it rather than calling it every frame. A `DatTable` is valid for the current area only: drop it on `RemoteEvents.AreaChanged`.

When one table's column points at rows of another, two helpers save you the plumbing:

- `DatFileReader.TryGetRowIndex(filePath, rowAddress, rowSize, out int index)` resolves a row address to its index in the named table, keeping the resolved table so repeated calls do not re-walk the File Root. It fails when the file is not loaded in the current area, which is worth reporting separately from an address that is simply not a row of that table.
- `DatFileReader.ReadForeignRows(arrayAddress, count)` reads the row addresses out of a parsed foreign-row array - the layout such a column has in memory. It returns an empty array when `count` is above 256.

The host clears the `TryGetRowIndex` cache and `ExpeditionRecipes` on every area change. The other readers below keep their parsed data until the game closes.

Convenience readers:

- `BaseItemTypes.TryGet(metadataPath, out BaseItemType itemType)` resolves an entity/item metadata path to `MetadataPath`, localized `Name`, and normalized `ClassName`.
- `BaseItemTypes.TryGetByRow(rowAddress, out BaseItemType itemType)` does the same for a row another table points at, and additionally fills `ArtPath` (the item's visual asset path, which tells visually distinct variants apart - `PriceQuery.ArtPath` wants it). `ArtPath` is empty on values that came from `TryGet`. It succeeds whenever the row names a metadata path; `Name` and `ClassName` come back empty when the cached table does not know that path, so you still get something priceable.
- `ExpeditionRecipes` parses the Expedition rune-forge tables; see [Expedition recipes](#expedition-recipes).
- `EndgameMapBiomes.TryGetNames(out IReadOnlyList<string> names)` returns biome display names indexed by biome id (the `AtlasMapsNodeUiElement.EndgameMapBiomeId`), cached.
- `EndgameMapContent.TryGetNames(out IReadOnlyList<string> names)` returns map-content display names (Breach, Expedition, Powerful Map Boss, …) indexed by row id from `EndgameMapContent.dat`, cached. Use it to present a content picker or canonical names; per-node content is on `AtlasMapsNodeUiElement.Content`.
- `AnimationDat.TryGetName(int animationId, out string name)` returns an animation name from the loaded `Animation.dat` table. Prefer `Actor.AnimationName` unless you already have a raw animation id.

```csharp
if (BaseItemTypes.TryGet(item.Path, out var baseType))
    Log.Info($"{baseType.Name} ({baseType.ClassName})", Name);
```

---

## Plugin metadata

```csharp
public override string Name        => "My Plugin";        // required
public override string Description => "Does X.";          // required
public override string Author      => "YourName";         // optional
public override string Version     => "1.2.3";            // optional

// Path to the plugin's deployment folder — build config/asset paths from this:
var configPath  = Path.Combine(DllDirectory, "config",   "settings.json");
var texturePath = Path.Combine(DllDirectory, "textures", "icon.png");
```

---

## Plugin manager

`OriathHub.Plugin.PluginHostApi` lists, enables, reloads and unloads plugins. It exists for plugins that
manage other plugins, such as the marketplace; most plugins never need it. Every request runs on the
render thread at the start of the next frame, so read the result with `GetPlugins()` afterwards.

| Member | What it does |
|---|---|
| `GetPlugins()` | Every plugin folder as a `PluginSnapshot`, including those that failed to load (`LoadError`). |
| `SetPluginEnabled(id, enabled)` | Turns a plugin on or off. |
| `ReloadPlugin(id)`, `UnloadPlugin(id)`, `RescanPlugins()` | Reload one plugin, unload it, or load new folders. |
| `OpenPlugin(id)` | Goes to the plugin's page in the settings window. (SDK 0.38.0) |
| `ReportUpdates(updates)` | Shows on the tiles which installed plugins have an update: folder name to new version. Replaces the previous report. The side list layout does not show them. (SDK 0.38.0) |
| `SearchText` | The text in the search box of the tiles layout. Always empty in the side list layout. (SDK 0.38.0) |

---

## Discovering the full surface

Because the SDK ships `OriathHub.xml` and `GameOffsets.xml`, your IDE shows XML docs and full IntelliSense over all `OriathHub.*` namespaces and the public `GameOffsets.Natives.*` types. Browsing `OriathHub.RemoteObjects.*` and `OriathHub.RemoteObjects.Components.*` in your editor is the fastest way to explore what data is available.

The SDK ships a stripped, `Natives`-only `GameOffsets`, so the `GameOffsets.Objects.*` layout structs are not present in the package at all — access game data through the host wrappers instead, and define your own `[StructLayout]` structs for any raw reads.
