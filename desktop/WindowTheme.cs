using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace G_Pokefarm;

internal static class WindowTheme
{
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    public static void Apply(Form form)
    {
        form.HandleCreated += (_, _) =>
        {
            try
            {
                int enabled = 1, black = 0x1C151E, white = 0xFFFFFF;
                DwmSetWindowAttribute(form.Handle, 20, ref enabled, sizeof(int));
                if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000))
                {
                    DwmSetWindowAttribute(form.Handle, 35, ref black, sizeof(int));
                    DwmSetWindowAttribute(form.Handle, 36, ref white, sizeof(int));
                }
            }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
        };
    }
}
