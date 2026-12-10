using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace G_Pokefarm;

public sealed partial class ShellForm
{
    private async Task ApplyLiveExtensionsAsync(int accountId,CoreWebView2Profile profile)
    {
        foreach(var definition in ExtensionPackages.Catalog.Where(d=>d.LiveOnly)){
            var installed=(await profile.GetBrowserExtensionsAsync()).FirstOrDefault(e=>e.Id==definition.Id);
            if(!desktopPreferences.Extensions.TryGetValue(definition.Id,out var preference)){
                if(installed!=null)await installed.RemoveAsync();
                continue;
            }
            string? path=ExtensionPackages.InstalledPath(definition,preference);
            if(path==null||!File.Exists(Path.Combine(path,"manifest.json")))continue;
            installed??=await profile.AddBrowserExtensionAsync(path);
            await installed.EnableAsync(preference.EnabledAccounts.Contains(accountId));
        }
    }

    private async Task WithDefinitionProfileAsync(ExtensionDefinition definition,int accountId,Func<CoreWebView2Profile,Task> action)
    {
        if(!definition.LiveOnly){await WithExtensionProfileAsync(accountId,action);return;}
        if(streamTabsWindows.TryGetValue(accountId,out var live)&&!live.IsDisposed){await live.WithProfileAsync(action);return;}
        string folder=Path.Combine(DesktopPreferences.Folder,"StreamBrowserProfiles",$"Account_{accountId}");
        var env=await CoreWebView2Environment.CreateAsync(userDataFolder:folder,options:new(){AreBrowserExtensionsEnabled=true});
        using var view=new WebView2{Bounds=new Rectangle(-5000,0,20,20)};
        Controls.Add(view);await view.EnsureCoreWebView2Async(env);
        await action(view.CoreWebView2.Profile);
    }

    private async Task<string> ReloadDefinitionAccountsAsync(ExtensionDefinition definition,int[] ids)
    {
        if(!definition.LiveOnly)return await ReloadExtensionAccountsAsync(ids);
        foreach(int id in ids){
            if(streamTabsWindows.TryGetValue(id,out var live)&&!live.IsDisposed)await live.RefreshLiveExtensionsAsync();
        }
        return "Lives abertas recarregadas. Na Twitch, abra o menu BetterTTV e ative Auto-claim Bonus Channel Points. O coletor do hub continua funcionando até o resgate da extensão ser ativado e evita cliques duplicados depois disso.";
    }
}
