using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
namespace G_Pokefarm;
internal static class WindowBrand
{
    internal static string VersionLabel => typeof(WindowBrand).Assembly.GetName().Version is { Major: >= 2 } ? "2" : typeof(WindowBrand).Assembly.GetName().Version?.ToString(3) ?? "2";

    internal static Icon Hub()=>Icon.ExtractAssociatedIcon(Application.ExecutablePath)??(Icon)SystemIcons.Application.Clone();
    internal static Icon Live(bool bright)
    {
        using var bitmap=new Bitmap(32,32);using var g=Graphics.FromImage(bitmap);g.SmoothingMode=SmoothingMode.AntiAlias;
        using var hub=Hub();g.DrawIcon(hub,new Rectangle(0,0,32,32));
        using var dark=new SolidBrush(Color.FromArgb(33, 26, 20));g.FillEllipse(dark,15,15,17,17);
        using var red=new SolidBrush(bright?Color.FromArgb(255,56,74):Color.FromArgb(143,32,43));g.FillEllipse(red,18,18,12,12);
        IntPtr handle=bitmap.GetHicon();try{return (Icon)Icon.FromHandle(handle).Clone();}finally{DestroyIcon(handle);}
    }
    [DllImport("user32.dll")]private static extern bool DestroyIcon(IntPtr handle);
}
