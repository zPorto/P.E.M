using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using CodKbmBridge.Models;

namespace CodKbmBridge.Services;

// The profile folder: one .json file per profile, next to config.json. The files are the
// profiles' saved copy; config.json keeps only app settings. A file copied into the folder
// is a new profile at the next start or "Reload settings and macros".
//
// Only files this process read or wrote are ever deleted or overwritten, so a file that
// could not be read, or one added while P.E.M runs, is left alone.
public static class ProfileFolder
{
    public const long MaxFileBytes = 2 * 1024 * 1024;
    public const int MaxFiles = 200;

    public static string Path => System.IO.Path.Combine(AppConfig.Folder, "Profiles");

    // Files skipped by the last Read, as "file: reason".
    public static List<string> LoadErrors { get; } = new();

    private static readonly object Gate = new();
    private static readonly Dictionary<string, string> Owned = new(StringComparer.OrdinalIgnoreCase);   // path -> text written/read
    private static readonly Dictionary<Profile, string> FileOf = new(ReferenceEqualityComparer.Instance);

    // Reads every profile file. Profiles with the same name as an earlier one are renamed.
    public static List<Profile> Read()
    {
        var result = new List<Profile>();
        lock (Gate)
        {
            LoadErrors.Clear();
            FileOf.Clear();
            Owned.Clear();
            if (!Directory.Exists(Path)) return result;
            IEnumerable<string> files;
            try
            {
                files = Directory.EnumerateFiles(Path, "*.json").OrderBy(f => f, StringComparer.OrdinalIgnoreCase).Take(MaxFiles).ToList();
            }
            catch (Exception ex) { LoadErrors.Add($"{Path}: {ex.Message}"); return result; }

            foreach (var file in files)
            {
                try
                {
                    if (new FileInfo(file).Length > MaxFileBytes) throw new InvalidDataException(Loc.T("S.Msg.FileTooLarge"));
                    var text = File.ReadAllText(file);
                    var p = JsonSerializer.Deserialize<Profile>(text, AppConfig.JsonOptions)
                            ?? throw new InvalidDataException(Loc.T("S.Msg.FileEmpty"));
                    p.Binds ??= new List<Bind>();
                    AppConfig.Migrate(p);
                    if (string.IsNullOrWhiteSpace(p.Name)) p.Name = System.IO.Path.GetFileNameWithoutExtension(file);
                    p.Name = UniqueName(p.Name.Trim(), result);
                    result.Add(p);
                    FileOf[p] = file;
                    Owned[file] = text;
                }
                catch (Exception ex)
                {
                    LoadErrors.Add($"{System.IO.Path.GetFileName(file)}: {ex.Message}");
                }
            }
        }
        DebugLog.Write("profile", $"read {result.Count} profiles from {Path}" + (LoadErrors.Count > 0 ? $", {LoadErrors.Count} files skipped" : ""));
        return result;
    }

    // Writes changed profiles, renames files of renamed profiles and removes the files of
    // deleted ones. False if any profile could not be written (config.json then keeps them).
    public static bool Write(IReadOnlyList<Profile> profiles)
    {
        lock (Gate)
        {
            try { Directory.CreateDirectory(Path); }
            catch { return false; }
            foreach (var gone in FileOf.Keys.Where(p => !profiles.Contains(p)).ToList()) FileOf.Remove(gone);

            bool ok = true;
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            // A profile already in <its name>.json keeps it; the others then take free names.
            var plan = new Dictionary<Profile, string>(ReferenceEqualityComparer.Instance);
            foreach (var p in profiles)
            {
                var wanted = FileFor(p.Name, 1);
                if (FileOf.TryGetValue(p, out var current) && string.Equals(current, wanted, StringComparison.OrdinalIgnoreCase)
                    && used.Add(current))
                    plan[p] = current;
            }
            foreach (var p in profiles)
            {
                if (plan.ContainsKey(p)) continue;
                for (int i = 1; ; i++)
                {
                    var candidate = FileFor(p.Name, i);
                    if (used.Contains(candidate)) continue;
                    if (File.Exists(candidate) && !Owned.ContainsKey(candidate)) continue;   // not P.E.M's file
                    used.Add(candidate);
                    plan[p] = candidate;
                    break;
                }
            }

            foreach (var p in profiles)
            {
                var target = plan[p];
                try
                {
                    var text = JsonSerializer.Serialize(p, AppConfig.JsonOptions);
                    if (!(Owned.TryGetValue(target, out var last) && last == text && File.Exists(target)))
                    {
                        var tmp = target + ".tmp";
                        File.WriteAllText(tmp, text);
                        File.Move(tmp, target, overwrite: true);
                        Owned[target] = text;
                    }
                    FileOf[p] = target;
                }
                catch { ok = false; Owned.Remove(target); }
            }

            // Files of profiles that were renamed or deleted (kept if anything failed: then the
            // old file may be the only copy on disk besides config.json).
            if (ok)
                foreach (var stale in Owned.Keys.Where(f => !used.Contains(f)).ToList())
                {
                    try { if (File.Exists(stale)) File.Delete(stale); Owned.Remove(stale); }
                    catch { ok = false; }
                }
            return ok;
        }
    }

    private static string FileFor(string name, int n) =>
        System.IO.Path.Combine(Path, n == 1 ? SafeFileName(name) + ".json" : $"{SafeFileName(name)} ({n}).json");

    private static string UniqueName(string name, List<Profile> taken)
    {
        string candidate = name;
        for (int i = 2; taken.Any(x => string.Equals(x.Name, candidate, StringComparison.OrdinalIgnoreCase)); i++)
            candidate = $"{name} ({i})";
        return candidate;
    }

    public static string SafeFileName(string name)
    {
        var invalid = System.IO.Path.GetInvalidFileNameChars();
        var s = new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray()).Trim().TrimEnd('.');
        if (s.Length > 80) s = s[..80];
        return s.Length == 0 ? "profile" : s;
    }
}
