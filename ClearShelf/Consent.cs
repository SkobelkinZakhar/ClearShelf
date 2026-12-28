using System.Drawing;
using System.Windows.Forms;

static class Consent
{
    internal static DialogResult AskClose(Form owner,string theme,bool russian,bool connected){
        bool dark=theme=="dark" || (theme=="system" && Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1) is 0);
        using var form=new Form{Text=owner.Text,Owner=owner,StartPosition=FormStartPosition.CenterParent,
            ShowInTaskbar=false,MinimizeBox=false,MaximizeBox=false,FormBorderStyle=FormBorderStyle.FixedDialog,
            AutoScaleMode=AutoScaleMode.Dpi,ClientSize=new Size(520,175),Font=new Font("Segoe UI",10),
            BackColor=dark?Color.FromArgb(26,41,57):Color.White,ForeColor=dark?Color.WhiteSmoke:Color.FromArgb(23,46,68)};
        form.Controls.Add(new Label{Text=russian?"Закрыть ClearShelf?":"Close ClearShelf?",Left=20,Top=16,AutoSize=true,
            Font=new Font("Segoe UI",15,FontStyle.Bold)});
        var message=connected
            ? russian?"При выходе соединение с сайтом завершится. В трее ClearShelf продолжит работу.":"Exiting disconnects the website. ClearShelf stays running when sent to the tray."
            : russian?"Можно завершить работу или оставить ClearShelf в трее.":"Exit ClearShelf or leave it running in the system tray.";
        form.Controls.Add(new Label{Text=message,Left=20,Top=52,Width=480,Height=55});
        Button Add(string text,int left,DialogResult result){
            var button=new Button{Text=text,Left=left,Top=120,Width=148,Height=36,DialogResult=result,FlatStyle=FlatStyle.Flat};
            form.Controls.Add(button);
            return button;
        }
        form.AcceptButton=Add(russian?"Выйти полностью":"Exit ClearShelf",20,DialogResult.OK);
        Add(russian?"Свернуть в трей":"Send to tray",186,DialogResult.Retry);
        form.CancelButton=Add(russian?"Отмена":"Cancel",352,DialogResult.Cancel);
        return form.ShowDialog(owner);
    }

    internal static bool Ask(string title,string text,string label,string theme,Icon? icon){
        bool dark=theme=="dark" || (theme=="system" && Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1) is 0);
        Color bg=dark?Color.FromArgb(26,41,57):Color.White;
        Color fg=dark?Color.FromArgb(230,239,250):Color.FromArgb(23,46,68);
        Color panel=dark?Color.FromArgb(34,53,73):Color.FromArgb(241,246,250);
        using var form=new Form{Text="ClearShelf",TopMost=true,StartPosition=FormStartPosition.CenterScreen,
            BackColor=bg,ForeColor=fg,Icon=icon,ClientSize=new Size(520,360),MinimizeBox=false,MaximizeBox=false,
            FormBorderStyle=FormBorderStyle.FixedDialog,AutoScaleMode=AutoScaleMode.Dpi,Font=new Font("Segoe UI",10)};
        form.Controls.Add(new Label{Text="ClearShelf    /    Запрос с сайта",Left=24,Top=17,AutoSize=true,ForeColor=dark?Color.Turquoise:Color.Teal});
        form.Controls.Add(new Label{Text=title,Left=24,Top=45,AutoSize=true,Font=new Font("Segoe UI",16,FontStyle.Bold)});
        form.Controls.Add(new TextBox{ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,Text=text,BorderStyle=BorderStyle.None,
            BackColor=panel,ForeColor=fg,Left=24,Top=94,Width=472,Height=184,TabStop=false});
        Button Make(string caption,int left,DialogResult result){
            var b=new Button{Text=caption,DialogResult=result,FlatStyle=FlatStyle.Flat,Width=146,Height=40,Left=left,Top=298,
                BackColor=result==DialogResult.OK?Color.FromArgb(5,119,107):panel,ForeColor=result==DialogResult.OK?Color.White:fg};
            b.FlatAppearance.BorderSize=0;
            form.Controls.Add(b);return b;
        }
        var cancel=Make("Отмена",192,DialogResult.Cancel);
        var ok=Make(label,350,DialogResult.OK);
        form.CancelButton=cancel;form.AcceptButton=cancel;
        form.Shown+=(_,_)=>{form.Activate();form.BringToFront();cancel.Focus();};
        return form.ShowDialog()==DialogResult.OK;
    }
}
