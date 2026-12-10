using System;
using System.Globalization;
using System.Windows;
using Microsoft.Win32;

namespace PEMSetup;

// Installer language: swaps the Strings.*.xaml dictionary and looks strings up for code-behind.
public static class Lang
{
    public const string RegistryKey = @"SOFTWARE\PEM";
    public static string Current { get; private set; } = "en";

    public static string Normalize(string? code) =>
        code is not null && code.StartsWith("pt", StringComparison.OrdinalIgnoreCase) ? "pt-BR" : "en";

    // Language chosen in a previous install, else Windows' display language.
    public static string InitialLanguage()
    {
        try
        {
            using var k = Registry.LocalMachine.OpenSubKey(RegistryKey);
            if (k?.GetValue("Language") is string s && s.Length > 0) return Normalize(s);
        }
        catch { }
        return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "pt" ? "pt-BR" : "en";
    }

    public static void Apply(string code)
    {
        code = Normalize(code);
        var dicts = Application.Current.Resources.MergedDictionaries;
        for (int i = dicts.Count - 1; i >= 0; i--)
            if (dicts[i].Source?.OriginalString.Contains("Strings/Strings.") == true) dicts.RemoveAt(i);
        dicts.Add(new ResourceDictionary { Source = new Uri($"Strings/Strings.{code}.xaml", UriKind.Relative) });
        Current = code;
    }

    public static string T(string key) => Application.Current.TryFindResource(key) as string ?? key;
    public static string F(string key, params object[] args) => string.Format(CultureInfo.CurrentCulture, T(key), args);
}
