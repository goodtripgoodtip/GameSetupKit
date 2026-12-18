# Game Setup Kit

Give players one Windows setup app that finds their game, installs the files they choose, and gets them to **Play Now**. Use the included wizard for a standalone game, a Steam mod with its own private copy, or a launcher for a game that is already installed.

**[Download the offline Windows demo][demo]** · [Build your installer](#build-your-installer) · [Give this to your coding agent](docs/AgentGuide.md) · [What's new in 0.8.2][release]

![The Game Setup Kit wizard shows one primary Continue button and expandable installation details.](docs/screenshots/easy.png)

## Try the demo

1. Download the [offline demo ZIP][demo] on a 64-bit Windows 11 PC.
2. Right-click the ZIP and choose **Extract All**. Run **GameSetupKit-Demo-Setup-Offline.exe** from the extracted folder.
3. Choose **Continue**, review the terms, and choose **Install**. When setup is ready, choose **Play Now**.

The demo includes a small example app and makes a mock Steam library. It works offline and needs no Steam account. Real mods that build on an original game require your own supported copy. [Get help with setup or removal](docs/Players.md).

## What players can do

| When a player wants to… | Setup offers… |
| --- | --- |
| Get straight to the game | A short path with recommended choices and one clear action per screen. |
| Pick what gets installed | **Customize installation** for optional packs, locations, and compatibility choices. |
| Use their own files | Automatic Steam discovery, a manual game picker, and a verified local-file picker for missing extras. |
| Start while extras are being prepared | **Play while preparing** for supported packages. Stopped work can resume from saved progress. |
| See what is happening | A live console with progress, recent activity, and details they can copy when asking for help. |
| Update or remove the setup | In-place upgrades and a reviewed uninstall flow. Setup preserves saves and user files. |

[See the wizard screens](docs/Players.md#see-the-wizard) · [See how NeonLoop uses the shared code](docs/NeonLoop.md)

## Build your installer

For the latest wizard, use [the source on main](https://github.com/goodtripgoodtip/GameSetupKit/archive/refs/heads/main.zip). It links the full terms above **Agree and install**. The published 0.8.2 demo and its matching source still use a separate checkbox.

1. Download the [matching source ZIP][source] and open **GameInstaller.slnx** in Visual Studio 2026 with the **.NET desktop development** workload and the **.NET 10 SDK**.
2. Set **GameInstaller.Sample** as the startup project and pick **Standalone game sample** or **Private-copy mod sample**.
3. Start with the matching recipe in [SampleRecipes.cs](samples/GameInstaller.Sample/SampleRecipes.cs). Set your product name, payloads, and launch target. For a mod, also set the original game and the build it supports.
4. Follow the [integration guide](docs/Integration.md) for the API and the [build guide](docs/Release.md) to package and check your installer.

Game Setup Kit is distributed as C# source. Reference **GameInstaller.WinForms** for the ready-made wizard or **GameInstaller.Core** for your own setup UI. Product assets and game-specific patching stay in your project.

<details>
<summary>Hand this to a coding agent</summary>

Give the agent [AGENTS.md](docs/AgentGuide.md), the matching sample recipe, and your game or mod's Windows build instructions. Tell it what gets installed, which file starts the game, where saves belong, and whether an original game is required. The agent guide includes a copyable brief and the checks that matter for a first setup.

</details>

[Latest release and checksums][release] · [Changelog](CHANGELOG.md) · [Report an issue](https://github.com/goodtripgoodtip/GameSetupKit/issues) · [MIT License](LICENSE) · [Hobby Release Terms](HOBBY-TERMS.txt)

Made by [GoodTripGoodTip](https://github.com/goodtripgoodtip), a hobby modder who builds small tools for games. | [GoodTripReviews on Steam](https://store.steampowered.com/curator/46773323-goodtripreviews/) | [YouTube](https://www.youtube.com/@GoodTripGoodTip) | [TikTok](https://www.tiktok.com/@goodtripgoodtip) | [X](https://x.com/GoodTripGoodTip)

[demo]: https://github.com/goodtripgoodtip/GameSetupKit/releases/download/v0.8.2/GameSetupKit-Windows-Demo-Offline-v0.8.2.zip
[source]: https://github.com/goodtripgoodtip/GameSetupKit/releases/download/v0.8.2/GameSetupKit-Source-v0.8.2.zip
[release]: https://github.com/goodtripgoodtip/GameSetupKit/releases/tag/v0.8.2


[Buy me a coffee on Patreon for $5](https://www.patreon.com/17222283/join).
