namespace G_Pokefarm;

internal sealed class MobilePurchase
{
    public string Id {get;set;}="";
    public string DeviceId {get;set;}="";
    public string Owner {get;set;}="";
    public string Key {get;set;}="";
    public int AccountId {get;set;}
    public string State {get;set;}="pending";
    public string Detail {get;set;}="Aguardando confirmação do jogo.";
    public long At {get;set;}
}
