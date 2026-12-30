# Getting started

Make a plugin, build it and see it run. You need:

- the [.NET 10 SDK](https://dotnet.microsoft.com/download)
- an OriathHub that you can start
- an editor for C#, such as Visual Studio, Rider or VS Code

You do not need the source of OriathHub.

## 1. Copy the sample

Copy the folder [`SampleHelloWorld`](../samples/SampleHelloWorld) and give it the name of your plugin, here `MyPlugin`:

```text
MyPlugin/
├── SDK/
│   └── OriathHub.Sdk.<version>.nupkg   the SDK
├── nuget.config                        tells the build to take the SDK from that folder
├── MyPlugin.csproj                     was SampleHelloWorld.csproj
├── MyPlugin.cs                         was SampleHelloWorldPlugin.cs
└── MyPluginSettings.cs                 was SampleHelloWorldSettings.cs
```

Then change the names in the code: the namespace, the two classes, `Name`, `Description` and `Author`.

The name of the `.csproj` is important: the DLL gets it, and OriathHub looks for `Plugins\MyPlugin\MyPlugin*.dll`.

## 2. Build it

```powershell
dotnet build MyPlugin.csproj -p:OriathHubDir="C:\Games\OriathHub"
```

`OriathHubDir` is the folder of the `OriathHub.exe` that you start. The build copies your DLL to `Plugins\MyPlugin` in it. To not type it every time, write it into the `.csproj`:

```xml
<OriathHubDir Condition="'$(OriathHubDir)' == ''">C:\Games\OriathHub</OriathHubDir>
```

When the folder does not exist, the build still works, and the DLL is only in `bin`.

## 3. Turn it on

1. Start OriathHub and open the **Plugins** tab.
2. Choose your plugin, and turn it on with the switch next to its name. New plugins start turned off.

Enter an area: your life now shows in the left top corner of the game, and on the **Dashboard** of the plugin.

**After every change:** build again, and press **Reload** on the page of your plugin. You do not have to restart OriathHub or the game.

Not there? See [Troubleshooting](troubleshooting.md).

## 4. Understand it

This is a whole plugin:

```csharp
namespace OriathHub.Plugins.MyPlugin
{
    using ImGuiNET;
    using OriathHub.Plugin;
    using OriathHub.RemoteEnums;
    using OriathHub.RemoteObjects.Components;
    using System.Collections.Generic;
    using System.Numerics;

    // What gets saved
    public sealed class MySettings
    {
        public bool ShowText = true;
    }

    // OriathHub looks for one sealed class that derives from PluginBase
    public sealed class MyPlugin : PluginBase
    {
        private MySettings settings = new();

        // Only these two are required. Everything below is optional
        public override string Name => "My Plugin";
        public override string Description => "Shows your life over the game.";

        // Turned on: load the settings
        public override void OnEnable(bool isGameOpened) => settings = LoadSettings<MySettings>();

        // OriathHub calls this when it is time to save
        public override void SaveSettings() => SaveSettings(settings);

        // The settings, as a list. OriathHub draws them on the page of your plugin
        public override IEnumerable<PluginSetting> GetSettings()
        {
            yield return new SwitchSetting("Text", "Show text", settings.ShowText, on => settings.ShowText = on);
        }

        // Every frame: draw over the game
        public override void DrawUI()
        {
            if (!settings.ShowText || Core.States.GameCurrentState != GameStateTypes.InGameState)
                return;

            var player = Core.States.InGameStateObject.CurrentAreaInstance.Player;
            if (player.TryGetComponent<Life>(out var life))
            {
                // 0, 0 is the left top corner of the game
                ImGui.GetBackgroundDrawList().AddText(new Vector2(20, 20), 0xFFFFFFFF, $"Life: {life.Health.Current} of {life.Health.Total}");
            }
        }
    }
}
```

Three things to remember:

1. **Everything about the game begins at `Core`.** Check `GameCurrentState` first, because most of it is only there while the player is in an area.
2. **An entity is made of components.** Ask for one with `TryGetComponent`, and use it only when you get `true`.
3. **Two places to show something.** `DrawUI` draws over the game, and is the only place for ImGui. Everything to read or change goes on the page of your plugin: `GetSettings` for settings, and [`DrawDashboard`](examples.md#show-live-values) for live values and buttons. Do not make ImGui windows.

## Where to go next

- [Plugin lifecycle](plugin-lifecycle.md): when each method runs.
- [Avalonia components](avalonia-components.md): every control for the page of your plugin, with pictures.
- [Examples](examples.md): draw over monsters, react to keys, and more.
- [Memory Lab](memory-lab.md): point at something in the game, and copy the C# that reads it.
- [All pages, and a table of common tasks](README.md).

## Add files or other libraries

Copy pictures and other files next to your DLL, and find them with `DllDirectory`:

```xml
<Target Name="CopyAssetsToHost" AfterTargets="Build" Condition="Exists('$(OriathHubDir)')">
  <ItemGroup>
    <PluginAssets Include="textures\*.*" />
  </ItemGroup>
  <Copy SourceFiles="@(PluginAssets)"
        DestinationFolder="$(OriathHubDir)\Plugins\$(AssemblyName)\textures"
        SkipUnchangedFiles="true" />
</Target>
```

ImGui.NET, ClickableTransparentOverlay, Coroutine, Newtonsoft.Json and SixLabors.ImageSharp come with OriathHub, so do not copy those. For other NuGet packages, see [Dependencies](gotchas.md#adding-a-third-party-dependency).

## Share it on the Marketplace

The Marketplace in OriathHub can build and install a plugin from its Git repository. It checks these things first, and shows *Cannot be built* with the reason in the details when one is missing:

- `<TargetFramework>net10.0-windows</TargetFramework>` and a `PackageReference` to `OriathHub.Sdk` in the `.csproj`.
- The SDK package in the repository, directly in the `SDK/` folder: `SDK/OriathHub.Sdk.<version>.nupkg`.
- The target `CopyToHostPluginsDir` that uses `OriathHubDir`.

A copy of `SampleHelloWorld` has all of them. If your `.gitignore` has the rule `*.nupkg`, add an exception, or the package is not in the repository:

```gitignore
!SDK/*.nupkg
```

With more than one `.csproj`, the Marketplace builds the one with the name of the repository, and the user can choose another. See [Multi-project plugins](gotchas.md#multi-project-plugins-a-shared-library-alongside-the-plugin).

You do not have to show your source: give out a [release ZIP](distributing-as-release.md), or keep the repository [private](private-plugins.md).

## Update the SDK

Download the new `OriathHub.Sdk.<version>.nupkg` from the [releases page](https://github.com/danthespal/OriathHubSDK/releases). Each release lists what changed. Then change three things together: the file in `SDK/`, the `Version` in the `.csproj`, and what the compiler complains about. Use the SDK that belongs to the OriathHub you make the plugin for.

### Why the `nuget.config`

`OriathHub.Sdk` is not on nuget.org. Without the `packageSourceMapping` in `nuget.config`, somebody could put another package there with that name, and your build could take it. The file in the sample makes sure that the SDK only comes from your `SDK/` folder, and everything else from nuget.org.
