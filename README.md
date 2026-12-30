# OriathHub.Sdk

Everything you need to write a plugin for OriathHub, without its source code.

```csharp
namespace OriathHub.Plugins.MyPlugin
{
    using ImGuiNET;
    using OriathHub.Plugin;
    using System.Numerics;

    public sealed class MyPlugin : PluginBase
    {
        public override string Name => "My Plugin";
        public override string Description => "Shows how many entities are near you.";

        public override void DrawUI()
        {
            var entities = Core.States.InGameStateObject.CurrentAreaInstance.AwakeEntities.Count;
            ImGui.GetBackgroundDrawList().AddText(new Vector2(20, 20), 0xFFFFFFFF, $"Entities: {entities}");
        }
    }
}
```

This is a complete plugin. It draws a text over the game.

Settings, buttons, tables and values to read go on the page of your plugin in the OriathHub window. That window is made with Avalonia. Its [components](docs/avalonia-components.md) are ready to use: you return a list of them, and OriathHub shows them. ImGui is only for drawing over the game: do not make windows or controls with it.

## Start here

1. Copy [`samples/SampleHelloWorld`](samples/SampleHelloWorld). It has the project file, the package and a working plugin.
2. Follow [Getting started](docs/getting-started.md) to build it and turn it on.
3. Open the [documentation](docs/README.md) for everything else. It has a table of common tasks and where to read about them.

Each of the five [samples](samples) is about one topic: the first plugin, settings, drawing over monsters, stash prices, and data the SDK does not have.

Already have a plugin? See [Moving to SDK 1.0.0](docs/migrating-to-1.0.md).

## Get the package

Download `OriathHub.Sdk.1.0.0.nupkg` from the [releases page](https://github.com/danthespal/OriathHubSDK/releases), put it in the `SDK/` folder of your plugin, and use the same version in your `PackageReference`:

```xml
<PackageReference Include="OriathHub.Sdk" Version="1.0.0" />
```

## What is in the package

- `OriathHub.Core.dll`: the API of OriathHub. It is only for the compiler. When your plugin runs, it uses the DLL of the OriathHub it runs in.
- `GameOffsets.dll`: the basic containers of the game, such as `StdVector` and `StdWString`, for [raw reads](docs/api/raw-memory.md).
- References to the libraries that OriathHub shares with plugins: ImGui.NET, ClickableTransparentOverlay, Coroutine, Newtonsoft.Json and SixLabors.ImageSharp.

Do not ship any of these with your plugin. Ship your own DLL, your own files, and libraries that are not in this list.

## Account risk

Reading the memory of an online game can put the account at risk under its Terms of Service. OriathHub only reads. Plugins must never write to the game's memory, put code into the game, or change it in another way.
