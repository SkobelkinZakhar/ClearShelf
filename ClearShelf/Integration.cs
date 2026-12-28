using Microsoft.Win32;
using System.Text.Json;

record Choices(bool Web, bool Shortcut, bool Tray);

sealed class Integration
{
    const string Key = @"Software\Classes\clearshelf";
    const string Command = Key + @"\shell\open\command";
    const string Marker = "ClearShelf · Portable";
    readonly string file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ClearShelf","portable.json");
    readonly string exe = Environment.ProcessPath!;
    record State(string Exe, Choices Options);
    State? saved;
    public bool Tray => saved?.Options.Tray == true;

    public string? Warning {get;private set;}
    internal static bool ShouldRegister(bool? preference,string? command,string exe,string? previous,bool disabled) =>
        preference!=false && !disabled && !Same(command,Launch(exe)) &&
        (command==null || Matches(command,exe) || (previous!=null && Matches(command,previous)));

    public Integration()
    {
        try { saved = JsonSerializer.Deserialize<State>(File.ReadAllText(file)); }
        catch(FileNotFoundException){}
        catch(DirectoryNotFoundException){}
        catch(Exception e) when(e is IOException or UnauthorizedAccessException or JsonException){
            Warning="Не удалось прочитать настройки запуска. Проверьте доступ к папке ClearShelf.";
            return;
        }
        try{
            using var root=Registry.CurrentUser.OpenSubKey(Key);
            var cmd=Registered();
            if(ShouldRegister(saved?.Options.Web,cmd,exe,saved?.Exe,Equals(root?.GetValue("PortableDisabled"),Marker)))Protocol(true);
            else if(cmd!=null && !Same(cmd,Launch(exe)))Warning="Ссылка на сайт закреплена за другой копией. Запустите эту версию вручную.";
        }catch(Exception){
            Warning="Не удалось включить запуск с сайта. Можно подключиться, пока ClearShelf открыт.";
        }
    }

    static string Launch(string path) => $"\"{path}\" --site";
    internal static bool Matches(string? cmd,string exe) => Same(cmd,Launch(exe)) || Same(cmd,$"\"{exe}\" --manage");
    static bool Same(string? a,string? b) => string.Equals(a,b,StringComparison.OrdinalIgnoreCase);
    bool Known(string? target) => Same(target,exe) || (saved != null && Same(target,saved.Exe));
    string? Registered()
    {
        using var key = Registry.CurrentUser.OpenSubKey(Command);
        return key?.GetValue("") as string;
    }
    void Protocol(bool enable)
    {
        var cmd = Registered();
        using var root = Registry.CurrentUser.OpenSubKey(Key);
        if (root != null && !(cmd==null && Equals(root.GetValue("PortableDisabled"),Marker)) && (!Matches(cmd,exe) && !(saved?.Options.Web == true && Matches(cmd,saved.Exe))))
        {
            if(enable)throw new IOException();
            return;
        }
        if(enable)
        {
            if(!SiteBridge.Register())throw new IOException();
            using var owner = Registry.CurrentUser.OpenSubKey(Key,true);
            owner?.DeleteValue("PortableDisabled",false);
        }
        else if(root != null)
        {
            using var k = Registry.CurrentUser.OpenSubKey(Command,true);
            k?.DeleteValue("",false);
            using var owner = Registry.CurrentUser.OpenSubKey(Key,true);
            owner?.DeleteValue("URL Protocol",false);
            owner?.SetValue("PortableDisabled",Marker);
        }
    }

    void Shortcut(bool enable)
    {
        var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        if(string.IsNullOrEmpty(desktop))throw new IOException();
        var path = Path.Combine(desktop,"ClearShelf.lnk");
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true)!)!;
        dynamic link = shell.CreateShortcut(path);
        if(File.Exists(path))
        {
            if(link.Description != Marker || !Known((string)link.TargetPath))
            {
                if(enable && !Same((string)link.TargetPath,exe))throw new IOException();
                return;
            }
            if(!enable){File.Delete(path);return;}
        }
        if(!enable)return;
        link.TargetPath=exe;
        link.WorkingDirectory=Path.GetDirectoryName(exe);
        link.Description=Marker;
        link.Save();
    }

    internal static void Apply(Choices old, Choices next, bool moved, Action<bool> web, Action<bool> shortcut)
    {
        if(old.Web!=next.Web || moved && next.Web)web(next.Web);
        if(old.Shortcut!=next.Shortcut || moved && next.Shortcut)shortcut(next.Shortcut);
    }

    public object Update(Choices? next, bool skip)
    {
        try
        {
            var current = Registered();
            var old = (saved?.Options ?? new Choices(false,false,false)) with {
                Web = Matches(current,exe) || saved?.Options.Web==true && Matches(current,saved.Exe)
            };
            bool moved = saved!=null && !Same(saved.Exe,exe) && (old.Web || old.Shortcut);
            if(next!=null || skip && saved==null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                var state = new State(exe,next??old);
                File.WriteAllText(file+".new",JsonSerializer.Serialize(state));
                Apply(old,state.Options,moved,Protocol,Shortcut);
                if(!skip && !moved && old.Web && state.Options.Web && !Same(current,Launch(exe)))Protocol(true);
                File.Move(file+".new",file,true);
                saved=state;
            }
            if(next!=null && next.Web && Matches(Registered(),exe))Warning=null;
            return new { first=saved==null || moved && next==null, moved, options=next??old,warning=Warning };
        }
        catch(Exception)
        {
            return new { error="Не удалось применить все параметры. Проверьте права, ярлык ClearShelf и регистрацию другой копии программы." };
        }
    }
}
