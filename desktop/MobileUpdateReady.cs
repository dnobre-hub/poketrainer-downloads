namespace G_Pokefarm;
public sealed partial class ShellForm
{
    // One completion notice explicitly requested for this update. Persisted to avoid repeat notices.
    partial void QueueRequestedUpdateNotice()
    {
        const string revision="sales-mobile-r12";
        if(mobileState==null||mobileState.LastReadyNotice==revision||MobileRoster().Count!=4||
           !streamTabsWindows.TryGetValue(1,out var lives)||lives.IsDisposed)return;
        string? nick=MobileNick(1);if(nick==null||!mobileState.Devices.Any(d=>d.Approved&&d.Confirmed))return;
        // The existing control-notice kind reaches phones still on the previous service worker.
        QueueMobilePush("ready:"+revision,1,nick,"Sistema pronto! Avisos de vendas atualizados. O hub e as lives da primeira conta estão abertos.","test");
        mobileState.LastReadyNotice=revision;mobileState.Save();
    }
}
