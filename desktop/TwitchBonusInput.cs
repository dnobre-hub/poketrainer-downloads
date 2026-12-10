using System.Text.Json;
using Microsoft.Web.WebView2.Core;
namespace G_Pokefarm;
internal static class TwitchBonusInput
{
    internal static async Task ClickAsync(CoreWebView2 core,string expectedUrl,Func<JsonElement,string?>? authorize=null,string agent="__spkBonus")
    {
        string? attempt=null;
        bool focusEmulated=false;
        bool chatPresentation=false;
        try{
            if(!Uri.TryCreate(core.Source,UriKind.Absolute,out var source)||!Uri.TryCreate(expectedUrl,UriKind.Absolute,out var expected)||source.Scheme!="https"||source.Host is not ("www.twitch.tv" or "twitch.tv")||source.Host!=expected.Host||!source.AbsolutePath.Trim('/').Equals(expected.AbsolutePath.Trim('/'),StringComparison.OrdinalIgnoreCase))return;
            if(agent is not ("__spkBonus" or "__spkRewards"))return;
            await core.ExecuteScriptAsync("window.__ptLiveChat?.beginInteraction();void 0;");
            chatPresentation=true;
            string raw=await core.ExecuteScriptAsync("window."+agent+"?.prepare()??null");
            using var doc=JsonDocument.Parse(raw);var p=doc.RootElement;
            if(p.ValueKind!=JsonValueKind.Object||!p.TryGetProperty("id",out var id)||id.ValueKind!=JsonValueKind.String)return;
            // CDP input and DOM rectangles both use CSS pixels, including page zoom.
            attempt=id.GetString();
            string? denied=authorize?.Invoke(p);
            if(denied!=null){await core.ExecuteScriptAsync("window."+agent+"?.fail("+JsonSerializer.Serialize(attempt)+","+JsonSerializer.Serialize(denied)+");void 0;");return;}
            if(!string.Equals(core.Source,source.AbsoluteUri,StringComparison.OrdinalIgnoreCase))return;
            if(agent=="__spkBonus"&&p.TryGetProperty("domClick",out var domClick)&&domClick.ValueKind==JsonValueKind.True){
                await core.ExecuteScriptAsync("window.__spkBonus?.activate("+JsonSerializer.Serialize(attempt)+");void 0;");
                return;
            }
            if(!p.TryGetProperty("x",out var px)||!px.TryGetDouble(out double x)||!p.TryGetProperty("y",out var py)||!py.TryGetDouble(out double y)||!double.IsFinite(x)||!double.IsFinite(y)||x<0||y<0)return;
            await core.CallDevToolsProtocolMethodAsync("Emulation.setFocusEmulationEnabled","{\"enabled\":true}");
            focusEmulated=true;
            // Native browser input to the official bonus control, without moving the Windows pointer.
            await core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type="mouseMoved",x,y}));
            await core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type="mousePressed",x,y,button="left",buttons=1,clickCount=1}));
            await core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type="mouseReleased",x,y,button="left",buttons=0,clickCount=1}));
            // Give page handlers a chance to process the trusted click before restoring focus state.
            await Task.Delay(120);
            if(agent=="__spkBonus")await core.ExecuteScriptAsync("window.__spkBonus?.activate("+JsonSerializer.Serialize(attempt)+");void 0;");
        }catch(Exception ex)when(ex is JsonException or InvalidOperationException or System.Runtime.InteropServices.COMException or ArgumentException){
            if(attempt!=null)try{await core.ExecuteScriptAsync("window."+agent+"?.fail("+JsonSerializer.Serialize(attempt)+");void 0;");}catch(Exception inner)when(inner is InvalidOperationException or System.Runtime.InteropServices.COMException){}
        }
        finally{
            if(chatPresentation)try{await core.ExecuteScriptAsync("window.__ptLiveChat?.endInteraction();void 0;");}
            catch(Exception ex)when(ex is InvalidOperationException or System.Runtime.InteropServices.COMException){}
            if(focusEmulated)try{await core.CallDevToolsProtocolMethodAsync("Emulation.setFocusEmulationEnabled","{\"enabled\":false}");}
            catch(Exception ex)when(ex is InvalidOperationException or System.Runtime.InteropServices.COMException){}
        }
    }
}
