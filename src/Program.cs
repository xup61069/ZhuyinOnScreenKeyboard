using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("注音小鍵盤")]
[assembly: AssemblyDescription("保留輸入焦點的台灣標準注音螢幕鍵盤")]
[assembly: AssemblyVersion("1.1.0.0")]
[assembly: ComVisible(false)]

namespace ZhuyinKeyboard
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            if (Array.IndexOf(args, "--enable-startup") >= 0) { StartupRegistration.SetEnabled(true); return; }
            if (Array.IndexOf(args, "--disable-startup") >= 0) { StartupRegistration.SetEnabled(false); return; }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            bool firstInstance;
            using (EventWaitHandle toggle = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\ZhuyinKeyboard.Toggle.942E6B82"))
            using (Mutex instance = new Mutex(true, @"Local\ZhuyinKeyboard.Instance.942E6B82", out firstInstance))
            {
                if (!firstInstance) { if (Array.IndexOf(args, "--startup") < 0) toggle.Set(); return; }
                try
                {
                    using (KeyboardForm keyboard = new KeyboardForm(new WindowsInputSender()))
                    using (TaskbarForm taskbar = new TaskbarForm(keyboard))
                    {
                        IntPtr handle = taskbar.Handle;
                        IntPtr keyboardHandle = keyboard.Handle;
                        RegisteredWaitHandle listener = ThreadPool.RegisterWaitForSingleObject(toggle, delegate {
                            try { taskbar.BeginInvoke((MethodInvoker)delegate { taskbar.RequestToggle(); }); }
                            catch (InvalidOperationException) { /* The main window is closing. */ }
                        }, null, Timeout.Infinite, false);
                        try { Application.Run(taskbar); }
                        finally { listener.Unregister(null); }
                    }
                }
                finally { instance.ReleaseMutex(); }
            }
        }
    }
}
