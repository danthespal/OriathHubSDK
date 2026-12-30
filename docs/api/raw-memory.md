# Raw memory

For data that the SDK has no class for. Try [Memory Lab](../memory-lab.md) first: it finds the data and writes the C#. Part of the [API reference](../api-overview.md).

**On this page:** [Read a struct](#read-a-struct) · [All read methods](#all-read-methods) · [Custom remote objects](#custom-remote-objects) · [Reading `.dat`/`.datc64` tables by name](#reading-datdatc64-tables-by-name)

## Read a struct

When the host wrappers do not expose what you need, read raw game memory through `Core.Process`. Define your own `[StructLayout]` struct with the relevant offsets — the host's internal layout structs are not visible to plugins. [Memory Lab](../memory-lab.md#when-the-sdk-does-not-have-it) helps you find the offsets and writes the struct.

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

## All read methods

These are all on `Core.Process`:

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

## Custom remote objects

For data the host does not track, wrap the address in your own `RemoteObjectBase` subclass. Use `forceUpdate: true` when the same address should be refreshed every frame, and use `skipFirstUpdate: true` so the base constructor does not call your override before your derived fields are initialized.

`RemoteObjectBase`, `UiElementBase`, and `ComponentBase` expose their constructor/update/cleanup hooks to derived plugin types. Override `UpdateData` and `CleanUpData` for the memory lifecycle. To look at the values while you develop, show them on your [dashboard](../examples.md#show-live-values).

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

private readonly CustomTrackedObject tracked = new(IntPtr.Zero);

public override void OnEnable(bool isGameOpened) => StartCoroutine(RefreshCustomData(), "MyPlugin.CustomData");

private IEnumerator<Wait> RefreshCustomData()
{
    while (true)
    {
        yield return new Wait(OriathEvents.PerFrameDataUpdate);

        tracked.Address = FindCurrentCustomAddress();
    }
}
```

## Reading `.dat`/`.datc64` tables by name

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
- `ExpeditionRecipes` parses the Expedition rune-forge tables; see [Expedition recipes](league-content.md#expedition-recipes).
- `EndgameMapBiomes.TryGetNames(out IReadOnlyList<string> names)` returns biome display names indexed by biome id (the `AtlasMapsNodeUiElement.EndgameMapBiomeId`), cached.
- `EndgameMapContent.TryGetNames(out IReadOnlyList<string> names)` returns map-content display names (Breach, Expedition, Powerful Map Boss, …) indexed by row id from `EndgameMapContent.dat`, cached. Use it to present a content picker or canonical names; per-node content is on `AtlasMapsNodeUiElement.Content`.
- `AnimationDat.TryGetName(int animationId, out string name)` returns an animation name from the loaded `Animation.dat` table. Prefer `Actor.AnimationName` unless you already have a raw animation id.

```csharp
if (BaseItemTypes.TryGet(item.Path, out var baseType))
    Log.Info($"{baseType.Name} ({baseType.ClassName})", Name);
```
