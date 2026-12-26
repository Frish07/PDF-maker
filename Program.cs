using System.Drawing.Imaging;

static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new Editor());
    }
}

sealed class Editor : Form
{
    readonly CropView view = new();
    readonly ListBox pages = new() { Dock = DockStyle.Fill, IntegralHeight = false, BorderStyle = BorderStyle.None };
    readonly Label status = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
    readonly Button preview, save, up, down, remove, rotate, reset;
    bool busy;
    int Index => pages.SelectedIndex;

    public Editor()
    {
        Text = "PDF Maker";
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
        pages.Format += (_,e) => e.Value = $"  {pages.Items.IndexOf(e.ListItem!)+1}.  {e.ListItem}";
        pages.FormattingEnabled = true;
        pages.SelectedIndexChanged += (_,_) => SelectPage();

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
                view.Preview = view.Page!.Render(view.Photo!,1600);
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
        view.Preview?.Dispose();
        view.Preview=null;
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
        view.Clear();
        if (pages.SelectedItem is Scan page)
        {
            view.Page=page;
            try { view.Photo=page.Load(); }
            catch (Exception ex) { MessageBox.Show(this,$"Не удалось открыть {page}\n{ex.Message}"); }
        }
        UpdateUi();
    }

    void Choose()
    {
        using var dialog = new OpenFileDialog { Multiselect=true, Filter="Изображения|*.jpg;*.jpeg;*.png;*.bmp;*.tif;*.tiff" };
        if (dialog.ShowDialog(this)==DialogResult.OK) Import(dialog.FileNames);
    }

    void Import(string[] files)
    {
        int start=pages.Items.Count;
        var errors=new List<string>();
        foreach (var path in files)
        {
            try
            {
                using var img=Image.FromFile(path);
                pages.Items.Add(new Scan(path));
            }
            catch { errors.Add(Path.GetFileName(path)); }
        }
        if (pages.Items.Count>start) pages.SelectedIndex=start;
        if (errors.Count>0) MessageBox.Show(this,"Пропущены файлы, которые не удалось открыть\n"+string.Join("\n",errors));
    }

    void Shift(int direction)
    {
        int pos=Index;
        var scan=pages.Items[pos];
        pages.Items.RemoveAt(pos);
        if (direction!=0) pages.Items.Insert(pos+direction,scan);
        pages.SelectedIndex=Math.Min(pos+direction,pages.Items.Count-1);
        pages.Refresh();
        UpdateUi();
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
                Pdf.Write(output,scans.Length,i=>{
                    ((IProgress<int>)progress).Report(i+1);
                    using var original=scans[i].Load();
                    using var bitmap=scans[i].Render(original);
                    using var stream=new MemoryStream();
                    using var options=new EncoderParameters(1);
                    options.Param[0]=new EncoderParameter(System.Drawing.Imaging.Encoder.Quality,93L);
                    bitmap.Save(stream,ImageCodecInfo.GetImageEncoders().First(c=>c.FormatID==ImageFormat.Jpeg.Guid),options);
                    return (bitmap.Width,bitmap.Height,stream.ToArray());
                });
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
