# Development

## Prerequisites

- **.NET 10 SDK** on Windows x64.
- **FFXIV with Dalamud installed.** The build resolves Dalamud assemblies from
  `%APPDATA%\XIVLauncher\addon\Hooks\dev\` (override with `DALAMUD_HOME`).
  A missing installation fails the build with
  `Dalamud.NET.Sdk: Dalamud installation not found at ...`.
- The Dalamud NuGet feed is supplied by a standard Dalamud dev setup; the repo
  intentionally has no `nuget.config`.

## Build

```sh
dotnet build NOTED.sln                # Debug
dotnet build NOTED.sln -c Release     # Release (also packs the deployment zip)
```

| Config  | Output                                                                                          |
|---------|-------------------------------------------------------------------------------------------------|
| Debug   | `NOTED/bin/x64/Debug/` — `NOTED.dll`, `NOTED.json`, `Media/`, `NOTED.pdb`                        |
| Release | same, plus `NOTED/bin/x64/Release/NOTED/latest.zip` — the deployable zip                          |

`DalamudPackager` (pulled in by `Dalamud.NET.Sdk`) runs automatically after
every build: it writes the augmented `NOTED.json` (fills in `AssemblyVersion`,
`DalamudApiLevel`, etc. from the assembly) next to the DLL, and in Release mode
also produces `latest.zip` containing everything needed to run the plugin.

## Test in game as a developer

1. Build Debug.
2. Launch the game. In chat run `/xlsettings` → **Experimental** tab →
   check **Enable Developer Mode** ("Unlocks developer-specific settings") →
   **Save and Close**.
3. The **Dev Plugin Locations** section is now visible. Click
   **Select Dev Plugin DLL** and pick the built DLL:
   `D:\Dev\ffxiv-noted\NOTED\bin\x64\Debug\NOTED.dll`.
   The path must point at the **DLL file**, and the manifest `NOTED.json` must
   sit next to it (the build puts it there; a path without a manifest is
   rejected). Optionally set a per-location **nickname** shown next to the
   plugin name, and use the checkbox to enable/disable the location.
4. **Save** the settings. Dalamud rescans dev locations immediately — the
   plugin appears in `/xlplugins` with a wrench icon (dev plugin). Toggle it
   on to load it.
5. Iterate: `dotnet build NOTED.sln` again. Dev plugins **hot-reload** on DLL
   change by default (file watcher). If a change doesn't take effect, toggle
   the plugin off/on in `/xlplugins` — the manifest is re-read on every toggle.
6. Notes for QA: `/noted` opens the config window; notes only render while
   inside the bound duty (enter a duty, or use **No Duty** notes to test
   outside); job filters, Next/Previous keybinds, and persistence across
   `/xlrestart` are the behavior checklist.
7. Debugging: `/xllog` opens the log window (`Plugin.Logger` output lands
   there); the Release `.pdb` symbols are not needed — Debug builds ship full
   symbols.
8. Cleanup: remove the path from **Dev Plugin Locations** (trash icon) when
   done. Dev plugins load first and shadow any installed copy of the same
   internal name, so don't leave stale locations around.

## Publish as a custom repository

> The Dalamud project offers **minimal support** for custom repositories;
> users must add the repo URL themselves. Submitting to the official repo
> (PR against `goatcorp/DalamudPluginsD17`) is the supported distribution
> path — see https://dalamud.dev/plugin-publishing/custom-repositories.

A "repository" is just a URL that serves a **JSON array of store entries**
over plain HTTP `GET` (no auth). Host it in any public GitHub repo, e.g.
`NOTED-repo`, with `master.json` at the root; the URL users add is then
`https://raw.githubusercontent.com/<user>/NOTED-repo/master/master.json`.

### 1. Produce the artifact

```sh
dotnet build NOTED.sln -c Release
```

Zip: `NOTED/bin/x64/Release/NOTED/latest.zip`. Host it where users can fetch
it directly — GitHub Releases (immutable per tag, recommended) or commit it
to the repo and use the raw URL.

### 2. Write the repo manifest

`master.json` — array; one entry per plugin (multiple plugins per repo are
allowed):

```json
[
  {
    "Author": "Tischel",
    "Name": "NOTED",
    "Punchline": "Duty-specific notes!",
    "Description": "Lets you create notes that are linked to specific duties...",
    "InternalName": "NOTED",
    "AssemblyVersion": "1.8.0.0",
    "RepoUrl": "https://github.com/Tischel/NOTED",
    "ApplicableVersion": "any",
    "DalamudApiLevel": 15,
    "Tags": [ "UI" ],
    "IsHide": false,
    "DownloadLinkInstall": "https://github.com/<user>/NOTED-repo/releases/download/v1.8.0.0/latest.zip",
    "DownloadLinkUpdate": "https://github.com/<user>/NOTED-repo/releases/download/v1.8.0.0/latest.zip",
    "LastUpdate": 1796515200
  }
]
```

Key notes:

- `Name`, `InternalName`, `AssemblyVersion`, `DownloadLinkInstall`,
  `DownloadLinkUpdate` are required. `InternalName` must match the plugin
  (`NOTED`) or updates won't match installed copies.
- `AssemblyVersion` drives update detection — bump it in the csproj **and**
  here on every release.
- `LastUpdate` is a Unix timestamp in **seconds**.
- `DownloadLinkTesting` / `TestingAssemblyVersion` / `TestingChangelog` /
  `TestingDalamudApiLevel` / `IsTestingExclusive` publish beta builds;
  `TestingAssemblyVersion` is only used when greater than `AssemblyVersion`,
  and `IsTestingExclusive` hides the plugin from users who haven't opted in
  to testing builds (Experimental → **Get plugin testing builds**).

### 3. Let users add the repo

In game: `/xlsettings` → **Experimental** → **Custom Plugin Repositories** →
acknowledge the warning → paste the `master.json` URL → add → save. The
plugin then appears in `/xlplugins` and installs/updates like any official
plugin.

### 4. Release a new version

1. Bump the version in all three places (keep them in sync):
   `AssemblyVersion`/`FileVersion`/`InformationalVersion` in `NOTED.csproj`,
   the `Changelog` field in `NOTED.json`, and `changelog.md`.
2. `dotnet build NOTED.sln -c Release`; upload the new `latest.zip`
   (e.g. as a GitHub Release asset for tag `v<version>`).
3. Update `AssemblyVersion`, `LastUpdate`, and `Changelog` in `master.json`;
   commit/push.
4. Users pick up the update via `/xlplugins` or Dalamud's auto-update.

Tip: `raw.githubusercontent.com` can serve stale content briefly after a
push; GitHub Release asset URLs avoid that entirely.