# Working with Game Setup Kit

Start with the [integration guide](Integration.md) and [sample recipes](../samples/GameInstaller.Sample/SampleRecipes.cs). Use the [build and test guide](Release.md) for packaging and local checks.

- Use the standalone sample for a game that ships its own files. Use the private-copy sample for a mod that needs to patch a supported game. Use the Core API if the project already has a setup UI.
- Keep product assets, Steam identity, patchers, and launch scripts in the consuming project. Keep shared changes reusable and sample fixtures synthetic.
- Keep the original game read-only. Check supported builds, pin any downloads and patch-sensitive files, and write patch outputs to the private install.
- Keep the primary path simple. Put choices, paths, and progress details behind the relevant controls. Keep separate storage for saves that should survive reinstall or removal.
- Verify a fresh install and launch using a scratch folder. When changing update or repair behavior, check the last working install still launches after a failed update. When touching optional preparation, check that it can be stopped and resumed.
- Package source and demos from a clean staging folder. Keep private files, signing credentials, logs, and installed games out of the ZIP. Publish only on an explicit request.

## Brief for an agent integrating the kit

> Build a Windows installer using Game Setup Kit for **[project name]**. The payload comes from **[build output or package folder]** and starts with **[EXE and arguments]**. Store saves and settings in **[location]**. If the player needs an original game, use **[store, app ID, supported build, and required files]**. Offer **[optional extras]** and make **[recommended defaults]** the Easy path. Verify the installer in a scratch folder through **Play Now**. Report the package path, what you checked, and any open issues.

Use the [NeonLoop integration notes](NeonLoop.md) when bringing the helper library into an existing Windows installer.
