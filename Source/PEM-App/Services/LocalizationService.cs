using System;
using System.Globalization;
using System.IO;
using System.Windows;

namespace CodKbmBridge.Services;

// Runtime language switcher. Replaces the Strings.*.xaml dictionary that
// Application.Resources.MergedDictionaries currently points at.
public static class LocalizationService
{
    public static event Action? LanguageChanged;
    public static string Current { get; private set; } = "en";

    public static string Normalize(string? code) =>
        string.Equals(code, "pt-BR", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(code, "pt", StringComparison.OrdinalIgnoreCase) ? "pt-BR" : "en";

    // Language the installer chose (pem.lang next to PEM.exe), else Windows' language.
    public static string InstallerOrSystemDefault()
    {
        var chosen = ReadInstallerLanguage();
        if (chosen is not null) return chosen;
        return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "pt" ? "pt-BR" : "en";
    }

    public static string? ReadInstallerLanguage()
    {
        try
        {
            var file = Path.Combine(AppContext.BaseDirectory, "pem.lang");
            if (!File.Exists(file)) return null;
            var txt = File.ReadAllText(file).Trim();
            return txt.Length == 0 ? null : Normalize(txt);
        }
        catch { return null; }
    }

    public static void Apply(string languageCode)
    {
        var app = Application.Current;
        if (app is null) return;
        languageCode = Normalize(languageCode);

        string file = languageCode == "pt-BR" ? "Strings/Strings.pt-BR.xaml" : "Strings/Strings.en.xaml";

        var dicts = app.Resources.MergedDictionaries;
        ResourceDictionary? existing = null;
        for (int i = 0; i < dicts.Count; i++)
        {
            var src = dicts[i].Source?.OriginalString ?? "";
            if (src.Contains("Strings/Strings.") && src.EndsWith(".xaml"))
            {
                existing = dicts[i];
                break;
            }
        }

        var next = new ResourceDictionary { Source = new Uri(file, UriKind.Relative) };
        if (existing is not null) dicts.Remove(existing);
        dicts.Add(next);

        Current = languageCode;
        LanguageChanged?.Invoke();
    }
}

// Short lookup of a translated string for code-behind and view models.
public static class Loc
{
    public static string T(string key) =>
        Application.Current?.TryFindResource(key) as string ?? key;

    public static string F(string key, params object[] args) =>
        string.Format(CultureInfo.CurrentCulture, T(key), args);
}
