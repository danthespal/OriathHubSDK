# Sample plugins

Complete plugins that build against the `OriathHub.Sdk` package. Each one is about one topic, so open the one that is closest to what you want to make.

| Sample | Shows how to | Look here for |
|---|---|---|
| [SampleHelloWorld](SampleHelloWorld) | Start a plugin | The smallest complete plugin: live values on its page, a text over the game, a setting that is saved, an icon. **Copy this folder to begin.** |
| [SampleSettings](SampleSettings) | Build a settings page | Every kind of setting, a dashboard, an advanced tab, an editable table, tabs with a live preview. Works without the game. |
| [SampleMonsterOverlay](SampleMonsterOverlay) | Draw over the game world | Entities, components, world and map positions, a hotkey, area changes. |
| [SampleStashPricing](SampleStashPricing) | Work with items and the game's windows | A lease for extra data, visible stash cells, shared item prices. |
| [SampleCustomMemory](SampleCustomMemory) | Read data the SDK does not have | A component of your own, an object of your own, safe raw reads. |

## Build one

```powershell
dotnet build SampleHelloWorld/SampleHelloWorld.csproj -p:OriathHubDir="C:\Games\OriathHub"
```

`OriathHubDir` is the folder of your `OriathHub.exe`. The build copies the plugin into its `Plugins` folder. Without it, the DLL stays in `bin`. Then turn the plugin on in the **Plugins** tab. New plugins start turned off.

## Start your own from SampleHelloWorld

1. Copy the `SampleHelloWorld` folder. Take its `SDK` folder and `nuget.config` too.
2. Rename the folder and the `.csproj` to the name of your plugin, for example `MyPlugin`. The DLL gets the name of the `.csproj`, and OriathHub looks for `Plugins/MyPlugin/MyPlugin*.dll`.
3. Rename the namespace and the classes, and change `Name` and `Description`.

Only `SampleHelloWorld` is laid out like a repository that the Marketplace can build. The other samples borrow its SDK package through [`nuget.config`](nuget.config).
