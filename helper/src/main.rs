#![cfg_attr(windows,windows_subsystem="windows")]
use serde_json::{json,Value};
use tiny_http::{Server,Header,Response,Method};
use std::time::{Instant,Duration};
#[cfg(windows)] mod tray;
const HOST:&str="127.0.0.1:48764";
const SITE:&str="https://skobelkinzakhar.github.io";
fn browse(){
    #[cfg(windows)] let launcher="explorer.exe";
    #[cfg(target_os="macos")] let launcher="/usr/bin/open";
    #[cfg(target_os="linux")] let launcher="/usr/bin/xdg-open";
    let _=std::process::Command::new(launcher).arg(format!("{SITE}/ClearShelf/")).spawn();
}
#[cfg(windows)]
fn inventory()->Value{
    use winreg::{RegKey,enums::*};
    let mut rows=Vec::new();
    let mut errors=0;
    for (hive,flags,scope) in [(HKEY_CURRENT_USER,0,"Пользователь"),(HKEY_LOCAL_MACHINE,KEY_WOW64_64KEY,"Компьютер"),(HKEY_LOCAL_MACHINE,KEY_WOW64_32KEY,"Компьютер")] {
        let root=RegKey::predef(hive);
        let Ok(keys)=root.open_subkey_with_flags(r"Software\Microsoft\Windows\CurrentVersion\Uninstall",KEY_READ|flags) else {errors+=1;continue};
        for id in keys.enum_keys().flatten(){
            let Ok(key)=keys.open_subkey(&id) else {errors+=1;continue};
            let text=|n:&str|key.get_value::<String,_>(n).unwrap_or_default();
            let num=|n:&str|key.get_value::<u32,_>(n).unwrap_or_default();
            let name=text("DisplayName");
            if name.trim().is_empty(){continue}
            let system=num("SystemComponent")==1||num("NoRemove")==1||!text("ParentKeyName").is_empty();
            let group=if system{"system"}else if id.starts_with("Steam App ")||text("Publisher").contains("Blizzard Entertainment"){"games"}else{"apps"};
            rows.push(json!({"name":name,"publisher":text("Publisher"),"version":text("DisplayVersion"),"scope":scope,"kb":num("EstimatedSize"),"group":group,"date":text("InstallDate")}));
        }
    }
    json!({"rows":rows,"errors":errors})
}
#[cfg(not(windows))]
fn inventory()->Value{
    let mut rows=Vec::new();
    let mac=cfg!(target_os="macos");
    let home=std::env::var("HOME").unwrap_or_default();
    let dirs=if mac{vec!["/Applications".into(),format!("{home}/Applications")]}else{vec!["/usr/share/applications".into(),"/usr/local/share/applications".into(),format!("{home}/.local/share/applications"),"/var/lib/flatpak/exports/share/applications".into()]};
    for dir in dirs{
        if let Ok(files)=std::fs::read_dir(dir){
            for file in files.flatten(){
                if let Some(name)=file.file_name().to_string_lossy().strip_suffix(if mac{".app"}else{".desktop"}){
                    rows.push(json!({"name":name,"group":"apps"}))
                }
            }
        }
    }
    json!({"rows":rows,"errors":0})
}
fn approve()->bool{
    #[cfg(windows)] {tray::approve()}
    #[cfg(not(windows))] {
        eprintln!("Разрешить https://skobelkinzakhar.github.io просмотр списка программ на 15 минут? [yes]");
        let mut line=String::new();
        std::io::stdin().read_line(&mut line).is_ok()&&line.trim()=="yes"
    }
}
fn allowed(host:&str,origin:&str)->bool{host==HOST&&origin==SITE}
fn serve(server:Server){
    let mut session:Option<(String,Instant)>=None;
    for request in server.incoming_requests(){
        let field=|key:&'static str|request.headers().iter().find(|h|h.field.equiv(key)).map(|h|h.value.as_str()).unwrap_or("");
        if !allowed(field("Host"),field("Origin")){
            let _=request.respond(Response::empty(403));continue;
        }
        let (status,body)=match (request.method(),request.url()){
            (Method::Options,_) => (204,String::new()),
            (Method::Get,"/status") => (200,"ClearShelf Lite".into()),
            (Method::Post,"/connect") if field("X-ClearShelf")=="1" && approve()=>{
                let mut bytes=[0u8;32];
                getrandom::getrandom(&mut bytes).expect("system randomness");
                let key=bytes.iter().map(|b|format!("{b:02x}")).collect::<String>();
                session=Some((format!("Bearer {key}"),Instant::now()));
                (200,key)
            }
            (Method::Post,"/list") if session.as_ref().is_some_and(|(key,start)|start.elapsed()<Duration::from_secs(900)&&field("Authorization")==key)=>(200,inventory().to_string()),
            _=>(403,String::new())
        };
        let mut res=Response::from_string(body).with_status_code(status);
        for (k,v) in [("Access-Control-Allow-Origin",SITE),("Access-Control-Allow-Methods","GET, POST"),("Access-Control-Allow-Headers","Authorization, X-ClearShelf"),("Access-Control-Allow-Private-Network","true"),("Cache-Control","no-store")]{
            res.add_header(Header::from_bytes(k,v).unwrap());
        }
        let _=request.respond(res);
    }
}
fn main(){
    let Ok(server)=Server::http(HOST) else {browse();return};
    std::thread::spawn(move||serve(server));
    browse();
    #[cfg(windows)] tray::run();
    #[cfg(not(windows))] loop{std::thread::park();}
}
#[test]
fn rejects_other_origins(){
    assert!(allowed(HOST,SITE));
    assert!(!allowed("localhost:48764",SITE));
    assert!(!allowed(HOST,"https://other.github.io"));
}
