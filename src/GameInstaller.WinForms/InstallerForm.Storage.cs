namespace GameInstaller.WinForms;

public sealed partial class InstallerForm
{
    private async Task ShowStorageMigrationAsync()
    {
        Page(Stage.Play, "Move setup storage", "Checking the current setup files and the destination…");
        Button("Stop", CancelOperation, cancel: true);
        await RunAsync(() => service.PreviewStorageMigrationAsync(operation!.Token), review =>
        {
            Page(Stage.Play, "Move setup storage", "Put the private runtime and setup files inside the install folder. Your settings and saves stay in place.");
            var details = InstallerText.Group("Storage plan");
            InstallerText.Row(details, "Current location", review.SourceDirectory);
            InstallerText.Row(details, "New location", review.DestinationDirectory);
            InstallerText.Row(details, "Space needed", review.MovesExistingFolder ? "Existing folder moves on the same drive." : SizeText(review.BytesToCopy));
            if (review.FreeBytes is long free)
                InstallerText.Row(details, "Space available", SizeText(free));
            if (!review.MovesExistingFolder)
                InstallerText.Row(details, "Previous copy", "Setup keeps it until you choose to remove it in storage cleanup.");
            Add(content, details);
            Primary("Move setup storage", async () => await MigrateStorageAsync(review));
            Button("Back", ShowInstalledOptions, cancel: true);
        }, ShowStorageMigrationError);
    }

    private async Task MigrateStorageAsync(InstallerStorageMigrationReview review)
    {
        ShowActivity("Moving setup storage", Stage.Play);
        var progress = new ActivityProgress(this);
        await RunAsync(async () =>
        {
            await service.MigrateReviewedStorageAsync(review, progress, operation!.Token);
            return true;
        }, completed =>
        {
            runtimeParent = null;
            try
            {
                service = CreateService();
                _ = ReloadMovedStorageAsync(review.MovesExistingFolder);
            }
            catch (Exception error)
            {
                Page(Stage.Play, "Storage moved", "Reopen setup to load the new storage location.");
                Add(content, Label(error.Message));
                Primary("Close", Close);
            }
        }, ShowStorageMigrationError, log: true);
    }

    private async Task ReloadMovedStorageAsync(bool movedFolder)
    {
        await RunAsync(() => service.InspectAsync(sourceFolder, operation!.Token), found =>
        {
            LoadStatus(found);
            ShowInstalledOptions();
            Add(content, Label(movedFolder ? "Setup now uses the new location on this drive." :
                "Setup now uses the new location. You can review the previous copy in Manage downloads and tools."));
        }, ShowStorageMigrationError);
    }

    private void ShowStorageMigrationError(string error)
    {
        Page(Stage.Play, "Storage move paused", "Review the storage plan before retrying.");
        Add(content, Label(error));
        Primary("Review storage", async () => await ShowStorageMigrationAsync());
        Button("Back", ShowInstalledOptions, cancel: true);
    }

    private async Task ShowCleanupAsync(bool firstVisit)
    {
        Action back = firstVisit ? ShowPlay : ShowInstalledOptions;
        Page(Stage.Play, "Manage downloads and tools", "Checking how much space setup used…");
        Button("Stop", CancelOperation, cancel: true);
        await RunAsync(() => service.PreviewCleanupAsync(operation!.Token), review =>
        {
            if (firstVisit && review.Groups.Count == 0)
                back();
            else
                ShowCleanup(review, firstVisit, back);
        }, error => ShowCleanupError(error, firstVisit, back));
    }

    private void ShowCleanup(InstallerCleanupReview review, bool firstVisit, Action back)
    {
        Page(Stage.Play, firstVisit ? "Installation complete" : "Manage downloads and tools",
            review.Groups.Count == 0 ? "There are no setup files to clean up." : "Free space by removing setup files. Installed content, saves, and settings stay in place.");
        if (review.HasUnfinishedSetup)
            Add(content, Label("Setup keeps working files by default so you can resume later."));
        if (review.Groups.Count > 0)
        {
            var selected = new HashSet<string>(review.Groups.Where(group => group.RemoveByDefault).Select(group => group.Id));
            Button remove = Button("Remove selected", async () => await CleanupAsync(review, selected.ToArray(), firstVisit, back), primary: true);
            void UpdateButton()
            {
                remove.Enabled = selected.Count > 0;
                long bytes = review.Groups.Where(group => selected.Contains(group.Id)).Sum(group => group.Bytes);
                remove.Text = bytes > 0 ? "Free " + SizeText(bytes) : "Remove selected";
            }
            foreach (InstallerCleanupGroup group in review.Groups)
            {
                Add(content, Check($"{group.Name} · {SizeText(group.Bytes)}", group.RemoveByDefault, value =>
                {
                    if (value)
                        selected.Add(group.Id);
                    else
                        selected.Remove(group.Id);
                    UpdateButton();
                }, group.Description));
            }
            UpdateButton();
        }
        Button(firstVisit ? "Keep files and continue" : "Back", back, cancel: true);
    }

    private async Task CleanupAsync(InstallerCleanupReview review, string[] selected, bool firstVisit, Action back)
    {
        ShowActivity("Removing selected setup files", Stage.Play);
        await RunAsync(() => service.CleanupReviewedAsync(review, selected, operation!.Token), result =>
        {
            back();
            Add(content, Label($"Removed {result.FilesRemoved:N0} setup files and freed {SizeText(result.BytesRemoved)}."));
        }, error => ShowCleanupError(error, firstVisit, back), log: true);
    }

    private void ShowCleanupError(string error, bool firstVisit, Action back)
    {
        Page(Stage.Play, "Cleanup paused", "Review the remaining files to continue.");
        Add(content, Label(error));
        Primary("Review remaining files", async () => await ShowCleanupAsync(firstVisit));
        Button("Continue", back, cancel: true);
    }
}
