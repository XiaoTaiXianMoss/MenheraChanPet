using System.Windows;
using Application = System.Windows.Application;

namespace MenheraChanPet;

public partial class App : Application
{
    private static Mutex? _singleInstance;
    private PetController? _controller;

    protected override void OnStartup(StartupEventArgs e)
    {
        _singleInstance = new Mutex(true, "MenheraChanPet.Win.SingleInstance", out bool createdNew);
        if (!createdNew)
        {
            Shutdown();
            return;
        }
        base.OnStartup(e);
        _controller = new PetController();
        _controller.StartPet();
        if (e.Args.Contains("--settings")) _controller.OpenSettings();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _controller?.Dispose();
        try { _singleInstance?.ReleaseMutex(); } catch { }
        base.OnExit(e);
    }
}
