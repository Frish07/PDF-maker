using System.Drawing.Drawing2D;
using System.Numerics;

sealed class CropView : Control
{
    public Scan? Page;
    public Bitmap? Photo, Preview;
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
        var g = e.Graphics;
        g.Clear(BackColor);
        var image = Preview ?? Photo;
        if (image == null)
        {
            TextRenderer.DrawText(g, "Перетащите фотографии сюда\nили нажмите «Добавить»\n\nJPG   ·   PNG   ·   BMP   ·   TIFF",Font,ClientRectangle,
                Color.Silver,TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }
        var r = Fit(image);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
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

    public void Open(Scan page)
    {
        Page = page;
        Photo = page.Load();
        if (page.Previewing) Preview = page.Render(Photo,1600);
        Invalidate();
    }

    public void Clear()
    {
        drag = -1;
        Capture = false;
        grabOffset = Vector2.Zero;
        Photo?.Dispose();
        Preview?.Dispose();
        Preview = Photo = null;
        Page = null;
        Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) Clear();
        base.Dispose(disposing);
    }
}
