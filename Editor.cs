using System.Drawing.Imaging;

sealed partial class Editor : Form
{
    readonly CropView view = new();
    readonly ListBox pages = new() { Dock = DockStyle.Fill, IntegralHeight = false, BorderStyle = BorderStyle.None };
    readonly Label status = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
    readonly Button preview, save, up, down, remove, rotate, reset;
    bool busy, changingPages;
    int Index => pages.SelectedIndex;

    public Editor()
    {
        Text = "PDF Maker";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Font = new Font("Segoe UI",10);
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96,96);
        MinimumSize = new Size(850,520);
        ClientSize = new Size(1060,730);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(33,36,45);
        ForeColor = Color.White;
        pages.BackColor = BackColor;
        pages.ForeColor = ForeColor;
        pages.HorizontalScrollbar = true;
        pages.Format += (_,e) => { if (e.ListItem is Scan page) e.Value = $"  {page.Number}.  {page}"; };
        pages.FormattingEnabled = true;
        pages.SelectedIndexChanged += (_,_) => { if (!changingPages) SelectPage(); };

        var layout = new TableLayoutPanel { Dock=DockStyle.Fill, ColumnCount=2, RowCount=3, Padding=new Padding(12) };
        layout.ColumnStyles.Add(new(SizeType.Absolute,238));
        layout.ColumnStyles.Add(new(SizeType.Percent,100));
        layout.RowStyles.Add(new(SizeType.Absolute,56));
        layout.RowStyles.Add(new(SizeType.Percent,100));
        layout.RowStyles.Add(new(SizeType.Absolute,52));
        Controls.Add(layout);
        var tools = new FlowLayoutPanel { Dock=DockStyle.Fill, WrapContents=false };
        var order = new FlowLayoutPanel { Dock=DockStyle.Fill, WrapContents=false };
        layout.Controls.Add(tools,0,0);
        layout.SetColumnSpan(tools,2);
        layout.Controls.Add(pages,0,1);
        layout.Controls.Add(view,1,1);
        layout.Controls.Add(order,0,2);
        layout.Controls.Add(status,1,2);
        Button Add(FlowLayoutPanel panel,string title,int width,Action action,bool accent=false)
        {
            var b = new Button { Text=title, Width=width, Height=37, FlatStyle=FlatStyle.Flat,
                BackColor=accent ? Color.FromArgb(48,94,198) : Color.FromArgb(55,60,74),
                ForeColor=Color.White, UseVisualStyleBackColor=false };
            b.FlatAppearance.BorderSize = 0;
            b.Click += (_,_) => action();
            panel.Controls.Add(b);
            return b;
        }
        Add(tools,"+  Добавить",130,Choose,true);
        rotate = Add(tools,"Поворот 90°",115,() => {
            view.Photo!.RotateFlip(RotateFlipType.Rotate90FlipNone);
            view.Page!.Rotate();
            Edit();
        });
        reset = Add(tools,"Сбросить рамку",145,() => { view.Page!.Corners=Scan.Full(); Edit(); });
        preview = Add(tools,"Предпросмотр",150,() => {
            if (view.Preview != null) Edit();
            else
            {
                try { view.ShowPreview(); }
                catch (Exception ex) { MessageBox.Show(this,$"Не удалось создать предпросмотр.\n{ex.Message}"); }
                UpdateUi();
            }
        });
        save = Add(tools,"Сохранить PDF",150,Export,true);
        up = Add(order,"Вверх",65,()=>Shift(-1));
        down = Add(order,"Вниз",65,()=>Shift(1));
        remove = Add(order,"Удалить",78,()=>Shift(0));
        view.FrameChanged += UpdateStatus;
        AllowDrop = true;
        DragEnter += (_,e) => {
            if (!busy && e.Data?.GetDataPresent(DataFormats.FileDrop)==true) e.Effect=DragDropEffects.Copy;
        };
        DragDrop += (_,e) => {
            if (!busy && e.Data?.GetData(DataFormats.FileDrop) is string[] files) Import(files);
        };
        FormClosing += (_,e) => e.Cancel=busy;
        UpdateUi();
    }

    void Edit()
    {
        view.Edit();
        UpdateUi();
    }

    void UpdateUi()
    {
        up.Enabled = Index>0;
        down.Enabled = Index>=0 && Index<pages.Items.Count-1;
        remove.Enabled = Index>=0;
        save.Enabled = pages.Items.Count>0;
        rotate.Enabled = preview.Enabled = reset.Enabled = view.Photo!=null;
        preview.Text = view.Preview==null ? "Предпросмотр" : "К обрезке";
        UpdateStatus();
        view.Invalidate();
    }

    void UpdateStatus()
    {
        if (view.Photo == null || view.Page == null)
        {
            status.Text = Index<0 ? "Добавьте снимки документов" : "Файл недоступен";
            return;
        }
        var (w,h) = CropFrame.Size(view.Photo.Size,view.Page.Corners);
        var mode = view.Preview==null ? "Перетащите углы рамки" : "Предпросмотр";
        status.Text = $"Страница {Index+1} из {pages.Items.Count}     •     {w} × {h} пикс.     •     {mode}";
    }

    void SelectPage()
    {
        var page = pages.SelectedItem as Scan;
        try { view.Open(page); }
        catch (Exception ex) { MessageBox.Show(this,$"Не удалось открыть {page}\n{ex.Message}"); }
        UpdateUi();
    }

    void Choose()
    {
        using var dialog = new OpenFileDialog { Multiselect=true, Filter="Изображения|*.jpg;*.jpeg;*.png;*.bmp;*.tif;*.tiff" };
        if (dialog.ShowDialog(this)==DialogResult.OK) Import(dialog.FileNames);
    }

    void Import(string[] files)
    {
        var added=new List<Scan>();
        var errors=new List<string>();
        foreach (var path in files)
        {
            try
            {
                using var img=Image.FromFile(path);
                added.Add(new Scan(path));
            }
            catch { errors.Add(Path.GetFileName(path)); }
        }
        if (added.Count>0)
            ChangePages(added[0], list => list.AddRange(added));
        if (errors.Count>0) MessageBox.Show(this,"Пропущены файлы, которые не удалось открыть\n"+string.Join("\n",errors));
    }

    // Bind once, after the list has reached its final order and selection.
    void ChangePages(Scan? selected, Action<List<Scan>> change)
    {
        var list = pages.Items.Cast<Scan>().ToList();
        change(list);
        // Native ListBox caches the formatted text at insertion time.
        for (int i=0; i<list.Count; i++) list[i].Number=i+1;
        int top = pages.Items.Count==0 ? 0 : pages.TopIndex;
        changingPages=true;
        pages.BeginUpdate();
        try
        {
            pages.Items.Clear();
            pages.Items.AddRange(list.ToArray());
            if (list.Count>0) pages.TopIndex=Math.Clamp(top,0,list.Count-1);
            pages.SelectedItem=selected;
        }
        finally
        {
            pages.EndUpdate();
            changingPages=false;
        }
        SelectPage();
    }

    void Shift(int direction)
    {
        int pos=Index;
        var scan=(Scan)pages.Items[pos];
        Scan? selected = direction!=0 ? scan : pages.Items.Count==1 ? null :
            (Scan)pages.Items[pos+1<pages.Items.Count ? pos+1 : pos-1];
        ChangePages(selected, list => {
            list.RemoveAt(pos);
            if (direction!=0) list.Insert(pos+direction,scan);
        });
    }

    static void WriteDocument(Stream output, Scan[] scans, IProgress<int>? progress=null)
    {
        Pdf.Write(output,scans.Length,i=>{
            progress?.Report(i+1);
            using var original=scans[i].Load();
            using var bitmap=scans[i].Render(original);
            using var stream=new MemoryStream();
            using var options=new EncoderParameters(1);
            options.Param[0]=new EncoderParameter(System.Drawing.Imaging.Encoder.Quality,93L);
            bitmap.Save(stream,ImageCodecInfo.GetImageEncoders().First(c=>c.FormatID==ImageFormat.Jpeg.Guid),options);
            return (bitmap.Width,bitmap.Height,stream.ToArray());
        });
    }

    async void Export()
    {
        using var dialog=new SaveFileDialog { Filter="PDF|*.pdf", FileName="Документ.pdf", DefaultExt="pdf" };
        if (dialog.ShowDialog(this)!=DialogResult.OK) return;
        var scans=pages.Items.Cast<Scan>().ToArray();
        string path=dialog.FileName;
        if (!path.EndsWith(".pdf",StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show(this,"Укажите имя с расширением .pdf");
            return;
        }
        string temp=path+"."+Guid.NewGuid()+".tmp";
        busy=true;
        Controls[0].Enabled=false;
        var progress=new Progress<int>(n=>status.Text=$"Сохранение страницы {n} из {scans.Length}…");
        try
        {
            await Task.Run(()=>{
                using var output=File.Create(temp);
                WriteDocument(output,scans,progress);
            });
            File.Move(temp,path,true);
            MessageBox.Show(this,$"PDF сохранён\n{path}","PDF Maker");
        }
        catch (Exception ex) { MessageBox.Show(this,"Не удалось создать PDF. Проверьте исходные файлы и папку сохранения.\n"+ex.Message); }
        finally
        {
            try { File.Delete(temp); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            busy=false;
            Controls[0].Enabled=true;
            UpdateUi();
        }
    }
}
