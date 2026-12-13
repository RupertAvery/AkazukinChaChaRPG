using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json;
using AkazukinChaChaExplorer.Core;
using AkazukinChaChaExplorer.Graphics;

namespace AkazukinChaChaExplorer.ViewModels;

public abstract class Observable : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(name);
        return true;
    }
}

/// <summary>Preview and editing options shown in the View menu and toolbar.</summary>
public sealed class ExplorerOptions : Observable
{
    private bool useFixedFont;
    private bool showJapanesePreview;
    private bool autoWrap = true;
    private int previewZoom = 2;

    public bool UseFixedFont { get => useFixedFont; set => Set(ref useFixedFont, value); }
    public bool ShowJapanesePreview { get => showJapanesePreview; set => Set(ref showJapanesePreview, value); }
    public bool AutoWrap { get => autoWrap; set => Set(ref autoWrap, value); }
    public int PreviewZoom { get => previewZoom; set => Set(ref previewZoom, Math.Clamp(value, 1, 4)); }
}

public sealed class AppSettings
{
    public string? LastRom { get; set; }
    public string? LastTranslation { get; set; }
    public bool UseFixedFont { get; set; }
    public bool ShowJapanesePreview { get; set; }
    public bool AutoWrap { get; set; } = true;
    public int PreviewZoom { get; set; } = 2;

    private static string FilePath => System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AkazukinChaChaExplorer", "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), Json.FileOptions) ?? new();
        }
        catch (Exception) { /* ignore a broken settings file */ }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Json.FileOptions));
        }
        catch (Exception) { /* settings are a convenience */ }
    }
}

/// <summary>The loaded ROM and everything derived from it.</summary>
public sealed class AppState : Observable
{
    public static AppState Current { get; } = new();

    public ExplorerOptions Options { get; } = new();
    public AppSettings Settings { get; private set; } = new();
    public ExplorerConfig Config { get; private set; } = new();
    public RomImage? Rom { get; private set; }
    public CharTable? Table { get; private set; }
    public ScriptDatabase? Script { get; private set; }
    public HackedEncoder? Encoder { get; private set; }
    public JapaneseFont? JapaneseFont { get; private set; }
    public EnglishFont? EnglishVariable { get; private set; }
    public EnglishFont? EnglishFixed { get; private set; }
    public DialogRenderer? Dialog { get; private set; }
    public MapRenderer? Maps { get; private set; }
    public List<string> LoadWarnings { get; } = new();

    private TranslationProject translation = new();
    public TranslationProject Translation
    {
        get => translation;
        set { translation = value; OnPropertyChanged(); }
    }

    /// <summary>The layout strategy of the current translation (or the configured default).</summary>
    public LayoutStrategyConfig LayoutStrategy => Config.Layout.Get(Translation.LayoutStrategy);

    private AppState()
    {
        Options.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ExplorerOptions.UseFixedFont)) ApplyFont();
            Settings.UseFixedFont = Options.UseFixedFont;
            Settings.ShowJapanesePreview = Options.ShowJapanesePreview;
            Settings.AutoWrap = Options.AutoWrap;
            Settings.PreviewZoom = Options.PreviewZoom;
        };
    }

    public void LoadConfig(string path)
    {
        Config = ExplorerConfig.Load(path);
        Settings = AppSettings.Load();
        Options.UseFixedFont = Settings.UseFixedFont;
        Options.ShowJapanesePreview = Settings.ShowJapanesePreview;
        Options.AutoWrap = Settings.AutoWrap;
        Options.PreviewZoom = Settings.PreviewZoom;
    }

    /// <summary>The ROM to open at start-up: the last one used, else a default name found near the program.</summary>
    public string? FindStartupRom()
    {
        if (!string.IsNullOrEmpty(Settings.LastRom) && File.Exists(Settings.LastRom)) return Settings.LastRom;
        foreach (var name in Config.Rom.DefaultFiles)
        {
            var p = Config.ResolvePath(name);
            if (p != null) return p;
        }
        return null;
    }

    public void LoadRom(string path)
    {
        LoadWarnings.Clear();
        var rom = RomImage.Load(path, Config.Rom);
        var tablePath = Config.ResolvePath(Config.Table.File)
                        ?? throw new FileNotFoundException($"Character table '{Config.Table.File}' not found (see Config/explorer.json).");
        var table = CharTable.Load(tablePath, Config.Table.Fixes);
        var script = new ScriptDatabase(rom, Config.Script, table);
        LoadWarnings.AddRange(script.Warnings);

        Rom = rom;
        Table = table;
        Script = script;
        Encoder = new HackedEncoder(Config);
        JapaneseFont = new JapaneseFont(rom, Config.JapaneseFont);
        EnglishVariable = TryFont(Config.EnglishFont.VariableWidthFile, true);
        EnglishFixed = TryFont(Config.EnglishFont.FixedWidthFile, false);
        Dialog = new DialogRenderer(Config, rom, JapaneseFont, table);
        Maps = new MapRenderer(rom, Config.Maps, Config.Rom);
        ApplyFont();
        Settings.LastRom = path;
        OnPropertyChanged(nameof(Rom));
    }

    private EnglishFont? TryFont(string file, bool variable)
    {
        var p = Config.ResolvePath(file);
        if (p == null)
        {
            LoadWarnings.Add($"English font '{file}' not found; English preview is off.");
            return null;
        }
        return new EnglishFont(p, Config.EnglishFont, variable);
    }

    private void ApplyFont()
    {
        if (Dialog == null) return;
        Dialog.English = Options.UseFixedFont ? EnglishFixed ?? EnglishVariable : EnglishVariable ?? EnglishFixed;
    }

    public void SaveSettings() => Settings.Save();
}
