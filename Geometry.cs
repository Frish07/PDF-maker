using System.Numerics;

readonly struct Projection
{
    readonly Vector2 origin, xAxis, yAxis;
    readonly float g, h;

    static float Cross(Vector2 a, Vector2 b) => a.X*b.Y - a.Y*b.X;

    public static bool Valid(Vector2[] p)
    {
        for (int i = 0; i < 4; i++)
        {
            var a = p[(i+1)%4] - p[i];
            var b = p[(i+2)%4] - p[(i+1)%4];
            if (Cross(a,b) < 0.0005f || a.Length() < 0.015f) return false;
        }
        return true;
    }

    // Map the unit square to the four source corners in clockwise order.
    public Projection(Vector2[] p)
    {
        origin = p[0];
        var a = p[1] - p[2];
        var b = p[3] - p[2];
        var d = p[0] - p[1] + p[2] - p[3];
        g = Cross(d,b)/Cross(a,b);
        h = Cross(a,d)/Cross(a,b);
        xAxis = (1+g)*p[1] - origin;
        yAxis = (1+h)*p[3] - origin;
    }

    public Vector2 Map(float x, float y) =>
        (origin + x*xAxis + y*yAxis) / (1 + g*x + h*y);
}

static class CropFrame
{
    // A handle dragged past the picture can always return to the exact border.
    public static Vector2 Position(System.Drawing.RectangleF image, Vector2 center, float snap)
    {
        float Normalize(float value, float length)
        {
            float margin = Math.Min(snap, length * .02f);
            if (value <= margin) return 0;
            if (value >= length-margin) return 1;
            return value / length;
        }
        return new(Normalize(center.X-image.X,image.Width),Normalize(center.Y-image.Y,image.Height));
    }
}
