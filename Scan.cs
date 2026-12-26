using System.Numerics;
using System.Drawing.Imaging;

sealed class Scan
{
    public readonly string FileName;
    public Vector2[] Corners = Full();
    public int Turns;
    public static Vector2[] Full() => [Vector2.Zero, Vector2.UnitX, Vector2.One, Vector2.UnitY];

    public Scan(string path) => FileName = path;
    public override string ToString() => Path.GetFileName(FileName);

    public Bitmap Load()
    {
        using var img = Image.FromFile(FileName);
        if (img.PropertyIdList.Contains(0x112) && img.GetPropertyItem(0x112)?.Value is [var orientation, ..])
            img.RotateFlip(orientation switch {
                2 => RotateFlipType.RotateNoneFlipX, 3 => RotateFlipType.Rotate180FlipNone,
                4 => RotateFlipType.RotateNoneFlipY, 5 => RotateFlipType.Rotate90FlipX,
                6 => RotateFlipType.Rotate90FlipNone, 7 => RotateFlipType.Rotate270FlipX,
                8 => RotateFlipType.Rotate270FlipNone, _ => RotateFlipType.RotateNoneFlipNone
            });
        if (Turns != 0) img.RotateFlip((RotateFlipType)Turns);
        var bmp = new Bitmap(img.Width, img.Height, PixelFormat.Format32bppRgb);
        using var graphics = Graphics.FromImage(bmp);
        graphics.Clear(Color.White);
        // Both rectangles are in pixels. Physical DPI must never resize a scan.
        graphics.PageUnit = GraphicsUnit.Pixel;
        var pixels = new Rectangle(Point.Empty, img.Size);
        graphics.DrawImage(img, pixels, pixels, GraphicsUnit.Pixel);
        return bmp;
    }

    public void Rotate()
    {
        Turns = (Turns+1)%4;
        Corners = Enumerable.Range(0,4).Select(i => Corners[(i+3)%4])
            .Select(p => new Vector2(1-p.Y, p.X)).ToArray();
    }

    public unsafe Bitmap Render(Bitmap source, int limit = 6000)
    {
        var size = new Vector2(source.Width, source.Height);
        var p = Corners.Select(v => v*size).ToArray();
        float Edge(int i) => Vector2.Distance(p[i], p[(i+1)%4]);
        float w = Math.Max(Edge(0), Edge(2)), h = Math.Max(Edge(1), Edge(3));
        float scale = Math.Min(1, limit/Math.Max(w,h));
        int width = Math.Max(2,(int)Math.Round(w*scale)), height = Math.Max(2,(int)Math.Round(h*scale));
        int maxX = source.Width-1, maxY = source.Height-1;
        var map = new Projection(Corners);
        var result = new Bitmap(width,height,PixelFormat.Format32bppRgb);
        var src = source.LockBits(new Rectangle(Point.Empty,source.Size),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
        try
        {
            var dst = result.LockBits(new Rectangle(Point.Empty,result.Size),ImageLockMode.WriteOnly,PixelFormat.Format32bppRgb);
            try
            {
                Parallel.For(0,height,y => {
                    byte* row = (byte*)dst.Scan0 + y*dst.Stride;
                    for (int x=0; x<width; x++)
                    {
                        var v = Vector2.Clamp(map.Map(x/(width-1f),y/(height-1f)),Vector2.Zero,Vector2.One);
                        float sx = v.X*maxX, sy = v.Y*maxY;
                        int ix = (int)sx, iy = (int)sy;
                        float dx = sx-ix, dy = sy-iy;
                        byte* top = (byte*)src.Scan0 + iy*src.Stride + ix*4;
                        byte* bottom = iy < maxY ? top+src.Stride : top;
                        int right = ix < maxX ? 4 : 0;
                        for (int c=0; c<3; c++)
                        {
                            float a = top[c] + dx*(top[c+right]-top[c]);
                            float b = bottom[c] + dx*(bottom[c+right]-bottom[c]);
                            row[4*x+c] = (byte)(a+dy*(b-a)+0.5f);
                        }
                    }
                });
            }
            finally { result.UnlockBits(dst); }
        }
        finally { source.UnlockBits(src); }
        return result;
    }
}
