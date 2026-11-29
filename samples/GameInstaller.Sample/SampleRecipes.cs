using System.Security.Cryptography;
using System.Text;

namespace GameInstaller.Sample;

internal static class SampleRecipes
{
    internal const string PreparedScene = "Prepared/optional-scene.txt";
    internal const string PreparedInput = "Prepared/scene-input.txt";
    internal static IReadOnlyList<InstallerWorkPhase> ScenePhases { get; } =
        [new("tools", "Tools"), new("prepare", "Prepare scene"), new("render", "Render scene")];
    internal static string Version { get; } = typeof(SampleRecipes).Assembly.GetName().Version!.ToString(3);
    internal const string StandaloneId = "SampleStandalone";
    internal const string ModId = "SamplePrivateMod";

    internal static InstallerDefinition Standalone() => new(StandaloneId, "Game Setup Kit Standalone Demo", Version, InstallMode.Standalone)
    {
        Required = new InstallContent { Payloads = [new InstallerPayload("BundledGame", "", PayloadKind.Directory)] },
        Launch = DemoLaunch(),
        Notice = InstallerNotice.HobbyRelease,
        NetworkDisclosure = "The sample installer and demo game work offline.",
        Managed = new ManagedInstaller("Good Trip Good Tip") { Subtitle = "A standalone setup example" }
    };

    internal static InstallerDefinition Mod(string? fixtureDirectory)
    {
        byte[] optional = Encoding.UTF8.GetBytes(SampleFixtures.OptionalSceneText);
        byte[] pack = SampleFixtures.ScenePack();
        byte[] profile = Encoding.UTF8.GetBytes(SampleFixtures.PreferredProfileText);
        return new InstallerDefinition(ModId, "Game Setup Kit Demo", Version, InstallMode.PrivateGameCopy)
        {
            Source = new GameSource(SampleFixtures.Executable)
            {
                DisplayName = "the built-in demo game",
                SteamAppId = SampleFixtures.AppId,
                SteamInstallDirectoryName = SampleFixtures.SteamInstallDirectoryName,
                SteamDirectory = Environment.GetEnvironmentVariable("GAMEINSTALLER_SAMPLE_MANUAL_STEAM") == "1" ? null : fixtureDirectory,
                CompatibilityNotice = "The demo includes a simulated Steam library. You can try it without installing Steam. Tested on Windows 11.",
                SupportedBuildIds = [SampleFixtures.BuildId],
                RequiredFiles = [SampleFixtures.StockSceneFile],
                FileHashes = new Dictionary<string, string>
                {
                    [SampleFixtures.StockSceneFile] = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(SampleFixtures.StockSceneText)))
                }
            },
            Required = new InstallContent
            {
                Payloads = [new InstallerPayload("mod-settings.txt", "mod-settings.txt")],
                Steps = fixtureDirectory is null ? [] :
                    [new InstallerStep("Prepare the demo player", (context, token) => SampleFixtures.PrepareCurrentPlayerAsync(fixtureDirectory, context, token))
                    { Description = "Use this setup version’s demo player in the private copy." }]
            },
            Components =
            [
                new InstallerComponent("bonus-scenes", "Install bonus scene pack", new InstallContent
                {
                    Assets = [Pinned("bonus-zip", SampleFixtures.ScenePackFile, pack) with { LocalFiles = [SampleFixtures.ScenePackFile] }],
                    Payloads = [new InstallerPayload("", "", PayloadKind.Zip) { AssetId = "bonus-zip" }]
                }) { Description = "Verify and extract the recommended demo ZIP.", AllowSkip = true, GroupId = "scene-packs",
                    ImportAssetId = "bonus-zip", CompatibleUpgradeFiles = [SampleFixtures.BonusScene] },
                new InstallerComponent("alternate-scenes", "Install alternate scene pack", new InstallContent
                {
                    Assets = [Pinned("alternate-zip", SampleFixtures.AlternatePack, SampleFixtures.ScenePack(alternate: true))],
                    Payloads = [new InstallerPayload("", "", PayloadKind.Zip) { AssetId = "alternate-zip" }]
                }) { Description = "Use a different verified ZIP.", Recommended = false, AllowSkip = true, GroupId = "scene-packs",
                    ImportAssetId = "alternate-zip", CompatibleUpgradeFiles = [SampleFixtures.BonusScene] },
                new InstallerComponent("prepared-scene", "Prepare optional scene", new InstallContent
                {
                    Assets = [Pinned("scene", SampleFixtures.OptionalSceneFile, optional) with { Purpose = "Provides the text for the optional demo scene." }],
                    Steps =
                    [
                        new InstallerStep("Prepare the optional scene", PrepareSceneAsync)
                        {
                            Description = "Run the sample worker to create Prepared/optional-scene.txt from the verified scene file.",
                            CheckpointFiles = [PreparedInput, PreparedScene],
                            Phases = ScenePhases,
                            PreparationPhaseId = "tools",
                            StandardConsent = new InstallerRouteConsent("Prepare the scene with the standard worker?", "Use standard preparation",
                                "The demo can build the optional scene without the accelerator profile.")
                            {
                                TimeEstimate = "The demo usually finishes quickly. Real projects can disclose longer CPU processing here.",
                                PlayerImpact = "You can skip the scene and keep the rest of the installation."
                            },
                            Preferred = new InstallerPreferredStep("simulated preferred worker",
                                "Check one mock accelerator profile file in the sample folder. The demo does not inspect actual hardware.",
                                token => HasPreferredProfile(fixtureDirectory, token), PreparePreferredAsync)
                            {
                                WorksOffline = true,
                                Consent = new InstallerRouteConsent("Use the demo accelerator?", "Use demo accelerator",
                                    "The mock profile demonstrates a separate approval for acceleration. It has no effect on your hardware."),
                                Assets = [Pinned("preferred-profile", SampleFixtures.PreferredProfile, profile) with
                                {
                                    LocalFiles = [SampleFixtures.PreferredProfile], Purpose = "Enables the sample’s simulated accelerated route."
                                }]
                            }
                        }
                    ]
                }) { Description = "Select optional-scene.txt when prompted. A separate worker prepares the scene.", AllowSkip = true,
                    BackgroundPreparation = new("1", "Play the demo while its optional scene is being prepared.") }
            ],
            ComponentGroups = [new InstallerComponentGroup("scene-packs", "Scene pack", Exclusive: true)],
            Managed = new ManagedInstaller("Good Trip Good Tip")
            {
                Subtitle = "Try a Windows game and mod installer",
                AllowLimitedPlay = true,
                AllowProgramFiles = true,
                CleanupFolders = [new("demo-tools", "Demo accelerator files", "Remove the sample’s private copy of the accelerator profile.", "DemoTools")],
                PrivateNetworkPrograms = [SampleFixtures.Executable, SampleFixtures.CrashReporter]
            },
            Settings =
            [
                new InstallerSetting("showExtras", "Presentation", "Show installed scenes when the demo opens"),
                new InstallerSetting("rememberSession", "Saves", "Show a reminder after saving", Recommended: false)
            ],
            Launch = DemoLaunch(withPreparedScene: true),
            Notice = InstallerNotice.HobbyRelease,
            NetworkDisclosure = "The sample uses mock files and works offline. These settings apply to installer downloads."
        };
    }

    private static LaunchDefinition DemoLaunch(bool withPreparedScene = false) => new(SampleFixtures.Executable)
    {
        Arguments = ["--demo-game"],
        Environment = new Dictionary<string, string>
        {
            ["GAMEINSTALLER_SAMPLE_DATA"] = "{data}",
            ["GAMEINSTALLER_SAMPLE_SETTINGS"] = "{settings}",
            ["GAMEINSTALLER_SAMPLE_PREPARED"] = withPreparedScene ? "{prepared:prepared-scene}" : ""
        }
    };

    private static async Task PrepareSceneAsync(InstallerStepContext context, CancellationToken token)
    {
        string executable = Path.Combine(context.PlayableDirectory!, SampleFixtures.Executable);
        context.PlanPhase("prepare", 1);
        context.PlanPhase("render", 2);
        context.ReportPhaseProgress("prepare", 0, 1, "Reading the verified scene input");
        await context.RunCheckpointAsync("scene-input", [PreparedInput], ct => context.RunToolAsync(executable,
            ["--prepare-demo", context.GetAsset("scene"), context.GetWorkingPath(PreparedInput)], ct), token);
        context.ReportPhaseProgress("prepare", 1, 1, "Scene input ready");
        context.ReportPhaseProgress("render", 0, 2, "Preparing the playable scene");
        if (File.Exists(Path.Combine(context.PackageDirectory, SampleFixtures.PauseWork)) ||
            Environment.GetEnvironmentVariable("GAMEINSTALLER_SAMPLE_SLOW_WORK") == "1")
            await Task.Delay(TimeSpan.FromSeconds(10), token);
        context.ReportPhaseProgress("render", 1, 2, "Running the sample scene renderer");
        await context.RunToolAsync(executable,
            ["--prepare-demo", context.GetWorkingPath(PreparedInput), context.GetWorkingPath(PreparedScene)], token);
        context.ReportPhaseProgress("render", 2, 2, "Optional scene ready");
    }

    internal static InstallerAsset Pinned(string id, string file, byte[] content) =>
        new(id, file, content.LongLength, Convert.ToHexString(SHA256.HashData(content)));

    private static Task<bool> HasPreferredProfile(string? fixtureDirectory, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        return Task.FromResult(fixtureDirectory is not null && File.Exists(Path.Combine(fixtureDirectory, SampleFixtures.PreferredProfile)));
    }

    private static async Task PreparePreferredAsync(InstallerStepContext context, CancellationToken token)
    {
        context.Log($"Using the verified {Path.GetFileName(context.GetAsset("preferred-profile"))} fixture.");
        if (File.Exists(Path.Combine(context.PackageDirectory, SampleFixtures.SimulateFailure)) ||
            Environment.GetEnvironmentVariable("GAMEINSTALLER_SAMPLE_FAIL_PREFERRED") == "1")
            throw new InvalidOperationException("The sample simulated a preferred worker failure.");
        string tools = Path.Combine(context.CacheDirectory, "DemoTools");
        Directory.CreateDirectory(tools);
        string profile = context.GetAsset("preferred-profile");
        await File.WriteAllBytesAsync(Path.Combine(tools, Path.GetFileName(profile)), await File.ReadAllBytesAsync(profile, token), token);
        await PrepareSceneAsync(context, token);
    }
}
