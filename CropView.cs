using System.Drawing.Drawing2D;
using System.Numerics;

sealed class CropView : Control
{
    public Scan? Page { get; private set; }
    public Bitmap? Photo { get; private set; }
    public Bitmap? Preview { get; private set; }
    public event Action? FrameChanged;
    int drag = -1;
    Vector2 grabOffset;
    float Unit => DeviceDpi/96f;

    public CropView()
    {
        DoubleBuffered = ResizeRedraw = true;
        BackColor = Color.FromArgb(21,23,29);
        Dock = DockStyle.Fill;
    }

    RectangleF Fit(Bitmap image)
    {
        float s = Math.Max(.001f,Math.Min((Width-64*Unit)/image.Width,(Height-64*Unit)/image.Height));
        float w = image.Width*s, h = image.Height*s;
        return new((Width-w)/2,(Height-h)/2,w,h);
    }

    PointF[] Points(RectangleF r) => Page!.Corners.Select(p =>
        new PointF(r.Left+p.X*r.Width,r.Top+p.Y*r.Height)).ToArray();

    protected override void OnPaint(PaintEventArgs e)
    {
        // WinForms permanently replaces the control with a red X if a paint
        // exception escapes. Keep the editor usable if GDI+ cannot resample.
        try { PaintFrame(e.Graphics, InterpolationMode.HighQualityBicubic); }
        catch (Exception ex) when (IsDrawingError(ex))
        {
            try { PaintFrame(e.Graphics, InterpolationMode.NearestNeighbor); }
            catch (Exception retry) when (IsDrawingError(retry))
            {
                e.Graphics.Clear(BackColor);
                TextRenderer.DrawText(e.Graphics, "Не удалось отобразить снимок. Выберите страницу заново.",
                    Font,ClientRectangle,Color.White,TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }
    }

    static bool IsDrawingError(Exception ex) => ex is ArgumentException or InvalidOperationException
        or System.Runtime.InteropServices.ExternalException or OutOfMemoryException;

    void PaintFrame(Graphics g, InterpolationMode interpolation)
    {
        g.Clear(BackColor);
        var image = Preview ?? Photo;
        if (image == null)
        {
            TextRenderer.DrawText(g, "Перетащите фотографии сюда\nили нажмите «Добавить»\n\nJPG   ·   PNG   ·   BMP   ·   TIFF",Font,ClientRectangle,
                Color.Silver,TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }
        var r = Fit(image);
        g.InterpolationMode = interpolation;
        g.PageUnit = GraphicsUnit.Pixel;
        g.DrawImage(image, r, new RectangleF(0,0,image.Width,image.Height), GraphicsUnit.Pixel);
        if (Preview != null) return;
        var pts = Points(r);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var cover = new GraphicsPath(FillMode.Alternate);
        cover.AddRectangle(r);
        cover.AddPolygon(pts);
        using var dim = new SolidBrush(Color.FromArgb(155,0,0,0));
        g.FillPath(dim,cover);
        using var shadow = new Pen(Color.FromArgb(145,0,0,0),4*Unit);
        using var line = new Pen(Color.White,1.8f*Unit);
        g.DrawPolygon(shadow,pts);
        g.DrawPolygon(line,pts);
        float radius = 10*Unit;
        foreach (var p in pts)
        {
            var circle = new RectangleF(p.X-radius,p.Y-radius,2*radius,2*radius);
            g.FillEllipse(dim,circle);
            g.DrawEllipse(line,circle);
        }
    }

    int Hit(Point mouse)
    {
        if (Preview != null || Photo == null) return -1;
        var pts = Points(Fit(Photo));
        return Enumerable.Range(0,4)
            .Select(i => (i,d:Vector2.Distance(new(mouse.X,mouse.Y),new(pts[i].X,pts[i].Y))))
            .Where(a=>a.d<=22*Unit).OrderBy(a=>a.d).Select(a=>a.i).FirstOrDefault(-1);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left || (drag = Hit(e.Location)) < 0) return;
        var center = Points(Fit(Photo!))[drag];
        grabOffset = new Vector2(center.X-e.X, center.Y-e.Y);
        Capture = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (drag < 0 || Photo == null)
        {
            Cursor = Hit(e.Location)<0 ? Cursors.Default : Cursors.Hand;
            return;
        }
        var r = Fit(Photo);
        var corners = Page!.Corners;
        var old = corners[drag];
        corners[drag] = CropFrame.Position(r, new Vector2(e.X,e.Y)+grabOffset, 4*Unit);
        if (!Projection.Valid(corners)) corners[drag] = old;
        if (corners[drag]!=old) FrameChanged?.Invoke();
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e) { Capture = false; drag = -1; }
    protected override void OnMouseCaptureChanged(EventArgs e) { if (!Capture) drag = -1; }

    public void Open(Scan? page)
    {
        Clear();
        if (page == null) return;

        // Render locks the source pixels. Never publish that bitmap to OnPaint
        // until rendering has finished and both images have been unlocked.
        var photo = page.Load();
        Bitmap? preview = null;
        try
        {
            if (page.Previewing) preview = page.Render(photo,1600);
        }
        catch
        {
            page.Previewing = false;
            photo.Dispose();
            throw;
        }
        Page = page;
        Photo = photo;
        Preview = preview;
        Invalidate();
    }

    public void ShowPreview()
    {
        if (Photo == null || Page == null || Preview != null) return;
        // The visible photo must stay paintable during preview generation.
        using var source = (Bitmap)Photo.Clone();
        Preview = Page.Render(source,1600);
        Page.Previewing = true;
        Invalidate();
    }

    public void Edit()
    {
        if (Page != null) Page.Previewing = false;
        var old = Preview;
        Preview = null;
        old?.Dispose();
        Invalidate();
    }

    void Clear()
    {
        drag = -1;
        Capture = false;
        grabOffset = Vector2.Zero;
        var photo = Photo;
        var preview = Preview;
        Preview = Photo = null;
        Page = null;
        photo?.Dispose();
        preview?.Dispose();
        Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) Clear();
        base.Dispose(disposing);
    }
}
