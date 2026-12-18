using System.Diagnostics;

namespace GameInstaller.WinForms;

public sealed partial class InstallerForm
{
    private readonly TableLayoutPanel diagnostics = Stack();
    private readonly TextBox console = new()
    {
        Multiline = true, ReadOnly = true, Dock = DockStyle.Fill, ScrollBars = ScrollBars.Vertical,
        AccessibleName = "Setup activity console", Margin = Padding.Empty
    };
    private readonly LinkLabel details = MakeLink("Show setup details");
    private readonly LinkLabel installationFiles = MakeLink("Open installation file list");
    private string? installationLog;
    private readonly Stopwatch operationTime = new();
    private readonly System.Windows.Forms.Timer activityClock = new() { Interval = 1000 };
    private readonly List<string> history = [];
    private readonly Panel consoleHost = new() { Dock = DockStyle.Top, Visible = false, Margin = Padding.Empty };
    private InstallerLog? operationLog;
    private string? latestLog;
    private string? localAssetDirectory;
    private bool detailsOpen;
    private Button openLog = null!;
    private Button copyLog = null!;
    private Label? currentAction;
    private Label? overallAction;
    private Label? elapsedAction;
    private ProgressBar? currentProgress;
    private ProgressBar? overallProgress;
    private InstallerProgress? lastProgress;

    private void BuildDiagnostics()
    {
        activityClock.Tick += (_, _) => UpdateElapsed();
        Disposed += (_, _) => activityClock.Dispose();
        var line = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 3, Margin = Padding.Empty };
        line.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        line.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        line.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        line.Controls.Add(details, 0, 0);
        details.LinkClicked += (_, _) => ToggleDetails();
        openLog = UtilityButton("Open setup log", () => { if (latestLog is not null) OpenPath(latestLog); });
        copyLog = UtilityButton("Copy details", CopyDetails);
        openLog.Visible = copyLog.Visible = false;
        line.Controls.Add(openLog, 1, 0);
        line.Controls.Add(copyLog, 2, 0);
        consoleHost.Controls.Add(console);
        Add(diagnostics, line);
        installationFiles.Visible = false;
        installationFiles.LinkClicked += (_, _) => { if (installationLog is not null) OpenPath(installationLog); };
        Add(diagnostics, installationFiles);
        Add(diagnostics, consoleHost);
        diagnostics.Visible = false;
    }

    private static Button UtilityButton(string text, Action click)
    {
        var button = new Button { Text = text, AutoSize = true };
        InstallerTheme.Secondary(button);
        button.Click += (_, _) => click();
        return button;
    }

    private void ToggleDetails()
    {
        detailsOpen = !detailsOpen;
        details.Text = detailsOpen ? "Hide setup details" : "Show setup details";
        consoleHost.Visible = detailsOpen;
        openLog.Visible = copyLog.Visible = detailsOpen;
        if (detailsOpen)
            RenderHistory();
        if (lastProgress is { } progress)
            Report(progress);
        FitDiagnostics();
        QueueFit();
    }

    private void FitDiagnostics()
    {
        if (detailsOpen)
            consoleHost.Height = Math.Max(Px(142), ClientSize.Height / 3);
    }

    private void CopyDetails()
    {
        if (history.Count == 0)
            return;
        string?[] paths = [location, service.RuntimeDirectory, service.LogDirectory, sourceFolder,
            definition.Source?.SteamDirectory, localAssetDirectory, packageDirectory, options.ManualFileDirectory,
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), .. options.AdditionalDiagnosticPaths];
        string text = InstallerLog.RedactPaths(string.Join(Environment.NewLine, history.TakeLast(80)), paths);
        try { Clipboard.SetText(text); }
        catch (System.Runtime.InteropServices.ExternalException error) { Add(content, Label(error.Message)); }
    }

    private void WriteLog(InstallerLogEntry entry)
    {
        operationLog?.Write(entry);
        if (!IsHandleCreated || IsDisposed)
            return;
        BeginInvoke(() =>
        {
            string line = $"{entry.Timestamp.LocalDateTime:HH:mm:ss}  {entry.Message}";
            history.Add(line);
            if (history.Count > 500)
            {
                history.RemoveRange(0, 100);
                if (detailsOpen)
                    RenderHistory();
            }
            else if (detailsOpen)
            {
                console.AppendText((console.TextLength == 0 ? "" : Environment.NewLine) + line);
                openLog.Enabled = latestLog is not null && File.Exists(latestLog);
                copyLog.Enabled = true;
            }
        });
    }

    private void RenderHistory()
    {
        console.Lines = history.ToArray();
        console.SelectionStart = console.TextLength;
        console.ScrollToCaret();
        openLog.Enabled = latestLog is not null && File.Exists(latestLog);
        copyLog.Enabled = history.Count != 0;
    }

    private async Task RunAsync<T>(Func<Task<T>> work, Action<T> complete, Action<string> failed, bool log = false, bool installing = false)
    {
        if (operation is not null)
            return;
        using var cancellation = new CancellationTokenSource();
        operation = cancellation;
        SetTabs();
        T result = default!;
        string? failure = null;
        try
        {
            if (log)
            {
                operationTime.Restart();
                activityClock.Start();
                operationLog = new InstallerLog(service.LogDirectory, additionalSink: options.LogSink);
                latestLog = operationLog.Path;
                if (installing)
                {
                    installationLog = latestLog;
                    installationFiles.Visible = false;
                }
                diagnostics.Visible = true;
            }
            result = await Task.Run(work).ConfigureAwait(false);
        }
        catch (OperationCanceledException error)
        {
            failure = cancellation.IsCancellationRequested ? "Setup stopped. Verified downloads and completed work are available for Retry." : error.Message;
        }
        catch (Exception error) { failure = error.Message; }
        await InvokeAsync(() =>
        {
            operationLog?.Dispose();
            if (installing)
                installationFiles.Visible = installationLog is not null && File.Exists(installationLog);
            operationLog = null;
            activityClock.Stop();
            operationTime.Stop();
            operation = null;
            ClearBackgroundControls();
            SetTabs();
            if (closeAfterStop)
            {
                Close();
                return;
            }
            if (failure is null)
                complete(result);
            else
                failed(failure);
        }).ConfigureAwait(false);
    }

    private async Task InstallAsync(InstallReview review, string? acceptedNoticeVersion)
    {
        playedDuringPreparation = false;
        ShowActivity(review.Intent == InstallIntent.Upgrade ? $"Upgrading {definition.Name}" : $"Installing {definition.Name}");
        var progress = new ActivityProgress(this);
        await RunAsync(async () =>
        {
            InstallResult result = await service.InstallReviewedAsync(review, this, progress, operation!.Token, acceptedNoticeVersion);
            return (result, await service.InspectAsync(sourceFolder, operation.Token));
        }, value =>
        {
            bool firstInstall = status?.InstalledVersion is null;
            LoadStatus(value.Item2);
            SetupCompleted = value.result.SkippedComponents.Count == 0;
            if (SetupCompleted || review.Intent == InstallIntent.Upgrade || status?.LimitedPlayAccepted == true)
            {
                resuming = false;
                intent = InstallIntent.Install;
                pendingImportFile = null;
                locationExpanded = false;
                if (firstInstall && SetupCompleted && !playedDuringPreparation && definition.Managed?.OfferCleanupAfterSetup == true)
                    _ = ShowCleanupAsync(firstVisit: true);
                else
                    ShowPlay();
                foreach (SkippedComponent item in value.result.SkippedComponents)
                    Add(content, Label($"{item.Name}: {item.Reason}"));
            }
            else
                ShowPaused(string.Join(Environment.NewLine, value.result.SkippedComponents.Select(item => $"{item.Name}: {item.Reason}")));
        }, error => _ = RefreshPauseAsync(error), log: true, installing: true);
    }

    private async Task RefreshPauseAsync(string error)
    {
        await RunAsync(() => service.InspectAsync(sourceFolder, operation!.Token), found =>
        {
            LoadStatus(found);
            ShowPaused(error);
        }, _ => ShowPaused(error));
    }

    private void ShowPaused(string message)
    {
        Page(Stage.Install, "Setup paused", "Review what stopped setup, then retry when you’re ready.");
        Add(content, InstallerText.Heading("What happened"));
        Add(content, Label(message));
        Primary("Retry", async () => await PreviewAsync());
        if (package?.Offline != true)
            Link("Use an offline installer to resume…", () => ChooseOffline(() => ShowPaused(message)));
        if (definition.Managed?.AllowLimitedPlay == true && status?.InstalledVersion is not null && status.PendingRequest is not null)
            Link("Continue with installed features", () =>
            {
                try
                {
                    service.AcceptLimitedPlay();
                    status = status with { CanLaunch = definition.Launch is not null, LimitedPlayAccepted = true };
                    ShowPlay();
                }
                catch (Exception error) { Add(content, Label(error.Message)); }
            });
        Link("Change setup options", () =>
        {
            pendingImportFile = null;
            resuming = false;
            if (intent == InstallIntent.Upgrade)
                custom = true;
            ShowSelection();
        });
        Button("Close", Close, cancel: true);
    }

    private async Task PlayAsync()
    {
        ShowActivity($"Opening {definition.Name}", Stage.Play);
        await RunAsync(() => service.LaunchAsync(operation!.Token), _ => ShowPlay(), error =>
        {
            Page(Stage.Play, "Couldn’t start the game", error);
            Primary("Retry", async () => await PlayAsync());
            Button("Back", ShowPlay, cancel: true);
        }, log: true);
    }

    private async Task BeginRemoveAsync(Action back)
    {
        await RunAsync(() => service.PreviewRemoveAsync(operation!.Token), review => ConfirmRemoval(review, 0, back),
            error => { back(); Add(content, Label(error)); });
    }

    private void ConfirmRemoval(RemoveReview review, int index, Action back)
    {
        InstallReviewAction step = review.Steps[index];
        Page(Stage.Location, $"Uninstall {definition.Name} · {index + 1} of {review.Steps.Count}");
        Add(content, InstallerText.Heading(step.Name));
        Add(content, Label(step.Description));
        bool last = index + 1 == review.Steps.Count;
        Primary(last ? "Confirm uninstall" : "Confirm and continue", async () =>
        {
            if (last)
                await RemoveAsync(review, back);
            else
                ConfirmRemoval(review, index + 1, back);
        });
        Button("Cancel", back, cancel: true);
    }

    private async Task RemoveAsync(RemoveReview review, Action back)
    {
        ShowActivity($"Uninstalling {definition.Name}");
        var progress = new ActivityProgress(this);
        await RunAsync(async () =>
        {
            RemoveResult removed = await service.RemoveReviewedAsync(review, RemovalApproval.All, this, progress, operation!.Token);
            return (removed, await service.InspectAsync(sourceFolder, operation.Token));
        }, value =>
        {
            LoadStatus(value.Item2);
            SetupCompleted = true;
            Page(Stage.Location, "Uninstall complete", $"Removed {value.removed.RemovedFiles:N0} owned files. Your saves and other personal files stay.");
            if (!options.UninstallOnOpen)
                Link("Return to setup", ShowLocation);
            Primary("Close", Close);
        }, error =>
        {
            Page(Stage.Location, "Uninstall paused", error);
            Primary("Retry", async () => await BeginRemoveAsync(back));
            Button("Back", back, cancel: true);
        }, log: true);
    }

    private void ShowActivity(string heading, Stage stage = Stage.Install, bool continuing = false)
    {
        if (!continuing)
            lastProgress = null;
        Page(stage, heading, "This may take a few minutes.");
        diagnostics.Visible = true;
        currentAction = ActivityLabel("Getting things ready…");
        currentProgress = new ProgressBar { Maximum = 1000, Height = Px(22), Dock = DockStyle.Top, AccessibleName = "Current step" };
        overallAction = ActivityLabel("");
        overallProgress = new ProgressBar { Maximum = 1000, Height = Px(18), Dock = DockStyle.Top, AccessibleName = "Overall progress" };
        elapsedAction = Label("");
        elapsedAction.Visible = operationTime.IsRunning;
        Add(content, currentAction);
        Add(content, currentProgress);
        Add(content, overallAction);
        Add(content, overallProgress);
        Add(content, elapsedAction);
        UpdateElapsed();
        if (backgroundSession is null)
            Button("Stop setup", CancelOperation, cancel: true);
        if (lastProgress is { } progress)
            Report(progress);
    }

    private void UpdateElapsed()
    {
        if (elapsedAction is not { IsDisposed: false } label || !operationTime.IsRunning)
            return;
        TimeSpan elapsed = operationTime.Elapsed;
        label.Text = elapsed.TotalHours >= 1 ? $"Elapsed · {(int)elapsed.TotalHours} hr {elapsed.Minutes} min {elapsed.Seconds} sec" :
            $"Elapsed · {elapsed.Minutes} min {elapsed.Seconds} sec";
        label.Visible = true;
    }

    private Label ActivityLabel(string text) => new()
    {
        Text = text, UseMnemonic = false, AutoEllipsis = true, Dock = DockStyle.Top,
        Height = Math.Max(Px(44), Font.Height * 2 + Px(4)), Margin = new Padding(0, Px(4), 0, 0)
    };

    private void Report(InstallerProgress progress)
    {
        lastProgress = progress;
        if (currentStage == Stage.Install)
            UpdatePhaseStrip(progress.PhaseProgress);
        if (currentAction is null || currentAction.IsDisposed || currentProgress is null || overallAction is null || overallProgress is null)
            return;
        InstallerPhaseStatus? phase = progress.PhaseProgress is { } phases ?
            phases.Phases.FirstOrDefault(item => item.Phase.Id == phases.ActivePhaseId) : null;
        string message = detailsOpen ? progress.Message : phase?.Phase.Name ?? progress.Stage ?? progress.Message;
        long? units = phase?.Total is > 0 ? phase.Total : progress.Total;
        long? done = phase?.Total is > 0 ? phase.Completed : progress.Completed;
        if (units is > 0 && done is long completed)
        {
            double fraction = Math.Clamp((double)completed / units.Value, 0, 1);
            currentProgress.Style = ProgressBarStyle.Blocks;
            currentProgress.Value = (int)(fraction * 1000);
            string eta = (phase?.EstimatedRemaining ?? progress.EstimatedRemaining) is { } remaining ? $" · {RemainingText(remaining)}" : "";
            currentAction.Text = $"{message} · {fraction:P0}{eta}";
        }
        else
        {
            currentProgress.Style = ProgressBarStyle.Marquee;
            currentAction.Text = message;
        }
        int total = Math.Max(1, progress.StageCount);
        overallProgress.Value = Math.Clamp(progress.StagesCompleted * 1000 / total, 0, 1000);
        overallAction.Text = progress.StageCount > 0 ? $"{progress.StagesCompleted} of {total} steps complete" +
            (progress.NextStage is { } next ? $" · Next: {next}" : "") : "Setup is working…";
    }

    private static string RemainingText(TimeSpan remaining) => remaining.TotalMinutes switch
    {
        <= 0 => "Done",
        <= 1 => "Under a minute left",
        < 60 => $"{Math.Ceiling(remaining.TotalMinutes):0} min left",
        _ => $"{(int)remaining.TotalHours} hr {remaining.Minutes} min left"
    };

    public Task<DownloadDecision> ChooseDownloadAsync(DownloadQuestion question, CancellationToken cancellationToken) =>
        AskAsync<DownloadDecision>(complete => ShowAsset(question, complete), cancellationToken);

    public Task<bool> ApproveCapabilityAsync(InstallerCapabilityQuestion question, CancellationToken cancellationToken) =>
        AskAsync<bool>(complete => ShowCapability(question, complete), cancellationToken);

    public Task<bool> ApproveRouteAsync(InstallerRouteQuestion question, CancellationToken cancellationToken) =>
        AskAsync<bool>(complete => ShowRoute(question, complete), cancellationToken);

    private void ShowRoute(InstallerRouteQuestion question, Action<bool> complete)
    {
        InstallerRouteConsent request = question.Consent;
        Page(Stage.Install, request.Title, request.Explanation);
        var details = InstallerText.Group("Preparation details");
        if (question.Reason != InstallerFallbackReason.None)
            InstallerText.Row(details, "Why this route", RouteReason(question.Reason));
        if (!string.IsNullOrWhiteSpace(request.TimeEstimate))
            InstallerText.Row(details, "Processing time", request.TimeEstimate);
        if (!string.IsNullOrWhiteSpace(request.PlayerImpact))
            InstallerText.Row(details, "While setup works", request.PlayerImpact);
        if (request.MinimumFreeBytes > 0)
            InstallerText.Row(details, "Free space needed", SizeText(request.MinimumFreeBytes));
        if (question.AllowsDownloadFromOfflineSetup)
            InstallerText.Row(details, "Offline package", "Approving this route enables downloads for the required accelerator files listed below.");
        if (question.Assets.Count > 0)
            InstallerText.Row(details, "Downloads", question.DownloadBytes > 0 ? $"Up to {SizeText(question.DownloadBytes)}. Verified local files are reused." :
                "Uses bundled or verified local files.");
        Add(content, details);
        if (question.Assets.Count > 0)
            Link("Show required files", () =>
            {
                Page(Stage.Install, "Files for this preparation route");
                foreach (InstallReviewAsset asset in question.Assets)
                    Add(content, AssetDetails(asset.FileName, asset.Bytes, asset.Sha256, asset.Url?.AbsoluteUri ?? "Local file", asset.Purpose));
                Primary("Back", () => ShowRoute(question, complete));
            });
        Primary(request.AcceptLabel, () => complete(true));
        Button(question.IsPreferred ? "Consider the standard route" : question.CanSkip ? "Skip this preparation" : "Stop setup",
            () => complete(false), cancel: true);
    }

    private static string RouteReason(InstallerFallbackReason reason) => reason switch
    {
        InstallerFallbackReason.CheckDisabled => "Compatibility checking is off.",
        InstallerFallbackReason.UnavailableOffline => "The accelerated route is unavailable in this offline package.",
        InstallerFallbackReason.Unsupported => "Setup couldn’t confirm that the accelerated route is compatible.",
        InstallerFallbackReason.InsufficientSpace => "There isn’t enough free space for the accelerated route.",
        InstallerFallbackReason.Declined => "The accelerated route was declined.",
        InstallerFallbackReason.PreferredFailed => "The accelerated route couldn’t finish. See the setup log for details.",
        _ => "The standard route is available."
    };

    private void ShowCapability(InstallerCapabilityQuestion question, Action<bool> complete)
    {
        Page(Stage.Install, "Use faster preparation?", $"This PC supports {question.Name}. The standard route is also available.");
        foreach (InstallReviewAsset asset in question.Assets)
            Add(content, Label($"{asset.FileName} · {SizeText(asset.Bytes)} · {asset.Url?.IdnHost ?? "Local file"}"));
        if (question.Assets.Count > 0)
            Link("Show file details", () =>
            {
                Page(Stage.Install, "Files for faster preparation");
                foreach (InstallReviewAsset asset in question.Assets)
                    Add(content, AssetDetails(asset.FileName, asset.Bytes, asset.Sha256, asset.Url?.AbsoluteUri ?? "Local file", asset.Purpose));
                Primary("Back", () => ShowCapability(question, complete));
            });
        Primary("Use faster preparation", () => complete(true));
        Button("Use standard route", () => complete(false), cancel: true);
    }

    public Task<bool> ApprovePlatformChangesAsync(IReadOnlyList<InstallReviewAction> changes, CancellationToken cancellationToken) =>
        AskAsync<bool>(complete =>
        {
            Page(Stage.Install, "Review Windows changes", "Windows may ask for administrator approval after you continue.");
            var rules = InstallerText.Group("Planned changes");
            foreach (InstallReviewAction change in changes)
                InstallerText.Row(rules, change.Name, change.Description);
            Add(content, rules);
            Primary("Continue to Windows approval", () => complete(true));
            Button("Keep current settings", () => complete(false), cancel: true);
        }, cancellationToken);

    private void ShowAsset(DownloadQuestion question, Action<DownloadDecision> complete)
    {
        Page(Stage.Install, question.IsRetry && question.CanDownload ? "Download paused" : "Setup file needed",
            question.Asset.FileName + " · " + SizeText(question.Asset.Bytes));
        if (!string.IsNullOrWhiteSpace(question.Asset.Purpose))
            Add(content, Label(question.Asset.Purpose));
        if (question.LastError is { } reason)
            Add(content, Label(reason));
        Add(content, Label(question.CanDownload ? $"Setup can make up to {question.MaxAttempts} attempts. You can also choose a verified local copy." :
            "Choose the file or a folder that contains it. Setup also checks that folder for other missing files."));
        Link("Show file details", () =>
        {
            Page(Stage.Install, "File details");
            InstallerAsset asset = question.Asset;
            Add(content, AssetDetails(asset.FileName, asset.Bytes, asset.Sha256, asset.Url?.AbsoluteUri ?? "Local file", asset.Purpose));
            Primary("Back", () => ShowAsset(question, complete));
        });
        if (question.CanOpenDownloadLink && question.Asset.Url is { } url)
            Link("Open download link", () => OpenPath(url.AbsoluteUri));
        if (question.CanDownload)
            Primary(question.IsRetry ? "Retry download" : "Download", () => complete(new DownloadDecision(DownloadChoice.Download)));
        Button("Choose file…", () => PickAsset(question, complete, folder: false), primary: !question.CanDownload);
        Button("Choose folder…", () => PickAsset(question, complete, folder: true));
        if (question.CanSkip)
            Button("Skip this extra", () => complete(new DownloadDecision(DownloadChoice.Skip)));
        if (backgroundSession is null)
            Button("Stop setup", () => complete(new DownloadDecision(DownloadChoice.Cancel)), cancel: true);
    }

    private void PickAsset(DownloadQuestion question, Action<DownloadDecision> complete, bool folder)
    {
        Page(Stage.Install, folder ? "Choose a folder" : "Choose a local file", $"Select a verified copy of {question.Asset.FileName}.");
        Add(content, new InstallerPathPicker(localAssetDirectory ?? options.ManualFileDirectory ?? question.SuggestedDirectory, folder, filename =>
        {
            localAssetDirectory = folder ? filename : Path.GetDirectoryName(filename);
            complete(new DownloadDecision(folder ? DownloadChoice.UseLocalFolder : DownloadChoice.UseLocalFile, filename));
        }, () => ShowAsset(question, complete), folder ? "*" : question.Asset.FileName));
    }

    private async Task<T> AskAsync<T>(Action<Action<T>> show, CancellationToken token)
    {
        var answer = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        using CancellationTokenRegistration cancel = token.Register(() => answer.TrySetCanceled(token));
        await InvokeAsync(() => show(value =>
        {
            ShowActivity($"Working on {definition.Name}", continuing: true);
            answer.TrySetResult(value);
        }), token);
        return await answer.Task.ConfigureAwait(false);
    }

    private void CancelOperation() => operation?.Cancel();

    private sealed class ActivityProgress(InstallerForm owner) : IProgress<InstallerProgress>
    {
        public void Report(InstallerProgress value)
        {
            if (owner.IsHandleCreated && !owner.IsDisposed)
                owner.BeginInvoke(() => owner.Report(value));
        }
    }
}
