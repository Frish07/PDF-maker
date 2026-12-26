using System.Globalization;
using System.Text;

static class Pdf
{
    public static void Write(Stream output, int count, Func<int,(int width,int height,byte[] jpeg)> page)
    {
        var offsets = new List<long>();
        void Print(string s) => output.Write(Encoding.ASCII.GetBytes(s));
        void Begin()
        {
            offsets.Add(output.Position);
            Print($"{offsets.Count} 0 obj\n");
        }
        Print("%PDF-1.4\n");
        output.Write([37,226,227,207,211,10]);
        Begin();
        Print("<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");
        Begin();
        Print($"<< /Type /Pages /Count {count} /Kids [");
        for (int i=0;i<count;i++) Print($"{3+i*3} 0 R ");
        Print("] >>\nendobj\n");
        for (int i=0;i<count;i++)
        {
            var (width,height,jpeg) = page(i);
            // Use a consistent 96 pixels per inch so cropping also shrinks the page.
            const double scale = 72.0 / 96.0;
            string w = (width*scale).ToString("0.###",CultureInfo.InvariantCulture);
            string h = (height*scale).ToString("0.###",CultureInfo.InvariantCulture);
            int image = 4+i*3;
            Begin();
            Print($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {w} {h}] /Resources << /XObject << /Scan {image} 0 R >> >> /Contents {image+1} 0 R >>\nendobj\n");
            Begin();
            Print($"<< /Type /XObject /Subtype /Image /Width {width} /Height {height} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length {jpeg.Length} >>\nstream\n");
            output.Write(jpeg);
            Print("\nendstream\nendobj\n");
            Begin();
            string commands = $"q\n{w} 0 0 {h} 0 0 cm\n/Scan Do\nQ\n";
            Print($"<< /Length {commands.Length} >>\nstream\n{commands}endstream\nendobj\n");
        }
        long xref = output.Position;
        Print($"xref\n0 {offsets.Count+1}\n0000000000 65535 f \n");
        foreach (var offset in offsets) Print($"{offset:D10} 00000 n \n");
        Print($"trailer\n<< /Size {offsets.Count+1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
    }
}
