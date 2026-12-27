using System.Net.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using System.Net;
using Microsoft.Win32;

static class SiteBridge
{
    const string Site="https://skobelkinzakhar.github.io";
    public static async Task<WebApplication?> Start(Action open,Func<bool>? approve=null,Func<object>? read=null,int port=48763){
        var b=WebApplication.CreateSlimBuilder();
        b.WebHost.ConfigureKestrel(o=>o.Listen(IPAddress.Loopback,port));
        var app=b.Build();
        long last=0;
        long expires=0;
        string? grant=null;
        var prompt=new SemaphoreSlim(1);
        app.Run(async c=>{
            var r=c.Request;
            var h=c.Response.Headers;
            if(r.Host.Value!="127.0.0.1:"+c.Connection.LocalPort || r.Headers.Origin!=Site){c.Response.StatusCode=403;return;}
            h["Access-Control-Allow-Origin"]=Site;
            h["Access-Control-Allow-Methods"]="GET, POST";
            h["Access-Control-Allow-Headers"]="X-ClearShelf, Authorization";
            h["Access-Control-Allow-Private-Network"]="true";
            h.CacheControl="no-store";
            if(r.Method=="OPTIONS"){c.Response.StatusCode=204;return;}
            if(r.Method=="GET"&&r.Path=="/status"){await c.Response.WriteAsync(approve==null?"ClearShelf":"ClearShelf 0.25");return;}
            if(read!=null && approve!=null && r.Method=="POST" && r.Path=="/connect" && r.Headers["X-ClearShelf"]=="1"){
                if(!await prompt.WaitAsync(0)){c.Response.StatusCode=409;return;}
                try{
                    if(!approve()){c.Response.StatusCode=403;return;}
                    var key=Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
                    grant="Bearer "+key;
                    expires=Environment.TickCount64+900000;
                    await c.Response.WriteAsync(key);
                }finally{prompt.Release();}
                return;
            }
            if(r.Method=="POST" && r.Path=="/list" && grant!=null && Environment.TickCount64<expires && r.Headers.Authorization==grant){
                await c.Response.WriteAsJsonAsync(read!());
                return;
            }
            if(r.Path=="/list"){c.Response.StatusCode=403;return;}
            if(r.Method=="POST"&&r.Path=="/open"&&r.Headers["X-ClearShelf"]=="1"){
                var now=Environment.TickCount64;
                if(now-Interlocked.Read(ref last)>2500){Interlocked.Exchange(ref last,now);open();}
                c.Response.StatusCode=204;return;
            }
            c.Response.StatusCode=404;
        });
        try{await app.StartAsync();return app;}
        catch(IOException){await app.DisposeAsync();return null;}
    }
    internal static async Task<bool> Test(){
        bool approve=false;
        await using var app=await Start(()=>{},()=>approve,()=>new{rows=new[]{"Demo"}},0);
        if(app==null)return false;
        using var client=new HttpClient(new HttpClientHandler{UseProxy=false}){BaseAddress=new Uri(app.Urls.Single())};
        client.DefaultRequestHeaders.Add("X-ClearShelf","1");
        if((await client.PostAsync("/connect",null)).StatusCode!=HttpStatusCode.Forbidden)return false;
        client.DefaultRequestHeaders.Add("Origin",Site);
        if((await client.PostAsync("/connect",null)).StatusCode!=HttpStatusCode.Forbidden)return false;
        if((await client.PostAsync("/list",null)).StatusCode!=HttpStatusCode.Forbidden)return false;
        approve=true;
        var key=await (await client.PostAsync("/connect",null)).Content.ReadAsStringAsync();
        client.DefaultRequestHeaders.Add("Authorization","Bearer "+key);
        var list=await client.PostAsync("/list",null);
        bool ok=list.IsSuccessStatusCode && (await list.Content.ReadAsStringAsync()).Contains("Demo")
            && (await client.PostAsync("/run",null)).StatusCode==HttpStatusCode.NotFound;
        await app.StopAsync();
        return ok;
    }
    public static bool Register(){
        if(!OperatingSystem.IsWindows() || Environment.ProcessPath is not {} exe || Path.GetFileName(exe).Equals("dotnet.exe",StringComparison.OrdinalIgnoreCase))return false;
        try{
            using var k=Registry.CurrentUser.CreateSubKey(@"Software\Classes\clearshelf");
            k.SetValue("","URL:ClearShelf");k.SetValue("URL Protocol","");
            using var cmd=k.CreateSubKey(@"shell\open\command");
            cmd.SetValue("",$"\"{exe}\" --browser");
            return true;
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException){return false;}
    }
}





