using Microsoft.Win32;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using SharpCompress.Archives;
using SharpCompress.Readers;

namespace OutboundModManager;

public partial class MainWindow : Window
{
    private const string GameExe = "Outbound.exe";
    private const string BepInExVersion = "6.0.0-be.755+3fab71a";
    private const string BepInExDownloadUrl = "https://builds.bepinex.dev/projects/bepinex_be/755/BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.755%2B3fab71a.zip";
    private readonly ObservableCollection<InstalledMod> _mods = [];
    private static readonly HashSet<string> SupportedArchiveExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".zip", ".7z", ".rar", ".tar", ".tgz", ".tbz", ".tbz2", ".txz",
        ".gz", ".gzip", ".bz2", ".bzip2", ".xz", ".lz", ".lzip", ".zst", ".zstd", ".arc", ".arj"
    };
    private string? _gamePath;

    private static string PreferencePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "OutboundModManager", "game-path.txt");

    private string StateFolder => Path.Combine(_gamePath!, "BepInEx", ".outbound-mod-manager");
    private string ManifestPath => Path.Combine(StateFolder, "installed-mods.json");

    public MainWindow()
    {
        InitializeComponent();
        ModsList.ItemsSource = _mods;
        Loaded += (_, _) => DetectGame();
    }

    private void DetectGame()
    {
        var saved = File.Exists(PreferencePath) ? File.ReadAllText(PreferencePath) : null;
        var candidates = new[]
        {
            saved,
            @"D:\SteamLibrary\steamapps\common\Outbound",
            @"C:\Program Files (x86)\Steam\steamapps\common\Outbound",
            @"C:\Program Files\Steam\steamapps\common\Outbound"
        };

        SetGamePath(candidates.FirstOrDefault(IsGameFolder));
    }

    private static bool IsGameFolder(string? path) => !string.IsNullOrWhiteSpace(path) && File.Exists(Path.Combine(path, GameExe));

    private void SetGamePath(string? path)
    {
        _gamePath = path;
        if (path is null)
        {
            GamePathText.Text = "Outbound was not found. Choose its installation folder.";
            BepInExStatusText.Text = "Game folder required";
            _mods.Clear();
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(PreferencePath)!);
        File.WriteAllText(PreferencePath, path);
        GamePathText.Text = path;
        RefreshStatus();
        LoadManifest();
    }

    private void RefreshStatus()
    {
        if (_gamePath is null) return;
        bool installed = Directory.Exists(Path.Combine(_gamePath, "BepInEx")) &&
                         (File.Exists(Path.Combine(_gamePath, "winhttp.dll")) || File.Exists(Path.Combine(_gamePath, "doorstop_config.ini")));
        BepInExStatusText.Text = installed ? "● BepInEx is installed" : "● BepInEx is not installed";
        BepInExStatusText.Foreground = installed
            ? new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(98, 216, 155))
            : new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 199, 100));
    }

    private void LoadManifest()
    {
        _mods.Clear();
        if (File.Exists(ManifestPath))
        {
            try
            {
                foreach (var mod in JsonSerializer.Deserialize<List<InstalledMod>>(File.ReadAllText(ManifestPath)) ?? [])
                    _mods.Add(mod);
            }
            catch (Exception ex) { SetStatus($"Could not read installed-mod list: {ex.Message}", true); }
        }
        RepairLegacyDisabledFolders();
        UpdateCount();
    }

    private void RepairLegacyDisabledFolders()
    {
        if (_gamePath is null) return;
        foreach (var mod in _mods)
        {
            string normal = Path.Combine(_gamePath, "BepInEx", "plugins", mod.Name);
            string legacy = Path.Combine(_gamePath, "BepInEx", "disabled", mod.Name);
            if (!Directory.Exists(normal) && Directory.Exists(legacy))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(normal)!);
                Directory.Move(legacy, normal);
            }
        }
    }

    private void SaveManifest()
    {
        Directory.CreateDirectory(StateFolder);
        File.WriteAllText(ManifestPath, JsonSerializer.Serialize(_mods, new JsonSerializerOptions { WriteIndented = true }));
        UpdateCount();
    }

    private void UpdateCount() => ModCountText.Text = $"{_mods.Count} mod{(_mods.Count == 1 ? "" : "s")}";

    private void ChooseFolder_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Choose the Outbound game folder", Multiselect = false };
        if (dialog.ShowDialog() == true)
        {
            if (!IsGameFolder(dialog.FolderName)) MessageBox.Show("That folder does not contain Outbound.exe.", "Outbound not found");
            else SetGamePath(dialog.FolderName);
        }
    }

    private async void InstallBepInEx_Click(object sender, RoutedEventArgs e)
    {
        if (!RequireGame()) return;
        InstallBepInExButton.IsEnabled = false;
        InstallBepInExButton.Content = "Downloading…";
        string tempZip = Path.Combine(Path.GetTempPath(), $"BepInEx-{Guid.NewGuid():N}.zip");
        try
        {
            SetStatus($"Downloading BepInEx {BepInExVersion} from the official build server…");
            using var client = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("OutboundModManager/0.1");
            using var response = await client.GetAsync(BepInExDownloadUrl, HttpCompletionOption.ResponseHeadersRead);
            response.EnsureSuccessStatusCode();
            await using (var input = await response.Content.ReadAsStreamAsync())
            await using (var output = File.Create(tempZip))
                await input.CopyToAsync(output);

            ValidateBepInExArchive(tempZip);
            string? backup = BackupExistingBepInEx();
            ExtractArchiveSafely(tempZip, _gamePath!, null, false);
            RefreshStatus();
            SetStatus(backup is null
                ? $"BepInEx {BepInExVersion} installed. Launch Outbound once to finish setup."
                : $"BepInEx {BepInExVersion} installed. Previous loader backed up to {Path.GetFileName(backup)}.");
        }
        catch (Exception ex) { ShowError("BepInEx could not be installed", ex); }
        finally
        {
            try { if (File.Exists(tempZip)) File.Delete(tempZip); } catch { }
            InstallBepInExButton.IsEnabled = true;
            InstallBepInExButton.Content = "Install BepInEx";
        }
    }

    private static void ValidateBepInExArchive(string zipPath)
    {
        using var archive = ZipFile.OpenRead(zipPath);
        bool hasLoader = archive.Entries.Any(e => e.FullName.Equals("winhttp.dll", StringComparison.OrdinalIgnoreCase));
        bool hasCore = archive.Entries.Any(e => e.FullName.Replace('\\', '/').StartsWith("BepInEx/core/", StringComparison.OrdinalIgnoreCase));
        bool hasConfig = archive.Entries.Any(e => e.FullName.Equals("doorstop_config.ini", StringComparison.OrdinalIgnoreCase));
        if (!hasLoader || !hasCore || !hasConfig)
            throw new InvalidDataException("The official download did not contain the expected Windows IL2CPP BepInEx files.");
    }

    private string? BackupExistingBepInEx()
    {
        string core = Path.Combine(_gamePath!, "BepInEx", "core");
        string loader = Path.Combine(_gamePath!, "winhttp.dll");
        if (!Directory.Exists(core) && !File.Exists(loader)) return null;

        string backupFolder = Path.Combine(_gamePath!, "BepInEx", ".outbound-mod-manager", "backups");
        Directory.CreateDirectory(backupFolder);
        string backupPath = Path.Combine(backupFolder, $"BepInEx-{DateTime.Now:yyyyMMdd-HHmmss}.zip");
        using var zip = ZipFile.Open(backupPath, ZipArchiveMode.Create);
        AddBackupFile(zip, Path.Combine(_gamePath!, "winhttp.dll"), "winhttp.dll");
        AddBackupFile(zip, Path.Combine(_gamePath!, "doorstop_config.ini"), "doorstop_config.ini");
        AddBackupFile(zip, Path.Combine(_gamePath!, ".doorstop_version"), ".doorstop_version");
        if (Directory.Exists(core))
            foreach (var file in Directory.EnumerateFiles(core, "*", SearchOption.AllDirectories))
                AddBackupFile(zip, file, Path.Combine("BepInEx", "core", Path.GetRelativePath(core, file)));
        return backupPath;
    }

    private static void AddBackupFile(ZipArchive zip, string file, string entryName)
    {
        if (File.Exists(file)) zip.CreateEntryFromFile(file, entryName, CompressionLevel.Fastest);
    }

    private void InstallMod_Click(object sender, RoutedEventArgs e)
    {
        if (!RequireGame()) return;
        var file = PickModFile("Choose a mod downloaded from Nexus Mods");
        if (file is null) return;
        if (Path.GetExtension(file).Equals(".dll", StringComparison.OrdinalIgnoreCase)) InstallDll(file);
        else InstallMod(file);
    }

    private void InstallDll(string dllPath)
    {
        if (!RequireGame()) return;
        try
        {
            string name = CleanName(Path.GetFileNameWithoutExtension(dllPath));
            var old = _mods.FirstOrDefault(m => string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase));
            if (old is not null) RemoveFiles(old, false);

            string destination = Path.Combine(_gamePath!, "BepInEx", "plugins", name);
            Directory.CreateDirectory(destination);
            string fileName = Path.GetFileName(dllPath);
            File.Copy(dllPath, Path.Combine(destination, fileName), true);

            if (old is not null) _mods.Remove(old);
            _mods.Add(new InstalledMod(name, fileName, DateTimeOffset.Now, [fileName]));
            SaveManifest();
            SetStatus($"Installed {name}.");
        }
        catch (Exception ex) { ShowError("The DLL could not be installed", ex); }
    }

    private void InstallMod(string zipPath)
    {
        if (!RequireGame()) return;
        try
        {
            using var archive = ArchiveFactory.OpenArchive(zipPath, new ReaderOptions());
            if (!archive.Entries.Any(e => !e.IsDirectory && (e.Key?.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ?? false)))
                throw new InvalidDataException("This archive does not contain a DLL, so it does not look like a BepInEx mod.");

            var name = DetermineModName(archive, zipPath);
            var old = _mods.FirstOrDefault(m => string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase));
            if (old is not null) RemoveFiles(old, false);

            var installedFiles = new List<string>();
            string destination = Path.Combine(_gamePath!, "BepInEx", "plugins", name);
            Directory.CreateDirectory(destination);
            ExtractModArchiveSafely(archive, destination, installedFiles);

            if (old is not null) _mods.Remove(old);
            _mods.Add(new InstalledMod(name, Path.GetFileName(zipPath), DateTimeOffset.Now, installedFiles));
            SaveManifest();
            SetStatus($"Installed {name} ({installedFiles.Count} files).", false);
        }
        catch (Exception ex) { ShowError("The mod could not be installed", ex); }
    }

    private static void ExtractModArchiveSafely(IArchive archive, string destination, List<string> installedFiles)
    {
        string root = Path.GetFullPath(destination) + Path.DirectorySeparatorChar;
        foreach (var entry in archive.Entries)
        {
            string relative = NormalizeModArchivePath(entry.Key ?? string.Empty);
            if (string.IsNullOrEmpty(relative)) continue;
            string target = Path.GetFullPath(Path.Combine(destination, relative));
            if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"Unsafe path found in archive: {entry.Key}");

            if (entry.IsDirectory) { Directory.CreateDirectory(target); continue; }
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            using var input = entry.OpenEntryStream();
            using var output = File.Create(target);
            input.CopyTo(output);
            installedFiles.Add(Path.GetRelativePath(destination, target));
        }
    }

    private static void ExtractArchiveSafely(string zipPath, string destination, List<string>? installedFiles, bool normalizeModLayout)
    {
        string root = Path.GetFullPath(destination) + Path.DirectorySeparatorChar;
        using var archive = ZipFile.OpenRead(zipPath);
        foreach (var entry in archive.Entries)
        {
            string relative = normalizeModLayout ? NormalizeModArchivePath(entry.FullName) : entry.FullName.Replace('/', Path.DirectorySeparatorChar);
            if (string.IsNullOrEmpty(relative)) continue;
            string target = Path.GetFullPath(Path.Combine(destination, relative));
            if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"Unsafe path found in ZIP: {entry.FullName}");

            if (string.IsNullOrEmpty(entry.Name)) { Directory.CreateDirectory(target); continue; }
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            entry.ExtractToFile(target, true);
            installedFiles?.Add(Path.GetRelativePath(destination, target));
        }
    }

    private static string NormalizeModArchivePath(string path)
    {
        var parts = path.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries).ToList();
        // Accept BepInEx/plugins/file.dll, wrapper/BepInEx/plugins/file.dll, and flat file.dll packages.
        int bepinexIndex = parts.FindIndex(p => p.Equals("BepInEx", StringComparison.OrdinalIgnoreCase));
        if (bepinexIndex > 0) parts.RemoveRange(0, bepinexIndex);
        else if (bepinexIndex < 0 && parts.Count > 1) parts.RemoveAt(0);
        if (parts.Count > 0 && parts[0].Equals("BepInEx", StringComparison.OrdinalIgnoreCase))
        {
            parts.RemoveAt(0);
            if (parts.Count > 0 && parts[0].Equals("plugins", StringComparison.OrdinalIgnoreCase)) parts.RemoveAt(0);
        }
        return Path.Combine(parts.ToArray());
    }

    private void Uninstall_Click(object sender, RoutedEventArgs e)
    {
        if (ModsList.SelectedItem is not InstalledMod mod) return;
        if (MessageBox.Show($"Uninstall {mod.Name}?", "Confirm uninstall", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try
        {
            RemoveFiles(mod, true);
            _mods.Remove(mod);
            SaveManifest();
            SetStatus($"Uninstalled {mod.Name}.");
        }
        catch (Exception ex) { ShowError("The mod could not be uninstalled", ex); }
    }

    private void ToggleMod_Click(object sender, RoutedEventArgs e)
    {
        if (ModsList.SelectedItem is not InstalledMod mod || !RequireGame()) return;
        try
        {
            bool enabling = !mod.IsEnabled;
            string folder = GetModFolder(mod);
            if (!Directory.Exists(folder))
                throw new DirectoryNotFoundException($"The managed mod folder could not be found: {folder}");

            var changes = enabling
                ? Directory.EnumerateFiles(folder, "*.dlldisable", SearchOption.AllDirectories)
                    .Select(file => (Source: file, Destination: file[..^"disable".Length])).ToList()
                : Directory.EnumerateFiles(folder, "*.dll", SearchOption.AllDirectories)
                    .Select(file => (Source: file, Destination: file + "disable")).ToList();

            if (changes.Count == 0)
                throw new InvalidOperationException(enabling
                    ? "No disabled DLL files were found for this mod."
                    : "No DLL files were found for this mod.");
            if (changes.Any(change => File.Exists(change.Destination)))
                throw new IOException("A destination file already exists, so the mod could not be safely renamed.");

            foreach (var change in changes) File.Move(change.Source, change.Destination);
            int index = _mods.IndexOf(mod);
            var updated = mod with { Enabled = enabling };
            _mods[index] = updated;
            SaveManifest();
            ModsList.SelectedItem = updated;
            UpdateSelectionButtons(updated);
            SetStatus($"{updated.DisplayName} is now {(enabling ? "enabled" : "disabled")}.");
        }
        catch (Exception ex) { ShowError("The mod state could not be changed", ex); }
    }

    private void RemoveFiles(InstalledMod mod, bool removeFolder)
    {
        string root = GetModFolder(mod);
        foreach (var relative in mod.Files)
        {
            string file = Path.GetFullPath(Path.Combine(root, relative));
            if (!file.StartsWith(Path.GetFullPath(root) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) continue;
            if (File.Exists(file)) File.Delete(file);
            string disabledFile = file.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ? file + "disable" : file;
            if (!disabledFile.Equals(file, StringComparison.OrdinalIgnoreCase) && File.Exists(disabledFile)) File.Delete(disabledFile);
        }
        if (removeFolder && Directory.Exists(root) && !Directory.EnumerateFileSystemEntries(root).Any()) Directory.Delete(root, true);
    }

    private string GetModFolder(InstalledMod mod) =>
        Path.Combine(_gamePath!, "BepInEx", "plugins", mod.Name);

    private static string CleanName(string name)
    {
        foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        return name.Trim();
    }

    private static string DetermineModName(IArchive archive, string archivePath)
    {
        string archiveName = Path.GetFileNameWithoutExtension(archivePath);
        string simplifiedArchiveName = SimplifyNexusName(archiveName);
        string comparableArchive = ToComparableName(simplifiedArchiveName);

        var dllNames = archive.Entries
            .Where(e => !e.IsDirectory && (e.Key?.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ?? false))
            .Select(e => Path.GetFileNameWithoutExtension((e.Key ?? string.Empty).Replace('/', Path.DirectorySeparatorChar)))
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        string? bestDll = dllNames
            .Select(name => new { Name = name, Score = NameSimilarity(ToComparableName(name), comparableArchive) })
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.Name.Length)
            .FirstOrDefault()?.Name;

        // Require a meaningful match so dependency DLLs do not accidentally become the mod name.
        if (bestDll is not null && NameSimilarity(ToComparableName(bestDll), comparableArchive) >= 4)
            return CleanName(bestDll);

        return CleanName(simplifiedArchiveName);
    }

    internal static string SimplifyNexusName(string name)
    {
        // Nexus appends a long file timestamp/identifier to downloads.
        name = Regex.Replace(name, @"[-_ ]\d{7,}$", string.Empty);
        // Common format: ModName-version-modId-fileId, after the long identifier is removed.
        var match = Regex.Match(name, @"^(?<title>.+?)(?:[-_ ]+[vV]?\d+(?:[._-]\d+){1,3})[-_ ]+\d+(?:[-_ ]+\d+)?$");
        return match.Success ? match.Groups["title"].Value.Trim(' ', '-', '_') : name.Trim(' ', '-', '_');
    }

    private static string ToComparableName(string value) => new(value.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    private static int NameSimilarity(string left, string right)
    {
        int length = Math.Min(left.Length, right.Length);
        int common = 0;
        while (common < length && left[common] == right[common]) common++;
        if (left.Contains(right, StringComparison.OrdinalIgnoreCase) || right.Contains(left, StringComparison.OrdinalIgnoreCase))
            common = Math.Min(left.Length, right.Length);
        return common;
    }

    private string? PickModFile(string title)
    {
        var dialog = new OpenFileDialog
        {
            Title = title,
            Filter = "Supported mod files|*.dll;*.zip;*.7z;*.rar;*.tar;*.tgz;*.tbz;*.tbz2;*.txz;*.gz;*.gzip;*.bz2;*.bzip2;*.xz;*.lz;*.lzip;*.zst;*.zstd;*.arc;*.arj|BepInEx plugins (*.dll)|*.dll|All files (*.*)|*.*",
            Multiselect = false
        };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    private void Window_DragOver(object sender, DragEventArgs e) => e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
    private void Window_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] files)
        {
            var modFile = files.FirstOrDefault(IsSupportedModFile);
            if (modFile is null) SetStatus("Drop a mod DLL or supported compressed archive.", true);
            else if (Path.GetExtension(modFile).Equals(".dll", StringComparison.OrdinalIgnoreCase)) InstallDll(modFile);
            else InstallMod(modFile);
        }
    }

    private static bool IsSupportedModFile(string path) =>
        File.Exists(path) && (Path.GetExtension(path).Equals(".dll", StringComparison.OrdinalIgnoreCase) || IsSupportedModArchive(path));

    private static bool IsSupportedModArchive(string path)
    {
        return File.Exists(path) && SupportedArchiveExtensions.Contains(Path.GetExtension(path));
    }

    private void LaunchGame_Click(object sender, RoutedEventArgs e) { if (RequireGame()) Start(Path.Combine(_gamePath!, GameExe)); }
    private void OpenGameFolder_Click(object sender, RoutedEventArgs e) { if (RequireGame()) Start(_gamePath!); }
    private void OpenModsFolder_Click(object sender, RoutedEventArgs e) { if (RequireGame()) { var p = Path.Combine(_gamePath!, "BepInEx", "plugins"); Directory.CreateDirectory(p); Start(p); } }
    private void OpenLog_Click(object sender, RoutedEventArgs e)
    {
        if (!RequireGame()) return;
        var log = new[] { "LogOutput.log", "LogOutput.txt" }.Select(n => Path.Combine(_gamePath!, "BepInEx", n)).FirstOrDefault(File.Exists);
        if (log is null) SetStatus("No BepInEx log exists yet. Launch the game once first.", true); else Start(log);
    }

    private static void Start(string path) => Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    private bool RequireGame() { if (_gamePath is not null) return true; SetStatus("Choose the Outbound game folder first.", true); return false; }
    private void ModsList_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateSelectionButtons(ModsList.SelectedItem as InstalledMod);
    private void UpdateSelectionButtons(InstalledMod? mod)
    {
        UninstallButton.IsEnabled = mod is not null;
        ToggleModButton.IsEnabled = mod is not null;
        ToggleModButton.Content = mod?.IsEnabled == false ? "Enable" : "Disable";
    }
    private void SetStatus(string message, bool error = false) { StatusText.Text = message; StatusText.Foreground = new System.Windows.Media.SolidColorBrush(error ? System.Windows.Media.Color.FromRgb(255, 120, 120) : System.Windows.Media.Color.FromRgb(154, 166, 181)); }
    private void ShowError(string title, Exception ex) { SetStatus(ex.Message, true); MessageBox.Show(ex.Message, title, MessageBoxButton.OK, MessageBoxImage.Error); }
}

public record InstalledMod(string Name, string SourceArchive, DateTimeOffset InstalledAt, List<string> Files, bool? Enabled = null)
{
    [JsonIgnore]
    public bool IsEnabled => Enabled != false;
    [JsonIgnore]
    public string DisplayName => MainWindow.SimplifyNexusName(Name);
    [JsonIgnore]
    public string Detail => $"{Files.Count} files · installed {InstalledAt.LocalDateTime:g}";
    [JsonIgnore]
    public string StatusLabel => IsEnabled ? "Enabled" : "Disabled";
    [JsonIgnore]
    public System.Windows.Media.Brush StatusBrush => new System.Windows.Media.SolidColorBrush(IsEnabled
        ? System.Windows.Media.Color.FromRgb(98, 216, 155)
        : System.Windows.Media.Color.FromRgb(154, 166, 181));
}
