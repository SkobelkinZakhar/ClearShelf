using System.Text.RegularExpressions;
using Microsoft.VisualBasic.FileIO;
using System.Security.Cryptography;
using System.Text;

record CopyInfo(string Key,string Name,string File,long Size,DateTime Created,bool Recent,string Category="",bool Suggested=false);
sealed class BackupList(bool demo,bool temp=false)
{
    readonly List<CopyInfo> samples=temp?[new("tmp","example.tmp","example.tmp",102400,DateTime.UtcNow.AddDays(-12),false,"Временные",true)]:[
        new("alpha","Aurora Studio","Aurora.reg",2456,DateTime.UtcNow.AddDays(-1),true),
        new("beta","Orbit Classic","Orbit.reg",1100,DateTime.UtcNow.AddDays(-42),false)];
    internal static bool Valid(string file)=>Regex.IsMatch(file,@"^\d{8}-\d{6}-(32|64)-[A-F0-9]{10}-[a-f0-9]{32}\.reg\z");
    string Root=>temp?Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Temp"):Cleanup.Backups;
    public bool Deep;
    public HashSet<string> RemovedNames=new(StringComparer.OrdinalIgnoreCase);
    IEnumerable<CopyInfo> Candidates(){
        var local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var names=new[]{"Temp","CrashDumps","D3DSCache",@"Microsoft\Windows\WER\ReportArchive"};
        foreach(var name in names.Concat(Deep?RemovedNames:[]).Distinct(StringComparer.OrdinalIgnoreCase)){
            bool residual=!names.Contains(name);
            if(residual && (name.Length<3 || name.TrimEnd('.',' ')!=name || name.IndexOfAny(Path.GetInvalidFileNameChars())>=0 ||
                name.Equals("Microsoft",StringComparison.OrdinalIgnoreCase) || name.Equals("Packages",StringComparison.OrdinalIgnoreCase)))continue;
            var root=new DirectoryInfo(Path.Combine(local,name));
            if(!root.Exists || root.Parent!.Attributes.HasFlag(FileAttributes.ReparsePoint))continue;
            if(residual && !DiskActions.Reviewable(root.FullName))continue;
            var options=new EnumerationOptions{RecurseSubdirectories=true,MaxRecursionDepth=6,IgnoreInaccessible=true,
                AttributesToSkip=FileAttributes.System|FileAttributes.Hidden|FileAttributes.ReparsePoint|FileAttributes.ReadOnly};
            if(root.Attributes.HasFlag(FileAttributes.ReparsePoint))continue;
            foreach(var file in root.EnumerateFiles("*",options)){
                CopyInfo? row=null;
                try{
                    var type=file.Extension.ToLowerInvariant();
                    var category=residual ? (type is ".tmp" or ".log" or ".dmp"?"После удаления · "+name:"") : (name,type) switch{
                        (@"Microsoft\Windows\WER\ReportArchive",".wer")=>"Отчёты об ошибках",
                        ("D3DSCache",_)=>"Кэш DirectX",
                        ("Temp",".tmp")=>"Временные",
                        ("Temp",".log")=>"Журналы",
                        (_,".dmp")=>"Дампы",
                        _=>""
                    };
                    if(category=="" || file.LastWriteTimeUtc>DateTime.UtcNow.AddDays(-7) ||
                       file.CreationTimeUtc>DateTime.UtcNow.AddDays(-7))continue;
                    using var probe=file.Open(FileMode.Open,FileAccess.Read,FileShare.None);
                    var hash=SHA256.HashData(Encoding.UTF8.GetBytes($"{file.FullName}|{file.Length}|{file.CreationTimeUtc.Ticks}|{file.LastWriteTimeUtc.Ticks}"));
                    row=new(Convert.ToHexString(hash),file.Name,file.FullName,file.Length,file.LastWriteTimeUtc,false,
                        category,category is "Временные" or "Кэш DirectX");
                }catch(IOException){}catch(UnauthorizedAccessException){}
                if(row!=null)yield return row;
            }
        }
    }

    static IEnumerable<CopyInfo> Shortcuts(){
        foreach(var id in new[]{Environment.SpecialFolder.Recent,Environment.SpecialFolder.DesktopDirectory,Environment.SpecialFolder.Programs}){
            var path=Environment.GetFolderPath(id);
            if(!Catalog.Local(path))continue;
            var root=new DirectoryInfo(path);
            if(!root.Exists || root.Attributes.HasFlag(FileAttributes.ReparsePoint) || !Catalog.Local(root.FullName))continue;
            var recent=id==Environment.SpecialFolder.Recent;
            var options=new EnumerationOptions{RecurseSubdirectories=id==Environment.SpecialFolder.Programs,MaxRecursionDepth=4,
                AttributesToSkip=FileAttributes.System|FileAttributes.Hidden|FileAttributes.ReparsePoint|FileAttributes.ReadOnly};
            foreach(var file in root.EnumerateFiles("*.lnk",options)){
                CopyInfo? row=null;
                try{
                    if(file.LastWriteTimeUtc>DateTime.UtcNow.AddDays(-7)||file.CreationTimeUtc>DateTime.UtcNow.AddDays(-7))continue;
                    if(!recent){
                        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
                        string target=shell.CreateShortcut(file.FullName).TargetPath;
                        if(!Catalog.Local(target)||!target.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)||
                            !string.Equals(Path.GetPathRoot(target),Path.GetPathRoot(Environment.SystemDirectory),StringComparison.OrdinalIgnoreCase))continue;
                        try{File.GetAttributes(target);continue;}catch(FileNotFoundException){}catch(DirectoryNotFoundException){}
                    }
                    var hash=SHA256.HashData(Encoding.UTF8.GetBytes($"{file.FullName}|{file.Length}|{file.CreationTimeUtc.Ticks}|{file.LastWriteTimeUtc.Ticks}"));
                    row=new(Convert.ToHexString(hash),file.Name,file.FullName,file.Length,file.LastWriteTimeUtc,false,
                        recent?"История недавних документов · только ярлыки":"Ярлыки без программы");
                }catch(Exception e) when(e is IOException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException or ArgumentException){}
                if(row!=null)yield return row;
            }
        }
    }

    public List<CopyInfo> Read()
    {
        if(demo)return [..samples];
        if(temp)return Candidates().Concat(Deep?Shortcuts():[]).DistinctBy(f=>f.Key).OrderByDescending(f=>f.Size).ToList();
        var dir=new DirectoryInfo(Root);
        List<CopyInfo> result=[];
        if(!dir.Exists||dir.Attributes.HasFlag(FileAttributes.ReparsePoint)||dir.Parent!.Attributes.HasFlag(FileAttributes.ReparsePoint))return result;
        foreach(var f in dir.EnumerateFiles(temp?"*":"*.reg",new EnumerationOptions{IgnoreInaccessible=true}))
        try{
            if(!Valid(f.Name)||f.Attributes.HasFlag(FileAttributes.ReparsePoint)||f.Length>8_000_000)continue;
            var lines=File.ReadLines(f.FullName).Take(100).ToArray();
            if(lines.FirstOrDefault()!="Windows Registry Editor Version 5.00"||!lines.Any(l=>l.StartsWith("[HKEY_")&&l.Contains(@"\Uninstall\",StringComparison.OrdinalIgnoreCase)))continue;
            var name=lines.FirstOrDefault(l=>l.StartsWith("\"DisplayName\"=\"",StringComparison.OrdinalIgnoreCase))?[15..].TrimEnd('"');
            string key=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{f.Name}|{f.Length}|{f.LastWriteTimeUtc.Ticks}")));
            result.Add(new(key,name??f.Name,f.Name,f.Length,f.LastWriteTimeUtc,f.LastWriteTimeUtc>DateTime.UtcNow.AddDays(-7)));
        }catch(IOException){}catch(UnauthorizedAccessException){}
        return result.OrderByDescending(c=>c.Created).ToList();
    }

    public int Recycle(string[] keys,Func<CopyInfo[],bool> confirm,Action<string>? moved=null)
    {
        var chosen=Read().Where(c=>keys.Contains(c.Key)).ToArray();
        if(chosen.Length!=keys.Length||keys.Length==0||!confirm(chosen))return 0;
        int count=0;
        foreach(var c in Read().Where(c=>chosen.Contains(c)))
        {
            if(demo)samples.Remove(c);
            else FileSystem.DeleteFile(temp?c.File:Path.Combine(Root,c.File),UIOption.OnlyErrorDialogs,RecycleOption.SendToRecycleBin,UICancelOption.ThrowException);
            if(!demo)moved?.Invoke(temp?c.File:Path.Combine(Root,c.File));
            count++;
        }
        return count;
    }
}

