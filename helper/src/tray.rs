use windows_sys::Win32::{Foundation::*,System::LibraryLoader::GetModuleHandleW,UI::{WindowsAndMessaging::*,Shell::*}};
use std::ptr::null_mut;
fn wide(text:&str)->Vec<u16>{text.encode_utf16().chain([0]).collect()}
pub fn approve()->bool{
    unsafe{MessageBoxW(null_mut(),wide("Разрешить сайту skobelkinzakhar.github.io просматривать названия, версии, издателей, даты и размеры программ в течение 15 минут? Разрешайте только после нажатия «Подключить» на сайте ClearShelf.").as_ptr(),wide("ClearShelf · Доступ к программам").as_ptr(),MB_YESNO|MB_DEFBUTTON2|MB_ICONQUESTION|MB_SETFOREGROUND)==IDYES}
}
unsafe extern "system" fn events(hwnd:HWND,msg:u32,w:WPARAM,l:LPARAM)->LRESULT{
    if msg==WM_APP+1{
        if l as u32==WM_LBUTTONDBLCLK{super::browse();}
        if l as u32==WM_RBUTTONUP{
            let menu=CreatePopupMenu();
            AppendMenuW(menu,MF_STRING,1,wide("Открыть ClearShelf").as_ptr());
            AppendMenuW(menu,MF_STRING,2,wide("Завершить работу").as_ptr());
            let mut p:POINT=std::mem::zeroed();GetCursorPos(&mut p);SetForegroundWindow(hwnd);
            let cmd=TrackPopupMenu(menu,TPM_RETURNCMD,p.x,p.y,0,hwnd,null_mut());
            DestroyMenu(menu);
            if cmd==1{super::browse()}else if cmd==2{PostQuitMessage(0)}
        }
        return 0
    }
    DefWindowProcW(hwnd,msg,w,l)
}
pub fn run(){unsafe{
    let name=wide("ClearShelfHelper");
    let instance=GetModuleHandleW(null_mut());
    let mut class:WNDCLASSW=std::mem::zeroed();
    class.lpfnWndProc=Some(events);class.hInstance=instance;class.lpszClassName=name.as_ptr();
    RegisterClassW(&class);
    let hwnd=CreateWindowExW(0,name.as_ptr(),name.as_ptr(),0,0,0,0,0,null_mut(),null_mut(),instance,null_mut());
    let mut n:NOTIFYICONDATAW=std::mem::zeroed();
    n.cbSize=std::mem::size_of::<NOTIFYICONDATAW>() as u32;n.hWnd=hwnd;n.uID=1;n.uFlags=NIF_ICON|NIF_TIP|NIF_MESSAGE;n.uCallbackMessage=WM_APP+1;
    let ico=include_bytes!("../../ClearShelf/logo.ico");
    let offset=u32::from_le_bytes(ico[18..22].try_into().unwrap()) as usize;
    n.hIcon=CreateIconFromResourceEx(ico[offset..].as_ptr(),(ico.len()-offset) as u32,1,0x30000,32,32,0);
    for (i,c) in "ClearShelf Lite".encode_utf16().enumerate(){n.szTip[i]=c;}
    if Shell_NotifyIconW(NIM_ADD,&n)==0{return}
    let mut msg:MSG=std::mem::zeroed();
    while GetMessageW(&mut msg,null_mut(),0,0)>0{TranslateMessage(&msg);DispatchMessageW(&msg);}
    Shell_NotifyIconW(NIM_DELETE,&n);
}}
