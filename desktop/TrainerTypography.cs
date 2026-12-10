using System.Runtime.InteropServices;

namespace G_Pokefarm;

internal static class TrainerTypography
{
    private static readonly System.Drawing.Text.PrivateFontCollection fonts = new();
    private static FontFamily? family;
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
    private static extern int AddFontResourceEx(string fileName, uint flags, IntPtr reserved);

    internal static void Initialize()
    {
        // Private to this process: no installation or changes to Windows fonts.
        foreach (string file in new[] { "Montserrat-Regular.ttf", "Montserrat-Bold.ttf" }) {
            string path = Path.Combine(AppContext.BaseDirectory, "ui", "fonts", file);
            if (File.Exists(path)) { AddFontResourceEx(path, 0x10, IntPtr.Zero); fonts.AddFontFile(path); }
        }
        family = fonts.Families.FirstOrDefault(f => f.Name == "Montserrat");
        Application.SetDefaultFont(Create(9f));
    }

    internal static Font Create(float size, FontStyle style = FontStyle.Regular) =>
        family == null ? new Font("Montserrat", size, style) : new Font(family, size, style);

    internal static string ToastFontCss()
    {
        var faces = new System.Text.StringBuilder();
        foreach (string subset in new[] { "latin", "latin-ext" }) {
            string path = Path.Combine(AppContext.BaseDirectory, "ui", "fonts", "montserrat-normal-" + subset + ".woff2");
            if (!File.Exists(path)) continue;
            string range = subset == "latin" ? "U+0000-00FF,U+0131,U+0152-0153,U+02BB-02BC,U+02C6,U+02DA,U+02DC,U+0304,U+0308,U+0329,U+2000-206F,U+20AC,U+2122,U+2191,U+2193,U+2212,U+2215,U+FEFF,U+FFFD"
                : "U+0100-02BA,U+02BD-02C5,U+02C7-02CC,U+02CE-02D7,U+02DD-02FF,U+0304,U+0308,U+0329,U+1D00-1DBF,U+1E00-1E9F,U+1EF2-1EFF,U+2020,U+20A0-20AB,U+20AD-20C4,U+2113,U+2C60-2C7F,U+A720-A7FF";
            faces.Append("@font-face{font-family:'Montserrat';font-style:normal;font-weight:100 900;font-display:swap;src:url(data:font/woff2;base64,")
                .Append(Convert.ToBase64String(File.ReadAllBytes(path))).Append(") format('woff2');unicode-range:").Append(range).Append('}');
        }
        return faces.ToString();
    }
}
