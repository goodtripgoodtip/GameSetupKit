# Build and package a Windows installer

Use a Windows PC with the .NET 10 SDK. At the solution root, open PowerShell and run:

```powershell
dotnet build GameInstaller.slnx -c Release
.\samples\Build-SamplePackages.ps1
```

The script writes self-contained Windows x64 setup EXEs to **artifacts/sample** by default. The offline EXE has the optional demo inputs embedded. The standard EXE exercises the file picker. Its inputs are staged under **inputs/offline** in the build output. The script also writes SHA-256 checksums for the EXEs.

## Acceptance checklist

Use [Build-SamplePackages.ps1](../samples/Build-SamplePackages.ps1) for the standard EXE, offline EXE, and checksums. Use a fresh install parent for these checks.

Set `GAMEINSTALLER_SAMPLE_ROOT` to an empty local folder for an isolated run. This puts demo fixtures and product state under `Fixtures` and `Products`. The sample simulates firewall changes. For a real current-user Desktop, Start menu, and Installed Apps check, use a packaged sample and set `GAMEINSTALLER_SAMPLE_WINDOWS=1`. Use the wizard to uninstall the scratch product at the end.

1. Run the standalone sample, install, and play. Choose **Write sample save**, close the game, remove the install, and confirm its `Data\sample-save.txt` remains.
2. Run the NeonLoop-style sample. Install and play the base with the optional scene unavailable. Use **Show installation details** to find the original game and private runtime. Confirm the mock Steam game remains unchanged and the private copy contains the current demo player.
3. Enable **Prepare optional scene**. Pick a wrong file, then the matching file. Set `GAMEINSTALLER_SAMPLE_SLOW_WORK=1` to make the rendering phase long enough to play during preparation or stop it. Resume and check that the first checkpoint is reused. A running game should show the optional scene after setup publishes it under `Prepared`.
4. After an install, use the log and product folder to locate the active generation. Add an untracked file and change `mod-settings.txt`. Remove the product and confirm the user files and setup logs remain. The original mock game remains in the fixture folder.
5. For update recovery, use the same sample product ID with a higher version and a deliberately missing required payload. Confirm the failed update leaves the previous version active and launchable. Open the matching offline build after stopping work in the standard build to confirm the mock source path and checkpoints still match. For remote acquisition, configure a small HTTPS asset you control and check a failed transfer, a fresh approval, and verified cache reuse.
6. Compare Easy and Custom reviews. Confirm the bonus pack ZIP is verified automatically, and skip the manually supplied scene. The bonus pack should install and the result should list the skipped scene. Enable local-only mode and confirm the download prompt offers local files without a download action.
7. In the standard sample, select the prepared scene and opt into the mock compatibility check. Set `GAMEINSTALLER_SAMPLE_FAIL_PREFERRED=1` to exercise CPU fallback. Try the separate approval and decline paths. In the offline sample, confirm the selected packs and standard worker run on embedded files.
8. Confirm **Agree and install** is available immediately. Open the terms, return to review and go back without installing. Confirm there is no new receipt. Start a fresh review, choose **Agree and install** and check the receipt under `Agreements`. An upgrade with a matching receipt should show **Upgrade**. Changed terms should show **Agree and upgrade**.
9. Compare the main and preparation stages with the reference at the default size and larger sizes. Check keyboard navigation, the in-window path picker, and the expandable bottom console. Set `GAMEINSTALLER_SAMPLE_MANUAL_STEAM=1` on a fresh sample root to trigger the mock Steam picker.
10. Inspect Custom’s two outbound block targets in the preview. Close the preview to leave policy alone. Confirm Easy produces no `firewall-preview.log`. Cancel on each of the three uninstall pages and verify the files stay until the final confirmation.

## Prepare a release ZIP

- Update the version in **Directory.Build.props**, package the matching installer, and include the matching source ZIP. Put an installer and a short start guide in each player ZIP. For a standard demo ZIP, put the optional local input files in **Demo files** beside the EXE.
- Include the license, hobby terms, and applicable third-party notices, including runtime notices when bundling .NET. Use generated sample data or files you have permission to distribute.
- Review staging for private payloads, copied game files, credentials, original developer paths, intermediate outputs and logs. List the contents of every final ZIP and compute SHA-256 checksums from the files you will distribute.
- After publishing, check the download links on the release and compare the attached files against the checksums.
