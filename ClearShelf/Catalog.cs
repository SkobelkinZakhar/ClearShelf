using Microsoft.Win32;
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;

partial record Package(string Id, string Name, string Publisher, string Version, string Scope,
               long KB, string Date, string Folder, string Command, bool Protected, string Kind = "Windows", string DisplayIcon = "", string Protection = "", bool Installer = false, bool HasChildren = false, bool HiddenPackage = false)
{
    public string Size => KB > 0 ? $"{KB / 1024d:N1} MB" : "—";
    public bool Matches(string query) => (Name + " " + Publisher).Contains(query.Trim(), StringComparison.OrdinalIgnoreCase);

    public string[] Remnants(Func<string,bool> exists) => new[] { Folder,
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData) }
        .Select((root,i) => i == 0 ? root : Name.Length >= 3 && Name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0
            && Name.TrimEnd('.', ' ') == Name ? Path.Combine(root, Name) : "")
        .Where(p => Catalog.Local(p) && exists(p)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

    public bool IsStore => Kind is "Store" or "StoreGame";
    public bool RequiresReview => Plan()==null && Plan(reviewRegistered:true)!=null;

    public ProcessStartInfo? Plan(bool allowComponent=false,bool reviewRegistered=false)
    {
        if (IsStore)return null;
        if (SystemReason()!="" && !(allowComponent && OptionalComponent))return null;
        if(Installer && Command.Length==0 && Guid.TryParseExact(Id.Split('\\').Last(),"B",out var code))
            return new(Path.Combine(Environment.SystemDirectory,"msiexec.exe"),$"/x {code:B}"){UseShellExecute=true};
        if (Command.Any(c => char.IsControl(c) || char.GetUnicodeCategory(c) == UnicodeCategory.Format)) return null;
        var line=Command.Trim();
        // Only accept an unquoted path with spaces when the entire path is unambiguous.
        var localManifest=Regex.Match(line,@"^([a-z]:\\[^""]+?\.exe) +(/uninstall +file:///\S+)$",RegexOptions.IgnoreCase);
        if(localManifest.Success && !localManifest.Groups[1].Value[..^4].Contains(".exe",StringComparison.OrdinalIgnoreCase))
            line="\""+localManifest.Groups[1].Value+"\" "+localManifest.Groups[2].Value;
        var raw=Regex.Match(line,@"^([a-z]:\\[^""]+?\\(?:uninstall(?: [^""\\]+)?|unins\d+|[\w.-]+uninstaller)\.exe)(?: +(.+))?$",RegexOptions.IgnoreCase);
        if(raw.Success && raw.Groups[1].Value.Contains(' ') && !raw.Groups[1].Value[..^4].Contains(".exe",StringComparison.OrdinalIgnoreCase))
            line="\""+raw.Groups[1].Value+"\" "+raw.Groups[2].Value;
        var m = Regex.Match(line.Trim(), """^(?:"([^"]+)"|([^" ]+))(?: +(.+))?$""");
        if (!m.Success) return null;
        var exe = m.Groups[1].Value + m.Groups[2].Value;
        var args = m.Groups[3].Value;
        // Normalize absolute DOS paths only, before validating location and verb.
        if(Regex.IsMatch(exe,@"^[A-Za-z]:[\\/]") && (exe.Contains("..") || exe.Contains("/") || exe.Contains(@"\.\") ) && !exe[2..].Contains(':')){
            try{exe=Path.GetFullPath(exe);}
            catch(Exception e) when(e is ArgumentException or IOException or NotSupportedException){return null;}
        }
        if(SteamId!="" || Kind=="Steam")
        {
            if(SteamId=="" || !Catalog.Local(exe) || !Path.GetFileName(exe).Equals("steam.exe",StringComparison.OrdinalIgnoreCase)
                || !args.Equals("steam://uninstall/"+SteamId,StringComparison.OrdinalIgnoreCase)) return null;
            return new(exe,args){UseShellExecute=true,WorkingDirectory=Path.GetDirectoryName(exe)!};
        }
        var msi = Path.Combine(Environment.SystemDirectory, "msiexec.exe");
        if (new[]{"msiexec", "msiexec.exe", msi}.Contains(exe, StringComparer.OrdinalIgnoreCase))
        {
            if (!Regex.IsMatch(args, @"^/[ix] *\{[a-f0-9-]+\}$", RegexOptions.IgnoreCase)
                || !Guid.TryParseExact(args[2..].Trim(), "B", out var product)
                || !Guid.TryParse(Id.Split('\\').Last(), out var key) || key != product) return null;
            return new(msi, $"/x {product:B}") { UseShellExecute = true };
        }
        if(!Catalog.Local(exe)||!exe.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)
            || exe.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows)+"\\",StringComparison.OrdinalIgnoreCase))return null;
        var file=Path.GetFileName(exe);
        if(Match(file,@"^(cmd|powershell|pwsh|rundll32|wscript|cscript|mshta|reg|explorer|msiexec)\.exe$"))return null;
        // Parse explicit uninstall verbs, never append switches or run through a shell.
        bool verb=Match(args,@"^(?:(?:--?|/)uninstall(?: +(?:/allusers|-cp))?|uninstall|""uninstall""|(?:/SunValley +)?/ForceUninstall|REMOVE=TRUE +MODIFY=FALSE)$")
            ||Match(args,@"^--uninstall-product=[\w.-]+ +--uninstall-patchline=[\w.-]*$")
            ||Match(args,@"^--lang=[a-z]{4} --uid=[a-z0-9._-]+ --displayname=""[^""]+""$")
            ||Match(args,@"^--uninstall-app=[a-z0-9]+$") && Id.EndsWith("_"+args.Split('=').Last(),StringComparison.OrdinalIgnoreCase);
        bool named=(Match(file,@"^(unins\d*|uninstall(?: [^\\]+)?|unwise|remove|maintenancetool)\.exe$") ||
            Match(file,@"uninstaller\.exe$")) && Match(args,@"^(?:/currentuser|/allusers)?$");
        named |= Match(file,@"^(?:uninst|uninstall-[\w.-]+)\.exe$")&&args=="";
        verb |= Match(args,@"^(?:--start-uninstaller|--uninstall(?: --channel=[\w.-]+)? --system-level(?: --verbose-logging)?)$");
        bool indexed=Match(file,@"^uninstall[\w.-]+\.exe$")&&Match(args,@"^\d{1,8}$");
        bool maintenance=Match(file,@"^setup[\w.-]*\.exe$")&&
            Match(args,@"^(?:uninstall +--installPath +""[a-z]:\\[^""]+""|--start-uninstall(?: +[\w.-]+)?)$");
        bool dedicated=args=="" && Match(exe,@"\\(?:uninstall|uninstaller)\\[^\\]+\.exe$") &&
            Catalog.Local(Folder) && string.Equals(Path.GetDirectoryName(Path.GetDirectoryName(exe)),Folder.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase);
        if(!named&&!verb&&!indexed&&!maintenance&&!dedicated)
        {
            if(!reviewRegistered || Installer || Protected || SystemReason()!="" ||
               (!Id.StartsWith("LocalMachine/") && !localManifest.Success) || (Publisher.Length==0 && !args.Equals("/U",StringComparison.OrdinalIgnoreCase)))return null;
            // Accept maintenance commands from machine-wide registration only.
            var roots=new[]{Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86};
            var full=Path.GetFullPath(exe);
            if(!roots.Select(Environment.GetFolderPath).Any(root=>root.Length>0 &&
                full.StartsWith(root+"\\",StringComparison.OrdinalIgnoreCase)))return null;
            if(localManifest.Success){
                var url=args.Split(' ',StringSplitOptions.RemoveEmptyEntries).Last();
                if(!Uri.TryCreate(url,UriKind.Absolute,out var manifest) || !manifest.IsFile || manifest.IsUnc ||
                   !Catalog.Local(manifest.LocalPath) || !manifest.LocalPath.EndsWith(".vsto",StringComparison.OrdinalIgnoreCase) ||
                   !Match(file,@"installer\.exe$") || manifest.Query!="" || manifest.Fragment!="")return null;
                return new(full,args){UseShellExecute=true,WorkingDirectory=Path.GetDirectoryName(full)!};
            }
            if(args.Contains("://") || args.Contains("--uninstall-app",StringComparison.OrdinalIgnoreCase)
                || args.Contains("/quiet",StringComparison.OrdinalIgnoreCase))return null;
            var arp=Match(args,@"(?:^| +)\w+=ARP(?: +|$)");
            var maintenanceSwitch=Match(args,@"^/(?:U|S)$") || args=="" && Match(file,@"ARP\.exe$");
            if(!arp && !maintenanceSwitch)return null;
            exe=full;
        }
        return new(exe, args) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(exe)! };
    }
}

static class Catalog
{
    internal static string InstallDate(string value)
    {
        string[] formats=["yyyyMMdd","yyyy-MM-dd","yyyy/MM/dd","dd.MM.yyyy"];
        if(!DateTime.TryParseExact(value,formats,CultureInfo.InvariantCulture,DateTimeStyles.None,out var date)
            || date.Year<1990 || date>DateTime.Today)return "";
        return date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
    }

    public static bool Local(string path) => Regex.IsMatch(path, @"^[a-zA-Z]:\\") && !path[2..].Contains(':')
        && path.IndexOfAny(Path.GetInvalidPathChars()) < 0 && !path.Contains('/') && !path.Split('\\').Contains("..");

    public static List<Package> Read(out int errors, Action<int,int>? report=null, string? only=null)
    {
        errors = 0;
        int visited = 0;
        var rows = new List<Package>();
        var parser = new UninstallTools.Factory.RegistryFactory(Array.Empty<Guid>());
        foreach (var hive in new[]{RegistryHive.LocalMachine, RegistryHive.CurrentUser})
        foreach (var view in Environment.Is64BitOperatingSystem && hive == RegistryHive.LocalMachine
            ? new[]{RegistryView.Registry64, RegistryView.Registry32} : new[]{RegistryView.Default})
        try
        {
            using var root = RegistryKey.OpenBaseKey(hive, view);
            using var apps = root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall");
            if (apps == null) continue;
            foreach (var id in apps.GetSubKeyNames())
            try
            {
                if(only!=null && only!=$"{hive}/{view}\\{id}")continue;
                report?.Invoke(++visited,rows.Count);
                using var k = apps.OpenSubKey(id);
                if (k == null) continue;
                string Get(string name) => k.GetValue(name)?.ToString()?.Trim() ?? "";
                var name = Get("DisplayName");
                if (name == "") continue;
                var entry = parser.TryCreateFromRegistry(k, view != RegistryView.Registry32 && Environment.Is64BitOperatingSystem);
                if (entry == null) continue;
                long.TryParse(Get("EstimatedSize"), out var kb);
                var date = InstallDate(Get("InstallDate"));
                var protection = Get("NoRemove")=="1" && Get("SystemComponent")=="1" ? "Издатель скрыл компонент и запретил его отдельное удаление. Управляйте им через основную программу." :
                    entry.IsProtected ? "Издатель запретил отдельное удаление в Windows." :
                    entry.IsUpdate ? "Обновление или часть другой программы." :
                    Get("SystemComponent")=="1" ? "Издатель отметил запись как скрытый компонент." : "";
                rows.Add(new($"{hive}/{view}\\{id}", name, Get("Publisher"), Get("DisplayVersion"),
                    hive == RegistryHive.CurrentUser ? "Пользователь" : "Компьютер", Math.Clamp(kb, 0, uint.MaxValue), date,
                    Get("InstallLocation").Trim('"').Replace('/','\\'), Get("UninstallString"),
                    entry.IsProtected || entry.IsUpdate || Get("SystemComponent") == "1" || Get("NoRemove") == "1" ||
                    Get("ParentKeyName") != "" || Get("ReleaseType").Contains("Update", StringComparison.OrdinalIgnoreCase), entry.UninstallerKind.ToString(), Get("DisplayIcon"),protection,Get("WindowsInstaller")=="1", k.SubKeyCount!=0, Get("SystemComponent")=="1" && !entry.IsUpdate && Get("ParentKeyName")=="" && !Get("Publisher").StartsWith("Microsoft",StringComparison.OrdinalIgnoreCase)));
            }
            catch (Exception e) when (AccessError(e)) { errors++; }
        }
        catch (Exception e) when (AccessError(e)) { errors++; }
        return DistinctRows(rows);
    }

    internal static List<Package> DistinctRows(IEnumerable<Package> rows) =>
        rows.GroupBy(p=>(p.Name,p.Version,p.Publisher,p.Scope,p.Folder,p.Command,p.Protected,p.Kind,
            Identity: p.Command.Length==0 || p.SteamId!="" || p.Command.Contains("msiexec",StringComparison.OrdinalIgnoreCase) ? p.Id:""))
            .Select(g=>g.OrderByDescending(p=>p.KB).ThenByDescending(p=>p.Date).First())
            .OrderBy(p=>p.Name).ToList();

    static bool AccessError(Exception e) => e is FormatException or ArgumentException or OverflowException or InvalidCastException or UnauthorizedAccessException or IOException or System.Security.SecurityException;
}










