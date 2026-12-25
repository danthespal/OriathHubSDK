# OriathHub plugin documentation

Build OriathHub plugins against the `OriathHub.Sdk` package. A plugin author needs the SDK package, the docs, and a host install to test against; they do not need the OriathHub source tree. Download the package from the [OriathHubSDK releases page](https://github.com/danthespal/OriathHubSDK/releases).

## Guides

| Guide | What it covers |
|---|---|
| [Getting started](getting-started.md) | Create a plugin project, write your first class, build and install. |
| [Distributing as a release ZIP](distributing-as-release.md) | Ship a closed-source plugin as a GitHub Release `.zip` that installs from the Marketplace with no build. |
| [Publishing a private plugin](private-plugins.md) | Keep your plugin repository private; licensed OriathHub users still install and update it from the Marketplace. |
| [Plugin lifecycle](plugin-lifecycle.md) | When each `PluginBase` method runs, how to write settings, and how to use coroutines. |
| [Settings page](settings-page.md) | The two window layouts (tiles and side list), what each shows of your plugin, and how to make a page that is easy to use in both. |
| [Memory Lab](memory-lab.md) | The window in OriathHub that shows live game data and gives you the C# for it. Also how to find and use data that the SDK does not have. |
| [Plugin examples](examples.md) | Small, focused examples for common plugin tasks. |
| [API reference](api-overview.md) | Properties and methods exposed by the host: `Core`, entities, components, UI panels, events, drawing, input, and raw memory reads. |
| [Gotchas](gotchas.md) | Shared assembly rules, deployment requirements, resource cleanup, and reload behavior. |

Complete package-consumer examples:

- [`samples/SampleHelloWorld/`](../samples/SampleHelloWorld) — lifecycle, settings, entities, and custom reads.
- [`samples/SampleStashPricing/`](../samples/SampleStashPricing) — inventory entries, visible stash cells, leases, and shared prices.
