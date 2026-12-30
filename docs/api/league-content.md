# League content

Expedition, Conquerors of Wraeclast and the Sanctum map. Part of the [API reference](../api-overview.md).

**On this page:** [Expedition](#expedition) · [Conquerors of Wraeclast](#conquerors-of-wraeclast) · [Sanctum floor map](#sanctum-floor-map)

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
[Custom remote objects](raw-memory.md#custom-remote-objects)) to get each row's position, size and visibility.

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

## Sanctum floor map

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
using OriathHub.RemoteObjects.States.InGameStateObjects;

// The host gives the lease back when the plugin is turned off
public override void OnEnable(bool isGameOpened) => TrackDisposable(ImportantUiElements.RequestSanctumData());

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
    {
        var text = $"Sacred Water: {state.SacredWater}, keys {state.BronzeKeys}/{state.SilverKeys}/{state.GoldKeys}";
    }
}
```
