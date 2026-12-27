using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;

var mac=OperatingSystem.IsMacOS();
var builder=WebApplication.CreateSlimBuilder(args);
builder.WebHost.ConfigureKestrel(k=>k.Listen(IPAddress.Loopback,0));
var app=builder.Build();
var token=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
string origin="";
var folders=mac?new[]{"/Applications",Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Applications")}:
    new[]{"/usr/share/applications","/usr/local/share/applications",Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".local/share/applications"),"/var/lib/flatpak/exports/share/applications"};
app.Run(async c=>{
    var r=c.Request;
    c.Response.Headers.CacheControl="no-store";
    c.Response.Headers["Content-Security-Policy"]="default-src 'self'; style-src 'unsafe-inline'; script-src 'unsafe-inline'; frame-ancestors 'none'";
    if("http://"+r.Host.Value!=origin){c.Response.StatusCode=403;return;}
    if(r.Method=="GET" && r.Path.Value is "/" or "/logo.svg"){
        bool logo=r.Path.Value!="/";
        c.Response.ContentType=logo?"image/svg+xml":"text/html; charset=utf-8";
        using var stream=typeof(Program).Assembly.GetManifestResourceStream(logo?"logo.svg":"index.html")!;
        await stream.CopyToAsync(c.Response.Body);return;
    }
    if(r.Method!="POST" || r.Headers.Origin!=origin || r.Headers.Authorization!="Bearer "+token){c.Response.StatusCode=403;return;}
    if(r.Path=="/apps"){
        var entries=new List<object>();
        foreach(var folder in folders.Where(Directory.Exists)){
            try{
                foreach(var path in Directory.EnumerateFileSystemEntries(folder,mac?"*.app":"*.desktop"))
                    entries.Add(new{name=Path.GetFileNameWithoutExtension(path),folder});
            }catch(Exception e) when(e is IOException or UnauthorizedAccessException){}
        }
        await c.Response.WriteAsJsonAsync(entries);return;
    }
    if(r.Path=="/exit"){c.Response.StatusCode=204;app.Lifetime.StopApplication();return;}
    c.Response.StatusCode=404;
});
await app.StartAsync();
origin=app.Urls.Single();
void Open(){
    try{Process.Start(new ProcessStartInfo(mac?"/usr/bin/open":"/usr/bin/xdg-open"){UseShellExecute=false,ArgumentList={origin+"/#"+token}});}
    catch(System.ComponentModel.Win32Exception){Console.Error.WriteLine("Не удалось открыть браузер");}
}
if(args is ["--self-test"]){
    using var client=new HttpClient();
    if(!(await client.GetStringAsync(origin)).Contains("ClearShelf"))throw new Exception("Missing UI");
    if((await client.PostAsync(origin+"/apps",null)).StatusCode!=HttpStatusCode.Forbidden)throw new Exception("Missing authentication");
    await app.StopAsync();
    return;
}
var bridge=await SiteBridge.Start(Open);
Open();
await app.WaitForShutdownAsync();
if(bridge!=null)await bridge.StopAsync();

