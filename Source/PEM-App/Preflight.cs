using System;
using System.IO;
using System.Runtime.InteropServices;
using CodKbmBridge.Services;

namespace CodKbmBridge;

// Named StartupCheck so it cannot clash with the separate Preflight project.
// Throws with a translated, user-facing message.
internal static class StartupCheck
{
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr LoadLibraryW(string name);

    public static void VerifyNativesOrThrow()
    {
        var dll = Path.Combine(AppContext.BaseDirectory, "interception.dll");
        if (!File.Exists(dll))
            throw new InvalidOperationException(Loc.T("S.Err.InterceptionDllMissing"));

        if (LoadLibraryW(dll) == IntPtr.Zero)
            throw new InvalidOperationException(Loc.T("S.Err.InterceptionDllLoad"));

        try
        {
            using var _ = new Nefarius.ViGEm.Client.ViGEmClient();
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(Loc.T("S.Err.VigemMissing") + "\n\n" + Loc.T("S.Err.Details") + " " + ex.Message, ex);
        }
    }
}
