using System.Diagnostics;

namespace GameInstaller.WinForms;

public sealed partial class InstallerForm
{
    private readonly FlowLayoutPanel backgroundActions = Flow();
    private readonly Panel backgroundSettings = new() { AutoScroll = true, Dock = DockStyle.Top };
    private InstallerBackgroundSession? backgroundSession;
    private Dictionary<string, bool>? backgroundSettingsDraft;
    private Button? backgroundPlay;
    private Label? backgroundStatus;
    private bool backgroundStopping;
    private bool backgroundLaunching;
    private bool backgroundAlreadyPlaying;
    private bool backgroundSettingsPending;
    private bool playedDuringPreparation;
    private CancellationTokenSource? watchBackgroundGame;

    public async Task PreparationReadyAsync(InstallerBackgroundSession session, CancellationToken cancellationToken)
    {
        await InvokeAsync(() =>
        {
            backgroundSession = session;
            backgroundSettingsPending = session.Status.SettingsPending;
            foreach (Button button in buttons.Controls.OfType<Button>().Where(button => button.Text == "Stop setup").ToArray())
                button.Dispose();
            CancelButton = null;
            ShowBackgroundControls();
            QueueFit();
        }, cancellationToken);
    }

    private void ShowBackgroundControls()
    {
        backgroundActions.Visible = backgroundSession is not null;
        backgroundSettings.Visible = backgroundSession is not null && backgroundSettings.Controls.Count > 0;
        if (backgroundSession is not { } session || backgroundActions.Controls.Count > 0)
            return;
        if (session.Status.CanLaunch)
        {
            backgroundPlay = UtilityButton("Play while preparing", () => _ = PlayDuringPreparationAsync(session));
            backgroundActions.Controls.Add(backgroundPlay);
        }
        var stop = UtilityButton("Stop optional preparation", () => _ = StopOptionalPreparationAsync(session));
        backgroundActions.Controls.Add(stop);
        backgroundStatus = Label(session.Status.CanLaunch ? "You can keep playing the ready game while setup prepares extras." :
            "Finish installing the selected game content before playing.");
        backgroundActions.Controls.Add(backgroundStatus);
    }

    private async Task StopOptionalPreparationAsync(InstallerBackgroundSession session)
    {
        if (backgroundStopping)
            return;
        backgroundStopping = true;
        backgroundStatus!.Text = "Stopping optional preparation…";
        await session.StopPreparationAsync();
    }

    private async Task PlayDuringPreparationAsync(InstallerBackgroundSession session)
    {
        if (backgroundLaunching || backgroundAlreadyPlaying)
            return;
        if (backgroundSettingsPending)
        {
            ShowBackgroundSettings(session);
            return;
        }
        backgroundLaunching = true;
        backgroundPlay!.Enabled = false;
        try
        {
            int pid = await Task.Run(() => session.LaunchAsync());
            playedDuringPreparation = true;
            if (backgroundSession == session)
            {
                backgroundAlreadyPlaying = true;
                backgroundPlay.Text = "Game is open";
                _ = WatchBackgroundGameAsync(session, pid);
            }
        }
        catch (Exception error)
        {
            if (backgroundSession == session)
                backgroundStatus!.Text = error.Message;
        }
        finally
        {
            if (backgroundSession == session)
            {
                backgroundLaunching = false;
                backgroundPlay.Enabled = !backgroundAlreadyPlaying;
            }
        }
    }

    private async Task WatchBackgroundGameAsync(InstallerBackgroundSession session, int processId)
    {
        using var watch = new CancellationTokenSource();
        watchBackgroundGame = watch;
        try
        {
            using Process game = Process.GetProcessById(processId);
            await game.WaitForExitAsync(watch.Token);
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or OperationCanceledException or System.ComponentModel.Win32Exception) { }
        finally
        {
            if (watchBackgroundGame == watch)
                watchBackgroundGame = null;
            if (backgroundSession == session)
            {
                backgroundAlreadyPlaying = false;
                backgroundPlay!.Text = "Play while preparing";
                backgroundPlay.Enabled = !backgroundLaunching;
            }
        }
    }

    private void ShowBackgroundSettings(InstallerBackgroundSession session)
    {
        if (backgroundSettings.Controls.Count > 0)
            return;
        Dictionary<string, bool> draft = backgroundSettingsDraft ??= new Dictionary<string, bool>(service.ReadSettings());
        var settings = Stack();
        Add(settings, InstallerText.Heading("First-launch settings"));
        foreach (var group in definition.Settings.GroupBy(item => item.Group))
        {
            Add(settings, InstallerText.Heading(group.Key));
            foreach (InstallerSetting item in group)
                Add(settings, Check(item.Name, draft[item.Id], value => draft[item.Id] = value));
        }
        var save = UtilityButton("Save and play", () => _ = SaveBackgroundSettingsAsync(session, draft));
        Add(settings, save);
        backgroundSettings.Controls.Add(settings);
        backgroundSettings.Height = Math.Min(Px(240), ClientSize.Height / 3);
        backgroundSettings.Visible = true;
        QueueFit();
        save.Focus();
    }

    private async Task SaveBackgroundSettingsAsync(InstallerBackgroundSession session, Dictionary<string, bool> draft)
    {
        if (backgroundLaunching)
            return;
        backgroundLaunching = true;
        try
        {
            var values = new Dictionary<string, bool>(draft);
            await Task.Run(() => session.SaveSettingsAsync(values));
            if (backgroundSession != session)
                return;
            backgroundSettingsPending = false;
            backgroundSettingsDraft = null;
            Clear(backgroundSettings);
            backgroundSettings.Visible = false;
        }
        catch (Exception error)
        {
            if (backgroundSession == session)
                backgroundStatus!.Text = error.Message;
        }
        finally
        {
            if (backgroundSession == session)
                backgroundLaunching = false;
        }
        if (backgroundSession == session && !backgroundSettingsPending)
            await PlayDuringPreparationAsync(session);
    }

    private void ClearBackgroundControls()
    {
        if (backgroundSession is null)
            return;
        backgroundSession = null;
        watchBackgroundGame?.Cancel();
        backgroundLaunching = backgroundStopping = backgroundAlreadyPlaying = backgroundSettingsPending = false;
        Clear(backgroundActions);
        Clear(backgroundSettings);
        backgroundActions.Visible = backgroundSettings.Visible = false;
        backgroundPlay = null;
        backgroundStatus = null;
    }
}
