using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using GateChecker.Infrastructure;

namespace GateChecker;

public partial class App : Application
{
    private const string MutexName = @"Local\GateChecker_SingleInstance_Mutex";
    private Mutex? _instanceMutex;

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    private const int SW_RESTORE = 9;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Загружаем тему и язык до показа любого окна, чтобы уведомление было в актуальной теме
        ThemeManager.Load();
        LanguageManager.Load();
        HomePagePreference.Load();

        _instanceMutex = new Mutex(true, MutexName, out bool isNewInstance);

        if (!isNewInstance)
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;

            var warningWindow = new AlreadyRunningWindow();
            warningWindow.ShowDialog();

            ActivateExistingInstance();
            Shutdown();
            return;
        }

        ShutdownMode = ShutdownMode.OnMainWindowClose;

        var mainWindow = new MainWindow();
        MainWindow = mainWindow;
        mainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_instanceMutex != null)
        {
            try
            {
                _instanceMutex.ReleaseMutex();
            }
            catch (ApplicationException)
            {
            }
            finally
            {
                _instanceMutex.Dispose();
                _instanceMutex = null;
            }
        }

        base.OnExit(e);
    }

    private static void ActivateExistingInstance()
    {
        using Process current = Process.GetCurrentProcess();
        foreach (Process process in Process.GetProcessesByName(current.ProcessName))
        {
            if (process.Id == current.Id)
                continue;

            IntPtr handle = process.MainWindowHandle;
            if (handle != IntPtr.Zero)
            {
                ShowWindow(handle, SW_RESTORE);
                SetForegroundWindow(handle);
                break;
            }
        }
    }
}
