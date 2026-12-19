# Publishing a private plugin

Your plugin repository can be **private** and still be installed and updated from the Plugins Marketplace by anyone with a valid OriathHub license. Users don't need a GitHub account or access to your repository.

Works for both install types: plugins built from source, and plugins shipped as a [release ZIP](distributing-as-release.md). Requires OriathHub **1.7.0** or later (Plugins Marketplace **1.3.0**) on the user's machine.

## What "private" gives you, and what it doesn't

- ✅ Only users with a valid OriathHub license can download your plugin through the Marketplace.
- ✅ Nobody else can browse, clone or download the repository.
- ❌ It doesn't hide a source plugin's code from those licensed users. The Marketplace builds it from source, so every user who installs it gets the full source on their machine. A release ZIP plugin gives them only what is in the ZIP.
- ❌ Don't put secrets in the repository: no API keys, tokens or passwords.

## 1. Prepare the repository

Set it up exactly like a public Marketplace plugin.

A **release ZIP** plugin follows [Distributing as a release ZIP](distributing-as-release.md); nothing changes for a private repository.

A **source** plugin must pass the [Plugins Marketplace readiness](getting-started.md#plugins-marketplace-readiness) checks:

- a `net10.0-windows` / `x64` class library referencing `OriathHub.Sdk`;
- an `SDK/` folder with the `OriathHub.Sdk.<version>.nupkg` committed in it;
- a `nuget.config` that maps `OriathHub.Sdk` to `SDK`.

[`samples/SampleHelloWorld/`](../samples/SampleHelloWorld) is a complete example.

Then make the repository private: **Settings → General → Danger Zone → Change visibility → Make private**.

If the repository was public before, any public forks of it stay public. GitHub doesn't make them private along with yours.

## 2. Install the OriathHub Plugin Access app

1. Open **https://github.com/apps/oriathhub-plugin-access** and click **Install**.
2. Choose the account or organization that owns the plugin.
3. Choose **Only select repositories** and select **only your plugin repository**.
4. Click **Install**.

The app can only **read** the repository's code and basic details. It can't push, change settings, or open issues or pull requests. It only works on the repositories you select.

## 3. Send us your details

After installing, copy your **installation ID** from the page's address:

- personal account: `github.com/settings/installations/<ID>`
- organization: `github.com/organizations/<org>/settings/installations/<ID>`

Send the OriathHub maintainer:

- the repository, as `owner/repo`;
- the branch to track, if it isn't the default;
- the installation ID;
- the plugin's display name and a one-line description.

We add the repository to the Marketplace catalog and enable access for it. Your plugin then appears with a ***[private]*** tag. The catalog itself is public, so your plugin's name and description are visible to everyone, but the code is not.

## 4. Updating your plugin

Push to your tracked branch, or publish a new release for a release ZIP plugin, as usual. Users see the update in the Marketplace within about 2 hours, when the catalog next refreshes, and install it with **Update**. A user who clicks the plugin's **Check for update** or **Fetch / refresh** sees it at once.

## Removing access

Uninstall the app from your repository, or remove the repository from the app's selected repositories. From that moment the Marketplace can no longer download or update your plugin. Copies users have already installed stay on their machines.

## What your users might see

| Message in the Marketplace | Meaning |
|---|---|
| *your OriathHub license was not accepted (EXPIRED)* | The user's license expired; they need to renew it. |
| *the OriathHub GitHub App has no access to this repository* | The app was uninstalled or the repository was deselected; repeat step 2. |
| *this repository is not served by OriathHub* | The repository isn't enabled yet; finish step 3. |
