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
