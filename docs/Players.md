# Using Game Setup Kit

The demo includes everything needed to try setup. You need a 64-bit Windows 11 PC. The offline demo uses its own example game files and mock Steam library.

1. Download the [offline demo ZIP][demo].
2. In File Explorer, right-click the ZIP and choose **Extract All**.
3. Run **GameSetupKit-Demo-Setup-Offline.exe** from the extracted folder.
4. Choose **Continue**, review the choices and terms, and choose **Install**. Save any starting options when asked, then choose **Play Now**.

## See the wizard

**Customize installation** lets you pick extras and installation options.

![Custom setup lists optional items, compatibility choices, and game location options.](screenshots/custom.png)

**Show setup details** opens a live console. It shows what setup is doing and gives you a way to copy details if you need help.

In installers built from the current source, choose **Open installation file list** after setup. Scroll to the end for the files and folders created, changed or removed. The list shows final changes in setup locations. It includes full paths, which can reveal your Windows username. Use **Copy details** for a shorter report when asking for help.

![The Install page shows progress bars above an expandable activity console.](screenshots/install.png)

**Play Now** starts the game. When an installer supports background preparation, **Play while preparing** can appear while optional content is still being prepared.

![The Play page shows Ready to play, a Play Now button, and a link to Setup options.](screenshots/play.png)

## Find the original game

For a real Steam mod, install the supported version of the original game through Steam first. If setup cannot find it, right-click the game in your Steam Library and choose **Manage → Browse local files**. In setup, use its game folder picker and select the folder Steam opened.

## Fix a missing file or continue setup

- Use **Choose file** or **Choose folder** when setup asks for an extra. In the [standard demo ZIP][standard], pick *optional-scene.txt* from **Demo files** beside the installer.
- If setup pauses, choose **Retry**. If you closed setup, reopen it and look for **Resume unfinished setup**. Setup can reuse work that completed before it stopped.
- If Windows warns about the installer, confirm that you downloaded it from the [official release][release]. The sample installer is unsigned. Keep Windows protections enabled. If you are unsure about the file, stop and report the message.
- To report a problem, open **Show setup details** and choose **Copy details**. Read the copied text before sharing it and remove anything personal. Include what you were trying to do and the version you ran.

## Remove the demo

Reopen Setup and select **Uninstall**, or use the uninstall shortcut if one is present. Read the removal screens. Setup starts removing files after the final confirmation and keeps your saves and unrelated files.

[demo]: https://github.com/goodtripgoodtip/GameSetupKit/releases/download/v0.8.2/GameSetupKit-Windows-Demo-Offline-v0.8.2.zip
[standard]: https://github.com/goodtripgoodtip/GameSetupKit/releases/download/v0.8.2/GameSetupKit-Windows-Demo-Standard-v0.8.2.zip
[release]: https://github.com/goodtripgoodtip/GameSetupKit/releases/tag/v0.8.2
