using System.Text.Json;
namespace G_Pokefarm;
public sealed partial class ShellForm{
 private readonly Dictionary<int,LiveChannelExclusions> channelExclusionsByAccount=new();
 private LiveChannelExclusions ChannelExclusionsFor(int accountId){if(!channelExclusionsByAccount.TryGetValue(accountId,out var store)){var folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"G_Pokefarm");store=new(Path.Combine(folder,$"live-excluded-channels-account-{accountId}.json"),Path.Combine(folder,"live-excluded-channels.json"));channelExclusionsByAccount.Add(accountId,store);}return store;}
 private void SendChannelExclusions()=>PostHuntMessage(new{type="gpokefarm:live-channel-exclusions",excluded=ChannelExclusionsFor(1).Entries,excludedByAccount=Enumerable.Range(1,4).ToDictionary(id=>id.ToString(),id=>ChannelExclusionsFor(id).Entries),errorsByAccount=Enumerable.Range(1,4).ToDictionary(id=>id.ToString(),id=>ChannelExclusionsFor(id).Error)});
 private void ChangeChannelExclusions(JsonElement message){
  if(!message.TryGetProperty("accountId",out var account)||!account.TryGetInt32(out int accountId)||accountId is <1 or >4){SendChannelExclusions();return;}
  var store=ChannelExclusionsFor(accountId);var previous=store.Entries;bool changed=false;
  if(message.TryGetProperty("restoreAll",out var all)&&all.ValueKind==JsonValueKind.True)changed=store.RestoreAll();
  else if(message.TryGetProperty("channels",out var channels)&&channels.ValueKind==JsonValueKind.Array&&channels.GetArrayLength()<=1000&&channels.EnumerateArray().All(c=>c.ValueKind==JsonValueKind.String)&&message.TryGetProperty("excluded",out var blocked)&&blocked.ValueKind is JsonValueKind.True or JsonValueKind.False)changed=store.SetMany(channels.EnumerateArray().Select(c=>c.GetString()!).ToArray(),blocked.GetBoolean());
  SendChannelExclusions();if(!changed)return;
  if(streamTabsWindows.TryGetValue(accountId,out var window)&&!window.IsDisposed)_=window.ApplyChannelExclusionsAsync(previous.Except(store.Entries,StringComparer.OrdinalIgnoreCase).ToArray());
 }
}
