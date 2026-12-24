using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace Tunuino;

internal sealed class LaunchPanel : Form
{
    internal static readonly string Build = typeof(LaunchPanel).Assembly.GetName().Version!.ToString(3);
    readonly Bitmap logo = ReadImage("tunuino.png");
    readonly Bitmap engine = ReadImage("engine-panel.png");
    int progress;

    static Bitmap ReadImage(string name)
    {
        using var stream = typeof(LaunchPanel).Assembly.GetManifestResourceStream(name)!;
        using var image = Image.FromStream(stream);
        return new Bitmap(image);
    }

    public LaunchPanel()
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(760,164);
        DoubleBuffered = true;
        ShowInTaskbar = false;
    }

    public void LoadWindow(Form window)
    {
        window.Shown += async (_, _) =>
        {
            var elapsed=System.Diagnostics.Stopwatch.StartNew();
            for (int i=1; i<=24 && !IsDisposed && !window.IsDisposed; i++)
            {
                progress = i;
                Refresh();
                if(window is StartWindow pages){
                    int index=StartWindow.StartupPage(i);
                    if(index>=0)pages.WarmTable(index);
                    int slack=i*30-(int)elapsed.ElapsedMilliseconds;
                    if(i>=18&&slack>3)pages.PreparePages(Math.Min(16,slack));
                }
                // Count preparation against the existing splash schedule.
                int remaining=i*30-(int)elapsed.ElapsedMilliseconds;
                if(remaining>0)await Task.Delay(remaining);
                else await Task.Yield();
            }
            Close();
            if(window is StartWindow start&&!start.IsDisposed)start.ContinuePreparation();
        };
        window.Opacity = 0;
        FormClosed += (_, _) => { if (!window.IsDisposed) window.Opacity = 1; };
    }

    protected override void OnPaint(PaintEventArgs e) => Draw(e.Graphics, false, progress);

    void Draw(Graphics g, bool setup, int bars)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        var bounds = new Rectangle(2,2,756,160);
        using var bg = new LinearGradientBrush(bounds, Color.FromArgb(36,23,26), Color.FromArgb(10,10,13), 12f);
        using var stroke = new Pen(Color.FromArgb(210,35,42), 2);
        g.Clear(Color.Black);
        g.FillRoundedRectangle(bg,bounds,new Size(9,9));
        g.DrawRoundedRectangle(stroke,bounds,new Size(9,9));
        using var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        void Label(string text, Rectangle box, int size, Brush brush)
        {
            using var font = new Font("Segoe UI",size,FontStyle.Bold,GraphicsUnit.Pixel);
            g.DrawString(text,font,brush,box,center);
        }
        double scale = Math.Min(234d/logo.Width,71d/logo.Height);
        int w=(int)(logo.Width*scale), h=(int)(logo.Height*scale);
        logo.MakeTransparent(Color.Black);
        g.DrawImage(logo,(setup?175:506)-w/2,(setup?82:64)-h/2,w,h);
        if (setup)
        {
            Label("Tunuino Setup",new(310,43,415,44),26,Brushes.White);
            Label("VERSION  "+Build,new(310,89,415,30),16,Brushes.IndianRed);
            return;
        }
        g.DrawImage(engine,new Rectangle(5,14,248,111),12,109,941,420,GraphicsUnit.Pixel);
        Label(Build,new(16,129,100,26),17,Brushes.Red);
        using var fill = new LinearGradientBrush(new Rectangle(256,120,480,26),Color.FromArgb(255,86,86),Color.FromArgb(185,19,30),90f);
        for(int i=0;i<24;i++) g.FillRectangle(i<bars ? fill : Brushes.DimGray,256+i*20,120,19,26);
        Label("Tunuino is loading...",new(256,120,480,26),13,Brushes.White);
    }

    internal static void Export()
    {
        Directory.CreateDirectory("installer/assets");
        using var panel = new LaunchPanel();
        using var bitmap = new Bitmap(760,164,PixelFormat.Format24bppRgb);
        using var g = Graphics.FromImage(bitmap);
        panel.Draw(g,true,0);
        bitmap.Save("installer/assets/setup-panel.bmp",ImageFormat.Bmp);
        bitmap.Save("installer/assets/setup.png",ImageFormat.Png);
        panel.Draw(g,false,12);
        bitmap.Save("installer/assets/startup.png",ImageFormat.Png);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { logo.Dispose(); engine.Dispose(); }
        base.Dispose(disposing);
    }
}