using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        NativeMethods.SetProcessDPIAware();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        string name = @"Local\PSSAutoLogin.Show." + System.Security.Principal.WindowsIdentity.GetCurrent().User.Value;
        bool first;
        using (EventWaitHandle request = new EventWaitHandle(false, EventResetMode.AutoReset, name, out first))
        {
            if (!first)
            {
                request.Set();
                return;
            }
            using (MainForm form = new MainForm())
            {
                RegisteredWaitHandle listener = null;
                form.Shown += delegate
                {
                    listener = ThreadPool.RegisterWaitForSingleObject(request, delegate
                    {
                        try { form.BeginInvoke(new Action(form.ShowLauncher)); }
                        catch (InvalidOperationException) { } // The form is closing.
                    }, null, Timeout.Infinite, false);
                };
                try { Application.Run(form); }
                finally { if (listener != null) listener.Unregister(null); }
            }
        }
    }
}

