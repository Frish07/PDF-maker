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
        }
        finally { Close(); folder.Delete(true); }
    }
}
#endif
