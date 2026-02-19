namespace CustomAetheria;

public class TxtFileWatcher
{
    private FileSystemWatcher _contentWatcher;

    public TxtFileWatcher(string directoryToWatch)
    {
        Directory.CreateDirectory(directoryToWatch);
        _contentWatcher = new FileSystemWatcher
        {
            Path = directoryToWatch,
            Filter = "aetheria.json", // Only watch our aetheria.json file
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName
        };

        _contentWatcher.Changed += OnFileChanged;
        _contentWatcher.EnableRaisingEvents = true;
    }

    private void OnFileChanged(object sender, FileSystemEventArgs e)
        => PatchClass.ReloadAetheria();

    public void Dispose() => _contentWatcher.Dispose();
}
