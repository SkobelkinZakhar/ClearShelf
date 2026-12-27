using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using System.Net;
using Microsoft.Win32;

static class SiteBridge
{
    const string Site="https://skobelkinzakhar.github.io";
    public static async Task<WebApplication?> Start(Action open){
        var b=WebApplication.CreateSlimBuilder();
        b.WebHost.ConfigureKestrel(o=>o.Listen(IPAddress.Loopback,48763));
        var app=b.Build();
        long last=0;
        app.Run(async c=>{
            var r=c.Request;
            var h=c.Response.Headers;
            if(r.Host.Value!="127.0.0.1:48763" || r.Headers.Origin!=Site){c.Response.StatusCode=403;return;}
            h["Access-Control-Allow-Origin"]=Site;
            h["Access-Control-Allow-Methods"]="GET, POST";
            h["Access-Control-Allow-Headers"]="X-ClearShelf";
            h["Access-Control-Allow-Private-Network"]="true";
            h.CacheControl="no-store";
            if(r.Method=="OPTIONS"){c.Response.StatusCode=204;return;}
            if(r.Method=="GET"&&r.Path=="/status"){await c.Response.WriteAsync("ClearShelf");return;}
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

