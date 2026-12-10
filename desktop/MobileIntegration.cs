using System.Drawing.Imaging;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace G_Pokefarm;

public sealed partial class ShellForm
{
    private const string MobileOrigin="https://poketrainer-contas.eagercargo16.chatgpt.site";
    private const string MobileInstallUrl="https://dnobre-hub.github.io/poketrainer/";
    private readonly HttpClient mobileHttp=new(){Timeout=TimeSpan.FromSeconds(12)};
    private readonly System.Windows.Forms.Timer mobileTimer=new(){Interval=2000};
    private readonly CancellationTokenSource mobileStop=new();
    private MobileState? mobileState;
    private bool mobileBusy,mobileConfigBusy;
    private string mobileDetail="",mobileInviteLink="",mobileCode="";
    private long mobileExpires,mobileSequence,mobileLastInteraction,mobileNextPoll;
    private string? mobileController;
    private int mobileSelected;
    private uint mobileLastPcInput;
    private readonly List<object> mobileEvents=new(),mobileResults=new();
    private readonly HashSet<string> mobileEventIds=new();
    private readonly Queue<string> mobileEventOrder=new();
    private bool RememberMobileEventId(string key)
    {
        if(!mobileEventIds.Add(key))return false;
        mobileEventOrder.Enqueue(key);
        while(mobileEventOrder.Count>2000)mobileEventIds.Remove(mobileEventOrder.Dequeue());
        return true;
    }
    private readonly Dictionary<int,MobileFrame> mobileFrames=new();
    private readonly Dictionary<int,List<MobileFrame>> mobileFrameHistory=new();
    private readonly Dictionary<int,object> mobileAccounts=new();
    private long mobileReadAt;
    partial void QueueRequestedUpdateNotice();
    private sealed record MobileFrame(string Id,string Image,int Width,int Height,int CssWidth,int CssHeight,Rectangle Bounds,double Zoom,long At,string Nick);
    [StructLayout(LayoutKind.Sequential)] private struct MobileLastInput{public uint Size;public uint Tick;}
    [DllImport("user32.dll")] private static extern bool GetLastInputInfo(ref MobileLastInput input);
    private static long MobileNow=>DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    private string? MobileNick(int id){string? nick=accountIdentities.GetName(id);return nick!=null&&accountIdentities.Resolve(id,nick,false)==id?nick:null;}
    private Dictionary<int,string> MobileRoster()=>pokemonBrowsers.Keys.Order().Where(id=>id is >=1 and <=4&&MobileNick(id)!=null).ToDictionary(id=>id,id=>MobileNick(id)!);
    private string MobileRosterProof()=>MobileProtocol.Hash(string.Join("|",MobileRoster().Select(p=>$"{p.Key}:{p.Value.ToLowerInvariant()}")));
    private void InitializeMobile()
    {
        try{mobileState=MobileState.Load();mobileSequence=mobileState.ReservedSequence;}
        catch{mobileDetail="Não foi possível ler o pareamento protegido do Windows. Seus dados foram preservados.";}
        mobileTimer.Tick+=async(_,_)=>await PollMobileAsync();mobileTimer.Start();
    }
    private void PublishMobile()=>interfaceWebView.CoreWebView2?.PostWebMessageAsJson(JsonSerializer.Serialize(new{type="gpokefarm:mobile-state",paired=mobileState?.Devices.Any(d=>d.Approved&&d.Confirmed)==true,devices=mobileState?.Devices.Select(d=>new{id=d.Id,label=d.Label,approved=d.Approved,confirmed=d.Confirmed}),link=mobileExpires>MobileNow?mobileInviteLink:null,code=mobileExpires>MobileNow?mobileCode:null,expiresAt=mobileExpires,busy=mobileConfigBusy,detail=mobileDetail,origin=MobileOrigin,controller=mobileController}));
    private bool HandleMobileCommand(JsonElement message)
    {
        string? type=Str(message,"type");if(type?.StartsWith("gpokefarm:mobile-",StringComparison.Ordinal)!=true)return false;
        if(type=="gpokefarm:mobile-get")PublishMobile();
        else if(type=="gpokefarm:mobile-invite")_ = CreateMobileInvitationAsync();
        else if(type=="gpokefarm:mobile-approve"&&mobileState!=null)
        {
            string id=Str(message,"deviceId");var d=mobileState.Devices.FirstOrDefault(d=>d.Id==id);var roster=MobileRoster();
            if(d!=null&&roster.Count>0){d.Approved=true;d.Accounts=roster;mobileState.Save();mobileDetail="Autorizado no PC. Confirme as contas no celular.";mobileNextPoll=0;PublishMobile();}
        }
        else if(type=="gpokefarm:mobile-revoke")_ = RevokeMobileAsync(Str(message,"deviceId"));
        else if(type=="gpokefarm:mobile-release"){ReleaseMobileControl();PublishMobile();}
        return true;
    }
    private async Task<JsonElement> MobileRequest(string path,object value,bool auth=true)
    {
        using var request=new HttpRequestMessage(HttpMethod.Post,MobileOrigin+"/api/remote/"+path){Content=new StringContent(JsonSerializer.Serialize(value),Encoding.UTF8,"application/json")};
        if(auth)request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",mobileState!.Token);
        using var response=await mobileHttp.SendAsync(request,mobileStop.Token);
        if(response.Content.Headers.ContentLength>1800000)throw new InvalidDataException();
        using var stream=await response.Content.ReadAsStreamAsync(mobileStop.Token);
        using var json=await JsonDocument.ParseAsync(stream,cancellationToken:mobileStop.Token);
        if(!response.IsSuccessStatusCode)throw new HttpRequestException("O serviço não confirmou a solicitação. Tente novamente em instantes.");
        return json.RootElement.Clone();
    }
    private async Task CreateMobileInvitationAsync()
    {
        if(mobileConfigBusy||mobileState==null)return;mobileConfigBusy=true;mobileDetail="Preparando QR Code…";PublishMobile();
        try
        {
            if(mobileState.Devices.Count>=3)throw new InvalidOperationException("Remova um aparelho antes de adicionar outro.");
            string nonce=MobileProtocol.Token(),code=RandomNumberGenerator.GetInt32(0,100000000).ToString("D8"),prefix=mobileState.Seed+":"+nonce;
            mobileState.Save();
            var result=await MobileRequest("register",new{roomId=mobileState.Room,pcToken=mobileState.Token,inviteHash=MobileProtocol.Hash(prefix),codeVerifier=MobileProtocol.Hash(prefix+":"+code)},false);
            mobileExpires=result.GetProperty("expiresAt").GetInt64();mobileCode=code;mobileInviteLink=MobileInstallUrl+"#room="+mobileState.Room+"&seed="+mobileState.Seed+"&invite="+nonce;
            mobileNextPoll=0;mobileDetail="Escaneie o QR Code e digite o código no celular. Depois autorize o aparelho aqui.";
        }
        catch(Exception ex)when(ex is HttpRequestException or TaskCanceledException or InvalidOperationException or IOException or CryptographicException or JsonException){mobileDetail=ex is InvalidOperationException?ex.Message:"Não foi possível gerar o QR Code. Confira sua conexão e tente novamente.";}
        finally{mobileConfigBusy=false;if(!closingApplication)PublishMobile();}
    }
    private async Task RevokeMobileAsync(string id)
    {
        if(mobileState==null||mobileConfigBusy||!mobileState.Devices.Any(d=>d.Id==id))return;mobileConfigBusy=true;
        try
        {
            // Local revocation takes effect immediately, even if the relay is offline.
            mobileState.Devices.First(d=>d.Id==id).Approved=false;mobileState.Devices.First(d=>d.Id==id).Confirmed=false;mobileState.Save();ReleaseMobileControl();
            await MobileRequest($"pc/{mobileState.Room}/revoke",new{devices=new[]{id}});mobileState.Devices.RemoveAll(d=>d.Id==id);mobileState.Save();mobileDetail="Acesso do aparelho removido.";
        }
        catch(Exception ex)when(ex is HttpRequestException or TaskCanceledException or IOException or CryptographicException or JsonException){mobileDetail="Controle bloqueado neste PC. Conecte-se à internet e remova novamente para concluir a revogação.";}
        finally{mobileConfigBusy=false;if(!closingApplication)PublishMobile();}
    }
    private void ReleaseMobileControl(){mobileController=null;mobileSelected=0;mobileFrames.Clear();mobileFrameHistory.Clear();AtualizarPosicoes();}
    private bool PrepareMobileBrowser(int id,WebView2 browser)
    {
        if(PrepareMobileActionView(id,browser))return true;
        if(mobileController==null||mobileSelected!=id||!readyAccounts.Contains(id))return false;
        browser.Region?.Dispose();browser.Region=null;browser.Bounds=new Rectangle(-6000,0,1280,850);browser.Visible=true;return true;
    }
    private void CheckMobileLocalInput()
    {
        var input=new MobileLastInput{Size=(uint)Marshal.SizeOf<MobileLastInput>()};
        if(GetLastInputInfo(ref input)){if(mobileLastPcInput!=0&&input.Tick!=mobileLastPcInput&&mobileController!=null)ReleaseMobileControl();mobileLastPcInput=input.Tick;}
        if(mobileController!=null&&MobileNow-mobileLastInteraction>=180000)ReleaseMobileControl();
    }
    private async Task PollMobileAsync()
    {
        if(mobileBusy||mobileConfigBusy||mobileState==null||closingApplication||IsDisposed)return;
        CheckMobileLocalInput();if(MobileNow<mobileNextPoll||mobileExpires<MobileNow&&mobileState.Devices.Count==0)return;
        mobileBusy=true;
        try
        {
            var reply=await MobileRequest($"pc/{mobileState.Room}/poll",new{});if(closingApplication)return;
            var devices=reply.GetProperty("devices").EnumerateArray().ToArray();bool changed=false;
            var missing=mobileState.Devices.Where(d=>!devices.Any(row=>Str(row,"id")==d.Id)).ToArray();foreach(var d in missing){mobileState.Devices.Remove(d);changed=true;if(mobileController==d.Id)ReleaseMobileControl();}
            foreach(var row in devices){string id=Str(row,"id");if(!mobileState.Devices.Any(d=>d.Id==id)){mobileState.Devices.Add(new(){Id=id,Label=Str(row,"label")});changed=true;}}
            var roster=MobileRoster();
            foreach(var d in mobileState.Devices.Where(d=>d.Approved))if(roster.Any(p=>!d.Accounts.TryGetValue(p.Key,out var nick)||nick!=p.Value)){d.Approved=false;d.Confirmed=false;changed=true;ReleaseMobileControl();mobileDetail="As contas mudaram. Autorize novamente o acesso do celular.";}
            if(changed){mobileState.Save();PublishMobile();}
            var acks=new List<string>();long now=reply.GetProperty("serverNow").GetInt64();
            foreach(var row in reply.GetProperty("commands").EnumerateArray())
            {
                string id=Str(row,"id"),deviceId=Str(row,"device_id");var d=mobileState.Devices.FirstOrDefault(d=>d.Id==deviceId);acks.Add(id);if(d==null)continue;
                long seq=row.GetProperty("seq").GetInt64();if(seq<=d.Sequence)continue;
                JsonElement command;try{var packet=row.GetProperty("packet").Deserialize<MobilePacket>()!;if(packet.seq!=seq)continue;command=MobileProtocol.Open(MobileProtocol.Key(mobileState.Seed,mobileState.Room),mobileState.Room,"device:"+deviceId,packet);}catch(Exception ex)when(ex is JsonException or CryptographicException or FormatException){continue;}
                // Commit replay protection before any input is dispatched. Uncertain actions are never replayed after restart.
                d.Sequence=seq;mobileState.Save();
                if(now-row.GetProperty("created_at").GetInt64()>15000){MobileResult(command,false,"Ação expirada. Confira a tela atual.");continue;}
                try{await ExecuteMobileAsync(d,command);}catch(Exception ex)when(ex is InvalidOperationException or System.Runtime.InteropServices.COMException or JsonException or ArgumentException or IOException){MobileResult(command,false,"A tela mudou. Atualize a conta antes de tentar novamente.");}
            }
            var active=devices.Any(d=>d.GetProperty("last_seen").GetInt64()>now-45000);
            object? snapshot=active?await BuildMobileSnapshotAsync():null;
            MobilePacket? packetOut=null;if(snapshot!=null)packetOut=MobileProtocol.Seal(MobileProtocol.Key(mobileState.Seed,mobileState.Room),mobileState.Room,"pc",NextMobileSequence(),snapshot);
            await MobileRequest($"pc/{mobileState.Room}/poll",packetOut==null?new{acks,allowedDevices=mobileState.Devices.Where(d=>d.Approved).Select(d=>d.Id).ToArray(),approvedDevices=mobileState.Devices.Where(d=>d.Approved&&d.Confirmed).Select(d=>d.Id).ToArray()}:(object)new{acks,allowedDevices=mobileState.Devices.Where(d=>d.Approved).Select(d=>d.Id).ToArray(),approvedDevices=mobileState.Devices.Where(d=>d.Approved&&d.Confirmed).Select(d=>d.Id).ToArray(),snapshot=packetOut});
            QueueRequestedUpdateNotice();
            await FlushMobilePushAsync();
            mobileNextPoll=MobileNow+(mobileState.PushQueue.Count>0?2000:active?1500:mobileExpires>MobileNow?2000:15000);
        }
        catch(Exception ex)when(ex is HttpRequestException or TaskCanceledException or IOException or CryptographicException or JsonException or InvalidOperationException or System.Runtime.InteropServices.COMException){mobileNextPoll=MobileNow+10000;}
        finally{mobileBusy=false;}
    }
    private static string Str(JsonElement el,string key)=>el.ValueKind==JsonValueKind.Object&&el.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString()??"":"";
    private static double Num(JsonElement el,string key)=>el.ValueKind==JsonValueKind.Object&&el.TryGetProperty(key,out var v)&&v.TryGetDouble(out var n)&&double.IsFinite(n)?n:0;
    private void MobileResult(JsonElement command,bool ok,string detail,object? data=null){mobileResults.Add(new{id=Str(command,"id"),ok,detail,data});if(mobileResults.Count>24)mobileResults.RemoveAt(0);}
    private async Task ExecuteMobileAsync(MobileDevice d,JsonElement c)
    {
        string kind=Str(c,"kind");int id=(int)Num(c,"accountId");var roster=MobileRoster();
        if(kind=="pair-ack")
        {
            if(!d.Approved){MobileResult(c,false,"Autorize este aparelho na janela do computador.");return;}
            if(Str(c,"rosterProof")!=MobileRosterProof()||d.Accounts.Count!=roster.Count||!d.Accounts.All(p=>roster.TryGetValue(p.Key,out var n)&&n==p.Value)||!c.TryGetProperty("accounts",out var ids)||!ids.EnumerateArray().Select(v=>v.GetInt32()).Order().SequenceEqual(roster.Keys.Order())){MobileResult(c,false,"As contas mudaram. Confira e autorize novamente no PC.");return;}
            d.Confirmed=true;mobileState!.Save();mobileExpires=0;mobileInviteLink="";mobileCode="";mobileDetail="Celular pareado. Suas contas continuam conectadas no PC.";PublishMobile();MobileResult(c,true,"Contas confirmadas.");return;
        }
        if(!d.Approved||!d.Confirmed)return;
        if(await HandleMobileServiceAsync(d,c))return;
        if(kind=="release-control"){if(mobileController==d.Id)ReleaseMobileControl();MobileResult(c,true,"Controle devolvido ao PC.");return;}
        if(kind=="activity"){if(mobileController==d.Id)mobileLastInteraction=MobileNow;return;}
        if(kind=="select"||kind=="take-control")
        {
            if(id==0){if(mobileController==d.Id)ReleaseMobileControl();return;}
            if(!roster.TryGetValue(id,out var nick)||!d.Accounts.TryGetValue(id,out var allowed)||nick!=allowed){MobileResult(c,false,"Esta conta precisa ser autorizada novamente no PC.");return;}
            if(mobileController!=null&&mobileController!=d.Id){MobileResult(c,false,"Outro aparelho está controlando o jogo.");return;}
            mobileController=d.Id;mobileSelected=id;mobileLastInteraction=MobileNow;mobileFrames.Clear();mobileFrameHistory.Clear();AtualizarPosicoes();MobileResult(c,true,"Controle no celular. Toque no jogo para interagir.");return;
        }
        if(kind is not("tap" or "scroll" or "drag" or "text" or "key"))return;
        if(mobileController!=d.Id||mobileSelected!=id||!roster.TryGetValue(id,out var owner)||!d.Accounts.TryGetValue(id,out var saved)||owner!=saved||!pokemonBrowsers.TryGetValue(id,out var browser)||!readyAccounts.Contains(id)||browser.CoreWebView2==null||browser.Source?.Scheme!="https"||browser.Source.Host is not("pokeidle.io" or "www.pokeidle.io")){MobileResult(c,false,"Controle indisponível. Abra a conta novamente.");return;}
        var frame=mobileFrameHistory.GetValueOrDefault(id)?.FirstOrDefault(f=>f.Id==Str(c,"frameId"));
        if(frame==null||MobileNow-frame.At>12000||browser.Bounds!=frame.Bounds||browser.ZoomFactor!=frame.Zoom||frame.Nick!=owner){MobileResult(c,false,"A imagem mudou ou expirou. Aguarde a próxima atualização.");return;}
        string state=await browser.CoreWebView2.ExecuteScriptAsync("window.__spkSession?.summary() ?? null");using var json=JsonDocument.Parse(state);
        if(Str(json.RootElement,"trainer")!=owner||!json.RootElement.TryGetProperty("connected",out var connected)||connected.ValueKind!=JsonValueKind.True){MobileResult(c,false,"A identidade da conta mudou. Confira no PC.");return;}
        double x=Num(c,"x"),y=Num(c,"y");if(x<0||x>1||y<0||y>1)return;
        double px=x*frame.CssWidth,py=y*frame.CssHeight;
        string probe="(()=>{const e=document.elementFromPoint("+JsonSerializer.Serialize(px)+","+JsonSerializer.Serialize(py)+");const a=e?.closest('a');return !!e&&!document.querySelector('input[type=password]')&&!e.closest('[data-action=logout]')&&!/logout|sair da conta|desconectar/i.test(e.closest('button,a')?.textContent||'')&&(!a||(!a.href||a.href.startsWith(location.origin+'/')));})()";
        if(kind is "text" or "key")probe="(()=>{const e=document.activeElement;return !!e&&(e.tagName==='INPUT'||e.tagName==='TEXTAREA'||e.isContentEditable)&&e.type!=='password'&&!/pass|senha|token|auth/i.test((e.name||'')+' '+(e.id||''));})()";
        if(await browser.CoreWebView2.ExecuteScriptAsync(probe)!="true"){MobileResult(c,false,"Este campo ou link precisa ser usado diretamente no PC.");return;}
        // Consume the frame before dispatch. Each new input must refer to a fresh image.
        mobileFrames.Remove(id);mobileFrameHistory.Remove(id);mobileLastInteraction=MobileNow;
        async Task Mouse(object data)=>await browser.CoreWebView2.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(data));
        if(kind=="tap"){await Mouse(new{type="mousePressed",x=px,y=py,button="left",clickCount=1});await Mouse(new{type="mouseReleased",x=px,y=py,button="left",clickCount=1});}
        else if(kind=="scroll")await Mouse(new{type="mouseWheel",x=px,y=py,deltaX=0,deltaY=Math.Clamp(Num(c,"delta"),-600,600)});
        else if(kind=="drag")
        {
            double endX=Num(c,"toX"),endY=Num(c,"toY");if(endX<0||endX>1||endY<0||endY>1)return;
            await Mouse(new{type="mousePressed",x=px,y=py,button="left",clickCount=1});
            try{for(int n=1;n<=6;n++)await Mouse(new{type="mouseMoved",x=px+(endX*frame.CssWidth-px)*n/6,y=py+(endY*frame.CssHeight-py)*n/6,button="left",buttons=1});}
            finally{await Mouse(new{type="mouseReleased",x=endX*frame.CssWidth,y=endY*frame.CssHeight,button="left",clickCount=1});}
        }
        else if(kind=="text")
        {
            string text=Str(c,"text");if(text.Length is <1 or >200||text.Any(ch=>char.IsControl(ch)))return;
            await browser.CoreWebView2.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent","{\"type\":\"keyDown\",\"key\":\"a\",\"code\":\"KeyA\",\"windowsVirtualKeyCode\":65,\"modifiers\":2}");
            await browser.CoreWebView2.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent","{\"type\":\"keyUp\",\"key\":\"a\",\"code\":\"KeyA\",\"windowsVirtualKeyCode\":65,\"modifiers\":2}");
            await browser.CoreWebView2.CallDevToolsProtocolMethodAsync("Input.insertText",JsonSerializer.Serialize(new{text}));
        }
        else if(kind=="key"&&Str(c,"key")=="Enter"){await browser.CoreWebView2.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent","{\"type\":\"keyDown\",\"key\":\"Enter\",\"code\":\"Enter\",\"windowsVirtualKeyCode\":13}");await browser.CoreWebView2.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent","{\"type\":\"keyUp\",\"key\":\"Enter\",\"code\":\"Enter\",\"windowsVirtualKeyCode\":13}");}
        MobileResult(c,true,"Ação enviada. Confira o resultado na nova imagem do jogo.");
    }
    private async Task<object> BuildMobileSnapshotAsync()
    {
        var roster=MobileRoster();
        if(MobileNow-mobileReadAt>8000)
        {
            mobileAccounts.Clear();
            foreach(var (id,nick) in roster)
            {
                var browser=pokemonBrowsers[id];if(browser.CoreWebView2==null||browser.Source?.Host is not("pokeidle.io" or "www.pokeidle.io"))continue;
                string raw=await browser.CoreWebView2.ExecuteScriptAsync("(()=>{window.__spkPvp?.read();return {summary:window.__spkSession?.summary()??null,detail:window.__spkSession?.mobile?.()??null,pvp:window.__spkPvp?.summary?.()??null,catalog:window.__gpokefarmAutoMarket?.mobileCatalog?.()??null,sales:window.__spkSales?.summary?.()??null}})()");
                if(raw.Length>100000)continue;
                using var doc=JsonDocument.Parse(raw);mobileAccounts[id]=MobileTelemetry(id,nick,doc.RootElement);
            }
            mobileReadAt=MobileNow;
        }
        var frames=new Dictionary<int,object>();var ids=roster.Keys.ToArray();
        int captureId=mobileSelected>0?mobileSelected:0;
        if(captureId>0&&pokemonBrowsers.TryGetValue(captureId,out var b)&&b.CoreWebView2!=null&&roster.TryGetValue(captureId,out var owner))
        {
            // Capture the existing profile. Never create a second login or transfer session cookies.
            bool hidden=!b.Visible||b.Width<120;Rectangle old=b.Bounds;bool visible=b.Visible;
            if(hidden){b.Region?.Dispose();b.Region=null;b.Bounds=new Rectangle(-6000,0,1280,850);b.Visible=true;await Task.Delay(150);}
            try
            {
                using var geo=JsonDocument.Parse(await b.CoreWebView2.ExecuteScriptAsync("({w:innerWidth,h:innerHeight})"));int cw=(int)Num(geo.RootElement,"w"),ch=(int)Num(geo.RootElement,"h");
                if(cw>0&&ch>0)
                {
                    using var stream=new MemoryStream();await b.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Jpeg,stream);stream.Position=0;
                    using var source=Image.FromStream(stream);int width=Math.Min(source.Width,mobileSelected>0?1152:360),height=(int)((double)source.Height*width/source.Width);
                    using var resized=new Bitmap(width,height);using(var g=Graphics.FromImage(resized)){g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;g.DrawImage(source,0,0,width,height);}
                    using var output=new MemoryStream();using var parameters=new EncoderParameters(1);parameters.Param[0]=new EncoderParameter(System.Drawing.Imaging.Encoder.Quality,70L);resized.Save(output,ImageCodecInfo.GetImageEncoders().First(c=>c.MimeType=="image/jpeg"),parameters);
                    if(output.Length<700000){var frame=new MobileFrame(MobileProtocol.Id(),Convert.ToBase64String(output.ToArray()),width,height,cw,ch,b.Bounds,b.ZoomFactor,MobileNow,owner);mobileFrames[captureId]=frame;var history=mobileFrameHistory.GetValueOrDefault(captureId)??new();history.Add(frame);while(history.Count>3)history.RemoveAt(0);mobileFrameHistory[captureId]=history;frames[captureId]=new{id=frame.Id,image=frame.Image,width,height,at=frame.At};}
                }
            }
            finally{if(hidden&&mobileSelected!=captureId){b.Bounds=old;b.Visible=visible;AtualizarPosicoes();}}
        }
        return new{version=2,accounts=mobileAccounts.Where(p=>roster.ContainsKey(p.Key)).Select(p=>p.Value).ToArray(),frames,orders=mobileState?.Orders.Where(o=>roster.TryGetValue(o.AccountId,out var nick)&&nick==o.Owner).Select(o=>new{id=o.Id,accountId=o.AccountId,key=o.Key,state=o.State,detail=o.Detail,at=o.At}).TakeLast(20).ToArray(),events=mobileEvents.ToArray(),results=mobileResults.ToArray(),controller=mobileController,rosterProof=MobileRosterProof(),at=MobileNow};
    }
    private void RecordMobileEvent(int id,JsonElement message)
    {
        string actor=Str(message,"actorNick"),expected=MobileNick(id)??"",eventId=Str(message,"eventId");if(expected.Length==0||!expected.Equals(actor,StringComparison.OrdinalIgnoreCase)||eventId.Length==0||eventId.Length>160)return;
        string type=Str(message,"type"),kind=Str(message,"kind"),title="";
        if(type=="spk:shiny-event"){if(kind is not("shiny-seen" or "shiny-captured"))return;string pokemon=Str(message,"pokemon");title=(kind=="shiny-captured"?"Shiny capturado! ":"Shiny visto! ")+pokemon;}
        else if(type=="spk:item-event"){string item=Str(message,"item");int itemId=(int)Num(message,"itemId");if(Str(message,"origin")!="battle"||Num(message,"quantity")<1||!IsSpecialDrop(item)&&!new[]{70000,70011,70012,70013,70014,70015,70017,70018,59194,40530}.Contains(itemId)&&!(message.TryGetProperty("outland",out var outland)&&outland.ValueKind==JsonValueKind.True))return;kind="item";string name=itemId switch{70000=>"Bronze Boss Token",70011=>"Fragmento de Chave",70012=>"Fragmento de Shiny Stone",70013=>"Fragmento de Bicicleta",70018=>"Osso do Sacrifício",_=>item};title="Recebeu "+Num(message,"quantity")+"x "+name;}
        else if(type=="spk:market-sale"){
            string currency=Str(message,"currency"),item=Str(message,"item");double amount=Num(message,"amount"),soldAt=Num(message,"soldAt");
            if((Str(message,"origin")!="own-sales-history"&&Str(message,"origin")!="own-sale-event")||currency is not("gold" or "gems")||amount<=0||amount>9007199254740991||amount!=Math.Floor(amount)||soldAt<MobileNow-86400000||soldAt>MobileNow+60000)return;
            string saleKey=id+":"+eventId;if(!RememberMobileEventId(saleKey))return;
            title="Vendido: "+item[..Math.Min(85,item.Length)];kind="market-sale";
            if(desktopPreferences.AllowsDesktopNotice(kind,currency)) {
                var notice=new MobilePushNotice{Title=title,Kind=kind,Currency=currency,Amount=(long)amount,SoldAt=(long)soldAt,At=MobileNow};
                gameAlertToastHost??=new GameAlertToastHost();
                gameAlertToastHost.Show(this,id,PushSaleTitle(notice),()=>{},expected,saleKey,"market-sale",GameAlertToastHost.SafeItemIcon(Str(message,"icon")));
            }
            mobileEvents.Add(new{id=saleKey,title,accountId=id,at=(long)soldAt,kind,currency,amount=(long)amount,soldAt=(long)soldAt});if(mobileEvents.Count>40)mobileEvents.RemoveAt(0);
            QueueMobilePush(saleKey,id,expected,title,kind,currency,(long)amount,(long)soldAt);return;
        }
        else return;
        string key=id+":"+eventId;if(!RememberMobileEventId(key))return;
        mobileEvents.Add(new{id=key,title=title[..Math.Min(title.Length,140)],accountId=id,at=MobileNow,kind});if(mobileEvents.Count>40)mobileEvents.RemoveAt(0);
        QueueMobilePush(key,id,expected,title,kind);
    }
    private void StopMobile(){mobileTimer.Stop();mobileStop.Cancel();mobileTimer.Dispose();mobileHttp.Dispose();mobileStop.Dispose();}
}
