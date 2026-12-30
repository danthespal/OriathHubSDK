# Items and prices

Inventories, stash tabs, flasks, and the item prices that all plugins share. Part of the [API reference](../api-overview.md).

**On this page:** [Server data and inventories](#server-data-and-inventories) · [Shared item prices](#shared-item-prices)

## Server data and inventories

`area.ServerDataObject` (`ServerData`) exposes player server-side data wrappers, including access to every loaded inventory — equipment, the main inventory, and any open stash tabs.

| Member | Type | Description |
|---|---|---|
| `FlaskInventory` | `Inventory` | Inventory wrapper for the flask slots (`InventoryName.Flask1`). |
| `AvailableInventories` | `IReadOnlyCollection<InventoryName>` | Inventory names currently present on the player's server data. Stash tabs carry dynamic ids beyond the named `InventoryName` values and appear here as unnamed `InventoryName` casts. |
| `GetInventory(name)` | `Inventory` | Returns a cached, self-updating wrapper for the given inventory. Safe to call every frame — the host keeps its address and items current (~5×/sec). When the inventory is not present the wrapper has a zero address and empty `Items`, filling in automatically once it appears. Pass any value from `AvailableInventories` (including stash-tab casts). |
| `SanctumState` | `SanctumState` | The player's Sanctum resources (Sacred Water, honour lost, keys). Only populated while a lease from `ImportantUiElements.RequestSanctumData()` is held; refreshed ~5×/sec. See [Sanctum floor map](league-content.md#sanctum-floor-map). |
| `Expedition` | `ClientExpedition` | The Expedition league controller for the current area. See [Expedition](league-content.md#expedition). |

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

## Shared item prices

`Core.Prices` owns provider downloads and the per-league disk cache. The economy league is a **global
host setting** chosen in *Settings → Prices*; the host keeps that league's
catalogue warm. Plugins should price against `Core.Prices.League` and do **not** need to acquire a lease
for it:

```csharp
var league = Core.Prices.League;   // the global league the user selected
if (Core.Prices.TryGetPrice(item, league, out var quote))
{
    var text = $"{quote.DisplayName}: {quote.ExaltedValue:0.##} ex ({quote.Source})";
}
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
{
    var text = $"{quote.DisplayName}: {quote.ExaltedValue:0.##} ex";
}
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

// In GetSettings: offer every unit, in the order of the enum.
yield return new ChoiceSetting("Prices", "Display unit", (int)settings.Unit, Enum.GetNames<PriceUnit>(),
    unit => settings.Unit = (PriceUnit)unit);

// Drawing: convert the quote.
var unit = settings.Unit;
var rate = Core.Prices.GetExaltedRate(unit, Core.Prices.League);
if (rate <= 0) { unit = PriceUnit.Exalted; rate = 1; }
var text = $"{quote.ExaltedValue / rate:0.##} {PriceService.GetUnitSuffix(unit)}";
```

| Member | Description |
|---|---|
| `PriceService.Units` | Every `PriceUnit`, in display order. |
| `PriceService.GetUnitSuffix(unit)` | Short label: `ex`, `div` or `c`. |
| `GetExaltedRate(unit, league)` | Exalted Orbs per one `unit`; 1 for `Exalted`, 0 before data. |
| `GetDivineToExaltedRate(league)` | Same as `GetExaltedRate(PriceUnit.Divine, league)`; kept for older plugins. |

For a "custom window" — one the host has no `ImportantUiElements` accessor for — see **Finding a window
that the SDK does not have** under [UI panels](ui-panels.md#all-panels) for how to relocate it, then price each slot with
either of the two approaches above depending on whether you can resolve a live `Item`.

### Pricing a different league (advanced)

To price against a league other than the global one, acquire a lease for it (so its catalogue loads and
stays cached):

```csharp
// The host gives the lease back when the plugin is turned off
public override void OnEnable(bool isGameOpened) => TrackDisposable(Core.Prices.Acquire("Hardcore"));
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

See the complete [`SampleStashPricing`](../../samples/SampleStashPricing) package consumer for lease cleanup,
data-phase pricing, status display, and drawing from visible cell geometry.
