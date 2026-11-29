namespace GameInstaller.WinForms;

public sealed partial class InstallerForm
{
    private readonly TableLayoutPanel phaseStrip = Stack();
    private readonly FlowLayoutPanel phaseNames = Flow();
    private readonly Label phaseEstimate = Label("");
    private readonly Dictionary<string, Button> phaseTabs = new(StringComparer.OrdinalIgnoreCase);
    private string[] phaseIds = [];
    private string? activePhaseTab;

    private void BuildPreparationTabs(int firstColumn)
    {
        foreach (InstallerWorkPhase phase in options.PreparationStageTabs)
        {
            var tab = new Button { Text = phase.Name, Dock = DockStyle.Fill, AutoSize = true, Margin = Padding.Empty,
                TabStop = false, AccessibleRole = AccessibleRole.PageTab, AccessibleDescription = phase.Description ?? "Preparation phase" };
            InstallerTheme.Secondary(tab);
            tab.FlatAppearance.BorderSize = 0;
            tab.BackColor = InstallerTheme.StageBar;
            tab.ForeColor = InstallerTheme.MutedText;
            phaseTabs.Add(phase.Id, tab);
            stages.Controls.Add(tab, firstColumn++, 0);
        }
    }

    private void BuildPhaseStrip()
    {
        phaseStrip.Visible = false;
        phaseStrip.Padding = new Padding(Px(8), Px(3), Px(8), Px(3));
        phaseStrip.BackColor = InstallerTheme.StageBar;
        phaseEstimate.AutoSize = false;
        phaseEstimate.AutoEllipsis = true;
        phaseEstimate.Dock = DockStyle.Top;
        phaseEstimate.Margin = Padding.Empty;
        phaseEstimate.Height = Px(23);
        Add(phaseStrip, phaseNames);
        Add(phaseStrip, phaseEstimate);
    }

    private void UpdatePhaseStrip(InstallerPhaseProgress? progress)
    {
        string? activeId = progress?.ActivePhaseId;
        string? selectedTab = activeId is not null && phaseTabs.ContainsKey(activeId) ? activeId : null;
        if (!string.Equals(activePhaseTab, selectedTab, StringComparison.OrdinalIgnoreCase))
        {
            activePhaseTab = selectedTab;
            foreach ((string id, Button tab) in phaseTabs)
            {
                bool active = id.Equals(selectedTab, StringComparison.OrdinalIgnoreCase);
                tab.BackColor = active ? InstallerTheme.Divider : InstallerTheme.StageBar;
                tab.ForeColor = active ? ForeColor : InstallerTheme.MutedText;
            }
            SetTabs();
        }
        if (progress is null || progress.Phases.Count == 0)
        {
            if (phaseStrip.Visible)
            {
                phaseStrip.Visible = false;
                QueueFit();
            }
            return;
        }

        string[] ids = progress.Phases.Select(item => item.Phase.Id).ToArray();
        bool useInlineTabs = ids.All(phaseTabs.ContainsKey);
        bool changed = !phaseStrip.Visible || !phaseIds.SequenceEqual(ids, StringComparer.OrdinalIgnoreCase);
        if (changed && !useInlineTabs)
        {
            Clear(phaseNames);
            foreach (InstallerPhaseStatus item in progress.Phases)
            {
                var label = Label(item.Phase.Name);
                label.AutoSize = false;
                label.AutoEllipsis = true;
                label.Size = new Size(Math.Min(Px(340), TextRenderer.MeasureText(item.Phase.Name + " · 100%", Font).Width + Px(20)), Px(32));
                label.Margin = new Padding(0, 0, Px(6), Px(3));
                label.Padding = new Padding(Px(8), Px(4), Px(8), Px(4));
                phaseNames.Controls.Add(label);
            }
        }
        phaseIds = ids;
        phaseNames.Visible = !useInlineTabs;
        for (int index = 0; !useInlineTabs && index < progress.Phases.Count; index++)
        {
            InstallerPhaseStatus item = progress.Phases[index];
            var label = (Label)phaseNames.Controls[index];
            bool active = item.Phase.Id == progress.ActivePhaseId;
            string portion = item.IsComplete ? " · Done" : item.Total is > 0 && item.Completed is long completed
                ? $" · {(double)completed / item.Total.Value:P0}" : "";
            label.Text = item.Phase.Name + portion;
            label.BackColor = active ? InstallerTheme.Divider : InstallerTheme.StageBar;
            label.ForeColor = active || item.IsComplete ? ForeColor : InstallerTheme.MutedText;
            label.AccessibleDescription = (item.Phase.Description ?? (active ? "Current preparation phase" : "Preparation phase")) +
                (item.EstimatedRemaining is { } remaining ? $" {RemainingText(remaining)}." : "");
        }
        phaseEstimate.Text = progress.EstimatedRemaining is { } total ? $"All phases · {RemainingText(total)}" :
            progress.MeasuredRemaining is { } measured ? $"{RemainingText(measured)} for measured work · Estimating the rest…" :
            "Estimated time for all phases · Calculating…";
        phaseStrip.Visible = true;
        if (changed)
            QueueFit();
    }
}
