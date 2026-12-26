#if WINDOWS
using System.Drawing.Imaging;
using System.Numerics;

sealed partial class Editor
{
    internal void TestPages()
    {
        Show();
        var folder=Directory.CreateTempSubdirectory();
        try
        {
            string Make(int width,int height,int dpi)
            {
                string path=Path.Combine(folder.FullName,$"{dpi}.png");
                using var bmp=new Bitmap(width,height);
                bmp.SetResolution(dpi,dpi);
                using (var g=Graphics.FromImage(bmp))
                {
                    g.Clear(Color.White);
                    g.FillRectangle(Brushes.Red,0,0,width/8,height);
                    g.FillRectangle(Brushes.Blue,width-width/8,0,width/8,height);
                }
                bmp.Save(path,ImageFormat.Png);
                return path;
            }
            void Check(int index,int width,int height)
            {
                Application.DoEvents();
                if (Index!=index || view.Page!=pages.SelectedItem ||
                    view.Photo?.Size!=new Size(width,height) || view.Preview!=null ||
                    !status.Text.Contains($"{width} × {height}"))
                    throw new Exception($"Page {index} state mismatch: {status.Text}");
                using var screen=new Bitmap(view.Width,view.Height);
                view.DrawToBitmap(screen,view.ClientRectangle);
                float scale=Math.Min((view.Width-64f*view.DeviceDpi/96)/width,
                                     (view.Height-64f*view.DeviceDpi/96)/height);
                int offset=(int)(width*scale*.44f);
                var left=screen.GetPixel(view.Width/2-offset,view.Height/2);
                var right=screen.GetPixel(view.Width/2+offset,view.Height/2);
                if (left.R<220 || left.B>30 || right.B<220 || right.R>30)
                    throw new Exception($"Edges on page {index}: {left} / {right}");
            }
            Import([Make(1200,600,72)]);
            Check(0,1200,600);
            view.Page!.Corners=[new(.25f,0),new(.75f,0),new(.75f,1),new(.25f,1)];
            preview.PerformClick();
            Import([Make(480,1280,300),Make(1440,480,144)]);
            Check(1,480,1280);
            view.Page!.Corners=[new(0,.25f),new(1,.25f),new(1,.75f),new(0,.75f)];
            preview.PerformClick();
            pages.SelectedIndex=2;
            Check(2,1440,480);
            pages.SelectedIndex=0;
            if (view.Preview?.Size!=new Size(600,600)) throw new Exception("First preview lost");
            pages.SelectedIndex=1;
            if (view.Preview?.Size!=new Size(480,640)) throw new Exception("Second preview lost");
            reset.PerformClick();
            Check(1,480,1280);
            rotate.PerformClick();
            if (view.Photo?.Size!=new Size(1280,480)) throw new Exception("Rotation failed");
            Shift(1);
            pages.SelectedIndex=1;
            Check(1,1440,480);
            Import([Make(640,640,96)]);
            Check(3,640,640);
            Console.WriteLine("Multiple imports, edges, previews, reset, rotate and reorder OK");
            // Revisit page five of seven at the reported output size.
            var jpeg=Path.Combine(folder.FullName,"photo_5.jpg");
            using (var original=new Bitmap(1260,1617))
            {
                using (var g=Graphics.FromImage(original))
                {
                    g.Clear(Color.Orange);
                    g.FillRectangle(Brushes.Green,189,202,441,1213);
                    g.FillRectangle(Brushes.Blue,630,202,441,1213);
                }
                original.Save(jpeg,ImageFormat.Jpeg);
            }
            Import([jpeg,Make(740,530,122),Make(300,820,123)]);
            Shift(1);
            Shift(-1);
            for (int i=0;i<pages.Items.Count;i++)
                if (!pages.GetItemText(pages.Items[i])!.TrimStart().StartsWith($"{i+1}. "))
                    throw new Exception($"Stale number at row {i}");
            view.Page!.Corners=[new(.15f,.125f),new(.85f,.125f),new(.85f,.875f),new(.15f,.875f)];
            preview.PerformClick();
            static void CheckColors(Bitmap bitmap, int offset)
            {
                var left=bitmap.GetPixel(bitmap.Width/2-offset,bitmap.Height/2);
                var right=bitmap.GetPixel(bitmap.Width/2+offset,bitmap.Height/2);
                if (left.R>50 || left.G<100 || left.B>50 || right.B<210 || right.R>50)
                    throw new Exception($"Preview/export color mismatch: {left} / {right}");
            }
            for (int round=0;round<6;round++)
            {
                pages.SelectedIndex=round%2==0 ? 5 : 6;
                view.Refresh();
                pages.SelectedIndex=4;
                ClientSize=new Size(1040+round*8,720+round*5);
                Application.DoEvents();
                if (view.Preview?.Size!=new Size(882,1213)) throw new Exception("Lost crop");
                using var canvas=new Bitmap(view.Width,view.Height);
                view.DrawToBitmap(canvas,view.ClientRectangle);
                CheckColors(canvas,60);
                preview.PerformClick();
                if (view.Photo?.Size!=new Size(1260,1617) || view.Preview!=null)
                    throw new Exception("Lost full image");
                preview.PerformClick();
            }
            using var pdf=new MemoryStream();
            WriteDocument(pdf,pages.Items.Cast<Scan>().ToArray());
            byte[] data=pdf.ToArray();
            string content=System.Text.Encoding.Latin1.GetString(data);
            string marker="16 0 obj\n<< /Type /XObject /Subtype /Image /Width 882 /Height 1213 ";
            int imageStart=content.IndexOf(marker,StringComparison.Ordinal);
            if (imageStart<0 || !content.Contains("/Count 7 ")) throw new Exception("Wrong PDF crop or page count");
            int start=content.IndexOf("stream\n",imageStart,StringComparison.Ordinal)+7;
            int end=content.IndexOf("\nendstream",start,StringComparison.Ordinal);
            using var encoded=new MemoryStream(data,start,end-start);
            using var exported=new Bitmap(encoded);
            CheckColors(exported,220);
            if (exported.Size!=view.Preview!.Size) throw new Exception("PDF differs from preview");
            Console.WriteLine("Repeated preview painting and exported JPEG match on page 5/7");
        }
        finally { Close(); folder.Delete(true); }
    }
}
#endif
