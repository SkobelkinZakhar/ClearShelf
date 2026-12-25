using System.Text;

sealed class Shelf : Form
{
    readonly IComputer pc;
    readonly bool demo;
    readonly TextBox search = new() { PlaceholderText = "Название или издатель", Width = 290 };
    int group;
    readonly Label heading = new() { Dock = DockStyle.Fill, Font = new("Segoe UI",18,FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft };
    readonly List<Button> categories = [];
    readonly bool preview;
    readonly ComboBox order = new() { Width = 172, DropDownStyle = ComboBoxStyle.DropDownList };
    readonly ListView list = new() {
        View = View.Details, FullRowSelect = true, CheckBoxes = true, HideSelection = false,
        BorderStyle = BorderStyle.None, Dock = DockStyle.Fill, MultiSelect = false
    };
    readonly Label info = new() { AutoSize = true, Margin = new(6,10,12,0) };
    readonly Button start;
    readonly List<string> history = [];
    List<Package> rows = [];
    int errors;
    bool busy, updating;
    static readonly Color Ink = Color.FromArgb(26,43,68);
    static readonly Color Teal = Color.FromArgb(0,106,94);

    static Button ActionButton(string title, EventHandler click, bool primary = false)
    {
        var button = new Button { Text = title, AutoSize = true, FlatStyle = FlatStyle.Flat,
            Padding = new(8,3,8,3), BackColor = primary ? Teal : Color.White,
            ForeColor = primary ? Color.White : Ink, Cursor = Cursors.Hand };
        button.FlatAppearance.BorderSize = 0;
        button.Click += click;
        return button;
    }

    public Shelf(IComputer computer, bool readOnly = false)
    {
        AutoScaleDimensions = new SizeF(96,96);
        AutoScaleMode = AutoScaleMode.Dpi;
        preview = readOnly;
        list.CheckBoxes = !preview;
        pc = computer;
        demo = pc is Demo;
        Text = demo ? "ClearShelf   /   Демонстрация" : "ClearShelf";
        Font = new("Segoe UI", 10);
        BackColor = Color.FromArgb(240,244,248);
        ForeColor = Ink;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new(1240,720);
        MinimumSize = new(1050,560);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 5 };
        layout.ColumnStyles.Add(new(SizeType.Absolute,224));
        layout.ColumnStyles.Add(new(SizeType.Percent,100));
        foreach (var height in new[]{76,44,58,0,72})
            layout.RowStyles.Add(height == 0 ? new(SizeType.Percent,100) : new(SizeType.Absolute,height));
        Controls.Add(layout);
        var nav = new FlowLayoutPanel { Dock=DockStyle.Fill, Margin=Padding.Empty, BackColor=Ink,
            Padding=new(14,22,0,0), FlowDirection=FlowDirection.TopDown, WrapContents=false };
        layout.Controls.Add(nav,0,0);
        layout.SetRowSpan(nav,5);
        nav.Controls.Add(new Label { Text="ClearShelf", ForeColor=Color.White, Font=new("Segoe UI",20,FontStyle.Bold),
            Size=new(195,64), Padding=new(8,0,0,0) });
        nav.Controls.Add(new Label { Text="ПРОГРАММЫ", ForeColor=Color.LightSteelBlue, Size=new(190,36), Padding=new(10,6,0,0) });
        string[] names = ["Все программы","От 500 МБ","Последние 30 дней","Защищённые","Без команды"];
        for (int i=0;i<names.Length;i++)
        {
            int index=i;
            var tab=ActionButton(names[i],(_,_)=>{group=index; Render();});
            tab.AutoSize=false;
            tab.Size=new(190,44);
            tab.TextAlign=ContentAlignment.MiddleLeft;
            tab.ForeColor=Color.White;
            categories.Add(tab);
            nav.Controls.Add(tab);
        }
        var journal=ActionButton("Журнал сеанса",(_,_)=>Report("Журнал сеанса", history.Count == 0 ? "Действий пока нет." : string.Join("\r\n\r\n",history)));
        journal.Margin=new(4,32,0,0);
        journal.BackColor=Ink;
        journal.ForeColor=Color.LightSteelBlue;
        nav.Controls.Add(journal);
        heading.Margin=new(24,8,0,0);
        layout.Controls.Add(heading,1,0);
        layout.Controls.Add(new Label { Dock=DockStyle.Fill, Margin=new(24,0,24,8), Padding=new(12,0,0,0),
            TextAlign=ContentAlignment.MiddleLeft, BackColor=demo ? Color.PapayaWhip : Color.FromArgb(210,240,235),
            Text=demo ? "Демо   •   Вымышленные программы. Система не сканируется, удаление имитируется." :
                preview ? "Только просмотр   •   Программы из реестра этого компьютера. Удаление отключено." :
                "Этот компьютер   •   Реальные программы. Каждое удаление требует подтверждения." },1,1);
        var tools = new FlowLayoutPanel { Dock = DockStyle.Fill, Margin=new(21,6,0,0) };
        order.Items.AddRange(["По названию","Сначала крупные","Сначала новые"]);
        order.SelectedIndex = 0;
        tools.Controls.AddRange([search,order,ActionButton(demo ? "Обновить" : "Сканировать заново",(_,_)=>Reload())]);
        layout.Controls.Add(tools,1,2);
        list.Margin=new(24,0,24,0);
        list.SmallImageList=new ImageList { ImageSize=new Size(1,38) };
        foreach (var (title,width) in new[]{("Программа",240),("Издатель",136),("Версия",90),("Размер",100),
            ("Установка",105),("Область",130),("Статус",125)}) list.Columns.Add(title,width);
        layout.Controls.Add(list,1,3);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, Margin=new(21,12,0,0) };
        start = ActionButton(demo ? "Имитировать" : "К удалению", async (_,_)=>await ProcessQueue(),true);
        if (!preview) actions.Controls.Add(start);
        actions.Controls.Add(ActionButton("Сведения и папки",(_,_)=>Details(),preview));
        if (!preview) actions.Controls.Add(ActionButton("Снять отметки",(_,_)=> { foreach (var item in list.CheckedItems.Cast<ListViewItem>().ToArray()) item.Checked=false; }));
        actions.Controls.Add(info);
        layout.Controls.Add(actions,1,4);
        list.ItemCheck += (_,e)=> { if (!updating && ((Package)list.Items[e.Index].Tag!).Plan() == null) e.NewValue = CheckState.Unchecked; };
        list.ItemChecked += (_,_)=>Status();
        
        search.TextChanged += (_,_)=>Render();
        
        order.SelectedIndexChanged += (_,_)=>Render();
        FormClosing += (_,e)=>e.Cancel=busy;
        Reload();
    }

    void Reload()
    {
        rows = pc.Read(out errors);
        Render();
    }

    internal void Render()
    {
        heading.Text = categories[group].Text;
        for (int i=0;i<categories.Count;i++) categories[i].BackColor = i==group ? Teal : Ink;
        updating = true;
        list.BeginUpdate();
        list.Items.Clear();
        var found = Workflow.Filter(rows,search.Text,group);
        found = order.SelectedIndex switch {
            1 => found.OrderByDescending(p=>p.KB),
            2 => found.OrderByDescending(p=>p.Date),
            _ => found.OrderBy(p=>p.Name)
        };
        foreach (var p in found)
        {
            var state = p.Protected ? "Защищено" : p.Plan() == null ? "Только обзор" : "Доступно";
            var item = new ListViewItem(new[]{p.Name,p.Publisher,p.Version,p.Size,p.Date,p.Scope,state}) {
                Tag = p, ForeColor = p.Plan() == null ? Color.SlateGray : Ink,
                BackColor = list.Items.Count % 2 == 0 ? Color.White : Color.FromArgb(248,250,252)
            };
            list.Items.Add(item);
        }
        list.EndUpdate();
        updating = false;
        Status();
    }

    void Status()
    {
        if (updating) return;
        start.Enabled = list.CheckedItems.Count > 0;
        info.Text = $"Показано {list.Items.Count} из {rows.Count}" + (preview ? "" : $"    •    Отмечено {list.CheckedItems.Count}") +
            (errors > 0 ? $"    •    Ошибок чтения {errors}" : "");
    }

    void Details()
    {
        if (list.SelectedItems.Count == 0) { Report("Сведения","Выделите строку программы."); return; }
        var p = (Package)list.SelectedItems[0].Tag!;
        var paths = p.Remnants(pc.Exists);
        Report(p.Name,$"{p.Publisher}   {p.Version}\r\n{p.Id}\r\n\r\nКоманда из реестра\r\n{p.Command}\r\n\r\n" +
            "Найденные папки могут содержать личные или общие данные. Только просмотр.\r\n" +
            (paths.Length == 0 ? "Совпадений нет." : string.Join("\r\n",paths)));
    }

    bool Report(string title, string body, bool review = false)
    {
        using var dialog = new Form { Text = title, Font = Font, ClientSize = new(680,360),
            StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, Padding = new(14) };
        var panel = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 52, FlowDirection = FlowDirection.RightToLeft };
        var close = ActionButton(review ? "Остановить очередь" : "Закрыть",(_,_)=>dialog.DialogResult=DialogResult.Cancel);
        dialog.CancelButton = close;
        panel.Controls.Add(close);
        if (review)
        {
            panel.Controls.Add(ActionButton("Пропустить",(_,_)=>dialog.DialogResult=DialogResult.No));
            panel.Controls.Add(ActionButton(demo ? "Имитировать" : "Запустить",(_,_)=>dialog.DialogResult=DialogResult.Yes,true));
        }
        dialog.Controls.Add(new TextBox { Multiline = true, ReadOnly = true, Dock = DockStyle.Fill,
            ScrollBars = ScrollBars.Vertical, Text = body, BackColor = Color.White });
        dialog.Controls.Add(panel);
        dialog.ActiveControl = close;
        var result = dialog.ShowDialog(this);
        if (review && result == DialogResult.Cancel) throw new OperationCanceledException();
        return result == DialogResult.Yes;
    }

    async Task ProcessQueue()
    {
        if (preview) return;
        var queue = list.CheckedItems.Cast<ListViewItem>().Select(i=>(Package)i.Tag!).ToArray();
        var log = new StringBuilder();
        busy = true;
        try
        {
            for (int i=0; i<queue.Length; i++)
            {
                var p = queue[i];
                string outcome;
                try
                {
                    outcome = await Workflow.Execute(pc,p,command => {
                        bool ok = Report($"Проверка {i+1} из {queue.Length}",command + "\r\n\r\n" +
                            (demo ? "Макет. Реального запуска не будет." :
                            "Сведения предоставлены программой. Подлинность файла не проверена. Запускайте только знакомые файлы. " +
                            "Деинсталлятор может сразу удалить данные или перезагрузить компьютер. Перед продолжением дождитесь завершения предыдущего удаления."),true);
                        if (ok) { Controls[0].Enabled=false; Text="ClearShelf   /   Ожидание завершения…"; }
                        return ok;
                    });
                }
                catch (OperationCanceledException) { log.AppendLine("Очередь остановлена."); break; }
                catch (Exception e) { outcome = "Ошибка: " + e.Message; }
                finally { Controls[0].Enabled=true; Text=demo ? "ClearShelf   /   Демонстрация" : "ClearShelf"; }
                log.AppendLine($"{p.Name} — {outcome}").AppendLine();
            }
        }
        finally { busy=false; }
        history.Add($"{DateTime.Now:T}\r\n{log}");
        Reload();
        Report("Результаты очереди",log.ToString());
    }
}



