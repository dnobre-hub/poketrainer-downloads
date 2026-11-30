using System.Text.Json;

namespace G_Pokefarm;

internal sealed class MobilePushNotice
{
    public string Id {get;set;}="";
    public int AccountId {get;set;}
    public string Nick {get;set;}="";
    public string Title {get;set;}="";
    public string Kind {get;set;}="item";
    public long At {get;set;}
    public List<string> Delivered {get;set;}=new();
}
public sealed partial class ShellForm
{
    private long NextMobileSequence()
    {
        if(mobileState==null)throw new InvalidOperationException();
        if(mobileSequence>=mobileState.ReservedSequence){mobileState.ReservedSequence=mobileSequence+1024;mobileState.Save();}return ++mobileSequence;
    }
    private void QueueMobilePush(string eventId,int accountId,string nick,string title,string kind)
    {
        if(mobileState==null||!mobileState.Devices.Any(d=>d.Approved&&d.Confirmed&&d.Accounts.TryGetValue(accountId,out var owner)&&owner.Equals(nick,StringComparison.OrdinalIgnoreCase)))return;
        string id=MobileProtocol.Hash(mobileState.Room+":"+eventId);if(mobileState.PushQueue.Any(n=>n.Id==id))return;
        mobileState.PushQueue.RemoveAll(n=>n.At<MobileNow-1800000);
        if(mobileState.PushQueue.Count>=128)mobileState.PushQueue.RemoveAt(0);
        mobileState.PushQueue.Add(new(){Id=id,AccountId=accountId,Nick=nick,Title=title[..Math.Min(180,title.Length)],Kind=kind,At=MobileNow});mobileNextPoll=0;
        try{mobileState.Save();}catch(Exception ex)when(ex is IOException or System.Security.Cryptography.CryptographicException or UnauthorizedAccessException){}
    }
    private async Task FlushMobilePushAsync()
    {
        if(mobileState==null||mobileState.PushQueue.Count==0||closingApplication)return;
        mobileState.PushQueue.RemoveAll(n=>n.At<MobileNow-1800000);
        foreach(var notice in mobileState.PushQueue.Take(8).ToArray())
        {
            var devices=mobileState.Devices.Where(d=>d.Approved&&d.Confirmed&&d.Accounts.TryGetValue(notice.AccountId,out var owner)&&owner.Equals(notice.Nick,StringComparison.OrdinalIgnoreCase)).ToArray();
            var targets=devices.Where(d=>!notice.Delivered.Contains(d.Id)).Select(d=>new{deviceId=d.Id,packet=MobileProtocol.Seal(MobileProtocol.Key(mobileState.Seed,mobileState.Room),mobileState.Room,"push:"+d.Id,NextMobileSequence(),new{id=notice.Id,accountId=notice.AccountId,nick=notice.Nick,title=notice.Title,kind=notice.Kind,at=notice.At})}).ToArray();
            if(targets.Length==0){mobileState.PushQueue.Remove(notice);continue;}
            var reply=await MobileRequest($"pc/{mobileState.Room}/push",new{eventId=notice.Id,kind=notice.Kind,packets=targets});
            foreach(var row in reply.GetProperty("results").EnumerateArray())if(Str(row,"state") is "sent" or "filtered" or "disabled" or "expired" or "failed")notice.Delivered.Add(Str(row,"deviceId"));
            if(devices.All(d=>notice.Delivered.Contains(d.Id)))mobileState.PushQueue.Remove(notice);
            mobileState.Save();
        }
    }
}
