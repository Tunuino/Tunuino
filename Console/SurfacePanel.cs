using System.Numerics;
using System.Drawing.Imaging;
namespace Tunuino;

internal sealed class SurfacePanel : Panel
{
    internal SurfacePanel(){
        DoubleBuffered=true;
        ResizeRedraw=true;
        SetStyle(ControlStyles.Selectable,true);
        TabStop=true;
    }
    internal Action<int,bool> SelectVertex=null!;
    internal float Angle=.29f, Tilt=.85f;
    internal Color? ZeroSurfaceColor;
    internal bool KnockPalette;
    private static Color KnockColor(float level){
        ReadOnlySpan<int> colors=[0xADD8E6,0x008000,0xFFFF00,0xFF0000];
        float position=FrameworkApi.Clamp(level,0,1)*3;
        int i=Math.Min(2,(int)position);
        int a=colors[i],b=colors[i+1];
        int Mix(int shift)=>(int)(((a>>shift)&255)*(1-(position-i))+((b>>shift)&255)*(position-i));
        return Color.FromArgb(Mix(16),Mix(8),Mix(0));
    }
    internal bool Wire,Invert,DebugView;
    private int[] hits=[];
    private int stride;
    internal int Hit(Point p){
        int k=p.Y*stride+p.X;
        return p.X>=0&&p.X<stride&&k>=0&&k<hits.Length?hits[k]-1:-1;
    }
    internal void Render(Graphics g,NumericUpDown[] cells,NumericUpDown[] xs,NumericUpDown[] ys,
        Func<int,bool> selected,string xlabel,string ylabel)
    {
        int w=Width,h=Height,nx=xs.Length,ny=ys.Length;
        if(w<160||h<100)return;
        stride=w;
        hits=new int[w*h];
        var pixels=new int[w*h];
        var depth=new float[w*h];
        for(int i=0;i<depth.Length;i++)depth[i]=float.NegativeInfinity;
        decimal low=cells.Min(n=>n.Value),high=cells.Max(n=>n.Value);
        float Ratio(decimal v,decimal a,decimal b)=>a==b ? .5f:FrameworkApi.Clamp((float)((v-a)/(b-a)),0,1);
        float ca=(float)Math.Cos(Angle),sa=(float)Math.Sin(Angle),ct=(float)Math.Cos(Tilt),st=(float)Math.Sin(Tilt);
        var vertices=new Vector3[cells.Length];
        var levels=new float[cells.Length];
        // Unconfigured axes have identical breakpoints. Space the vertices by index
        // for display and picking while preserving the original labels and data.
        bool flatX=nx>1&&xs.All(n=>n.Value==xs[0].Value);
        bool flatY=ny>1&&ys.All(n=>n.Value==ys[0].Value);
        for(int i=0;i<cells.Length;i++){
            int r=ny-1-i/nx;
            float x=(flatX?(float)(i%nx)/(nx-1):Ratio(xs[i%nx].Value,xs[0].Value,xs[^1].Value))-.5f;
            float y=((flatY?(float)r/(ny-1):Ratio(ys[r].Value,ys[0].Value,ys[^1].Value))-.5f)*(Invert?-1:1);
            float z=levels[i]=Ratio(cells[i].Value,low,high);
            float d=sa*x+ca*y;
            vertices[i]=new(ca*x-sa*y,-st*d-ct*z*.46f,-ct*d+st*z*.46f);
        }
        float left=vertices.Min(p=>p.X),top=vertices.Min(p=>p.Y);
        float sx=(w-108)/Math.Max(.1f,vertices.Max(p=>p.X)-left);
        float sy=(h-82)/Math.Max(.15f,vertices.Max(p=>p.Y)-top);
        for(int i=0;i<vertices.Length;i++){
            ref var v=ref vertices[i];
            v.X=72+(v.X-left)*sx;v.Y=25+(v.Y-top)*sy;
        }
        // Depth and picking use the same triangles, including after rotation.
        void Triangle(int ia,int ib,int ic){
            var a=vertices[ia];var b=vertices[ib];var c=vertices[ic];
            var u=b-a;var v=c-a;
            float det=u.X*v.Y-u.Y*v.X;
            if(Math.Abs(det)<.001f)return;
            int x0=(int)Math.Min(a.X,Math.Min(b.X,c.X)),x1=(int)Math.Max(a.X,Math.Max(b.X,c.X));
            int y0=(int)Math.Min(a.Y,Math.Min(b.Y,c.Y)),y1=(int)Math.Max(a.Y,Math.Max(b.Y,c.Y));
            float edgeB=(float)Math.Sqrt(v.X*v.X+v.Y*v.Y)/Math.Abs(det)*.65f;
            float edgeC=(float)Math.Sqrt(u.X*u.X+u.Y*u.Y)/Math.Abs(det)*.65f;
            for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++){
                float s=((x-a.X)*v.Y-(y-a.Y)*v.X)/det;
                float t=((y-a.Y)*u.X-(x-a.X)*u.Y)/det;
                float r=1-s-t;
                if(s<-.00001f||t<-.00001f||r<-.00001f)continue;
                int k=y*w+x;
                float z=a.Z+s*u.Z+t*v.Z;
                if(z<depth[k])continue;
                depth[k]=z;
                hits[k]=1+(r>=s&&r>=t?ia:s>=t?ib:ic);
                float level=r*levels[ia]+s*levels[ib]+t*levels[ic];
                int red=FrameworkApi.Clamp((int)(510*level),0,255),green=FrameworkApi.Clamp((int)(440*(1-level)),0,220);
                pixels[k]=s<edgeB||t<edgeC?Color.WhiteSmoke.ToArgb():Wire?BackColor.ToArgb():KnockPalette?KnockColor(level).ToArgb():low==0&&high==0&&ZeroSurfaceColor is Color flat?flat.ToArgb():Color.FromArgb(red,green,28).ToArgb();
            }
        }
        for(int j=0;j<ny-1;j++)for(int i=0;i<nx-1;i++){
            int a=j*nx+i,b=a+nx+1;
            Triangle(a,a+1,a+nx);Triangle(b,b-1,b-nx);
        }
        using var img=new Bitmap(w,h,PixelFormat.Format32bppArgb);
        var data=img.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,img.PixelFormat);
        try{System.Runtime.InteropServices.Marshal.Copy(pixels,0,data.Scan0,pixels.Length);}
        finally{img.UnlockBits(data);}
        g.DrawImageUnscaled(img,0,0);
        g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        var labels=new List<RectangleF>();
        using var format=new StringFormat{Alignment=StringAlignment.Center};
        for(int i=0;i<cells.Length;i++){
            var p=vertices[i];
            if(selected(i)||cells[i].ReadOnly){
                g.FillEllipse(cells[i].ReadOnly?Brushes.DarkRed:Brushes.Black,p.X-5,p.Y-5,10,10);
                g.DrawEllipse(selected(i)?Pens.White:Pens.Black,p.X-5,p.Y-5,10,10);
            }
            if(i%nx==0){
                string tick=ys[ny-1-i/nx].Value.ToString("0.###");
                var size=g.MeasureString(tick,Font);
                var rect=new RectangleF(p.X-14-size.Width,p.Y-size.Height/2,size.Width+3,size.Height);
                while(labels.Any(r=>r.IntersectsWith(rect)))rect.X-=size.Width+4;
                if(rect.X<20){
                    rect.X=20;
                    while(labels.Any(r=>r.IntersectsWith(rect)))rect.Y+=size.Height;
                }
                labels.Add(rect);
                g.DrawString(tick,Font,Brushes.White,rect.Location);
            }
            if(i/nx==ny-1){
                string tick=xs[i%nx].Value.ToString("0.###");
                var size=g.MeasureString(tick,Font);
                var rect=new RectangleF(p.X-size.Width/2,p.Y+6,size.Width,size.Height);
                if(!labels.Any(r=>r.IntersectsWith(rect))){
                    labels.Add(rect);
                    g.DrawString(tick,Font,Brushes.White,p.X,p.Y+6,format);
                }
            }
        }
        g.DrawString(xlabel,Font,Brushes.White,w/2,h-23,format);
        var state=g.Save();
        g.TranslateTransform(0,h/2);g.RotateTransform(-90);
        g.DrawString(ylabel,Font,Brushes.White,0,0,format);g.Restore(state);
        if(DebugView)g.DrawString($"{nx} × {ny}   {Angle*180/Math.PI:F1}° / {Tilt*180/Math.PI:F1}°   {low} … {high}",Font,Brushes.White,30,1);
    }
}
