using System;

namespace PEMSetup;

// The parts this installer can install or remove one by one.
public enum Component { DotNet, Vigem, Interception, App }

public static class Components
{
    // Install order; removal runs in reverse (the program first, the runtime last).
    public static readonly Component[] InstallOrder = { Component.DotNet, Component.Vigem, Component.Interception, Component.App };

    // Names used by /only= and by P.E.M when it asks the installer to change one part.
    public static string Arg(Component c) => c switch
    {
        Component.DotNet       => "dotnet",
        Component.Vigem        => "vigem",
        Component.Interception => "interception",
        _                      => "app",
    };

    public static bool TryParse(string s, out Component c)
    {
        foreach (var x in InstallOrder)
            if (string.Equals(Arg(x), s.Trim(), StringComparison.OrdinalIgnoreCase)) { c = x; return true; }
        c = default;
        return false;
    }

    public static string TitleKey(Component c) => c switch
    {
        Component.DotNet       => "S.Card.DotNet.Title",
        Component.Vigem        => "S.Card.Vigem.Title",
        Component.Interception => "S.Card.Interception.Title",
        _                      => "S.Card.App.Title",
    };
}
