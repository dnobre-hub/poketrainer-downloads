using System.Security.Cryptography;
using System.Text.Json;

namespace G_Pokefarm;

internal sealed class MobileDevice
{
    public string Id {get;set;}="";
    public string Label {get;set;}="Celular";
    public bool Approved {get;set;}
    public bool Confirmed {get;set;}
    public long Sequence {get;set;}
    public Dictionary<int,string> Accounts {get;set;}=new();
}
internal sealed class MobileState
{
    public string Room {get;set;}=MobileProtocol.Id();
    public string Token {get;set;}=MobileProtocol.Token();
    public string Seed {get;set;}=MobileProtocol.Token();
    public long ReservedSequence {get;set;}
    public string? LastReadyNotice {get;set;}
    public List<MobileDevice> Devices {get;set;}=new();
    public List<MobilePurchase> Orders {get;set;}=new();
    public List<MobilePushNotice> PushQueue {get;set;}=new();
    private static readonly string FilePath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"G_Pokefarm","mobile-pairing-v1.dat");
    public static MobileState Load()
    {
        if(!File.Exists(FilePath))return new();
        var bytes=ProtectedData.Unprotect(File.ReadAllBytes(FilePath),null,DataProtectionScope.CurrentUser);
        var state=JsonSerializer.Deserialize<MobileState>(bytes)??throw new InvalidDataException("Pareamento inválido.");
        if(state.Room.Length!=32||MobileProtocol.Bytes(state.Seed).Length!=32||MobileProtocol.Bytes(state.Token).Length!=32||state.Devices.Count>3)throw new InvalidDataException("Pareamento inválido.");
        return state;
    }
    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        string temp=FilePath+".new";
        try{File.WriteAllBytes(temp,ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(this),null,DataProtectionScope.CurrentUser));File.Move(temp,FilePath,true);}
        finally{if(File.Exists(temp))File.Delete(temp);}
    }
}
