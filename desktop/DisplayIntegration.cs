using System.Text.Json;
using Microsoft.Web.WebView2.WinForms;
namespace G_Pokefarm;
public sealed partial class ShellForm
{
    private readonly AccountZoomSettings zoomSettings=new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"G_Pokefarm"));
    private bool displayGridMode,borderless;
    private readonly Dictionary<int,bool> gameGridLayouts=new();
    private static readonly Lazy<string> GridLayoutScript=new(()=>{
        using var resource=typeof(ShellForm).Assembly.GetManifestResourceStream("SUPER_POKEIDLE.GridGameLayout.js")??throw new InvalidOperationException("Layout de grade ausente.");
        using var reader=new StreamReader(resource);return reader.ReadToEnd();
    });
    private async void ApplyGameGridLayout(int id,WebView2 browser,bool force=false)
    {
        if(browser.IsDisposed||browser.CoreWebView2==null||browser.Source?.Scheme!="https"||browser.Source.Host is not ("pokeidle.io" or "www.pokeidle.io"))return;
        bool grid=displayGridMode&&mobileActionAccount!=id;
        if(!force&&gameGridLayouts.TryGetValue(id,out bool previous)&&previous==grid)return;
        gameGridLayouts[id]=grid;
        try{await browser.CoreWebView2.ExecuteScriptAsync("window.__spkGridLayout?.setEnabled("+(grid?"true":"false")+");void 0;");}
        catch(Exception ex)when(ex is InvalidOperationException or System.Runtime.InteropServices.COMException){if(gameGridLayouts.GetValueOrDefault(id)==grid)gameGridLayouts.Remove(id);}
    }
    private Rectangle previousBounds;
    private FormWindowState previousWindowState;
    private void PublishDisplaySettings()=>interfaceWebView.CoreWebView2?.PostWebMessageAsJson(JsonSerializer.Serialize(new{type="gpokefarm:display-settings",zoom=zoomSettings.Grid,normalZoom=zoomSettings.Normal,borderless}));
    private double DesiredAccountZoom(int id)=>zoomSettings.Get(id,displayGridMode);
    private void ApplyAccountZoom(int id,WebView2 browser){if(browser.CoreWebView2!=null&&!browser.IsDisposed&&Math.Abs(browser.ZoomFactor-DesiredAccountZoom(id))>.001)browser.ZoomFactor=DesiredAccountZoom(id);}
    private void SetAccountZoom(int id,int percent,bool grid)
    {
        if(id<1||id>4||percent<50||percent>150)return;
        zoomSettings.Set(id,percent,grid);
        if(grid==displayGridMode&&pokemonBrowsers.TryGetValue(id,out var browser))ApplyAccountZoom(id,browser);

        PublishDisplaySettings();
    }
    private void ToggleBorderless()
    {
        if(!borderless){previousBounds=WindowState==FormWindowState.Normal?Bounds:RestoreBounds;previousWindowState=WindowState;WindowState=FormWindowState.Normal;FormBorderStyle=FormBorderStyle.None;Bounds=Screen.FromControl(this).Bounds;borderless=true;}
        else{WindowState=FormWindowState.Normal;FormBorderStyle=FormBorderStyle.Sizable;Bounds=previousBounds;WindowState=previousWindowState;borderless=false;}
        AtualizarPosicoes();PublishDisplaySettings();
    }
    private void InstallDisplayShortcuts(WebView2 browser)
    {
        _=browser.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync("if(window.top===window&&['pokeidle.io','www.pokeidle.io','app.gpokefarm.test'].includes(location.hostname))document.addEventListener('keydown',e=>{if(e.key==='F11'){e.preventDefault();if(!e.repeat)window.chrome?.webview?.postMessage({type:'spk:toggle-borderless'});}},true);");
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys keyData){if(keyData==Keys.F11){ToggleBorderless();return true;}return base.ProcessCmdKey(ref msg,keyData);}
}
