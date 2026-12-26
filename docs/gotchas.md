# Gotchas

Common mistakes that bite plugin authors.

## Shared assemblies

The host loads each plugin into a collectible `PluginAssemblyLoadContext`. The loader forwards `OriathHub`, `GameOffsets`, and the shared SDK dependencies listed below to the host's already-loaded copies, so their types have the same identity in the host and plugins.

Consequences:

- Do not ship `OriathHub.dll` or `GameOffsets.dll` next to your plugin DLL. The SDK provides them as compile-time reference assemblies.
- Omit the shared SDK dependencies (`ImGui.NET`, `ClickableTransparentOverlay`, `Coroutine`, `Newtonsoft.Json`, `SixLabors.ImageSharp`) from your deployment too. The host supplies these versions even if your plugin folder contains copies; a plugin needing a newer API must use a compatible host version.
- Treat `Core.OHSettings` as host-owned. Read it when needed, but store plugin settings in your own file under `DllDirectory`.

## Trust model — plugins run with full access

There is no sandbox. A plugin loads into the host process as ordinary full-trust .NET code, so it can do anything the process can: read and write any file, open network connections, start other processes, call native APIs, and open the game process with **write** access. The SDK reference assemblies only narrow what you can reference *at compile time*; at runtime your plugin binds to the host's real, full `OriathHub.dll`, and nothing — including the host's `internal` types and the licensing code — is actually unreachable (reflection ignores accessibility in full trust).

What this means in practice:

- The host's "external, read-only" guarantee covers the host's own behavior. It does **not** extend to plugins. If a plugin writes to or injects into the game, that is on the plugin and carries the same account-ban risk the host avoids.
- Installing a plugin is equivalent to running an unsigned program from its author. Users should only install plugins from authors they trust, from source they can inspect.
- Do not treat the compile-time reference surface as a security boundary in your own design.

Author responsibly: keep your plugin to reads through the documented `Core` facade, and never open the game with write access.

## Settings are drawn while the plugin is off

With the *Side list (old)* window layout, the host calls `DrawSettings()`, `DrawDashboard()` and `DrawAdvancedSettings()` for a plugin that is off, with the controls greyed out. This can happen before the first `OnEnable` and after `OnDisable`. A settings field that is `null` until `OnEnable`, or a texture that `OnDisable` removed, then causes an error on the page. The default tiles layout never does this, so test your page once in the side list with the plugin off. See [The two window layouts](settings-page.md#the-two-window-layouts).

## SDK version stamps

The SDK package stamps consuming plugin assemblies with `AssemblyMetadata("OriathHubSdkVersion", "...")`. `PluginManager` logs the plugin SDK version and the host SDK version when the plugin loads, and shows a mismatch on the plugin's tile, or as **(!)** after its name in the side list.

The loader warns when the major version differs or when a plugin was built against a newer SDK than the host. The plugin may still load, but it can reference APIs the running host does not provide. Rebuild against the SDK version that matches the host before investigating runtime bugs.

## Adding a third-party dependency

If your plugin references a NuGet package the host does not already ship, copy that dependency's runtime DLLs into your `Plugins/<Name>/` folder beside your plugin DLL. The default copy target usually copies only your own DLL.

For package references, set this property so runtime assemblies are copied into your plugin output:

```xml
<EnableDynamicLoading>true</EnableDynamicLoading>
```

Then include those DLLs in your deployment target:

```xml
<ItemGroup>
  <PluginFiles Include="$(OutDir)$(TargetName)$(TargetExt)" />
  <PluginFiles Include="$(OutDir)System.Linq.Dynamic.Core.dll" />
</ItemGroup>
```

Avoid unmanaged/native dependencies when possible. If you need one, ship it in the `runtimes/` layout inside your plugin folder. When that folder exists, the host loads your dependencies from their files instead of from memory, so those files stay locked while the plugin is loaded. Test reload and startup carefully because native load/unload behavior is less forgiving.

## Multi-project plugins (a shared library alongside the plugin)

A plugin can be more than one project — e.g. a thin `MyPlugin.csproj` plus a `MyPlugin.Common.csproj` shared library. This is fully supported:

- **At runtime**, the loader picks the main `Plugins/<FolderName>/<FolderName>*.dll` (the one with your `sealed PluginBase`) and resolves any other DLLs in that same folder as dependencies. So shipping a sidecar like `MyPlugin.Common.dll` beside your plugin DLL just works.
- **In the Marketplace**, a source repo with several `.csproj` files builds fine. The Marketplace selects the project whose file name matches the repo/folder name as the one to build (and shows a picker under **Source code** in its details so a user can override it); that project's `ProjectReference`s are compiled in as usual. There is no "single project" requirement.

The only thing you must get right is **deployment** — your build has to land every DLL the plugin needs in the host folder, and **only** those. The default copy target ships just your own `<TargetName>.dll`, so a separate sidecar would be left behind and the plugin would fail to load at runtime. Pick one of two patterns:

**A. Merge into a single DLL (simplest).** Use [ILRepack](https://github.com/gluck/il-repack) (`ILRepack.Lib.MSBuild.Task`) to fold your library project(s) into the plugin DLL at build time. There is then exactly one DLL to deploy and nothing else to manage. Add the package reference and a merge target that runs after build but **before** your deploy target, so the copy step ships the already-merged DLL:

```xml
<ItemGroup>
  <PackageReference Include="ILRepack.Lib.MSBuild.Task" Version="2.0.34" />
</ItemGroup>

<!-- Fold MyPlugin.Common.dll into the plugin DLL, then drop the now-redundant standalone copy. -->
<Target Name="ILRepackPlugin" AfterTargets="Build" BeforeTargets="CopyToHostPluginsDir">
  <PropertyGroup>
    <_CommonDll>$(OutputPath)MyPlugin.Common.dll</_CommonDll>
  </PropertyGroup>
  <ItemGroup Condition="Exists('$(_CommonDll)')">
    <_RepackInput Include="$(TargetPath)" />   <!-- your plugin DLL -->
    <_RepackInput Include="$(_CommonDll)" />   <!-- the library to fold in -->
    <_RepackLibDirs Include="$(OutputPath)" />
    <!-- Let ILRepack *resolve* (not merge) any host-shared package the library references.
         Add one line per such package — here, Newtonsoft.Json: -->
    <_RepackLibDirs Include="@(ReferencePathWithRefAssemblies)" Condition="'%(Filename)' == 'Newtonsoft.Json'" />
  </ItemGroup>
  <ILRepack Condition="Exists('$(_CommonDll)')"
            Parallel="true"
            Internalize="true"
            InputAssemblies="@(_RepackInput)"
            OutputFile="$(TargetPath)"
            TargetKind="Dll"
            LibraryPath="@(_RepackLibDirs->'%(RootDir)%(Directory)')" />
  <Delete Condition="Exists('$(_CommonDll)')" Files="$(_CommonDll)" />
  <Delete Condition="Exists('$(_CommonDll).pdb')" Files="$(_CommonDll).pdb" />
</Target>
```

`Internalize="true"` keeps the merged library's types private to your plugin so they can't collide with another plugin's. With this in place there is a single `MyPlugin.dll` to deploy, so the default copy target needs no changes.

**B. Copy your private DLLs explicitly.** Keep them separate and list each one in your deploy target, exactly as for a [third-party dependency](#adding-a-third-party-dependency):

```xml
<Target Name="CopyToHostPluginsDir" AfterTargets="Build" Condition="Exists('$(OriathHubDir)')">
  <ItemGroup>
    <PluginFiles Include="$(OutDir)$(TargetName)$(TargetExt)" />
    <PluginFiles Include="$(OutDir)MyPlugin.Common.dll" />
  </ItemGroup>
  <Copy SourceFiles="@(PluginFiles)"
        DestinationFolder="$(OriathHubDir)\Plugins\$(AssemblyName)"
        SkipUnchangedFiles="true" />
</Target>
```

**Omit host-shared assemblies from deployment.** List only your *own* private DLLs. The host supplies `OriathHub`, `GameOffsets`, `ImGui.NET`, `ClickableTransparentOverlay`, `Coroutine`, `Newtonsoft.Json`, and `SixLabors.ImageSharp`; extra copies of these in your plugin folder are unused. See [Shared assemblies](#shared-assemblies). When using Pattern A, merge only your private assemblies.

For a release-ZIP plugin, the same rule applies to the zip: include your main DLL plus your private sidecars, and no host-shared assemblies.

## Discovery rules

- The loader scans the `Plugins` folder next to the running `OriathHub.exe`.
- It searches each non-hidden subfolder for `Plugins/<FolderName>/<FolderName>*.dll`.
- Your assembly name must start with the folder name, or the plugin will not be found. When several DLLs match, an exact `<FolderName>.dll` is preferred.
- A newly discovered plugin starts disabled. The user turns it on in the **My plugins** tab, or in the list on the left with the *Side list (old)* window layout.
- Assemblies are loaded from memory, so `Assembly.Location` is empty. Use `DllDirectory` for paths.
- A plugin DLL must contain exactly one `sealed PluginBase` subclass.
- Discovery and instantiation failures are logged through `Log` and the DLL is skipped.

## Component wrappers are discovered by name

If your plugin ships a `ComponentBase` subclass (see [examples](examples.md)), the host registers it by **type name** — which must match the game's component name — when the plugin loads.

- The host registers its own components first, so a plugin can never replace a host component (e.g. your own `Life`). The collision is logged and the host's type is kept.
- Two plugins that ship a component of the same name collide the same way: first loaded wins. Plugin folders load in alphabetical order.
- Registrations are dropped when the plugin is reloaded from disk, so the wrapper type stops pinning the old assembly. They are re-registered from the rebuilt DLL.
- A custom component still only resolves when the entity actually has that component; discovery only maps the name to a type, it does not invent the component on entities that lack it.

## Release has no console

OriathHub Release is a `WinExe` with no console window. `Console.WriteLine` diagnostics are not useful for plugin users. Use `OriathHub.Utils.Log`; it writes to `oriathhub.log` next to the executable.

```csharp
Log.Info("loaded", Name);
Log.Warning("config not found, using defaults", Name);
Log.Error($"failed to load texture: {ex}", Name);
```

## `DrawUI` runs every rendered frame

`DrawUI()` is called once per rendered frame while the plugin is enabled, except while the user's *Hide when game is in background* setting hides game visuals. Keep it cheap:

- Check `GameCurrentState` before reading in-game objects.
- Call `TryGetComponent` once per component, entity and frame, and reuse the result. Each call refreshes cached component data while the entity is valid, even for awake monsters and repeated calls in one frame. Invalid entities can return frozen cached values; check `IsValid` before drawing moving entities. See [Components](api-overview.md#components).
- Gate hotkeys and automation with `FocusHelper.IsGameForeground()`. `Core.Process.Foreground` is sampled about once per second and can lag.
- Return early when `GameUi.IsAnyLargePanelOpen` if your world overlay would cover menus.
- Cache expensive work outside `DrawUI` and update caches on events such as `RemoteEvents.AreaChanged`.
- If you search the UI tree for a panel with `UiElementTraversal.FindFirst`/`FindAll` (e.g. "is my
  window open"), don't call it unconditionally every frame — that search is most expensive exactly
  when it keeps failing, which is the common case while the panel stays closed. Gate it behind
  `ChangeGate<T>` (see [api-overview.md](api-overview.md#ui-panels)) so the tree walk only runs
  when a cheap signal (a raw pointer, a visibility flag) actually changes. A real plugin lost ~50ms/frame
  this way — an unconditional `FindFirst` scan on every `DrawUI` call while its target window was closed.

## Releasing resources on disable and reload

A plugin is torn down whenever it is disabled or reloaded. The host cancels coroutines started with `StartCoroutine(...)` or passed to `TrackCoroutine(...)`. It cleans up nothing else.

Release everything else you allocated in `OnEnable`:

- Coroutines started directly with `CoroutineHandler.Start(...)`: keep the returned `ActiveCoroutine` and call `.Cancel()` in `OnDisable`, or use `StartCoroutine(...)` instead.
- Leases: dispose every `IDisposable` from an `ImportantUiElements.Request*` method or `Core.Prices.Acquire`.
- Textures: call `Core.Overlay.RemoveImage(key)` for each texture you loaded.
- Timers/events: unsubscribe, stop timers, and clear static references.
- Files/resources: close or dispose file handles and disposable objects.

A lingering coroutine, texture, timer, or static reference can keep your assembly alive. The new DLL can still load, but the old copy stays in memory until the process exits.

## Reloading during development

Right-click the plugin's tile on the **My plugins** tab (or click the three dots on the tile or on the plugin's page) and choose **Reload** to unload it and read the updated DLL without restarting OriathHub. With the side list, **Reload** is a button at the top of the plugin's page. The host loads plugin DLLs from an in-memory byte copy, so the file is not locked and you can rebuild while OriathHub is running.

During early development, draw a small unconditional debug window. If you gate all output on `GameCurrentState == InGameState`, the plugin may appear to do nothing until you are in a loaded area.

## Updating to a newer SDK package

Use the `.nupkg` from the [OriathHubSDK releases page](https://github.com/danthespal/OriathHubSDK/releases) that matches the OriathHub version you are targeting. If you receive a newer SDK package with the same package version during private testing, clear NuGet's cached copy before rebuilding your plugin:

```powershell
Remove-Item -Recurse -Force "$env:USERPROFILE\.nuget\packages\oriathhub.sdk"
```

For normal releases, the SDK package version should change when the plugin-facing API changes, so clearing the cache should not be necessary.

## ImageSharp audit warnings (NU1902 / NU1903)

Restoring against the SDK shows NuGet audit warnings for `SixLabors.ImageSharp` 3.1.12, the version the host ships and the SDK declares. They do not affect compilation. The fixed ImageSharp releases (3.2.0+) require a Six Labors license key to build, so the host stays on 3.1.12 for now. At runtime your plugin always uses the host's copy, so referencing a newer ImageSharp yourself does not help.

The advisories involve TIFF decoding and encoding, ICC colour profiles, and `HistogramEqualization`. If your plugin only decodes images it ships itself, you can silence them in your `.csproj`:

```xml
<ItemGroup>
  <NuGetAuditSuppress Include="https://github.com/advisories/GHSA-v76p-62qx-wwq2" />
  <NuGetAuditSuppress Include="https://github.com/advisories/GHSA-gwg2-r3hj-4w44" />
  <NuGetAuditSuppress Include="https://github.com/advisories/GHSA-j3p4-wp97-rph4" />
  <NuGetAuditSuppress Include="https://github.com/advisories/GHSA-j9gm-c75j-xc9q" />
  <NuGetAuditSuppress Include="https://github.com/advisories/GHSA-wmxv-xphr-5c9g" />
  <NuGetAuditSuppress Include="https://github.com/advisories/GHSA-jjfr-hcj7-qf5w" />
</ItemGroup>
```

If your plugin decodes images from the internet or from user-picked files, load them with a decoder configuration limited to the formats you need (for example PNG, JPEG and WebP), so a crafted TIFF is rejected instead of decoded:

```csharp
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.PixelFormats;

var configuration = new Configuration(new PngConfigurationModule(), new JpegConfigurationModule(), new WebpConfigurationModule());
var options = new DecoderOptions { Configuration = configuration };
using var image = Image.Load<Rgba32>(options, downloadedBytes);
```

## Entity delta lists are empty on zone-change frames

`EntitiesAddedThisFrame` and `EntitiesRemovedThisFrame` are both empty on the frame a zone transition is detected because the area dictionary is bulk-cleared rather than drained one entity at a time.

They are also pure per-frame deltas: on their own they never report entities that were already alive before your plugin started observing — present in the spawn bubble at zone-in, or already awake when the plugin is enabled or reloaded mid-area. Seed that initial set from `AreaInstance.GetAwakeEntitiesSnapshot()` once (in `OnEnable` and on `RemoteEvents.AreaChanged`), then follow later arrivals through `EntitiesAddedThisFrame`.

Use `RemoteEvents.AreaChanged` to reset per-area caches.

## `*Required` reads on hot paths

`ReadMemoryRequired<T>` and `ReadMemoryArrayRequired<T>` throw `MemoryReadException` on failure. A torn frame during a parallel entity loop can become an `AggregateException` and destabilize the host.

Use `ReadMemory<T>` and `ReadMemoryArray<T>` in `DrawUI`, entity loops, coroutines, and other hot paths. Reserve required reads for one-shot startup checks where failure genuinely means an offset or layout is wrong.

## Some members read memory when you touch them

Most wrapper properties are filled in by the host's own update and are free to read. A few are not:
they sit far from the fields their object refreshes, so reading them for every entity on every frame
would cost the whole host. These read on access instead:

- `Positioned.Rotation` and `Positioned.ExplosionRadiusBonus`
- `StateMachine.GetListenerObjects(...)`
- `AreaInstance.TryGetAreaStat(...)` and `AreaInstance.GetAreaStats()`
- `ClientExpedition.Refresh()`

Read them once and keep the value for the frame rather than calling them inside a loop over entities,
and prefer `TryGetAreaStat` over `GetAreaStats` when you want one stat.

## Some data requires an opt-in lease

The host skips expensive reads unless at least one plugin holds a lease for them. Without a lease, these members are empty:

| Lease | Populates |
|---|---|
| `ImportantUiElements.RequestAtlasMapNodes()` | `AtlasMapsNodesUiElements`, `AtlasMapConnections`, `AtlasShips` |
| `ImportantUiElements.RequestSanctumData()` | `SanctumRoomsByLayer`, `SanctumRoomConnections`, `SanctumCurrentRoom`, `ServerData.SanctumState` |
| `ImportantUiElements.RequestVisibleStashItems()` | `VisibleStashItems`, `VisibleStashSlots` |
| `ImportantUiElements.RequestVisibleInventoryItems()` | `VisibleInventoryItems` |
| `AreaInstance.RequestKillTracking()` | `AreaInstance.KillTracker` *(SDK 0.40.0)* |

Request the lease in `OnEnable` and dispose the returned `IDisposable` in `OnDisable`. Forgetting to dispose leaves the reference count permanently incremented, so the data is read every frame even after the plugin is disabled.

```csharp
private IDisposable? atlasLease;

public override void OnEnable(bool isGameOpened)
{
    this.atlasLease = ImportantUiElements.RequestAtlasMapNodes();
}

public override void OnDisable()
{
    this.atlasLease?.Dispose();
    this.atlasLease = null;
}
```
