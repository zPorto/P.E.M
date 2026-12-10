using System;
using System.IO;

namespace CodKbmBridge;

internal static class Safety
{
    private static BridgeService? _bridge;
    private static readonly object _gate = new();
    private static bool _done;

    public static void Register(BridgeService b) => _bridge = b;

    public static void Panic(Exception? ex)
    {
        try
        {
            Directory.CreateDirectory(AppConfig.Folder);
            File.AppendAllText(Path.Combine(AppConfig.Folder, "crash.log"), $"[{DateTime.Now:O}] {ex}\n");
        }
        catch { }
        Shutdown();
        Environment.Exit(1);
    }

    public static void Shutdown()
    {
        lock (_gate)
        {
            if (_done) return;
            _done = true;
            try { _bridge?.Stop(); } catch { }
            try { _bridge?.Dispose(); } catch { }
        }
    }
}
