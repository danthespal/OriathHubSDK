# The game's windows and maps

The windows of the game, the large map, the minimap and the atlas map. Part of the [API reference](../api-overview.md).

**On this page:** [All panels](#all-panels) · [Working with UI elements](#working-with-ui-elements) · [Draw on the large map and the minimap](#draw-on-the-large-map-and-the-minimap) · [Visible stash and inventory cells](#visible-stash-and-inventory-cells) · [Controller mode](#controller-mode)

## All panels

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
| `LargeMap` | `LargeMapUiElement` | The in-area large map. |
| `MiniMap` | `MapUiElement` | The minimap. |
| `ChatParent` | `ChatParentUiElement` | The chat UI element. |
| `AtlasMapsNodesUiElements` | `List<AtlasMapsNodeUiElement>` | Atlas map node controls currently present on the endgame atlas map screen. **Only populated while a lease from `ImportantUiElements.RequestAtlasMapNodes()` is held** — see below. Each node exposes UI-element basics plus map name/id, description, biome id, raw status flags, derived status state, completion, and current runnable state. |
| `AtlasMapConnections` | `IReadOnlyList<AtlasMapNodeConnection>` | Connections (edges) between revealed atlas map nodes on the endgame atlas map. Each entry exposes `From` and `To` (`AtlasMapsNodeUiElement`); draw a routing line between `From.Position` and `To.Position`. Edges are deduplicated (one per undirected pair) and only include endpoints that have an on-screen control — connections involving fogged/unrevealed nodes are omitted. **Only populated while a lease from `ImportantUiElements.RequestAtlasMapNodes()` is held.** Enumerate during `DrawUI`, do not mutate or cache across frames. |
| `AtlasShips` | `IReadOnlyList<AtlasShipUiElement>` | Ships on the endgame atlas map (SDK 0.36.0): the buttons that use a logbook to reveal an ocean region. Includes ships the game currently hides, so check `IsVisible` before drawing on one. **Only populated while a lease from `ImportantUiElements.RequestAtlasMapNodes()` is held.** Enumerate during `DrawUI`, do not cache across frames. |
| `SanctumFloorWindow` | `UiElementBase` | The Sanctum floor map window. Visible only while open. |
| `IsSanctumFloorWindowOpen` | `bool` | `true` while the Sanctum floor map is open. |
| `SanctumRoomsByLayer` | `IReadOnlyList<IReadOnlyList<SanctumRoomUiElement>>` | Sanctum rooms grouped by layer, indexed `[layer][room]` (matches each room's `Layer`/`RoomIndex`). **Only populated while the floor map is open and a lease from `ImportantUiElements.RequestSanctumData()` is held** — see [Sanctum floor map](league-content.md#sanctum-floor-map). |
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
| `VtableRva` | `long` | The element's vtable address, expressed as an offset from the game module's base (mod+0xRVA). Every element sharing a C++ class shares this value, so it identifies the element's *type* rather than its position in the tree — it survives a relayout that reorders, adds, or removes siblings, unlike a hardcoded child-index path. Not unique by itself (every element of that type has it); pair it with `StringId` and/or a tightly-scoped search anchor. 0 when the vtable isn't inside the game module. Computed lazily, same caching as `StringId` (cheaper — no memory read, just a comparison). See **Finding a window that the SDK does not have** below for the recommended way to use it. |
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
the request/dispose pattern are in [Gotchas](../gotchas.md#some-data-requires-an-opt-in-lease).

## Working with UI elements

**Go through the elements:**

```csharp
var ui = Core.States.InGameStateObject.GameUi;
var panel = ui.RightPanel;
if (panel.IsVisible)
{
    var place = $"panel at {panel.Position}, size {panel.Size}";

    var firstChild = panel[0];
    if (firstChild != null && firstChild.TryGetParent(out var parent))
    {
        var children = $"child count: {parent.TotalChildrens}";
    }
}
```

**Finding a window that the SDK does not have:**

When no `ImportantUiElements` lease covers the window you need (for example a one-off reward screen), find it once with the tools in OriathHub:

1. Open [Memory Lab](../memory-lab.md) and choose the window with **Pick in game**, or search for it under **UI elements, hidden ones too**.
2. Press **Open in UI Explorer**. The Game UI Explorer opens with that element.
3. Use **Open** next to a child and **Go to the parent** until you have the element you want. The chosen element is outlined in the game.
4. Press **Copy**. The code at the bottom has two ways to find the element again:

```
UiElementTraversal.FindFirst(anchor, e => e.VtableRva == 0xRVA && e.StringId == "some_id");
Path from the root: root[3][12]
```

- **The first line, its identity**: the element's `VtableRva`, and its `StringId` when it has one. This identifies the element's *type*, not its position, so it keeps working when the game reorders, adds or removes elements around it. **Prefer this.**
- **The second line, its path**: the child numbers from the root, which is the element that you opened in the UI Explorer first. Exact, but it breaks the moment the game changes how many children something has on the way to your target.

*Identity (preferred):* `anchor` is an element that your plugin can always get, as close to the target as possible. Most plain layout, list and container elements have no `StringId`. That is normal, and the copied line then only has the `VtableRva`. With a `StringId` the search is stricter.

Either way, `VtableRva` by itself only says "an element built from this C++ class" — every
element sharing that class (every row in a generic list, say) shares the same value — so **verify it's
actually unique under the anchor you intend to use** before hardcoding it, rather than assuming:

```csharp
// Temporary — run once, check the count, then delete. Anchor as tight as you can re-obtain reliably —
// e.g. the target's immediate parent, found with Go to the parent in the Game UI Explorer.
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
// From the Game UI Explorer — verified unique under its immediate parent, see above.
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

*Path (fallback, when identity search can't be scoped tightly enough):* open an element that your plugin can
always get in the UI Explorer first, and go down from there with **Open**. Then hardcode the child numbers of the
path, `[3, 12]`, and walk them from that same element:

```csharp
// From the Game UI Explorer: "Path from the root: root[3][12]"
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
    var center = largeMap.Center + largeMap.Shift + largeMap.DefaultShift;
    ImGui.GetBackgroundDrawList().AddCircle(center, 6f, 0xFFFFFFFF);
}

var minimap = Core.States.InGameStateObject.GameUi.MiniMap;
if (minimap.IsVisible)
{
    var zoom = $"minimap zoom: {minimap.Zoom:0.00}";
}
```

## Draw on the large map and the minimap

The game draws the LargeMap and the MiniMap with one projection.
`OriathHub.RemoteObjects.UiElement.LargeMapHelper` uses the same one, so your markers stay on the
right spot at every zoom level, window size and slope. Pass the `Zoom` of the map you draw on.
Use `Zoom` as it is: no scale correction is needed, whatever the size of the window.

| Member | Description |
|---|---|
| `GridDeltaToMapPixels(Vector2 gridDelta, float terrainHeightDelta, float zoom)` | Converts an entity-to-player grid delta into a pixel delta from the map center. |
| `MapHeightToGridFactor` | Terrain height that moves a point on the map as far as one unit of grid X + Y. For plugins that bake terrain height into a map texture. |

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
            ImGui.GetBackgroundDrawList().AddCircleFilled(center + delta, 4f, 0xFF00FF00);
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

## Visible stash and inventory cells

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
using OriathHub.RemoteObjects.States.InGameStateObjects;

// The host gives the lease back when the plugin is turned off
public override void OnEnable(bool isGameOpened) => TrackDisposable(ImportantUiElements.RequestVisibleStashItems());

public override void DrawUI()
{
    if (Core.States.GameCurrentState != GameStateTypes.InGameState)
        return;

    foreach (var cell in Core.States.InGameStateObject.GameUi.VisibleStashItems)
        ImGui.GetBackgroundDrawList().AddRect(cell.Element.Position,
            cell.Element.Position + cell.Element.Size, 0xFFFFFFFF);
}
```

## Controller mode

The host detects the game's gamepad UI every frame and reports it as `Core.IsControllerMode`. **Reading the
gamepad UI is not supported yet.** While it is active, the side panels, checkpoint travel, Esc menu, chat,
skill trees, atlas, Sanctum map and visible stash/inventory cells stay empty or hidden. This also means
`IsAnyLargePanelOpen` stays `false`, so it cannot hide your overlay behind an open menu. `LargeMap` and
`MiniMap` are read but unverified. Entities, components, server inventories and world data do not depend on the UI mode.
