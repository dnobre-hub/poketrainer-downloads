using System.Text.Json;
using Microsoft.Web.WebView2.WinForms;

namespace G_Pokefarm;

public sealed partial class ShellForm
{
    private readonly Dictionary<string,(int AccountId,string Owner,TaskCompletionSource<JsonElement> Completion)> mobileServiceRequests=new();
    private readonly Dictionary<string,(string DeviceId,int AccountId,string Owner,JsonElement Data)> mobileQuotes=new();
    private static readonly HashSet<string> MobileItemKeys=new(StringComparer.Ordinal){"b1","b2","b3","b4","i200","i201","i202","i203","i204","i70070","i205","i206"};
    private void ReceiveMobileService(int accountId,JsonElement message)
    {
        string requestId=Str(message,"requestId");
        if(!mobileServiceRequests.TryGetValue(requestId,out var pending)||pending.AccountId!=accountId||MobileNick(accountId)!=pending.Owner||Str(message,"owner")!=pending.Owner||!message.TryGetProperty("result",out var result)||result.ValueKind!=JsonValueKind.Object||result.GetRawText().Length>6000)return;
        pending.Completion.TrySetResult(result.Clone());
    }
    private async Task<JsonElement> CallMobileGameAsync(int accountId,string owner,string operation,bool buying=false)
    {
        if(!pokemonBrowsers.TryGetValue(accountId,out var browser)||browser.IsDisposed||browser.CoreWebView2==null||!readyAccounts.Contains(accountId)||browser.Source?.Scheme!="https"||browser.Source.Host is not("pokeidle.io" or "www.pokeidle.io")||MobileNick(accountId)!=owner)throw new InvalidOperationException("A conta não está pronta no PC.");
        if(mobileActionAccount!=0||desktopReloading||extensionWorking)throw new InvalidOperationException("Aguarde a acao em andamento.");
        bool wasGrid=await browser.CoreWebView2.ExecuteScriptAsync("document.documentElement.classList.contains('spk-hub-grid')")=="true";
        if(browser.IsDisposed)throw new InvalidOperationException("A conta foi fechada.");
        string requestId=MobileProtocol.Id();var completion=new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);mobileServiceRequests.Add(requestId,(accountId,owner,completion));
        bool wasVisible=browser.Visible;var bounds=browser.Bounds;double zoom=browser.ZoomFactor;var region=browser.Region;browser.Region=null;
        mobileActionBounds=new Rectangle(112,90,Math.Max(1280,ClientSize.Width-124),Math.Max(850,ClientSize.Height-102));mobileActionAccount=accountId;
        try
        {
            AtualizarPosicoes();browser.ZoomFactor=1;
            await browser.CoreWebView2.ExecuteScriptAsync("window.__spkGridLayout?.setEnabled(false);void 0;");await Task.Delay(250);
            using(var check=JsonDocument.Parse(await browser.CoreWebView2.ExecuteScriptAsync("window.__spkSession?.summary()??null")))if(Str(check.RootElement,"trainer")!=owner||!check.RootElement.TryGetProperty("connected",out var connected)||connected.ValueKind!=JsonValueKind.True)throw new InvalidOperationException("A identidade da conta mudou. Atualize o painel.");
            string exit=UltraEconomyAgent.Script.Replace("__DESIRED__","false",StringComparison.Ordinal),restore=UltraEconomyAgent.Script.Replace("__DESIRED__","true",StringComparison.Ordinal);
            string script="(async()=>{let result;const owner="+JsonSerializer.Serialize(owner)+",same=()=>window.__spkSession?.summary()?.trainer===owner,wasUltra=document.documentElement.classList.contains('modo-ultra');try{if(!same())throw Error('A conta mudou.');if(wasUltra){const exited=await "+exit+";if(!exited.success)throw Error(exited.error||'Nao foi possivel sair do Ultra.');await new Promise(r=>setTimeout(r,200));}if(!same())throw Error('A conta mudou.');result=await ("+operation+");}catch(e){result={ok:false,state:'"+(buying?"uncertain":"blocked")+"',detail:String(e.message||e).slice(0,180)}}finally{if((wasUltra||"+(buying?"true":"false")+"&&result?.ok===true)&&same()){try{const restored=await "+restore+";result={...result,ultraRestored:restored.success};if(!restored.success)result.detail=(result.detail||'')+' Confira o modo Ultra no PC.';}catch{result={...result,ultraRestored:false,detail:(result?.detail||'')+' Confira o modo Ultra no PC.'}}}}window.chrome.webview.postMessage({type:'spk:mobile-service-result',requestId:"+JsonSerializer.Serialize(requestId)+",owner,result:result||{ok:false,state:'unknown',detail:'Aguardando confirmacao do jogo.'}})})();void 0;";
            await browser.CoreWebView2.ExecuteScriptAsync(script);return await completion.Task.WaitAsync(TimeSpan.FromSeconds(45),mobileStop.Token);
        }
        finally
        {
            mobileServiceRequests.Remove(requestId);
            try{if(!browser.IsDisposed&&browser.CoreWebView2!=null){try{await browser.CoreWebView2.ExecuteScriptAsync("window.__spkGridLayout?.setEnabled("+(wasGrid?"true":"false")+");void 0;");}catch(Exception ex)when(ex is InvalidOperationException or System.Runtime.InteropServices.COMException){}browser.ZoomFactor=zoom;browser.Region?.Dispose();browser.Region=region;region=null;browser.Bounds=bounds;browser.Visible=wasVisible;}}
            finally{region?.Dispose();mobileActionAccount=0;AtualizarPosicoes();}
        }
    }
    private Task<JsonElement> CallMobileMarketAsync(int accountId,string owner,string action,params object[] parameters)
    {
        string method=action switch{"quote"=>"mobileQuote","buy"=>"mobileBuy","status"=>"mobileOrderStatus","clear"=>"mobileClear",_=>throw new InvalidOperationException("Acao invalida.")};
        string args=string.Join(",",new object[]{owner}.Concat(parameters).Select(v=>JsonSerializer.Serialize(v)));
        return CallMobileGameAsync(accountId,owner,"window.__gpokefarmAutoMarket."+method+"("+args+")",action=="buy");
    }
    private async Task<bool> HandleMobileServiceAsync(MobileDevice device,JsonElement command)
    {
        string kind=Str(command,"kind");if(kind is not("market-quote" or "market-buy" or "market-status" or "market-clear" or "refresh" or "pvp-refresh" or "session-reset" or "push-test"))return false;
        if(kind is "refresh" or "pvp-refresh"){mobileReadAt=0;MobileResult(command,true,"Dados solicitados ao jogo.");return true;}
        if(kind=="push-test"){var account=device.Accounts.FirstOrDefault(p=>MobileNick(p.Key)==p.Value);if(account.Key>0){QueueMobilePush("test:"+MobileProtocol.Id(),account.Key,account.Value,"Teste do PokeTrainer. As notificações deste aparelho estão sendo verificadas.","test");MobileResult(command,true,"Teste enviado ao serviço de notificações. Confira o celular.");}else MobileResult(command,false,"Nenhuma conta pronta para o teste.");return true;}
        int accountId=(int)Num(command,"accountId");string? owner=MobileNick(accountId);
        if(owner==null||!device.Accounts.TryGetValue(accountId,out var authorized)||owner!=authorized){MobileResult(command,false,"Autorize esta conta novamente no PC.");return true;}
        if(mobileController!=null&&mobileController!=device.Id){MobileResult(command,false,"Outro aparelho está usando a conta.");return true;}
        try
        {
            if(kind=="market-clear")
            {
                string key=Str(command,"key");if(!MobileItemKeys.Contains(key)||!command.TryGetProperty("confirmed",out var confirmed)||confirmed.ValueKind!=JsonValueKind.True){MobileResult(command,false,"Confirme o item e a conta antes de remover a pendencia.");return true;}
                var result=await CallMobileMarketAsync(accountId,owner,"clear",key);bool ok=result.TryGetProperty("ok",out var cleared)&&cleared.ValueKind==JsonValueKind.True;
                if(ok){foreach(var order in mobileState!.Orders.Where(o=>o.AccountId==accountId&&o.Owner==owner&&o.Key==key&&o.State is "pending" or "uncertain")){order.State="reviewed";order.Detail="Pendencia removida apos conferencia manual. Nenhuma compra reenviada.";}mobileState.Save();mobileReadAt=0;}
                MobileResult(command,ok,Str(result,"detail"),new{accountId,state=ok?"reviewed":"blocked"});return true;
            }
            if(kind=="session-reset")
            {
                string expected=Str(command,"sessionId");if(expected.Length is <1 or >180){MobileResult(command,false,"Atualize a conta antes de zerar a sessão.");return true;}
                if(!pokemonBrowsers.TryGetValue(accountId,out var target)||target.CoreWebView2==null||target.Source?.Host is not("pokeidle.io" or "www.pokeidle.io")){MobileResult(command,false,"A conta não está pronta.");return true;}
                var result=await CallMobileGameAsync(accountId,owner,"window.__spkSession.reset("+JsonSerializer.Serialize(owner)+","+JsonSerializer.Serialize(expected)+")");bool ok=result.ValueKind==JsonValueKind.Object&&result.TryGetProperty("ok",out var success)&&success.ValueKind==JsonValueKind.True;
                if(ok)mobileReadAt=0;MobileResult(command,ok,ok?"Sessão zerada. Os novos ganhos começam agora.":"A sessão mudou. Atualize antes de zerar.",new{accountId,sessionReset=ok});return true;
            }
            if(kind=="market-quote")
            {
                if(mobileState!.Orders.Any(o=>o.Owner==owner&&o.AccountId==accountId&&o.State is "pending" or "uncertain")){MobileResult(command,false,"Existe um pedido aguardando conferência. Atualize o estado no Market ou confira a pendência no Auto Market do PC.");return true;}
                string key=Str(command,"key");double qty=Num(command,"quantity");
                if(!MobileItemKeys.Contains(key)||qty<1||qty>9999||qty!=Math.Truncate(qty)){MobileResult(command,false,"Escolha um item e uma quantidade entre 1 e 9.999.");return true;}
                string quoteId=MobileProtocol.Id();var result=await CallMobileMarketAsync(accountId,owner,"quote",key,(int)qty,quoteId);
                bool ok=result.TryGetProperty("ok",out var success)&&success.ValueKind==JsonValueKind.True;
                if(ok&&result.TryGetProperty("quote",out var quote)&&Str(quote,"id")==quoteId&&Str(quote,"owner")==owner&&Str(quote,"key")==key&&Num(quote,"quantity")==qty)
                {
                    foreach(var id in mobileQuotes.Where(p=>Num(p.Value.Data,"expiresAt")<MobileNow).Select(p=>p.Key).ToArray())mobileQuotes.Remove(id);
                    mobileQuotes[quoteId]=(device.Id,accountId,owner,quote.Clone());MobileResult(command,true,Str(result,"detail"),new{quote=quote.Clone(),accountId});
                }
                else MobileResult(command,false,Str(result,"detail"));
                return true;
            }
            if(kind=="market-buy")
            {
                string quoteId=Str(command,"quoteId");
                if(!mobileQuotes.Remove(quoteId,out var quote)||quote.DeviceId!=device.Id||quote.AccountId!=accountId||quote.Owner!=owner||Num(quote.Data,"expiresAt")<MobileNow){MobileResult(command,false,"A consulta expirou. Confira o preço novamente.");return true;}
                if(mobileState!.Orders.Any(o=>o.Owner==owner&&o.AccountId==accountId&&o.State is "pending" or "uncertain")){MobileResult(command,false,"Existe um pedido aguardando confirmação. Atualize o estado da compra.");return true;}
                var order=new MobilePurchase{Id=MobileProtocol.Id(),DeviceId=device.Id,AccountId=accountId,Owner=owner,Key=Str(quote.Data,"key"),At=MobileNow};
                mobileState.Orders.RemoveAll(o=>o.State is not("pending" or "uncertain")&&o.At<MobileNow-86400000);mobileState.Orders.Add(order);mobileState.Save();
                try
                {
                    var result=await CallMobileMarketAsync(accountId,owner,"buy",quoteId,order.Id);order.State=Str(result,"state");order.Detail=Str(result,"detail");
                    if(order.State is not("complete" or "blocked" or "uncertain"))order.State="uncertain";
                    mobileState.Save();mobileReadAt=0;MobileResult(command,order.State=="complete",order.Detail,new{orderId=order.Id,state=order.State,accountId});
                }
                catch(Exception ex)when(ex is TimeoutException or OperationCanceledException or InvalidOperationException or System.Runtime.InteropServices.COMException){order.State="uncertain";order.Detail="Sem confirmação do pedido. Confira o estoque no PC antes de repetir.";mobileState.Save();MobileResult(command,false,order.Detail,new{orderId=order.Id,state=order.State,accountId});}
                return true;
            }
            foreach(var order in mobileState!.Orders.Where(o=>o.AccountId==accountId&&o.Owner==owner&&o.DeviceId==device.Id&&o.State is "pending" or "uncertain").Take(8))
            {
                var result=await CallMobileMarketAsync(accountId,owner,"status",order.Id);string state=Str(result,"state");if(state is "complete" or "blocked" or "reviewed"){order.State=state;order.Detail=Str(result,"detail");mobileState.Save();}
            }
            mobileReadAt=0;MobileResult(command,true,"Estado dos pedidos atualizado.");return true;
        }
        catch(Exception ex)when(ex is InvalidOperationException or TimeoutException or System.Runtime.InteropServices.COMException or JsonException or IOException){MobileResult(command,false,ex is InvalidOperationException?ex.Message:"O jogo não confirmou a solicitação. Confira no PC.");return true;}
    }
    private static object MobileTelemetry(int id,string owner,JsonElement pack)
    {
        var s=pack.TryGetProperty("summary",out var ss)?ss:default;
        var meta=pack.TryGetProperty("detail",out var detail)&&Str(detail,"trainer")==owner?detail:default;
        var p=s.ValueKind==JsonValueKind.Object&&s.TryGetProperty("pokemon",out var poke)?poke:default;
        var session=s.ValueKind==JsonValueKind.Object&&s.TryGetProperty("session",out var se)?se:default;
        JsonElement? Field(JsonElement el,string key)=>el.ValueKind==JsonValueKind.Object&&el.TryGetProperty(key,out var v)&&v.ValueKind is not(JsonValueKind.Null or JsonValueKind.Undefined)?v.Clone():null;
        bool Flag(JsonElement el,string key)=>el.ValueKind==JsonValueKind.Object&&el.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.True;
        return new{id,nick=owner,connected=Str(s,"trainer")==owner&&Flag(s,"connected"),level=Num(s,"trainerLevel"),pokemon=Str(p,"name"),speciesId=Num(p,"speciesId"),pokemonLevel=Num(p,"level"),portrait=Str(p,"sprite") is string art&&art.Length<32000&&System.Text.RegularExpressions.Regex.IsMatch(art,"^data:image/png;base64,[A-Za-z0-9+/=]+$")?art:null,shiny=Flag(p,"shiny"),sessionId=Str(session,"id"),startedAt=Num(session,"startedAt"),hp=Num(p,"hp"),maxHp=Num(p,"maxHp"),progress=Field(p,"progress"),trainerProgress=Field(s,"trainerProgress"),xpH=Field(session,"xpTrainerH"),goldH=Field(session,"goldH"),gold=Field(s,"gold"),xp=Num(session,"xpTrainer"),xpPokemon=Num(session,"xpPokemon"),earnedGold=Num(session,"gold"),kills=Num(session,"kills"),shinySeen=Num(session,"shinySeen"),shinyCaught=Num(session,"shinyCaught"),rareDrops=Num(session,"rareDrops"),status=Str(s,"status"),hunt=Str(s,"hunt"),region=Str(meta,"region"),outland=Flag(meta,"outland"),lastBattleAt=Num(meta,"lastBattleAt"),elapsedMs=Num(session,"elapsedMs"),captures=Field(meta,"captures"),drops=Field(meta,"drops"),inventory=Field(pack,"catalog")??Field(meta,"inventory"),sales=pack.TryGetProperty("sales",out var sales)&&Str(sales,"trainer")==owner?sales.Clone():(JsonElement?)null,pvp=Field(pack,"pvp")};
    }
}
