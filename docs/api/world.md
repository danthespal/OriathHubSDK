# The area and its entities

The area the player is in, what is in it, and how to turn a place in the game into a place on the screen. Part of the [API reference](../api-overview.md).

**On this page:** [Area instance](#area-instance) · [Entity](#entity) · [World data](#world-data) · [Kill tracking](#kill-tracking) · [Preloaded files](#preloaded-files) · [Math helpers](#math-helpers)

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

## Kill tracking

*(SDK 0.40.0)* `area.KillTracker` counts the monsters the player kills and lists each kill as it happens. The host does this only while a plugin asks for it. Request a lease in `OnEnable` and dispose it in `OnDisable`:

```csharp
using OriathHub.RemoteObjects.States.InGameStateObjects;

// The host gives the lease back when the plugin is turned off
public override void OnEnable(bool isGameOpened) => TrackDisposable(AreaInstance.RequestKillTracking());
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

var text = $"This map: {kills.Area.Total}, rares: {kills.Area.GetByRarity(Rarity.Rare)}";
```

The game's counter says that there was a kill, but not of what. The host finds the monster that died at that moment, so keep in mind:

- `Total` is exact. `Identified` can be lower, for example when a monster was gone before the host saw it die, or while a kill of the last 0.15 seconds is still being matched.
- The game does not count everything that dies. In a test, summoned objects and a monster that came back to life and died again were not counted.
- When another player kills a monster next to you at the same moment as your own kill, the wrong one of the two can be listed. `KillerIsPlayer` tells you which kills are certain. `Total` is not affected.

## Preloaded files

`Core.CurrentAreaLoadedFiles.PathNames` is a `ConcurrentDictionary<string, int>` of all game files loaded for the current area. Populated after `HybridEvents.PreloadsUpdated` fires.

```csharp
bool isDelirium = Core.CurrentAreaLoadedFiles.PathNames
    .ContainsKey("Metadata/Monsters/LeagueDelirium/DoodadDaemons/DoodadDaemon");
```

## Math helpers

```csharp
using OriathHub.Utils;

float   v = MathHelper.Lerp(0f, 1f, 0.5f);           // 0.5
Vector2 p = MathHelper.Lerp(vecA, vecB, t);           // interpolated Vector2
```
