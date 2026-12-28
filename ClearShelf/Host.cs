using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Web.WebView2.WinForms;
using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;

sealed class Host : Form
{
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential, Pack=1)]
    struct BinInfo { public int Length; public long Size,Count; }
    [System.Runtime.InteropServices.DllImport("shell32.dll",ExactSpelling=true,CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
    static extern int SHQueryRecycleBinW(string? root,ref BinInfo info);
    [System.Runtime.InteropServices.DllImport("Shell32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
    static extern int SHEmptyRecycleBinW(IntPtr window,string? root,uint flags);
    readonly WebApplication server;
    readonly string token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    readonly IComputer computer;
    readonly bool manage;
    readonly BackupList backups,temporary,deep;
    readonly DiskPool disk;
    readonly Journal journal;
    Preferences prefs;
    readonly SemaphoreSlim changes=new(1);
    readonly SemaphoreSlim settingsGate=new(1);
    readonly SemaphoreSlim gate = new(1);
    readonly System.Collections.Concurrent.ConcurrentDictionary<string,Package> inventory = new();
    readonly Dictionary<string,Package> removed = new();
    readonly SemaphoreSlim iconSlots=new(3);
    readonly SemaphoreSlim sizeSlots=new(2);
    volatile int visited,found,checkedFiles;
    volatile string stage="Чтение реестра";
    string origin = "";
    string Link => origin + "/#" + token;
    volatile bool running;

    public Host(IComputer pc, bool allow, bool browser, bool smoke=false, bool site=false, EventWaitHandle? wake=null)
    {
        if(smoke && pc is not Demo) throw new InvalidOperationException();
        startupFixture=smoke;
        computer = pc;
        disk=new DiskPool(pc is Demo);
        backups=new BackupList(pc is Demo);
        temporary=new BackupList(pc is Demo,true);
        deep=new BackupList(pc is Demo,true){Deep=true};
        journal=new Journal(pc is Demo);
        prefs=pc is Demo ? new() : Preferences.Load();
        manage = allow;
        Icon=System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!);
        Text = "ClearShelf "+DisplayVersion;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new(1170,735);
        MinimumSize = new(740,520);
        Opacity=0;
        if(smoke || browser)ShowInTaskbar=false;
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { ContentRootPath=AppContext.BaseDirectory });
        builder.WebHost.ConfigureKestrel(o=>o.Listen(IPAddress.Loopback,0));
        server=builder.Build();
        server.Run(Respond);
        FormClosing += (_,e)=>{
            if(running){e.Cancel=true;return;}
            if(!exitRequested && (browserOpened || !smoke && computer is not Demo) && e.CloseReason==CloseReason.UserClosing && Controls.OfType<WebView2>().FirstOrDefault() is {} view){
                if(!smoke){
                    var choice=Consent.AskClose(this,prefs.Theme,prefs.Language=="ru" ||
                        prefs.Language=="auto" && System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName=="ru",bridgeReady);
                    if(choice==DialogResult.OK)return;
                    e.Cancel=true;
                    if(choice!=DialogResult.Retry)return;
                }
                e.Cancel=true;
                browserOpened=false;
                BeginInvoke(new Action(()=>{if(smoke){Controls.Remove(view);view.Dispose();}Browser(false);}));
            }
        };
        WebApplication? bridge=null;
        RegisteredWaitHandle? listener=null;
        if(manage && pc is not Demo)integration=new Integration();
        var loading=new Label { Dock=DockStyle.Fill, Text="",TextAlign=ContentAlignment.MiddleCenter,
            Font=new Font("Segoe UI",15),BackColor=BackColor,ForeColor=ForeColor };
        bool dark=prefs.Theme=="dark" || prefs.Theme=="system" &&
            Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1) is 0;
        loading.BackColor=BackColor=dark?Color.FromArgb(17,26,38):Color.FromArgb(248,250,252);
        loading.ForeColor=dark?Color.WhiteSmoke:Color.FromArgb(27,48,69);

        Controls.Add(loading);
        Resize += (_,_)=>{
            if(WindowState==FormWindowState.Minimized && Visible && integration?.Tray==true)Browser(false);
        };
        FormClosed += (_,_)=>{listener?.Unregister(null);bridge?.Lifetime.StopApplication();tray?.Dispose();trayMenu?.Dispose();disk.Stop();server.Lifetime.StopApplication();};
        Shown += async (_,_)=>{
            try
            {
                await server.StartAsync();
                origin = server.Urls.Single();
                if(manage && computer is not Demo)bridge=await SiteBridge.Start(
                    ()=>BeginInvoke(new Action(BringBack)),
                    ()=>Approve("Подключить сайт?", "https://skobelkinzakhar.github.io/ClearShelf/\r\n\r\nНа 15 минут откроется доступ к программам, путям файлов, размерам папок и истории. Удаление требует отдельного подтверждения в Windows. Если вы не открывали сайт, отмените запрос.","Подключить"),
                    c=>Api(c,true));
                bridgeReady=bridge!=null;
                if(site && bridge==null){
                    MessageBox.Show("Не удалось запустить помощник. Закройте старую версию ClearShelf в трее и повторите запуск.","ClearShelf");
                    Close();return;
                }
                disk.Start(disk.SystemDrive);
                if (browser && (!manage || computer is Demo)) { Browser(); return; }
                var view = new WebView2 {Dock=DockStyle.Fill,CreationProperties=new CoreWebView2CreationProperties {
                    UserDataFolder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ClearShelf",!manage && pc is not Demo?"ViewReadOnly":"View") }};
                Controls.Add(view);
                loading.BringToFront();
                view.DefaultBackgroundColor=loading.BackColor;
                try { await view.EnsureCoreWebView2Async(); }
                catch { if(smoke){Environment.ExitCode=44;Close();return;} Controls.Remove(view); view.Dispose(); Browser(!site); return; }
                view.CoreWebView2.NavigationStarting += (_,e)=>e.Cancel=!e.Uri.StartsWith(origin+"/",StringComparison.Ordinal);
                view.CoreWebView2.NewWindowRequested += (_,e)=>{
                    e.Handled=true;
                    if(!e.IsUserInitiated || smoke || !IsProjectLink(e.Uri))return;
                    try{Process.Start(new ProcessStartInfo(e.Uri){UseShellExecute=true});}
                    catch(System.ComponentModel.Win32Exception){tray?.ShowBalloonTip(3000,"ClearShelf","Не удалось открыть браузер.",ToolTipIcon.Warning);}
                };
                view.NavigationCompleted+=(_,e)=>{
                    if(e.IsSuccess){loading.Visible=false;view.BringToFront();}
                    if(!smoke && Visible && ShowInTaskbar)Opacity=1;
                    if(!e.IsSuccess){loading.Text="Не удалось загрузить интерфейс. Нажмите, чтобы повторить.";loading.BringToFront();}
                };
                loading.Click+=(_,_)=>{if(view.CoreWebView2!=null){view.BringToFront();view.Reload();}};
                if(smoke){
                    Browser(false);
                    if(Visible || tray?.Visible!=true || desktopLoaded)throw new InvalidOperationException();
                    LoadDesktop(view);
                    Show();
                    if(!desktopLoaded)throw new InvalidOperationException();
                }
                else if(!browser || Visible && Opacity>0)LoadDesktop(view);
                if(wake!=null)listener=ThreadPool.RegisterWaitForSingleObject(wake,(_,_)=>{
                    try{BeginInvoke(new Action(BringBack));}catch(InvalidOperationException){}
                },null,Timeout.Infinite,false);
                if(browser && Opacity==0){browserOpened=true;Browser(!site);}
                if(smoke)
                {
                    Environment.ExitCode=41;
                    for(int i=0;i<60;i++)
                    {
                        await Task.Delay(150);
                        if(await view.ExecuteScriptAsync("document.querySelectorAll('.name').length")!="5") continue;
                        if(await view.ExecuteScriptAsync("document.querySelectorAll('dialog[open] .portableChoices input:not(:checked)').length")!="2") continue;
                        await view.ExecuteScriptAsync("document.querySelector('dialog[open] .actionLine button').click()");
                        await Task.Delay(300);
                        if(await view.ExecuteScriptAsync("!!document.querySelector('dialog[open]')")!="false")break;
                        for(int pass=0;pass<3;pass++){
                            await view.ExecuteScriptAsync("document.querySelector('.toolsBottom button').click()");
                            await Task.Delay(150);
                            if(await view.ExecuteScriptAsync("document.querySelectorAll('.previewTable .row').length")!="4"){Close();return;}
                            await view.ExecuteScriptAsync("document.querySelector('aside button').click()");
                            await Task.Delay(150);
                        }
                        if(disk.Summary() is not object[] {Length:2})break;
                        await view.ExecuteScriptAsync("document.querySelectorAll('aside button')[6].click()");
                        await Task.Delay(350);
                        if(await view.ExecuteScriptAsync("document.querySelectorAll('.fileTree .branch').length===3")!="true")break;
                        await view.ExecuteScriptAsync("document.querySelectorAll('.platforms button')[1].click()");
                        await Task.Delay(250);
                        if(await view.ExecuteScriptAsync("document.querySelectorAll('.fileTree .branch').length===2")!="true")break;
                        await view.ExecuteScriptAsync("document.querySelector('.fileTree .branch').click()");
                        await Task.Delay(250);
                        await view.ExecuteScriptAsync("document.querySelectorAll('.fileTree .branch')[1].click()");
                        await Task.Delay(250);
                        if(await view.ExecuteScriptAsync("!!document.querySelector('.fileTree .leaf')")!="true")break;
                        if(Environment.GetEnvironmentVariable("CS_SCREENSHOT")=="1"){
                            using var screen=File.Create(Path.Combine(AppContext.BaseDirectory,"disk.png"));
                            await view.CoreWebView2.CapturePreviewAsync(Microsoft.Web.WebView2.Core.CoreWebView2CapturePreviewImageFormat.Png,screen);
                        }
                        foreach(var driveIndex in new[]{0,1}){
                            await view.ExecuteScriptAsync($"document.querySelectorAll('.platforms button')[{driveIndex}].click()");
                            await Task.Delay(300);
                        }
                        if(await view.ExecuteScriptAsync("!!document.querySelector('.fileTree .leaf')")!="true")break;
                        await view.ExecuteScriptAsync("document.querySelectorAll('aside button')[5].click()");
                        await Task.Delay(350);
                        if(await view.ExecuteScriptAsync("document.querySelectorAll('.backup').length===2")!="true")break;
                        await view.ExecuteScriptAsync("document.querySelector('section button').click()");
                        await Task.Delay(150);
                        if(await view.ExecuteScriptAsync("document.querySelectorAll('.backup input:checked').length===1")!="true")break;
                        await view.ExecuteScriptAsync("document.querySelectorAll('section button')[1].click()");
                        await Task.Delay(150);
                        if(await view.ExecuteScriptAsync("!!document.querySelector('dialog[open] .controls .active')")!="true")break;
                        await view.ExecuteScriptAsync("document.querySelector('dialog[open] .controls .active').click()");
                        await Task.Delay(120);
                        if(await view.ExecuteScriptAsync("document.querySelectorAll('.backup input:checked').length===2")!="true")break;
                        await view.ExecuteScriptAsync("document.querySelectorAll('aside button')[1].click()");
                        await Task.Delay(200);
                        await view.ExecuteScriptAsync("document.querySelectorAll('.platforms button')[1].click()");
                        await Task.Delay(150);
                        if(await view.ExecuteScriptAsync("document.querySelector('.name')?.textContent.includes('Solar Drift')")!="true")break;
                        await view.ExecuteScriptAsync("document.querySelector('aside button').click()");
                        await Task.Delay(150);
                        await view.ExecuteScriptAsync("document.querySelectorAll('.head button')[2].click()");
                        await Task.Delay(150);
                        if(await view.ExecuteScriptAsync("document.querySelector('.name').textContent.includes('Aurora')")!="true")break;
                        await view.ExecuteScriptAsync("document.querySelectorAll('.head button')[2].click()");
                        await Task.Delay(150);
                        if(await view.ExecuteScriptAsync("document.querySelector('.name').textContent.includes('Paperplane')")!="true")break;
                        await view.ExecuteScriptAsync("document.querySelectorAll('nav button')[2].click()");
                        await Task.Delay(150);
                        if(await view.ExecuteScriptAsync("!!document.querySelector('input[type=range]') && document.querySelectorAll('.name').length===2")!="true")break;
                        await view.ExecuteScriptAsync("document.querySelector('input[type=range]').value='0';document.querySelector('.range button').click()");
                        await Task.Delay(150);
                        if(await view.ExecuteScriptAsync("document.querySelectorAll('.name').length===4")!="true")break;
                        await view.ExecuteScriptAsync("document.querySelectorAll('aside button')[2].click()");
                        await Task.Delay(150);
                        if(await view.ExecuteScriptAsync("document.querySelector('.name')?.textContent.includes('Quartz') && !document.querySelector('.remove')")!="true") break;
                        await view.ExecuteScriptAsync("document.querySelectorAll('aside button')[3].click()");
                        await Task.Delay(150);
                        await view.ExecuteScriptAsync("document.querySelectorAll('.platforms button')[1].click()");
                        await Task.Delay(350);
                        await view.ExecuteScriptAsync("document.querySelector('.reviewRefresh').click()");
                        await Task.Delay(350);
                        await view.ExecuteScriptAsync("document.querySelector('.fullPanel .sectionRow').click()");
                        await Task.Delay(180);
                        if(await view.ExecuteScriptAsync("!!document.querySelector('.reviewTable tbody input')")!="true")break;
                        await view.ExecuteScriptAsync("document.querySelector('.reviewClose').click()");
                        await view.ExecuteScriptAsync("document.querySelectorAll('.platforms button')[2].click()");
                        await Task.Delay(150);
                        if(await view.ExecuteScriptAsync("document.querySelector('.name')?.textContent.includes('Orbit') && !document.querySelector('.remove')")!="true") break;
                        await view.ExecuteScriptAsync("document.querySelector('section button').click()");
                        await Task.Delay(150);
                        if(await view.ExecuteScriptAsync("document.querySelector('footer button').innerText.includes('(1)')")!="true")break;
                        await view.ExecuteScriptAsync("document.querySelector('.more').click()");
                        await Task.Delay(200);
                        if(await view.ExecuteScriptAsync("document.querySelector('dl')?.textContent.includes('unins000.exe')")!="true")break;
                        await view.ExecuteScriptAsync("document.querySelector('.controls button').click()");
                        await Task.Delay(150);
                        if(Environment.GetEnvironmentVariable("CS_SCREENSHOT")=="1"){
                            using var shot=File.Create(Path.Combine(AppContext.BaseDirectory,"cleanup.png"));
                            await view.CoreWebView2.CapturePreviewAsync(Microsoft.Web.WebView2.Core.CoreWebView2CapturePreviewImageFormat.Png,shot);
                        }
                        await view.ExecuteScriptAsync("document.querySelector('footer button').click()");
                        await Task.Delay(150);
                        await view.ExecuteScriptAsync("document.querySelector('[role=dialog] button.active').click()");
                        await Task.Delay(400);
                        if(await view.ExecuteScriptAsync("document.querySelector('pre')?.textContent.includes('Cleanup simulation complete')")!="true")break;
                        await view.ExecuteScriptAsync("document.querySelector('.history button').click()");
                        await Task.Delay(180);
                        if(await view.ExecuteScriptAsync("document.querySelector('h1').textContent==='Cleanup'")!="true")break;
                        await view.ExecuteScriptAsync("document.querySelector('aside button').click()");
                        await Task.Delay(200);
                        if(Environment.GetEnvironmentVariable("CS_SCREENSHOT")=="1"){
                            await Task.Delay(350);
                            using var shot=File.Create(Path.Combine(AppContext.BaseDirectory,"preview.png"));
                            await view.CoreWebView2.CapturePreviewAsync(Microsoft.Web.WebView2.Core.CoreWebView2CapturePreviewImageFormat.Png,shot);
                        }
                        await view.ExecuteScriptAsync("document.querySelector('.toolsBottom button').click()");
                        await Task.Delay(180);
                        await view.ExecuteScriptAsync("document.querySelectorAll('.themes button')[2].click()");
                        await Task.Delay(300);
                        if(await view.ExecuteScriptAsync("document.documentElement.dataset.theme==='dark'")!="true")break;
                        if(Environment.GetEnvironmentVariable("CS_SCREENSHOT")=="1"){
                            using var shot=File.Create(Path.Combine(AppContext.BaseDirectory,"settings.png"));
                            await view.CoreWebView2.CapturePreviewAsync(Microsoft.Web.WebView2.Core.CoreWebView2CapturePreviewImageFormat.Png,shot);
                        }
                        await view.ExecuteScriptAsync("document.querySelector('aside button').click()");
                        await Task.Delay(200);
                        await view.ExecuteScriptAsync("document.querySelectorAll('nav button')[1].click()");
                        await Task.Delay(200);
                        await view.ExecuteScriptAsync("document.querySelector('main').style.height='440px'; document.querySelector('article').scrollTop=94; document.querySelector('[data-key] input[type=checkbox]').click()");
                        await Task.Delay(200);
                        if(await view.ExecuteScriptAsync("document.querySelector('footer button').innerText.includes('(1)')")=="true")
                        {
                            await view.ExecuteScriptAsync("document.querySelector('footer button').click()");
                            await Task.Delay(250);
                            if(await view.ExecuteScriptAsync("document.querySelectorAll('.name img').length===4 && !!document.querySelector('[role=dialog] button.active')")!="true") break;
                            await view.ExecuteScriptAsync("document.querySelector('#skip').click()");
                            await Task.Delay(180);
                            await view.ExecuteScriptAsync("document.querySelector('[role=dialog] button.active').click()");
                            for(int j=0;j<20;j++)
                            {
                                await Task.Delay(100);
                                if(await view.ExecuteScriptAsync("document.querySelector('pre')?.textContent.includes('Aurora Studio')")=="true")
                                {
                                    if(await view.ExecuteScriptAsync("document.querySelector('dialog h2')?.textContent.includes('Leftovers found')")!="true")break;
                                    await view.ExecuteScriptAsync("document.querySelector('dialog .controls button').click()");
                                    await Task.Delay(150);
                                    await view.ExecuteScriptAsync("document.querySelector('.history button').click()");
                                    await Task.Delay(250);
                                    if(await view.ExecuteScriptAsync("document.querySelector('nav .on').textContent==='Recent' && document.querySelector('article').scrollTop>0")!="true")break;
                                    await view.ExecuteScriptAsync("document.querySelector('.toolsBottom button').click()");
                                    await Task.Delay(200);
                                    if(await view.ExecuteScriptAsync("document.querySelector('#confirmation').checked")!="false")break;
                                    await view.ExecuteScriptAsync("document.querySelector('#confirmation').click()");
                                    await Task.Delay(200);
                                    if(await view.ExecuteScriptAsync("document.querySelector('#confirmation').checked && document.querySelectorAll('.previewTable .row').length===4")=="true"){
                                        await view.ExecuteScriptAsync("window.fetch=()=>Promise.reject(new TypeError('test'));window.dispatchEvent(new Event('focus'))");
                                        await Task.Delay(180);
                                        if(await view.ExecuteScriptAsync("!!document.querySelector('.offline')")=="true"){
                                            browserOpened=true;
                                            Close();
                                            await Task.Delay(300);
                                            using var probe=new System.Net.Http.HttpClient(new System.Net.Http.HttpClientHandler{UseProxy=false});
                                            if(!IsDisposed && !Controls.OfType<WebView2>().Any() && (await probe.GetStringAsync(origin+"/")).Contains("ClearShelf")) Environment.ExitCode=0;
                                        }
                                    }
                                    break;
                                }
                            }
                        }
                        break;
                    }
                    Close();
                }
            }
            catch(Exception e){ if(smoke){Environment.ExitCode=45;Close();return;} MessageBox.Show(e.Message,"ClearShelf"); Close(); }
        };
    }

    internal async Task<int> TestAsync()
    {
        if (computer is not Demo demo) return 31;
        await server.StartAsync();
        try
        {
            origin = server.Urls.Single();
            using var client = new System.Net.Http.HttpClient(new System.Net.Http.HttpClientHandler { UseProxy=false });
            foreach(var path in new[]{"/","/app.js","/style.css"})
                if((await client.GetStringAsync(origin+path)).Length<100) return 32;
            if((await client.PostAsync(origin+"/list",null)).StatusCode!=HttpStatusCode.Forbidden) return 33;
            client.DefaultRequestHeaders.Add("Origin",origin);
            if((await client.PostAsync(origin+"/list",null)).StatusCode!=HttpStatusCode.Forbidden) return 34;
            client.DefaultRequestHeaders.Add("Authorization","Bearer "+token);
            var response=await client.PostAsync(origin+"/list",null);
            string body=await response.Content.ReadAsStringAsync();
            if(!body.Contains("Aurora Studio") || body.Contains("unins000")) return 35;
            var key=inventory.First(x=>x.Value.Name=="Aurora Studio").Key;
            var icons=await client.PostAsync(origin+"/icons?keys="+key,null);
            if(!(await icons.Content.ReadAsStringAsync()).Contains("data:image/png"))return 37;
            if((await client.PostAsync(origin+"/run?key="+key,null)).StatusCode!=HttpStatusCode.PreconditionFailed || demo.Calls!=0)return 39;
            if(!(await client.PostAsync(origin+"/run?reviewed=1&key="+key,null)).IsSuccessStatusCode || demo.Calls!=1) return 36;
            if(!(await (await client.PostAsync(origin+"/history",null)).Content.ReadAsStringAsync()).Contains("Aurora Studio"))return 81;
            if(!(await (await client.PostAsync(origin+"/temporary",null)).Content.ReadAsStringAsync()).Contains("example.tmp"))return 82;
            await gate.WaitAsync();
            var pendingDetails=client.PostAsync(origin+"/details?key="+key,null);
            await Task.Delay(150);
            gate.Release();
            if(!(await pendingDetails).IsSuccessStatusCode)return 92;
            var recommendations=await client.PostAsync(origin+"/recommendations",null);
            using var recommendationData=System.Text.Json.JsonDocument.Parse(await recommendations.Content.ReadAsStringAsync());
            if(recommendationData.RootElement.GetProperty("files").GetInt32()!=1 ||
                recommendationData.RootElement.GetProperty("bytes").GetInt64()!=102400)return 91;
            var again=await client.PostAsync(origin+"/list",null);
            if(!(await again.Content.ReadAsStringAsync()).Contains("leftovers"))return 38;
            return 0;
        }
        finally {await server.StopAsync();}
    }

    bool Approve(string title,string text,string label){
        if(InvokeRequired)return (bool)Invoke(new Func<bool>(()=>Approve(title,text,label)));
        return Consent.Ask(title,text,label,prefs.Theme,Icon);
    }
    Integration? integration;
    internal static bool IsProjectLink(string uri){
        const string repo="https://github.com/SkobelkinZakhar/ClearShelf";
        const string releasePrefix=repo+"/releases/tag/";
        return (uri.StartsWith(releasePrefix,StringComparison.Ordinal) &&
            System.Text.RegularExpressions.Regex.IsMatch(uri[releasePrefix.Length..],@"\Av?[0-9]{1,9}(\.[0-9]{1,9}){1,2}\z")) ||
            uri==repo || uri==repo+"/issues/new?template=bug.md" || uri==repo+"/issues/new?template=idea.md";
    }

    readonly bool startupFixture;
    bool desktopLoaded;
    void LoadDesktop(WebView2 view){
        if(desktopLoaded || view.CoreWebView2==null)return;
        view.Source=new Uri(Link);
        desktopLoaded=true;
    }
    void BringBack(){
        if(!Visible || Opacity==0){
            if(Controls.OfType<WebView2>().FirstOrDefault() is not {} view)return;
            LoadDesktop(view);
            WindowState=FormWindowState.Normal;ShowInTaskbar=true;Opacity=1;Show();browserOpened=true;
        }
        if(tray!=null)tray.Visible=false;
        WindowState=FormWindowState.Normal;Show();TopMost=true;Activate();TopMost=false;
    }
    void Open(){
        try{Process.Start(new ProcessStartInfo(manage && computer is not Demo ? "https://skobelkinzakhar.github.io/ClearShelf/#connect" : Link){UseShellExecute=true});}
        catch(System.ComponentModel.Win32Exception){ MessageBox.Show(this,"Браузер не открылся. Проверьте браузер по умолчанию или скопируйте ссылку через значок в трее."); }
    }
    static readonly Version AppVersion=typeof(Host).Assembly.GetName().Version!;
    static string DisplayVersion=>AppVersion.ToString(3)+(AppVersion.Revision>0?$" · TEST {AppVersion.Revision:D3}":"");
    bool exitRequested;
    NotifyIcon? tray;
    ContextMenuStrip? trayMenu;
    volatile bool browserLoaded;
    bool browserOpened;
    volatile bool bridgeReady;
    async void Browser(bool launch=true)
    {
        ShowInTaskbar=false;
        Hide();
        if(tray!=null){tray.Visible=true;if(launch)Open();return;}
        trayMenu=new ContextMenuStrip();
        if(Controls.OfType<WebView2>().Any())trayMenu.Items.Add("Открыть ClearShelf",null,(_,_)=>BringBack());
        trayMenu.Items.Add("Открыть ClearShelf в браузере",null,(_,_)=>Open());
        trayMenu.Items.Add("Скопировать ссылку",null,(_,_)=>{
            try{Clipboard.SetText(manage?"https://skobelkinzakhar.github.io/ClearShelf/":Link);}
            catch(System.Runtime.InteropServices.ExternalException){tray?.ShowBalloonTip(2500,"ClearShelf","Буфер занят. Попробуйте ещё раз.",ToolTipIcon.Warning);}
        });
        trayMenu.Items.Add(new ToolStripSeparator());
        trayMenu.Items.Add("Завершить работу",null,(_,_)=>{
            if(running)tray?.ShowBalloonTip(2500,"ClearShelf","Дождитесь завершения операции.",ToolTipIcon.Info);
            else {exitRequested=true;Close();}
        });
        tray=new NotifyIcon{Icon=Icon??SystemIcons.Application,Text="ClearShelf "+DisplayVersion,ContextMenuStrip=trayMenu,Visible=true};
        tray.DoubleClick+=(_,_)=>{if(Controls.OfType<WebView2>().Any())BringBack();else Open();};
        if(launch)Open();
        if(computer is Demo && Environment.GetEnvironmentVariable("CS_BROWSER_TEST")=="1"){
            for(int i=0;i<150&&!browserLoaded;i++)await Task.Delay(100);
            Environment.ExitCode=browserLoaded?0:49;
            if(!IsDisposed)Close();
        }
    }

    async Task Respond(HttpContext c)
    {
        var r=c.Request;
        var res=c.Response;
        res.Headers.CacheControl="no-store";
        res.Headers["Content-Security-Policy"]="default-src 'self'; connect-src 'self' https://api.github.com/repos/SkobelkinZakhar/ClearShelf/releases/latest; img-src 'self' data:; frame-ancestors 'none'; base-uri 'none'; object-src 'none'";
        res.Headers["Referrer-Policy"]="no-referrer";
        if ("http://"+r.Host.Value!=origin) {res.StatusCode=403;return;}
        string path=r.Path.Value??"";
        if(r.Method=="GET" && path=="/favicon.ico"){res.StatusCode=204;return;}
        if (r.Method=="GET" && path is "/" or "/app.js" or "/style.css" or "/logo.svg")
        {
            res.ContentType=path switch { "/logo.svg"=>"image/svg+xml","/" => "text/html; charset=utf-8", "/app.js"=>"text/javascript", _=>"text/css" };
            using var stream=typeof(Host).Assembly.GetManifestResourceStream("ClearShelf.public."+(path=="/"?"index.html":path[1..]))!;
            await stream.CopyToAsync(res.Body);
            return;
        }
        if (r.Method!="POST" || r.Headers.Origin!=origin || r.Headers.Authorization!="Bearer "+token)
        {res.StatusCode=403;return;}
        await Api(c,false);
    }

    async Task Api(HttpContext c,bool remote){
        var r=c.Request;
        var res=c.Response;
        var path=r.Path.Value??"";
        if(path=="/reveal"){
            await res.WriteAsJsonAsync(disk.Reveal(r.Query["file"].ToString()));
            return;
        }
        if(path=="/bin-info"){
            var info=new BinInfo{Length=System.Runtime.InteropServices.Marshal.SizeOf<BinInfo>()};
            bool ok=computer is Demo || SHQueryRecycleBinW(null,ref info)==0;
            await res.WriteAsJsonAsync(new{ok,count=info.Count,size=info.Size,canEmpty=!remote && manage && computer is not Demo,admin=!remote && manage && computer is not Demo});
            return;
        }
        if(path=="/bin-empty"){
            if(remote || !manage || computer is Demo){res.StatusCode=403;return;}
            if(!Approve("Очистить корзину?", "Все элементы корзины будут удалены без возможности восстановления.", "Очистить корзину")){
                await res.WriteAsJsonAsync("cancelled");return;
            }
            await res.WriteAsJsonAsync(SHEmptyRecycleBinW(IntPtr.Zero,null,7)==0?"done":"failed");
            return;
        }
        if(path is "/bin-open" or "/admin-view"){
            bool launched=false;
            try{
                if(computer is not Demo && (manage || path=="/bin-open")){
                    var start=path=="/bin-open"
                        ?new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),"shell:RecycleBinFolder")
                        :new ProcessStartInfo(Environment.ProcessPath!,"--preview"){Verb="runas"};
                    start.UseShellExecute=true;
                    Process.Start(start);
                    launched=true;
                }
            }catch(System.ComponentModel.Win32Exception){}
            await res.WriteAsJsonAsync(launched);
            return;
        }
        if(path=="/disk-progress"){await res.WriteAsJsonAsync(disk.Progress());return;}
        if(path=="/disk-summary"){await res.WriteAsJsonAsync(disk.Summary());return;}
        if(path=="/disk"){
            if(r.Query["stop"]=="1")disk.Pause();
            if(r.Query.ContainsKey("drive"))disk.Start(r.Query["drive"].ToString(),r.Query["reset"]=="1");
            var paths=r.ContentLength is >0 and <1000000 ? await System.Text.Json.JsonSerializer.DeserializeAsync<string[]>(r.Body):[];
            await res.WriteAsJsonAsync(disk.Report(paths??[]));
            return;
        }
        if(path=="/progress")
        {
            await res.WriteAsJsonAsync(new {visited,found,stage,checkedFiles});
            return;
        }
        if(path=="/measure" && inventory.TryGetValue(r.Query["key"].ToString(),out var target))
        {
            await sizeSlots.WaitAsync(c.RequestAborted);
            try
            {
                long? bytes=null;
                if(target.SystemReason()=="" && Measure.SafeFolder(target.Folder))
                    bytes=computer is Demo? (target.KB+1024)*1024:Measure.Folder(target.Folder,c.RequestAborted);
                await res.WriteAsJsonAsync(new {bytes});
            }
            finally{sizeSlots.Release();}
            return;
        }
        if(path=="/icons")
        {
            var result=new Dictionary<string,string?>();
            await iconSlots.WaitAsync(c.RequestAborted);
            try
            {
                foreach(var id in r.Query["keys"].ToString().Split(',').Take(12))
                {
                    if(c.RequestAborted.IsCancellationRequested) return;
                    if(inventory.TryGetValue(id,out var app)) result[id]=Artwork.Load(app,computer is Demo);
                }
            }
            finally {iconSlots.Release();}
            await res.WriteAsJsonAsync(result);
            if(result.Count>0)browserLoaded=true;
            return;
        }
            if(path=="/prefs")
            {
                if(r.Query.ContainsKey("theme"))
                {
                    var next=new Preferences(r.Query["theme"].ToString(),r.Query["confirm"]!="false",r.Query["compact"]=="true",r.Query["measure"]!="false",r.Query["icons"]!="false",r.Query["approximate"]!="false",r.Query["denseDisk"]!="false",r.Query["language"].FirstOrDefault()??"en",r.Query["snooze"].ToString());
                    if(!next.Valid){res.StatusCode=400;return;}
                    if(computer is not Demo)
                    {
                        try {next.Save();}
                        catch(Exception e) when(e is IOException or UnauthorizedAccessException)
                        {res.StatusCode=500;return;}
                    }
                    prefs=next;
                }
                else if(computer is not Demo)prefs=Preferences.Load();
                await res.WriteAsJsonAsync(prefs);return;
            }
        if(path=="/settings" && computer is WindowsComputer){
            await settingsGate.WaitAsync(c.RequestAborted);
            try{
                if(!inventory.TryGetValue(r.Query["key"].ToString(),out var targetApp)){
                    await res.WriteAsJsonAsync("Обновите список приложений.");
                    return;
                }
                var unique=inventory.Values.Count(x=>x.Name==targetApp.Name)==1;
                await res.WriteAsJsonAsync(WindowsEntry.Find(targetApp,unique));
            }finally{settingsGate.Release();}
            return;
        }
        if(path=="/updates" && (manage || computer is Demo)){
            await res.WriteAsJsonAsync(computer is Demo?"Aurora Studio    4.2 → 4.3":await Maintenance.Updates());
            return;
        }
        if(path=="/integration"){
            if(remote || !HttpMethods.IsPost(r.Method)){res.StatusCode=403;return;}
            if(startupFixture && computer is Demo){
                await res.WriteAsJsonAsync(new { first=!r.Query.ContainsKey("skip"),moved=false,options=new Choices(true,false,false) });
                return;
            }
            if(!manage || computer is Demo){await res.WriteAsJsonAsync(new{disabled=true});return;}
            var next=r.ContentLength is >0 and <512
                ? await System.Text.Json.JsonSerializer.DeserializeAsync<Choices>(r.Body,new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))
                : null;
            bool skip=r.Query["skip"]=="1";
            var result=Invoke(new Func<object>(()=>(integration??=new Integration()).Update(next,skip)));
            await res.WriteAsJsonAsync(result);
            return;
        }
        if(path=="/status"){await res.WriteAsJsonAsync(Maintenance.Status(computer is Demo));return;}
        if(path=="/settings-link"){await res.WriteAsJsonAsync(computer is not Demo && Maintenance.Open(r.Query["id"].ToString()));return;}
        bool changing=path is "/disk-action" or "/run" or "/clean" or "/recycle" or "/trash" or "/full-trash";
        if(changing && !await changes.WaitAsync(0)){res.StatusCode=409;return;}
        try{await gate.WaitAsync(c.RequestAborted);}
        catch{if(changing)changes.Release();throw;}
        try
        {
            bool temp=path is "/temporary" or "/trash" or "/full-trash" or "/full-temporary";
            var files=path is "/full-temporary" or "/full-trash"?deep:temp?temporary:backups;
            if(path=="/disk-action" && (manage || computer is Demo)){
                if(r.ContentLength is not (>0 and <1000000)){res.StatusCode=400;return;}
                var action=await System.Text.Json.JsonSerializer.DeserializeAsync<DiskRequest>(r.Body,new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));
                if(action?.Action=="trash" && r.Query["reviewed"]!="1"){res.StatusCode=412;return;}
                if(action?.Paths==null || action.Paths.Any(string.IsNullOrWhiteSpace)){res.StatusCode=400;return;}
                running=true;
                if(remote && !Approve("Операция с файлами",action.Action switch{
                    "trash"=>"Перенести в корзину", "mkdir"=>"Создать папку "+action.Name, _=>"Открыть в Проводнике"
                }+"\r\n\r\n"+string.Join("\r\n",action.Paths),"Продолжить")){await res.WriteAsJsonAsync("Отменено");return;}
                var result=computer is Demo?"Имитация выполнена":(string)Invoke(new Func<string>(()=>DiskActions.Run(disk,action)));
                await res.WriteAsJsonAsync(result);
            }
            else if(path=="/recommendations"){
                var candidates=temporary.Read().Where(f=>f.Suggested).OrderByDescending(f=>f.Size).Take(400).ToArray();
                await res.WriteAsJsonAsync(new{files=candidates.Length,bytes=candidates.Sum(f=>f.Size)});
            }
            else if(path=="/history")await res.WriteAsJsonAsync(journal.Read());
            else if(path is "/backups" or "/temporary" or "/full-temporary")
            {
                await res.WriteAsJsonAsync(files.Read());
            }
            else if((path is "/recycle" or "/trash" or "/full-trash") && (manage || computer is Demo))
            {
                if(r.Query["reviewed"]!="1"){res.StatusCode=412;return;}
                if(c.Request.ContentLength is not (>0 and <=32000)){res.StatusCode=400;return;}
                var keys=await System.Text.Json.JsonSerializer.DeserializeAsync<string[]>(r.Body);
                running=true;
                var count=(int)Invoke(new Func<int>(()=>files.Recycle(keys??[],chosen=>!remote||Approve("Перенести в корзину?",string.Join("\r\n",chosen.Select(x=>x.File)),"В корзину"),file=>disk.Update(file))));
                if(count>0)journal.Add(temp?"Временные файлы":"Копии","В корзину · "+count);
                await res.WriteAsJsonAsync(count);
            }
            else if(path=="/list")
            {
                stage="Чтение реестра";
                visited=found=checkedFiles=0;
                int errors;
                var rows=computer is WindowsComputer ? Catalog.Read(out errors,(n,f)=>{visited=n;found=f;}) : computer.Read(out errors);
                if(computer is WindowsComputer){
                    try{rows=Catalog.DistinctRows(rows.Concat(await StorePackages.Read(c.RequestAborted)));}
                    catch(Exception e) when(e is IOException or System.ComponentModel.Win32Exception or System.Text.Json.JsonException or OperationCanceledException){errors++;}
                }
                found=rows.Count;
                stage="Проверка файлов";
                var output = new List<object>();
                var fresh = new Dictionary<string,Package>();
                var previous=inventory.ToDictionary(x=>x.Value,x=>x.Key);
                var shared=rows.GroupBy(p=>p.Folder.TrimEnd('\\'),StringComparer.OrdinalIgnoreCase)
                    .Where(g=>g.Count()>1).Select(g=>g.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
                foreach(var item in rows)
                {
                    var key=previous.GetValueOrDefault(item)??Guid.NewGuid().ToString("N");
                    fresh.Add(key,item);
                    var check=item.Inspect(computer);
                    output.Add(new {key,item.Name,item.Publisher,item.Version,item.Size,item.KB,item.Date,item.Scope,item.Kind,
                        folderDate=computer is Demo || shared.Contains(item.Folder.TrimEnd('\\'))?"":item.FolderDate(),
                        reviewCommand=check.Available && item.RequiresReview ? item.Command : "",category=item.Category(),platform=item.Platform(),check.Group,check.Explanation,check.Issue,check.Route,check.Available,
                        everyone=item.Command.Contains("/allusers",StringComparison.OrdinalIgnoreCase)||item.Command.Contains("--system-level",StringComparison.OrdinalIgnoreCase),
                        force=item.Command.Contains("/ForceUninstall",StringComparison.OrdinalIgnoreCase),
                        measure=check.Group is "apps" or "games" && !shared.Contains(item.Folder.TrimEnd('\\')) && Measure.SafeFolder(item.Folder),
                        after=removed.TryGetValue(item.Id,out var prior)&&prior==item&&errors==0,clean=check.Group=="leftovers"&&Cleanup.Eligible(item,computer)});
                    checkedFiles++;
                }
                deep.RemovedNames.Clear();
                foreach(var old in removed.Values.ToArray())
                {
                    if(rows.Any(a=>a.Id==old.Id) || errors>0)continue;
                    if(!rows.Any(a=>a.Name.Equals(old.Name,StringComparison.OrdinalIgnoreCase)))deep.RemovedNames.Add(old.Name);
                    var matches=old.Remnants(computer.Exists);
                    if(matches.Length==0)continue;
                    var item=old with{Command="",Protected=true};
                    var key=previous.GetValueOrDefault(item)??Guid.NewGuid().ToString("N");
                    fresh.Add(key,item);
                    output.Add(new {key,item.Name,item.Publisher,item.Version,size="—",kb=0L,item.Date,item.Scope,item.Kind,
                        group="leftovers",after=true,explanation="После исчезновения записи найдены папки по пути установки или названию. Они могут содержать личные или общие данные.",
                        issue="",route="Возможные файлы после удаления",available=false});
                }
                inventory.Clear();
                foreach(var pair in fresh) inventory.TryAdd(pair.Key,pair.Value);
                await res.WriteAsJsonAsync(new {appVersion=AppVersion.ToString(3),displayVersion=DisplayVersion,mode=computer is Demo?"demo":manage?"manage":"preview",errors,rows=output});
            }
            else if(path=="/details" && inventory.TryGetValue(r.Query["key"].ToString(),out var entry))
            {
                var folders=entry.Remnants(computer.Exists);
                await res.WriteAsJsonAsync(new {entry.Folder,file=entry.Plan(true,true)?.FileName,folders,diagnostic=Diagnostics.Describe(entry,computer),registry=entry.Id,backup=Cleanup.Backups});
            }
            else if(path=="/clean" && (manage || computer is Demo))
            {
                running=true;
                if(c.Request.ContentLength is not (>0 and <=16000)){res.StatusCode=400;return;}
                var keys=await System.Text.Json.JsonSerializer.DeserializeAsync<string[]>(r.Body);
                if(keys==null||keys.Length is <1 or >400||keys.Any(k=>k==null||!inventory.ContainsKey(k)))
                {res.StatusCode=400;return;}
                if(remote&&!Approve("Очистить записи реестра?",string.Join("\r\n",keys.Select(k=>inventory[k].Name+" · "+inventory[k].Id)),"Очистить")){await res.WriteAsJsonAsync(keys.Select(_=>"Отменено").ToArray());return;}
                var results=await Cleanup.Batch(keys.Select(k=>inventory[k]).ToArray(),computer);
                for(int i=0;i<results.Length;i++)journal.Add("Реестр · "+inventory[keys[i]].Name,results[i]);
                await res.WriteAsJsonAsync(results);
            }
            else if(path=="/browser") { if(manage && computer is not Demo && !bridgeReady){await res.WriteAsJsonAsync(false);return;} Invoke(new Action(()=>{browserOpened=true;Open();})); await res.WriteAsJsonAsync(true); }
            else if(path=="/run" && (manage || computer is Demo) && inventory.TryGetValue(r.Query["key"].ToString(),out var p))
            {
                running=true;
                if(remote&&!Approve("Удалить программу?",p.Name+" · "+p.Version+"\r\n"+p.Publisher+"\r\n\r\n"+(p.IsStore?p.Id:p.Command)+"\r\n\r\nДеинсталлятор может удалить данные программы.","Удалить")){await res.WriteAsJsonAsync("Отменено");return;}
                bool launched=false;
                if(computer is not Demo)prefs=Preferences.Load();
                bool reviewed=r.Query["reviewed"]=="1";
                if(!reviewed && (p.IsStore||p.RequiresReview||p.OptionalComponent||prefs.Confirm||p.Command.Contains("/allusers",StringComparison.OrdinalIgnoreCase)
                    ||p.Command.Contains("--system-level",StringComparison.OrdinalIgnoreCase)||p.Command.Contains("/ForceUninstall",StringComparison.OrdinalIgnoreCase)))
                {res.StatusCode=412;return;}
                var outcome=p.IsStore && computer is WindowsComputer ? await StorePackages.Remove(p) : await Workflow.Execute(computer,p,_=>reviewed||!prefs.Confirm,()=>launched=true,reviewed&&p.OptionalComponent,reviewed);
                journal.Add("Удаление · "+p.Name,outcome);
                if(launched)removed[p.Id]=p;
                else removed.Remove(p.Id);
                await res.WriteAsJsonAsync(outcome);
            }
            else res.StatusCode=404;
        }
        finally {running=false;gate.Release();if(changing)changes.Release();}
    }
}



































