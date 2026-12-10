using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace CodKbmBridge.Preflight;

internal static class Program
{
    private const string LogDir = @"C:\ProgramData\PEM\Logs";

    // Exit codes:
    //   0 = all checks pass or warnings only
    //   1 = at least one Missing / Blocked
    //   2 = reboot pending
    //   3 = internal error
    public static int Main(string[] args)
    {
        try
        {
            Directory.CreateDirectory(LogDir);
            var mode = args.FirstOrDefault() ?? "report";
            var results = RunAll();
            WriteLog(results);

            if (mode == "json")
                Console.WriteLine(JsonSerializer.Serialize(results, new JsonSerializerOptions { WriteIndented = true }));
            else
                PrintReport(results);

            if (results.Any(r => r.State == State.Blocked || r.State == State.Missing)) return 1;
            if (results.Any(r => r.State == State.RebootRequired))                        return 2;
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("Preflight error: " + ex);
            try { File.AppendAllText(Path.Combine(LogDir, "preflight.log"), $"[{DateTime.Now:O}] {ex}\n"); } catch { }
            return 3;
        }
    }

    private static List<CheckResult> RunAll()
    {
        var checks = new List<ICheck>
        {
            new AdminCheck(),
            new DotNetCheck(),
            new DiskSpaceCheck("C:\\", 2L * 1024 * 1024 * 1024),
            new TpmCheck(),
            new SecureBootCheck(),
            new HvciCheck(),
            new InterceptionCheck(),
            new ViGEmBusCheck(),
            new Ds4WindowsCheck(),
            new RebootPendingCheck(),
        };
        var r = new List<CheckResult>();
        foreach (var c in checks)
        {
            try { r.Add(c.Run()); }
            catch (Exception ex) { r.Add(new CheckResult(c.GetType().Name, State.Unknown, ex.Message, null)); }
        }
        return r;
    }

    private static void PrintReport(List<CheckResult> rs)
    {
        Console.WriteLine("P.E.M preflight");
        Console.WriteLine("======================");
        foreach (var r in rs)
        {
            Console.WriteLine($"[{r.State,-16}] {r.Title}");
            if (!string.IsNullOrEmpty(r.Detail)) Console.WriteLine($"   {r.Detail}");
            if (r.FixUrl is not null)            Console.WriteLine($"   Fix: {r.FixUrl}");
        }
    }

    private static void WriteLog(List<CheckResult> rs)
    {
        try
        {
            var path = Path.Combine(LogDir, "preflight.log");
            using var sw = new StreamWriter(path, append: true);
            sw.WriteLine($"[{DateTime.Now:O}] preflight run");
            foreach (var r in rs)
                sw.WriteLine($"  {r.State}\t{r.Title}\t{r.Detail}");
        }
        catch { }
    }
}
