using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using CodKbmBridge.Models;

namespace CodKbmBridge.Services;

// The macro folder: one .json file per macro. Used on the UI thread only; the input
// side gets copies through Snapshot().
public sealed class MacroLibrary
{
    public const long MaxFileBytes = 512 * 1024;
    public const int MaxFiles = 500;

    private readonly AppConfig _cfg;

    public List<Macro> Items { get; } = new();
    public List<string> LoadErrors { get; } = new();

    // Raised after a macro was added, changed, removed or the folder was reloaded.
    public event Action? Changed;

    public MacroLibrary(AppConfig cfg) { _cfg = cfg; }

    public static string DefaultFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "PEM", "Macros");

    public string Folder => string.IsNullOrWhiteSpace(_cfg.MacroFolder) ? DefaultFolder : _cfg.MacroFolder!;

    public IReadOnlyList<Macro> Snapshot() => Items.Select(m => m.Clone()).ToList();

    public void Load()
    {
        Items.Clear();
        LoadErrors.Clear();
        try
        {
            Directory.CreateDirectory(Folder);
            foreach (var file in Directory.EnumerateFiles(Folder, "*.json").OrderBy(f => f, StringComparer.OrdinalIgnoreCase).Take(MaxFiles))
            {
                try
                {
                    if (new FileInfo(file).Length > MaxFileBytes) throw new InvalidDataException(Loc.T("S.Msg.FileTooLarge"));
                    var m = Parse(File.ReadAllText(file));
                    if (string.IsNullOrWhiteSpace(m.Name) || m.Name == "Macro")
                        m.Name = MacroRules.CleanName(Path.GetFileNameWithoutExtension(file));
                    m.Name = UniqueName(m.Name, null);
                    m.FileName = file;
                    Items.Add(m);
                }
                catch (Exception ex)
                {
                    LoadErrors.Add($"{Path.GetFileName(file)}: {ex.Message}");
                }
            }
        }
        catch (Exception ex)
        {
            LoadErrors.Add($"{Folder}: {ex.Message}");
        }
        DebugLog.Write("macro", $"loaded {Items.Count} macros from {Folder}" + (LoadErrors.Count > 0 ? $", {LoadErrors.Count} files skipped" : ""));
        Changed?.Invoke();
    }

    // Parses and repairs one macro. Throws InvalidDataException / JsonException when unusable.
    public static Macro Parse(string json)
    {
        var m = JsonSerializer.Deserialize<Macro>(json, AppConfig.JsonOptions)
                ?? throw new InvalidDataException(Loc.T("S.Msg.FileEmpty"));
        MacroRules.Normalize(m);
        return m;
    }

    public static string ToJson(Macro m) => JsonSerializer.Serialize(m, AppConfig.JsonOptions);

    public string UniqueName(string name, Macro? self)
    {
        name = MacroRules.CleanName(name);
        string candidate = name;
        for (int i = 2; Items.Any(x => x != self && string.Equals(x.Name, candidate, StringComparison.OrdinalIgnoreCase)); i++)
            candidate = $"{name} ({i})";
        return candidate;
    }

    // Writes the macro to its file; a renamed macro moves to a file with the new name.
    public void Save(Macro m)
    {
        MacroRules.Normalize(m);
        Directory.CreateDirectory(Folder);
        var target = Path.Combine(Folder, SafeFileName(m.Name) + ".json");
        bool ownFile = m.FileName is { } old && SamePath(old, target);
        if (!ownFile && File.Exists(target))       // another macro's file: never overwrite it
            target = Path.Combine(Folder, SafeFileName(m.Name) + "-" + Guid.NewGuid().ToString("N")[..6] + ".json");
        var tmp = target + ".tmp";
        File.WriteAllText(tmp, ToJson(m));
        File.Move(tmp, target, overwrite: true);
        if (m.FileName is { } previous && !SamePath(previous, target))
        {
            try { if (File.Exists(previous)) File.Delete(previous); } catch { }
        }
        m.FileName = target;
        if (!Items.Contains(m)) Items.Add(m);
        Changed?.Invoke();
    }

    // The JSON editor produced a new object for an existing macro: it takes over the file.
    public void Replace(Macro old, Macro fresh)
    {
        fresh.FileName = old.FileName;
        fresh.Name = UniqueName(fresh.Name, old);
        int i = Items.IndexOf(old);
        if (i >= 0) Items[i] = fresh; else Items.Add(fresh);
        Save(fresh);
    }

    public void Delete(Macro m)
    {
        if (m.FileName is { } f && File.Exists(f)) File.Delete(f);
        Items.Remove(m);
        Changed?.Invoke();
    }

    // Switches to another folder; optionally copies the current macros there first.
    public void SetFolder(string? folder, bool copyCurrent)
    {
        var current = Items.Select(m => m.Clone()).ToList();
        _cfg.MacroFolder = string.IsNullOrWhiteSpace(folder) ||
                           string.Equals(Path.GetFullPath(folder), Path.GetFullPath(DefaultFolder), StringComparison.OrdinalIgnoreCase)
                           ? null : Path.GetFullPath(folder);
        _cfg.Save();
        Load();
        if (!copyCurrent) return;
        foreach (var m in current)
        {
            if (Items.Any(x => string.Equals(x.Name, m.Name, StringComparison.OrdinalIgnoreCase))) continue;
            m.FileName = null;
            Save(m);
        }
    }

    // Adds each built-in macro once: all of them on a new install, and on an update only
    // the ones added since the version that last ran (v0.2.0 adds the A+D macro).
    public void EnsureDefaults()
    {
        int seen = _cfg.DefaultMacrosAdded ? Math.Max(_cfg.DefaultMacrosVersion, 1) : 0;
        if (seen >= DefaultMacros.Version) return;
        foreach (var (m, since) in DefaultMacros.Build())
        {
            if (since <= seen) continue;
            if (Items.Any(x => string.Equals(x.Name, m.Name, StringComparison.OrdinalIgnoreCase))) continue;
            try { Save(m); } catch (Exception ex) { LoadErrors.Add($"{m.Name}: {ex.Message}"); }
        }
        _cfg.DefaultMacrosAdded = true;
        _cfg.DefaultMacrosVersion = DefaultMacros.Version;
        _cfg.Save();
    }

    // v0.1.2 kept up to 4 macros inside each profile, started by binds on Macro key 1..4.
    // Each becomes a file here, and the key bound to its macro key becomes its own trigger.
    public int MigrateFromProfiles()
    {
        int moved = 0;
        foreach (var p in _cfg.Profiles)
        {
            var macros = p.Macros;
            if (macros is not null)
            {
                for (int i = 0; i < macros.Count; i++)
                {
                    var m = macros[i];
                    MacroRules.Normalize(m);
                    var slot = PadControl.Macro1 + i;
                    var bind = p.Binds.Where(b => b.Control == slot && b.Enabled && !b.Trigger.IsEmpty)
                                      .OrderBy(b => b.Rank).FirstOrDefault();
                    if (bind is not null && i < 4)
                    {
                        m.Source = MacroSource.Key;
                        m.Key = bind.Trigger.Clone();
                        if (bind.Mode == BindMode.Toggle) m.Activation = MacroActivation.Toggle;
                    }
                    else m.Enabled = false;      // no key started it before; keep it, switched off
                    m.Name = UniqueName(m.Name, null);
                    m.FileName = null;
                    try { Save(m); moved++; }
                    catch (Exception ex) { LoadErrors.Add($"{m.Name}: {ex.Message}"); }
                }
            }
            p.Macros = null;
            p.Binds.RemoveAll(b => PadControls.IsMacro(b.Control));
        }
        if (moved > 0) DebugLog.Write("macro", $"moved {moved} macros from profiles to {Folder}");
        return moved;
    }

    private static bool SamePath(string a, string b) =>
        string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);

    public static string SafeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var chars = name.Select(c => invalid.Contains(c) ? '_' : c).ToArray();
        var s = new string(chars).Trim().TrimEnd('.');
        if (s.Length > 60) s = s[..60];
        return s.Length == 0 ? "macro" : s;
    }
}
