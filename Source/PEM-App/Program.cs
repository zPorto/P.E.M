using System;
using System.Threading.Tasks;
using System.Windows;
using CodKbmBridge.Services;
using CodKbmBridge.Views;

namespace CodKbmBridge;

public static class Program
{
    [STAThread]
    public static int Main()
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Safety.Panic(e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) => Safety.Panic(e.Exception);
        AppDomain.CurrentDomain.ProcessExit += (_, _) => Safety.Shutdown();
        Console.CancelKeyPress += (_, _) => Safety.Shutdown();

        var app = new App();
        app.InitializeComponent();
        app.ShutdownMode = ShutdownMode.OnExplicitShutdown;

        var cfg = AppConfig.LoadOrDefault();
        LocalizationService.Apply(cfg.Language!);

        if (!SingleInstance.TryAcquire())
        {
            SingleInstance.SignalExisting();
            PemMessage.Show(Loc.T("S.Msg.AlreadyRunning"), Loc.T("S.Msg.AlreadyRunningTitle"), PemMessageKind.Warning);
            return 3;
        }

        try
        {
            StartupCheck.VerifyNativesOrThrow();
        }
        catch (Exception ex)
        {
            PemMessage.Show(ex.Message, Loc.T("S.Msg.StartupErrorTitle"), PemMessageKind.Error);
            return 2;
        }

        App.StartupConfig = cfg;
        return app.Run();
    }
}
