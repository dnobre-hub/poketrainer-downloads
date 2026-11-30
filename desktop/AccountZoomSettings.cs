using System.Text.Json;
namespace G_Pokefarm;
internal sealed class AccountZoomSettings
{
    private readonly string directory;
    internal Dictionary<int,int> Grid{get;}
    internal Dictionary<int,int> Normal{get;}
    internal AccountZoomSettings(string directory){this.directory=directory;Grid=Load(true);Normal=Load(false);}
    private string PathFor(bool grid)=>Path.Combine(directory,grid?"account-zoom.json":"account-zoom-normal.json");
    private Dictionary<int,int> Load(bool grid){try{return (JsonSerializer.Deserialize<Dictionary<int,int>>(File.ReadAllText(PathFor(grid)))??new()).Where(x=>x.Key>=1&&x.Key<=4&&x.Value>=50&&x.Value<=150).ToDictionary(x=>x.Key,x=>x.Value);}catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or JsonException){return new();}}
    internal double Get(int id,bool grid)=>(grid?Grid:Normal).GetValueOrDefault(id,100)/100d;
    internal void Set(int id,int percent,bool grid)
    {
        if(id<1||id>4||percent<50||percent>150)return;
        var values=grid?Grid:Normal;values[id]=percent;
        try{Directory.CreateDirectory(directory);File.WriteAllText(PathFor(grid),JsonSerializer.Serialize(values));}catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){}
    }
}
