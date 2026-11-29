namespace GameInstaller.WinForms;

public sealed partial class InstallerForm
{
    private string? pendingImportFile;

    private void ShowInstalledContent()
    {
        Page(Stage.Play, "Installed content");
        foreach (InstallerComponent component in definition.Components.Where(item =>
            status?.InstalledComponents.Contains(item.Id, StringComparer.OrdinalIgnoreCase) == true))
        {
            Add(content, InstallerText.Heading(component.Name));
            if (component.Description is { Length: > 0 } description)
                Add(content, Label(description));
        }
        Button("Back", ShowPlay, primary: true, cancel: true);
    }

    private void ShowAvailableContent()
    {
        pendingImportFile = null;
        Page(Stage.Play, "Optional content", "Add content to your current installation.");
        foreach (InstallerComponent component in definition.Components)
        {
            if (status?.InstalledComponents.Contains(component.Id, StringComparer.OrdinalIgnoreCase) == true)
                Add(content, Label(component.Name + " · Installed"));
            else
                Link("Add " + component.Name, async () =>
                {
                    BeginAddingContent([component.Id]);
                    await PreviewAsync();
                });
        }
        if (definition.Components.Any(component => component.ImportAssetId is not null))
            Link("Add a downloaded pack…", ShowLocalContentPicker);
        Link("Customize optional content", () =>
        {
            BeginAddingContent(status?.InstalledComponents ?? []);
            ShowSelection();
        });
        Button("Back", ShowPlay, cancel: true);
    }

    private void BeginAddingContent(IEnumerable<string> components)
    {
        pendingImportFile = null;
        resuming = false;
        intent = InstallIntent.AddComponents;
        custom = true;
        SetSelection(components);
    }

    private void ShowLocalContentPicker()
    {
        Page(Stage.Play, "Choose an optional pack", "Select a downloaded pack for this product.");
        Add(content, new InstallerPathPicker(localAssetDirectory ?? options.ManualFileDirectory, folders: false,
            file => _ = PreviewLocalContentAsync(file), ShowAvailableContent));
    }

    private async Task PreviewLocalContentAsync(string file)
    {
        BeginAddingContent([]);
        pendingImportFile = file;
        localAssetDirectory = Path.GetDirectoryName(file);
        agreed = false;
        Page(Stage.Review, "Checking the local pack", "Setup verifies the file before preparing your review.");
        Button("Stop setup", CancelOperation, cancel: true);
        await RunAsync(() => service.PreviewImportAsync(file, sourceFolder, operation!.Token), ShowReview, error =>
        {
            ShowLocalContentPicker();
            Add(content, Label(error));
        });
    }
}
