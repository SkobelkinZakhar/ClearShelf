using System.Text.Json;

sealed class Journal(bool demo)
{
    readonly List<string> memory=[];
    static string FileName=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ClearShelf","history.json");
    public string[] Read(){
        if(demo)return memory.ToArray();
        try{return File.Exists(FileName)?JsonSerializer.Deserialize<string[]>(File.ReadAllText(FileName))??[]:[];}
        catch(Exception e) when(e is IOException or UnauthorizedAccessException or JsonException){return ["Журнал недоступен"];}
    }
    public void Add(string name,string result){
        static string Short(string value){
            var s=value.Split('\r','\n')[0];
            return s.Contains('\\')||s.Contains('/')?"Подробности скрыты":s[..Math.Min(160,s.Length)];
        }
        var line=$"{DateTime.Now:dd.MM.yyyy HH:mm}   {Short(name)} · {Short(result)}";
        if(demo){memory.Insert(0,line);return;}
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(FileName)!);
            using var guard=File.Open(FileName+".lock",FileMode.OpenOrCreate,FileAccess.Write,FileShare.None);
            var prior=Read();
            if(prior.FirstOrDefault()=="Журнал недоступен")return;
            File.WriteAllText(FileName+".new",JsonSerializer.Serialize(prior.Prepend(line).Take(500)));
            File.Move(FileName+".new",FileName,true);
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException){}
    }
}
