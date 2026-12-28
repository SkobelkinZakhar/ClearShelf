using System.Net.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using System.Net;
using Microsoft.Win32;

static class SiteBridge
{
    const string Site="https://skobelkinzakhar.github.io";
    public static async Task<WebApplication?> Start(Action open,Func<bool>? approve=null,Func<HttpContext,Task>? dispatch=null,int port=48763){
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
            if(r.Method=="GET"&&r.Path=="/status"){await c.Response.WriteAsync(approve==null?"ClearShelf":"ClearShelf 0.31");return;}
            if(dispatch!=null && approve!=null && r.Method=="POST" && r.Path=="/connect" && r.Headers["X-ClearShelf"]=="1"){
                if(!await prompt.WaitAsync(0)){c.Response.StatusCode=409;return;}
                try{
                    if(c.RequestAborted.IsCancellationRequested || !approve() || c.RequestAborted.IsCancellationRequested){c.Response.StatusCode=403;return;}
                    var key=Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
                    grant="Bearer "+key;
                    expires=Environment.TickCount64+900000;
                    await c.Response.WriteAsync(key);
                }finally{prompt.Release();}
                return;
            }
            if(r.Method=="POST" && r.Path=="/disconnect" && grant!=null && r.Headers.Authorization==grant){
                grant=null;expires=0;await c.Response.WriteAsJsonAsync(true);return;
            }
            if(r.Method=="POST" && r.Path.Value is "/list" or "/details" or "/icons" or "/measure" or "/progress" or "/disk" or "/disk-summary" or "/disk-progress" or "/bin-info" or "/history" or "/backups" or "/temporary" or "/full-temporary" or "/recommendations" or "/machine" or "/run" or "/disk-action" or "/clean" or "/recycle" or "/trash" or "/full-trash" or "/bin-open" or "/updates" or "/settings-link" or "/settings"){
                if(dispatch==null || grant==null || Environment.TickCount64>=expires || r.Headers.Authorization!=grant){c.Response.StatusCode=403;return;}
                if(r.Path=="/machine")r.Path="/status";
                await dispatch(c);
                return;
            }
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
        await using var app=await Start(()=>{},()=>approve,async c=>{if(c.Request.Path=="/list")await c.Response.WriteAsJsonAsync(new{rows=new[]{"Demo"}});else c.Response.StatusCode=409;},0);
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
            && (await client.PostAsync("/run",null)).StatusCode==HttpStatusCode.Conflict && (await client.PostAsync("/integration",null)).StatusCode==HttpStatusCode.NotFound && (await client.PostAsync("/disconnect",null)).IsSuccessStatusCode && (await client.PostAsync("/list",null)).StatusCode==HttpStatusCode.Forbidden;
        await app.StopAsync();
        return ok;
    }
    public static bool Register(){
        if(!OperatingSystem.IsWindows() || Environment.ProcessPath is not {} exe || Path.GetFileName(exe).Equals("dotnet.exe",StringComparison.OrdinalIgnoreCase))return false;
        try{
            using var k=Registry.CurrentUser.CreateSubKey(@"Software\Classes\clearshelf");
            k.SetValue("","URL:ClearShelf");k.SetValue("URL Protocol","");
            using var cmd=k.CreateSubKey(@"shell\open\command");
            cmd.SetValue("",$"\"{exe}\" --site");
            return true;
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException){return false;}
    }
}






