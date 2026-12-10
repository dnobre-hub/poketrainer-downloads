using System.Text.Json;
using Microsoft.Web.WebView2.WinForms;
namespace G_Pokefarm;
public sealed partial class ShellForm
{
    private bool liveOutputMuted=true;
    private void SetAllLiveOutputMuted(bool muted)
    {
        if(closingApplication||IsDisposed)return;
        liveOutputMuted=muted;
        foreach(var window in streamTabsWindows.Values.ToArray())if(!window.IsDisposed)window.SetOutputMuted(muted);
        string message=JsonSerializer.Serialize(new{type="gpokefarm:live-output-muted",muted});
        void Apply(WebView2? browser){
            if(browser==null||browser.IsDisposed||browser.CoreWebView2==null)return;
            try{browser.CoreWebView2.IsMuted=muted;browser.CoreWebView2.PostWebMessageAsJson(message);}
            catch(Exception ex)when(ex is InvalidOperationException or System.Runtime.InteropServices.COMException){}
        }
        // A interface React pode conter prévias. Os WebViews do jogo são separados.
        Apply(interfaceWebView);Apply(liveManagerWebView);
    }
}
