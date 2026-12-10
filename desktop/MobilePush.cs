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
    public string? Currency {get;set;}
    public long? Amount {get;set;}
    public long? SoldAt {get;set;}
    public List<string> Delivered {get;set;}=new();
}
public sealed partial class ShellForm
{
    private long NextMobileSequence()
    {
        if(mobileState==null)throw new InvalidOperationException();
        if(mobileSequence>=mobileState.ReservedSequence){mobileState.ReservedSequence=mobileSequence+1024;mobileState.Save();}return ++mobileSequence;
    }
    private void QueueMobilePush(string eventId,int accountId,string nick,string title,string kind,string? currency=null,long? amount=null,long? soldAt=null)
    {
        if(!desktopPreferences.AllowsNotice(kind,title,currency))return;
        if(mobileState==null||!mobileState.Devices.Any(d=>d.Approved&&d.Confirmed&&d.Accounts.TryGetValue(accountId,out var owner)&&owner.Equals(nick,StringComparison.OrdinalIgnoreCase)))return;
        string id=MobileProtocol.Hash(mobileState.Room+":"+eventId);if(mobileState.PushQueue.Any(n=>n.Id==id))return;
        mobileState.PushQueue.RemoveAll(n=>n.At<MobileNow-1800000||!desktopPreferences.AllowsNotice(n.Kind,n.Title,n.Currency));
        if(mobileState.PushQueue.Count>=128)mobileState.PushQueue.RemoveAt(0);
        mobileState.PushQueue.Add(new(){Id=id,AccountId=accountId,Nick=nick,Title=title[..Math.Min(180,title.Length)],Kind=kind,At=MobileNow,Currency=currency,Amount=amount,SoldAt=soldAt});mobileNextPoll=0;
        try{mobileState.Save();}catch(Exception ex)when(ex is IOException or System.Security.Cryptography.CryptographicException or UnauthorizedAccessException){}
    }
    private static string PushSaleTitle(MobilePushNotice n){if(n.Kind!="market-sale"||n.Amount==null)return n.Title;decimal value=n.Amount.Value;string unit=value>=1000000000?"B":value>=1000000?"M":value>=1000?"mil":"";decimal size=value>=1000000000?1000000000:value>=1000000?1000000:value>=1000?1000:1;string formatted=(Math.Floor(value/size*10)/10).ToString("0.#",System.Globalization.CultureInfo.InvariantCulture)+unit;var zone=TimeZoneInfo.FindSystemTimeZoneById("E. South America Standard Time");string time=TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeMilliseconds(n.SoldAt??n.At),zone).ToString("HH:mm");return n.Title+" · "+formatted+" "+(n.Currency=="gems"?"gemas":"gold")+" · "+time;}
    private async Task FlushMobilePushAsync()
    {
        if(mobileState==null||mobileState.PushQueue.Count==0||closingApplication)return;
        mobileState.PushQueue.RemoveAll(n=>n.At<MobileNow-1800000||!desktopPreferences.AllowsNotice(n.Kind,n.Title,n.Currency));
        foreach(var notice in mobileState.PushQueue.Take(8).ToArray())
        {
            var devices=mobileState.Devices.Where(d=>d.Approved&&d.Confirmed&&d.Accounts.TryGetValue(notice.AccountId,out var owner)&&owner.Equals(notice.Nick,StringComparison.OrdinalIgnoreCase)).ToArray();
            var targets=devices.Where(d=>!notice.Delivered.Contains(d.Id)).Select(d=>new{deviceId=d.Id,packet=MobileProtocol.Seal(MobileProtocol.Key(mobileState.Seed,mobileState.Room),mobileState.Room,"push:"+d.Id,NextMobileSequence(),new{id=notice.Id,accountId=notice.AccountId,nick=notice.Nick,title=PushSaleTitle(notice),shortTitle=notice.Title,marketSale=notice.Kind=="market-sale",kind=notice.Kind=="market-sale"?"item":notice.Kind,at=notice.At,currency=notice.Currency,amount=notice.Amount,soldAt=notice.SoldAt})}).ToArray();
            if(targets.Length==0){mobileState.PushQueue.Remove(notice);continue;}
            var reply=await MobileRequest($"pc/{mobileState.Room}/push",new{eventId=notice.Id,kind=notice.Kind,packets=targets});
            if(notice.Kind=="market-sale"||notice.Kind=="test"&&notice.Title.StartsWith("Sistema pronto!",StringComparison.Ordinal)){
                var states=reply.GetProperty("results").EnumerateArray().Select(row=>Str(row,"state")).ToArray();
                try{File.WriteAllText(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"G_Pokefarm",notice.Kind=="market-sale"?"sale-delivery-status.json":"update-ready-delivery.json"),JsonSerializer.Serialize(new{revision="sales-mobile-r12",at=MobileNow,states,accepted=states.Contains("sent")}));}catch(IOException){}
            }
            foreach(var row in reply.GetProperty("results").EnumerateArray())if(Str(row,"state") is "sent" or "filtered" or "disabled" or "expired" or "failed")notice.Delivered.Add(Str(row,"deviceId"));
            if(devices.All(d=>notice.Delivered.Contains(d.Id)))mobileState.PushQueue.Remove(notice);
            mobileState.Save();
        }
    }
}
