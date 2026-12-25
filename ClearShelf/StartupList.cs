using Microsoft.Win32;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;

sealed class StartupList(bool demo)
{
    const string Run=@"Software\Microsoft\Windows\CurrentVersion\Run";
    const string Approved=@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    const string Saved=@"Software\ClearShelf\Delayed";
    internal record Entry(string Key,string Name,string Source,string Command,bool Delayed,bool Editable);
    readonly List<Entry> samples=[new("a","Aurora Studio","Реестр","Aurora.exe",false,true),
        new("b","Orbit Notes","Реестр","Orbit.exe",true,true),new("c","Quartz","Планировщик","Quartz.exe",false,false)];
    static string Hash(string s)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)));
    internal static (string exe,string args)? Parse(string command){
        var m=Regex.Match(command,"^(?:\"([^\"]+\\.exe)\"|([^\\s\"]+\\.exe))(?: +(.*))?$",RegexOptions.IgnoreCase);
        var exe=m.Groups[1].Value+m.Groups[2].Value;
        if(!m.Success || !Catalog.Local(exe) || command.Contains('%') || command.Length>260 ||
            exe.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows)+"\\",StringComparison.OrdinalIgnoreCase))return null;
        return (exe,m.Groups[3].Value);
    }
    static dynamic Service(){
        dynamic service=Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")!)!;
        service.Connect();
        return service;
    }
    static bool Enabled(string name){
        using var key=Registry.CurrentUser.OpenSubKey(Approved);
        return key?.GetValue(name) is not byte[] state || state is [2,..] or [6,..];
    }
    public List<Entry> Read(){
        if(demo)return [..samples];
        List<Entry> rows=[];
        foreach(var (root,path,source) in new[]{(Registry.CurrentUser,Run,"Реестр"),(Registry.CurrentUser,Saved,"ClearShelf"),(Registry.LocalMachine,Run,"Все пользователи")})
        {
            using var k=root.OpenSubKey(path);
            if(k==null)continue;
            foreach(var name in k.GetValueNames()){
                if(name=="" || k.GetValue(name,null,RegistryValueOptions.DoNotExpandEnvironmentNames) is not string cmd)continue;
                bool delayed=path==Saved;
                bool edit=delayed || root==Registry.CurrentUser && k.GetValueKind(name)==RegistryValueKind.String &&
                    Enabled(name) && Parse(cmd) is {} p && File.Exists(p.exe);
                rows.Add(new(Hash(source+"\0"+name+"\0"+cmd),name,source,cmd,delayed,edit));
            }
        }
        foreach(var id in new[]{Environment.SpecialFolder.Startup,Environment.SpecialFolder.CommonStartup}){
            var dir=Environment.GetFolderPath(id);
            if(Directory.Exists(dir))foreach(var f in Directory.EnumerateFiles(dir).Where(f=>!f.EndsWith(".ini",StringComparison.OrdinalIgnoreCase)))
                rows.Add(new(Hash(f),Path.GetFileName(f),"Папка автозагрузки",f,false,false));
        }
        try{
            dynamic folder=Service().GetFolder("\\");
            foreach(dynamic task in folder.GetTasks(0)){
                string name=task.Name;
                if(name.StartsWith("ClearShelf-",StringComparison.Ordinal))continue;
                foreach(dynamic trigger in task.Definition.Triggers)if(trigger.Type==9 && trigger.Enabled && task.Enabled){
                    rows.Add(new(Hash("task:"+name),name,"Планировщик",task.Path,false,false));break;
                }
            }
        }catch(System.Runtime.InteropServices.COMException){}
        return rows;
    }
    public string Change(string[] keys,bool restore){
        var rows=Read().Where(e=>keys.Contains(e.Key)&&e.Editable&&e.Delayed==restore).ToList();
        if(rows.Count!=keys.Length || keys.Length is <1 or >50)return "Список изменился. Обновите данные.";
        int done=0;
        foreach(var e in rows)try{
            if(demo)samples[samples.IndexOf(e)]=e with{Delayed=!restore};
            else if(!ChangeOne(e))continue;
            done++;
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException or ArgumentException){}
        return $"Изменено {done} из {rows.Count}. "+(done==rows.Count?"":"Проверьте права и конфликты записей.");
    }
    static bool ChangeOne(Entry e){
        using var run=Registry.CurrentUser.OpenSubKey(Run,true);
        using var saved=Registry.CurrentUser.CreateSubKey(Saved);
        if(run==null)return false;
        string sid=WindowsIdentity.GetCurrent().User!.Value;
        string id="ClearShelf-"+Hash(sid+"\0"+e.Name+"\0"+e.Command);
        dynamic service=Service(),folder=service.GetFolder("\\");
        if(e.Delayed){
            if(saved.GetValue(e.Name) as string!=e.Command)return false;
            var current=run.GetValue(e.Name,null,RegistryValueOptions.DoNotExpandEnvironmentNames);
            if(current!=null && current as string!=e.Command)return false;
            try{folder.DeleteTask(id,0);}catch(System.Runtime.InteropServices.COMException ex) when(ex.HResult==unchecked((int)0x80070002)){}
            if(current==null)run.SetValue(e.Name,e.Command,RegistryValueKind.String);
            saved.DeleteValue(e.Name);
            return true;
        }
        if(Parse(e.Command) is not {} p || saved.GetValue(e.Name)!=null || run.GetValue(e.Name) as string!=e.Command || !Enabled(e.Name))return false;
        dynamic def=service.NewTask(0);
        def.RegistrationInfo.Description="ClearShelf · "+e.Name+" · запуск через 5 минут после входа";
        def.Principal.UserId=sid;def.Principal.LogonType=3;def.Principal.RunLevel=0;
        def.Settings.DisallowStartIfOnBatteries=false;def.Settings.StopIfGoingOnBatteries=false;
        def.Settings.ExecutionTimeLimit="PT0S";
        dynamic trigger=def.Triggers.Create(9);
        trigger.UserId=sid;trigger.Delay="PT5M";
        dynamic action=def.Actions.Create(0);
        action.Path=p.exe;action.Arguments=p.args;
        saved.SetValue(e.Name,e.Command,RegistryValueKind.String);
        bool registered=false;
        try{
            folder.RegisterTaskDefinition(id,def,2,sid,null,3);
            registered=true;
            if(run.GetValue(e.Name) as string!=e.Command)throw new IOException();
            run.DeleteValue(e.Name);
            return true;
        }catch{
            if(registered)folder.DeleteTask(id,0);
            saved.DeleteValue(e.Name,false);
            throw;
        }
    }
}
