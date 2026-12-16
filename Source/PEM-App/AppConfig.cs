using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using CodKbmBridge.Models;
using CodKbmBridge.Services;

namespace CodKbmBridge;

public enum CloseAction { MinimizeToTray, Exit }

public sealed class AppConfig
{
    // 2 = v0.1.3 (macros in their own folder, movement angles). Missing in older files.
    public const int CurrentVersion = 2;
    public int ConfigVersion { get; set; }

    // Mouse that drives the aim. The hardware id is its type (two receivers of one model
    // share it); the instance id is the exact Windows device (see Services.MouseProbe);
    // the device number is the Interception number it had last, which can change after a
    // restart. The name is shown while the mouse is not connected.
    public string? SelectedMouseHwid { get; set; }
    public string? SelectedMouseInstance { get; set; }
    public string? SelectedMouseName { get; set; }
    public int SelectedMouseDevice { get; set; }

    // Toggle (arm/disarm) key. HOME by default — scan code 0x47 with E0 extended flag.
    public ushort ToggleScanCode    { get; set; } = 0x47;
    public bool   ToggleIsExtended  { get; set; } = true;

    // A short tone when P.E.M arms (rising) or disarms (falling), so the state is
    // known without looking at the window.
    public bool ArmSound { get; set; } = true;

    // Response curves saved by name; any profile can load them (Aim page).
    public List<SavedCurve> SavedCurves { get; set; } = new();

    // How often the virtual controller is updated. 0 = follow the mouse polling rate (max 1000).
    public int OutputRateHz { get; set; } = 0;

    // The mouse's polling rate as set in its own software. 0 = measure it.
    public int MousePollingHz { get; set; } = 0;

    // While armed: keys and mouse buttons with no bind and no macro still work as
    // normal keyboard / mouse input instead of being blocked.
    public bool PassUnboundKeys { get; set; } = false;

    // P.E.M "on" = drivers open, toggle key works. Off = everything released, P.E.M idle.
    public bool ActivateOnStart { get; set; } = true;

    public CloseAction CloseAction { get; set; } = CloseAction.MinimizeToTray;
    public bool TrayNoticeOnClose { get; set; } = true;

    // Profile loaded when P.E.M starts. null = the profile used last time.
    public string? DefaultProfileName { get; set; }

    // Macro files live here. null = C:\ProgramData\PEM\Macros.
    public string? MacroFolder { get; set; }
    public bool DefaultMacrosAdded { get; set; }
    // Newest DefaultMacros.Version already added (0 with DefaultMacrosAdded = version 1).
    public int DefaultMacrosVersion { get; set; }

    public bool DebugMode { get; set; } = false;

    // UI language: "en" or "pt-BR". null until first start (then installer choice / Windows language).
    public string? Language { get; set; }

    // Last language the installer wrote (pem.lang). A new install with another
    // language replaces the in-app choice once.
    public string? InstallerLanguageSeen { get; set; }

    public bool StartMinimizedToTray { get; set; } = false;
    public bool TrayHintShown { get; set; } = false;

    // Saved one file per profile in ProfileFolder.Path. config.json lists them only if those
    // files could not be written, and profiles in it are read once (from v0.1.6 and older).
    public List<Profile> Profiles { get; set; } = new();
    public string ActiveProfileName { get; set; } = "Call of Duty (default)";

    public static string Folder
    {
        get
        {
            var exeDir = AppContext.BaseDirectory;
            if (File.Exists(System.IO.Path.Combine(exeDir, "portable.flag"))) return exeDir;
            return System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PEM");
        }
    }

    public static string Path => System.IO.Path.Combine(Folder, "config.json");

    // Set when config.json existed but could not be read; the app keeps a copy and warns.
    public static string? LoadError { get; private set; }

    public static AppConfig LoadOrDefault()
    {
        AppConfig? cfg = null;
        bool existed = File.Exists(Path);
        try
        {
            if (existed)
                cfg = JsonSerializer.Deserialize<AppConfig>(File.ReadAllText(Path), JsonOptions);
        }
        catch (Exception ex)
        {
            LoadError = ex.Message;
            try { File.Copy(Path, Path + ".broken", overwrite: true); } catch { }
        }

        if (cfg is null)
        {
            cfg = new AppConfig();
            if (!existed) cfg.ConfigVersion = CurrentVersion;   // fresh install: nothing to migrate
        }
        AddFolderProfiles(cfg);
        Migrate(cfg);
        EnsureInvariants(cfg);
        ApplyLanguageDefaults(cfg);
        if (cfg.DefaultProfileName is { } def && cfg.Profiles.Any(p => p.Name == def))
            cfg.ActiveProfileName = def;
        return cfg;
    }

    // For the JSON editor: parses and repairs a config the same way loading does. Throws on invalid JSON.
    // readProfileFolder: also read the profile folder, as when P.E.M starts (reload from disk).
    public static AppConfig FromJson(string json, bool readProfileFolder = false)
    {
        var cfg = JsonSerializer.Deserialize<AppConfig>(json, JsonOptions)
                  ?? throw new InvalidDataException("empty");
        if (readProfileFolder) AddFolderProfiles(cfg);
        Migrate(cfg);
        EnsureInvariants(cfg);
        cfg.Language = LocalizationService.Normalize(cfg.Language);
        return cfg;
    }

    public string ToJson()
    {
        EnsureInvariants(this);
        return JsonSerializer.Serialize(this, JsonOptions);
    }

    // Replaces every setting with the other config's (JSON editor "Apply").
    public void CopyFrom(AppConfig other)
    {
        foreach (var prop in typeof(AppConfig).GetProperties())
            if (prop.CanRead && prop.CanWrite && prop.GetIndexParameters().Length == 0)
                prop.SetValue(this, prop.GetValue(other));
    }

    public void Save()
    {
        try
        {
            EnsureInvariants(this);
            Directory.CreateDirectory(Folder);
            // Profile files first: config.json drops the profiles only once they are on disk.
            bool profilesSaved = ProfileFolder.Write(Profiles);
            var node = JsonSerializer.SerializeToNode(this, JsonOptions)!.AsObject();
            if (profilesSaved) node.Remove(nameof(Profiles));
            var tmp = Path + ".tmp";
            File.WriteAllText(tmp, node.ToJsonString(JsonOptions));
            File.Move(tmp, Path, overwrite: true);
        }
        catch { }
    }

    // The profile folder's profiles, then any in config.json with a name not taken
    // (written before v0.1.7, or kept there because the folder could not be written).
    private static void AddFolderProfiles(AppConfig cfg)
    {
        var merged = ProfileFolder.Read();
        foreach (var p in cfg.Profiles ?? new List<Profile>())
            if (p is not null && !merged.Any(x => string.Equals(x.Name, p.Name, StringComparison.OrdinalIgnoreCase)))
                merged.Add(p);
        cfg.Profiles = merged;
    }

    public Profile ActiveProfile =>
        Profiles.FirstOrDefault(p => p.Name == ActiveProfileName) ?? Profiles.First();

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() },   // also reads v0.1.1 numeric enums
    };

    private static void ApplyLanguageDefaults(AppConfig cfg)
    {
        var installer = LocalizationService.ReadInstallerLanguage();
        if (installer is not null && installer != cfg.InstallerLanguageSeen)
        {
            cfg.Language = installer;
            cfg.InstallerLanguageSeen = installer;
        }
        cfg.Language = LocalizationService.Normalize(cfg.Language ?? LocalizationService.InstallerOrSystemDefault());
    }

    // v0.1.1 -> v0.1.2: game actions become controller inputs, sensitivity becomes X/Y,
    // curve points become objects, ranks become per-input list positions.
    public static void Migrate(AppConfig cfg)
    {
        cfg.Profiles ??= new List<Profile>();
        foreach (var p in cfg.Profiles)
        {
            Migrate(p);
        }

        if (cfg.ConfigVersion < 2)
        {
            // v0.1.2 "double movement" sent movement keys to the game as keyboard keys too.
            // In v0.1.3 it means custom movement angles, so old profiles start with it off.
            foreach (var p in cfg.Profiles) p.DoubleMovement = false;
            cfg.ConfigVersion = CurrentVersion;
        }
    }

    public static void Migrate(Profile p)
    {
        if (p.HipSensitivity is double hip)
        {
            double s = Mapping.SensitivityScale.Clean(hip / Mapping.AimMath.SensitivityUnit);
            p.SensitivityX = s;
            p.SensitivityY = s;
        }
        p.HipSensitivity = null;
        p.AdsSensitivity = null;

        if (p.CircularClamp is bool circ) p.DeadzoneShape = circ ? DeadzoneShape.Circular : DeadzoneShape.Square;
        p.CircularClamp = null;

        p.LookCurve ??= new Curve();
        p.LookCurve.Commit();          // resets the empty "{}" points v0.1.1 wrote

        bool legacy = p.Binds.Any(b => b.Control == PadControl.None && b.Action != PadAction.None);
        foreach (var b in p.Binds)
        {
            if (b.Control == PadControl.None && b.Action != PadAction.None)
                b.Control = PadControls.FromLegacy(b.Action);
            b.Action = PadAction.None;
            if (b.Mode == BindMode.Turbo) b.Mode = BindMode.RapidFire;
            if (b.AlsoPress == b.Control || PadControls.IsMacro(b.AlsoPress) || !Enum.IsDefined(b.AlsoPress))
                b.AlsoPress = PadControl.None;
            b.Trigger ??= new InputTrigger();
            b.Trigger.Modifiers ??= new List<ushort>();
        }
        p.Binds.RemoveAll(b => b.Control == PadControl.None);
        if (legacy) RenumberRanks(p);

        if (p.Macros is { Count: 0 }) p.Macros = null;
        if (p.Macros is not null)
            foreach (var m in p.Macros) MacroRules.Normalize(m);
    }

    // Keeps each controller input's list numbered 0..n-1 in its current order.
    public static void RenumberRanks(Profile p)
    {
        foreach (var g in p.Binds.GroupBy(b => b.Control))
        {
            int r = 0;
            foreach (var b in g.OrderBy(b => b.Rank).ToList()) b.Rank = r++;
        }
    }

    private static void EnsureInvariants(AppConfig cfg)
    {
        cfg.Profiles ??= new List<Profile>();
        if (cfg.Profiles.Count == 0)
            cfg.Profiles.Add(DefaultProfile.BuildCod());
        foreach (var p in cfg.Profiles)
        {
            p.SensitivityX = Mapping.SensitivityScale.Clean(p.SensitivityX);
            p.SensitivityY = Mapping.SensitivityScale.Clean(p.SensitivityY);
            p.MouseDpi     = Mapping.SensitivityScale.CleanDpi(p.MouseDpi);
            p.DeadzoneMin  = Clean(p.DeadzoneMin, 0, 0.9, 0.14);
            p.DeadzoneMax  = Clean(p.DeadzoneMax, 0.1, 1, 1);
            p.AccumulatorDecayHz = Clean(p.AccumulatorDecayHz, 1, 120, 35);
            p.MoveForwardDiagonalDeg = Clean(p.MoveForwardDiagonalDeg, 1, 89, 65);
            p.MoveStrafeDeg          = Clean(p.MoveStrafeDeg, 1, 179, 90);
            p.MoveBackDiagonalDeg    = Clean(p.MoveBackDiagonalDeg, 91, 179, 135);
            p.MoveTiltPercent        = Clean(p.MoveTiltPercent, 10, 100, 100);
            p.CurveExponent          = Clean(p.CurveExponent, 0.2, 5, 2);
            if (!Enum.IsDefined(p.CurvePreset)) p.CurvePreset = CurvePreset.Custom;
            p.Binds ??= new List<Bind>();
            p.LookCurve ??= new Curve();
            if (string.IsNullOrWhiteSpace(p.Name)) p.Name = "Profile";
        }
        if (!cfg.Profiles.Any(p => p.Name == cfg.ActiveProfileName))
            cfg.ActiveProfileName = cfg.Profiles[0].Name;
        if (cfg.DefaultProfileName is not null && !cfg.Profiles.Any(p => p.Name == cfg.DefaultProfileName))
            cfg.DefaultProfileName = null;
        cfg.SavedCurves = SavedCurve.Clean(cfg.SavedCurves);
        cfg.OutputRateHz = cfg.OutputRateHz <= 0 ? 0 : Math.Clamp(cfg.OutputRateHz, 60, 2000);
        cfg.MousePollingHz = cfg.MousePollingHz <= 0 ? 0 : Math.Clamp(cfg.MousePollingHz, 125, 8000);
        if (!Enum.IsDefined(cfg.CloseAction)) cfg.CloseAction = CloseAction.MinimizeToTray;
        if (cfg.SelectedMouseDevice is < 0 or > 20) cfg.SelectedMouseDevice = 0;
        if (cfg.SelectedMouseHwid is { Length: > 400 }) cfg.SelectedMouseHwid = null;
        if (cfg.SelectedMouseHwid is null) cfg.SelectedMouseInstance = cfg.SelectedMouseName = null;
        if (cfg.SelectedMouseInstance is { Length: > 400 }) cfg.SelectedMouseInstance = null;
        if (cfg.SelectedMouseName is { Length: > 200 }) cfg.SelectedMouseName = cfg.SelectedMouseName[..200];
    }

    private static double Clean(double v, double lo, double hi, double fallback) =>
        double.IsFinite(v) ? Math.Clamp(v, lo, hi) : fallback;
}
