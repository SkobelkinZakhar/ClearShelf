using System.Text.Json;

sealed record Preferences(string Theme="system",bool Confirm=true,bool Compact=true,bool Measure=true,bool Icons=true,bool Approximate=true,bool DenseDisk=true,string Language="en",string Snooze="")
{
    static string FileName=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ClearShelf","preferences.json");
    public bool Valid=>(Theme is "system" or "light" or "dark") && (Language is "auto" or "ru" or "en" or "de" or "es" or "fr" or "zh");

    public static Preferences Load()
    {
        try
        {
            var value=JsonSerializer.Deserialize<Preferences>(File.ReadAllText(FileName));
            if(value is {Valid:true})return value;
        }
        catch(Exception e) when(e is IOException or UnauthorizedAccessException or JsonException){}
        return new();
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FileName)!);
        string temporary=FileName+"."+Guid.NewGuid().ToString("N")+".tmp";
        File.WriteAllText(temporary,JsonSerializer.Serialize(this));
        File.Move(temporary,FileName,true);
    }
}
