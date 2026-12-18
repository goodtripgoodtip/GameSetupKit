namespace GameInstaller;

public sealed partial class InstallerService
{
    private FileChanges? BeginFileChanges(InstallerEvents events, bool hadLock)
    {
        try { return logger?.LocalLog is { } log ? new FileChanges(this, log, events, hadLock) : null; }
        catch (Exception error)
        {
            events.Log("Files", "Could not start the installation file list: " + error.Message, InstallerLogLevel.Warning);
            return null;
        }
    }

    private sealed class FileChanges : IDisposable
    {
        private readonly record struct Stamp(bool Folder, long Length, DateTime Created, DateTime Written, FileAttributes Attributes);

        private readonly InstallerService service;
        private readonly InstallerLog log;
        private readonly InstallerEvents events;
        private readonly HashSet<string> incomplete = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Stamp> before;

        internal FileChanges(InstallerService service, InstallerLog log, InstallerEvents events, bool hadLock)
        {
            this.service = service;
            this.log = log;
            this.events = events;
            before = Capture();
            foreach (string path in log.NewFolders)
                before.Remove(path);
            before.Remove(log.Path);
            if (!hadLock)
                before.Remove(Path.Combine(service.store.Root, "operation.lock"));
        }

        private Dictionary<string, Stamp> Capture()
        {
            var snapshot = new Dictionary<string, Stamp>(StringComparer.OrdinalIgnoreCase);
            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            InstallStore store = service.store;
            void Read(FileSystemInfo item, bool recursive)
            {
                string path = item.FullName;
                try
                {
                    FileAttributes attributes = item.Attributes;
                    if (attributes == (FileAttributes)(-1))
                    {
                        File.GetAttributes(path);
                        item.Refresh();
                        attributes = item.Attributes;
                    }
                    if ((attributes & FileAttributes.ReparsePoint) != 0)
                    {
                        incomplete.Add(path);
                        return;
                    }
                    bool folder = item is DirectoryInfo;
                    snapshot[path] = new Stamp(folder, item is FileInfo file ? file.Length : 0,
                        item.CreationTimeUtc, item.LastWriteTimeUtc, attributes);
                    if (recursive && item is DirectoryInfo directory && visited.Add(path))
                        foreach (var child in directory.EnumerateFileSystemInfos())
                            Read(child, true);
                }
                catch (FileNotFoundException) { }
                catch (DirectoryNotFoundException) { }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                {
                    incomplete.Add(path);
                }
            }

            void Include(string path, bool folder = false, bool tree = false)
            {
                try
                {
                    InstallFiles.CheckNoLinks(path);
                    Read(folder ? new DirectoryInfo(path) : new FileInfo(path), tree);
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
                {
                    incomplete.Add(path);
                }
            }

            Include(service.productDirectory, true);
            Include(store.Root, true);
            Include(store.Runtime, true);
            Include(service.LogDirectory, true);
            Include(log.Path);
            foreach (var dir in log.NewFolders)
                Include(dir, true);
            foreach (var folder in new[] { store.Installs, store.Staging, store.Cache, store.Prepared, store.Data,
                Path.Combine(store.Root, "Agreements") })
                Include(folder, true, true);
            foreach (string name in new[] { ".gameinstaller-owner.json", "operation.lock", "state.json", "running.json",
                "runtime.json", "windows.json", "Settings.json", "setup-session.json", "prepared-package.json" })
                Include(Path.Combine(store.Root, name));
            Include(Path.Combine(store.Runtime, "owner.json"));
            if (service.platform is WindowsInstallerPlatform && service.definition.Managed is { } managed)
            {
                var registration = service.Registration(managed.DefaultShortcuts);
                foreach (string path in WindowsInstallerPlatform.InstalledFiles(registration))
                    Include(path);
            }
            return snapshot;
        }

        public void Dispose()
        {
            try
            {
                var after = Capture();
                var changes = new List<(string Path, string Action, bool Folder)>();
                foreach (var path in before.Keys.Union(after.Keys, StringComparer.OrdinalIgnoreCase))
                {
                    bool existed = before.TryGetValue(path, out var old);
                    bool exists = after.TryGetValue(path, out var current);
                    if (existed && exists && old == current)
                        continue;
                    if (incomplete.Any(folder => path.Equals(folder, StringComparison.OrdinalIgnoreCase) || InstallFiles.IsInside(path, folder)))
                        continue;
                    if (existed && (!exists || old.Folder != current.Folder))
                        changes.Add((path, "Removed", old.Folder));
                    if (exists)
                        changes.Add((path, !existed || old.Folder != current.Folder ? "Created" : "Modified", current.Folder));
                }

                var foldersListed = changes.Where(item => item.Folder).Select(item => item.Path)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
                foreach (var file in changes.Where(item => !item.Folder).ToArray())
                {
                    string? parent = Path.GetDirectoryName(file.Path);
                    if (parent is not null && foldersListed.Add(parent))
                        changes.Add((parent, "Contents changed in", true));
                }
                int folders = changes.Count(item => item.Folder);
                string summary = $"Installation changes: {changes.Count - folders} files, {folders} folders.";
                if (incomplete.Count > 0)
                    summary += $" Partial list: {incomplete.Count} paths could not be inspected.";
                events.Log("Files", summary, incomplete.Count > 0 ? InstallerLogLevel.Warning : InstallerLogLevel.Info);
                log.WriteInventory(changes.OrderBy(item => item.Action).ThenByDescending(item => item.Folder)
                    .ThenBy(item => item.Path, StringComparer.OrdinalIgnoreCase)
                    .Select(item => $"{item.Action} {(item.Folder ? "folder" : "file")} | {item.Path}")
                    .Concat(incomplete.Order(StringComparer.OrdinalIgnoreCase).Select(path => "Not inspected | " + path)));
            }
            catch (Exception error)
            {
                events.Log("Files", "Could not finish the installation file list: " + error.Message, InstallerLogLevel.Warning);
            }
        }
    }
}
