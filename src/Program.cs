using System;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;
using System.Windows.Forms;

internal static class Program
{
    [DllImport("user32")] internal static extern bool SetForegroundWindow(IntPtr handle);
    [DllImport("user32")] internal static extern bool ShowWindow(IntPtr handle, int command);

    [STAThread]
    private static void Main(string[] args)
    {
        string name = @"Global\ytDownload-" + WindowsIdentity.GetCurrent().User.Value;
        bool first;
        using (var activation = new EventWaitHandle(false, EventResetMode.AutoReset, name + "-activate"))
        using (var instance = new Mutex(true, name, out first))
        {
            if (!first)
            {
                bool acquired;
                try { acquired = instance.WaitOne(0); }
                catch (AbandonedMutexException) { acquired = true; }
                if (!acquired)
                {
                    activation.Set();
                    return;
                }
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e)
            {
                Telemetry.ReportCrash(e.Exception);
            };
            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
            {
                Telemetry.ReportCrash(e.ExceptionObject as Exception);
            };
            using (var window = new MainWindow(args.Length == 1 && args[0] == "--setup"))
            {
                var handle = window.Handle;
                var listener = ThreadPool.RegisterWaitForSingleObject(activation, delegate
                {
                    if (window.IsHandleCreated)
                    {
                        try { window.BeginInvoke(new Action(window.ShowExisting)); }
                        catch (InvalidOperationException) { }
                    }
                }, null, -1, false);
                try { Application.Run(window); }
                finally { listener.Unregister(null); }
            }
            instance.ReleaseMutex();
        }
    }
}
