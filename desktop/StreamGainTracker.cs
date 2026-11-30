namespace G_Pokefarm;
internal sealed record StreamGainRow(int accountId,string platform,string name,long openedAt,int? baseline,int? balance,long received,long spent,long reductions,long lastReadAt,long lastCreditAt,bool incomplete,string? avatar=null);
internal sealed class StreamGainTracker{
 private readonly Dictionary<string,StreamGainRow> rows=new(StringComparer.OrdinalIgnoreCase);
 private readonly Dictionary<string,string> identities=new(StringComparer.OrdinalIgnoreCase);
 private static string Key(int account,string platform,string name)=>account+":"+platform+":"+name.ToLowerInvariant();
 internal StreamGainRow[] Rows=>rows.Values.ToArray();
 internal void Sync(IEnumerable<(int account,string platform,string name)> open,long now){
  var keys=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var (account,platform,name) in open){string key=Key(account,platform,name);keys.Add(key);if(!rows.ContainsKey(key))rows[key]=new(account,platform,name,now,null,null,0,0,0,0,0,false);}
  foreach(string key in rows.Keys.Where(k=>!keys.Contains(k)).ToArray())rows.Remove(key);
 }
 internal void Reset(int account,string platform){foreach(string key in rows.Where(p=>p.Value.accountId==account&&p.Value.platform==platform).Select(p=>p.Key).ToArray())rows.Remove(key);}
 internal void Identify(int account,string platform,string? username){if(string.IsNullOrWhiteSpace(username))return;string key=account+":"+platform;if(identities.TryGetValue(key,out var old)&&!old.Equals(username,StringComparison.OrdinalIgnoreCase))Reset(account,platform);identities[key]=username;}
 internal void SetAvatar(int account,string name,string avatar){string key=Key(account,"Twitch",name);if(rows.TryGetValue(key,out var old))rows[key]=old with{avatar=avatar};}
 internal bool Observe(int account,string platform,string name,int points,bool approximate,long now){
  string key=Key(account,platform,name);if(approximate||points<0||!rows.TryGetValue(key,out var old)||now<old.lastReadAt)return false;
  if(old.balance==null){rows[key]=old with{baseline=points,balance=points,lastReadAt=now};return true;}
  bool gap=now-old.lastReadAt>120000;long delta=(long)points-old.balance.Value;
  rows[key]=old with{balance=points,lastReadAt=now,received=old.received+(delta>0?delta:0),reductions=old.reductions+(delta<0?-delta:0),lastCreditAt=gap||delta<0?0:delta>0?now:old.lastCreditAt,incomplete=old.incomplete||gap||delta<0};return true;
 }
 internal void ConfirmedBalance(int account,string name,int? before,int after,long attemptedAt,long completedAt){
  if(!rows.TryGetValue(Key(account,"Twitch",name),out var old)||old.lastReadAt>attemptedAt||after<0)return;
  if(before is >=0)Observe(account,"Twitch",name,before.Value,false,attemptedAt);
  Observe(account,"Twitch",name,after,false,completedAt);
 }
 internal void Debit(int account,string name,int cost,int? after,long now){
  string key=Key(account,"Twitch",name);if(cost<1||!rows.TryGetValue(key,out var old))return;
  // Keep confirmed spending separate. Never fabricate credits masked by a debit.
  rows[key]=old with{spent=old.spent+cost,incomplete=true};
  // A delayed redemption response must not overwrite a newer DOM balance.
 }
}
