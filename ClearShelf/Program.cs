using System.Diagnostics;
using System.Security.Principal;

interface IComputer
{
    List<Package> Read(out int errors);
    bool Exists(string path);
    bool Absent(string path);
    string Problem(ProcessStartInfo command);
    Task<int> Run(ProcessStartInfo command);
}

sealed class WindowsComputer : IComputer
{
    public List<Package> Read(out int errors) => Catalog.Read(out errors);
    public bool Absent(string path) => Package.DefinitelyAbsent(path);
    public bool Exists(string path) => Directory.Exists(path);
    public string Problem(ProcessStartInfo command) => Package.CheckFile(command.FileName);

    public async Task<int> Run(ProcessStartInfo command)
    {
        using var process = Process.Start(command) ?? throw new InvalidOperationException("Нет процесса для наблюдения.");
        await process.WaitForExitAsync();
        return process.ExitCode;
    }
}

sealed class Demo : IComputer
{
    public const string Product = "{00000000-1111-2222-3333-444444444444}";
    public List<Package> Items = [
        new("demo1", "Aurora Studio", "North Labs", "4.2", "Компьютер", 2460000, DateTime.Today.ToString("yyyy-MM-dd"),
            @"C:\Aurora Studio", @"""C:\Aurora Studio\unins000.exe""", false),
        new(Product, "Paperplane", "Mint Works", "1.8", "Пользователь", 85000, "2024-09-01",
            "", "MsiExec.exe /I" + Product, false),
        new("demo3", "Quartz Runtime", "North Labs", "12.0", "Компьютер", 160000, "", "", @"C:\Quartz\remove.exe", true),
        new("demo4", "Vista Notes", "Vista Lab", "3.0", "Пользователь", 0, "", "", "", false)
    ];
    public List<Package> Read(out int errors) { errors = 0; return [..Items]; }
    public bool Exists(string path) => path == @"C:\Aurora Studio";
    public static Demo ForScreen()
    {
        var pc=new Demo();
        var sample=pc.Items[0];
        pc.Missing=@"C:\Old\unins000.exe";
        pc.MissingFolder=@"C:\Old";
        pc.Items.AddRange([
            sample with { Id="old",Name="Orbit Classic",Folder=pc.MissingFolder,Command=pc.Missing },
            sample with { Id="Steam App 123",Name="Solar Drift",Kind="Steam",Command=@"C:\Steam\steam.exe steam://uninstall/123"},
            sample with { Id="studio",Folder=@"C:\Demo\Lumen",Name="Lumen Photo",Publisher="Lumen",KB=695000,Version="9.1",Command=@"C:\Lumen\remove.exe"},
            sample with { Id="audio",Folder=@"C:\Demo\Pulse",Name="Pulse Audio",Publisher="Vibe",KB=1249000,Version="2.7",Command=@"C:\Pulse\setup.exe --uninstall"},
            sample with { Id="edit",Folder=@"C:\Demo\Cobalt",Name="Cobalt Editor",Publisher="Cobalt",KB=248900,Version="1.2",Command=@"C:\Cobalt\unins.exe"}
        ]);
        return pc;
    }
    public string Missing = "";
    public string MissingFolder = "";
    public bool Absent(string path) => path==Missing || path==MissingFolder;
    public string Problem(ProcessStartInfo command) => command.FileName==Missing ? "Не найден файл деинсталлятора" : "";
    public int Calls;
    public Task<int> Run(ProcessStartInfo command)
    {
        Calls++;
        Items.RemoveAll(p => p.Plan()?.FileName == command.FileName);
        return Task.FromResult(0);
    }
}

static class Workflow
{
    public static IEnumerable<Package> Filter(IEnumerable<Package> rows, string query, int group)
        => rows.Where(p => p.Matches(query) && group switch {
            1 => p.KB >= 500 * 1024,
            2 => string.CompareOrdinal(p.Date, DateTime.Today.AddDays(-29).ToString("yyyy-MM-dd")) >= 0,
            3 => p.Protected,
            4 => !p.Protected && p.Plan() == null,
            _ => true
        });

    public static async Task<string> Execute(IComputer pc, Package item, Func<string,bool> confirm, Action? afterRun=null,bool allowComponent=false,bool reviewRegistered=false)
    {
        var cmd = item.Plan(allowComponent,reviewRegistered);
        if (cmd == null) return "Запуск заблокирован";
        var issue=pc.Problem(cmd);
        if(issue!="")return issue+" · "+cmd.FileName;
        var scope=cmd.Arguments.Contains("/allusers",StringComparison.OrdinalIgnoreCase)
            ? "Удаление для всех пользователей компьютера.\r\n\r\n" : "";
        if (!confirm(scope+$"«{item.Name}»   {item.Version}\r\n{item.Publisher} • {item.Scope}\r\n\r\nФайл: {cmd.FileName}\r\nАргументы: {cmd.Arguments}"))
            return "Пропущено";
        if (!pc.Read(out _).Contains(item) || pc.Problem(cmd)!="") return "Данные изменились. Обновите список.";
        int code;
        try { code = await pc.Run(cmd); }
        catch(System.ComponentModel.Win32Exception e) { return e.NativeErrorCode==1223 ? "Отменено в Windows" : "Ошибка запуска: "+e.Message; }
        catch(Exception e) when(e is InvalidOperationException or IOException or UnauthorizedAccessException) { return "Запуск не подтверждён: "+e.Message; }
        if(code==0)afterRun?.Invoke();
        var current = pc.Read(out var errors).FirstOrDefault(p => p.Id == item.Id);
        if(current?.Inspect(pc).Group=="leftovers")return $"Код выхода {code}. Папка и деинсталлятор исчезли. Запись перенесена в «Остатки».";
        if(current!=null && current.Inspect(pc) is {Available:false} stateNow)
            return $"Код выхода {code}. Запись осталась. {stateNow.Issue}";
        var registered = current!=null;
        var state = registered ? item.SteamId!="" ? "запрос передан Steam. Завершите удаление в клиенте и обновите список" : "запись осталась" : errors > 0 ? "проверка неполная" : "запись исчезла";
        var paths = registered ? [] : item.Remnants(pc.Exists);
        return $"Код выхода {code}, {state}" + (paths.Length == 0 ? "" :
            "\r\nВозможные остатки (только просмотр):\r\n" + string.Join("\r\n", paths));
    }
}

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        if(args is ["--clean-batch",var sid,.. var hashes])return Cleanup.Worker(sid,hashes);
        if (args is ["--self-test"]) {
            var result=Checks.Run();
            if(result!=0)return result;
            using var host = new Host(new Demo(),false,false);
            return Task.Run(host.TestAsync).GetAwaiter().GetResult();
        }
        if(args is ["--ui-test"]){
            Application.Run(new Host(Demo.ForScreen(),false,false,true));
            return Environment.ExitCode;
        }
        if (args.Any(a => a is not ("--demo" or "--browser" or "--preview" or "--manage" or "--site"))) return 2;
        bool demo = args.Contains("--demo");
        bool manage = !demo && !args.Contains("--preview");
        if (manage && new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))
        {
            manage = false;
        }
        bool site=args.Contains("--site");
        if(site && !manage)return 2;
        bool browser = args.Contains("--browser") || string.Equals(Path.GetFileName(Environment.ProcessPath),"Browser.exe",StringComparison.OrdinalIgnoreCase);
        bool primary=true;
        using var wake = manage ? new EventWaitHandle(false,EventResetMode.AutoReset,
            @"Local\ClearShelf.Show."+WindowsIdentity.GetCurrent().User!.Value,out primary) : null;
        if(wake!=null && !primary){
            if(!site && !browser)wake.Set();
            if(browser && !site)System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://skobelkinzakhar.github.io/ClearShelf/"){UseShellExecute=true});
            return 0;
        }
        Application.Run(new Host(demo ? Demo.ForScreen() : new WindowsComputer(), manage, site || browser,site:site,wake:wake));
        return 0;
    }
}












