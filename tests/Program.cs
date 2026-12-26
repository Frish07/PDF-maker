using System.Numerics;
using System.Globalization;

CultureInfo.CurrentCulture = new CultureInfo("ru-RU");
Vector2[] square = [Vector2.Zero,Vector2.UnitX,Vector2.One,Vector2.UnitY];
Vector2[] quad = [new(.2f,.3f),new(.95f,.1f),new(.95f,.8f),new(.3f,.9f)];
if (!Projection.Valid(quad) || Projection.Valid([quad[0],quad[2],quad[1],quad[3]]))
    throw new Exception("Invalid corner constraints");
foreach (var shape in new[]{square,quad})
{
    var map = new Projection(shape);
    for (int i=0;i<4;i++)
        if (!(Vector2.Distance(map.Map(square[i].X,square[i].Y),shape[i])<.00001f))
            throw new Exception("Corner mismatch");
    for(int y=0;y<=100;y++)
    for(int x=0;x<=100;x++)
    {
        var p=map.Map(x/100f,y/100f);
        if (!(p.X>=0 && p.X<=1 && p.Y>=0 && p.Y<=1)) throw new Exception("Outside source");
    }
}
Console.WriteLine("Projection OK");
if (args.Length==3)
{
    using var output=File.Create(args[2]);
    Pdf.Write(output,2,i=>i==0 ? (200,300,File.ReadAllBytes(args[0])) : (300,200,File.ReadAllBytes(args[1])));
}

foreach (var scale in new[] {1f, 1.25f, 1.5f, 2f})
{
    var rect = new System.Drawing.RectangleF(35.5f,40,810*scale,500*scale);
    foreach (var corner in square)
    {
        var handle = new Vector2(rect.X,rect.Y) + corner*new Vector2(rect.Width,rect.Height);
        foreach (float overshoot in new[] {-2f,0f,100f})
        {
            var mouse = handle + (2*corner-Vector2.One)*overshoot;
            if (CropFrame.Position(rect,mouse,4*scale)!=corner) throw new Exception("Lost edge");
        }
    }
}
Console.WriteLine("Crop handles OK");

#if WINDOWS
foreach (int dpi in new[] {72,96,144,300})
{
    string path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.png");
    try
    {
        using (var original = new Bitmap(400,200))
        {
            original.SetResolution(dpi, dpi);
            using (var g = Graphics.FromImage(original))
            {
                g.Clear(Color.White);
                g.FillRectangle(Brushes.Red,0,0,10,200);
                g.FillRectangle(Brushes.Blue,390,0,10,200);
            }
            original.Save(path,System.Drawing.Imaging.ImageFormat.Png);
        }
        var scan = new Scan(path);
        using var loaded = scan.Load();
        scan.Corners = [new(.2f,0),new(.8f,0),new(.8f,1),new(.2f,1)];
        using var crop = scan.Render(loaded);
        if (crop.Width!=240 || crop.GetPixel(0,0).B<240) throw new Exception("Crop failed");
        scan.Corners = Scan.Full();
        using var full = scan.Render(loaded);
        using var preview = scan.Render(loaded,200);
        foreach (var img in new[]{loaded,full,preview})
            foreach (int y in new[]{0,img.Height-1})
                if (img.GetPixel(0,y).B>15 || img.GetPixel(img.Width-1,y).R>15)
                    throw new Exception($"Missing edge at {dpi} DPI");
    }
    finally { File.Delete(path); }
}
Console.WriteLine("Import, crop, reset and preview OK");
#endif

var landscape = new System.Drawing.Size(1600,900);
if (CropFrame.Size(landscape,square)!=(1600,900) ||
    CropFrame.Size(landscape,[new(.25f,0),new(.75f,0),new(.75f,1),new(.25f,1)])!=(800,900) ||
    CropFrame.Size(new(900,1600),square,800)!=(450,800))
    throw new Exception("Crop size mismatch");
Console.WriteLine("Page sizing OK");

#if WINDOWS
Exception? error=null;
var ui=new Thread(()=>{
    try { using var editor=new Editor(); editor.TestPages(); }
    catch(Exception e) { error=e; }
});
ui.SetApartmentState(ApartmentState.STA);
ui.Start();
ui.Join();
if (error!=null) throw error;
#endif
