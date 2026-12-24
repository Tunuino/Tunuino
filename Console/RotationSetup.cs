using System.Numerics;
using System.Drawing.Drawing2D;

namespace Tunuino;

internal sealed class RotationSetup : Form
{
    internal Quaternion Orientation {get; private set;}
    private readonly decimal[] angles=new decimal[3];
    private readonly Viewport view=new();
    private readonly Button[] cameras=new Button[3];

    internal static Quaternion Compose(double yaw,double pitch,double roll){
        const double rad=Math.PI/180;
        return Quaternion.Normalize(
            Quaternion.CreateFromAxisAngle(Vector3.UnitZ,(float)(yaw*rad))*
            Quaternion.CreateFromAxisAngle(Vector3.UnitY,(float)(pitch*rad))*
            Quaternion.CreateFromAxisAngle(Vector3.UnitX,(float)(roll*rad)));
    }

    internal static decimal[] Decompose(Quaternion input){
        var q=Quaternion.Normalize(input);
        double x=q.X,y=q.Y,z=q.Z,w=q.W;
        double sin=FrameworkApi.Clamp(2*(w*y-z*x),-1,1);
        bool pole=Math.Abs(sin)>.9999999;
        double yaw=pole?2*Math.Atan2(z,w):Math.Atan2(2*(w*z+x*y),1-2*(y*y+z*z));
        double pitch=pole?(sin<0?-Math.PI/2:Math.PI/2):Math.Asin(sin);
        double roll=pole?0:Math.Atan2(2*(w*x+y*z),1-2*(x*x+y*y));
        decimal Degrees(double a)=>(decimal.Round((decimal)(a*180/Math.PI),2)+360)%360;
        return [Degrees(yaw),Degrees(pitch),Degrees(roll)];
    }

    internal RotationSetup(Quaternion input){
        Text="ECU Rotation Setup";Name="rotationSetup";
        StartPosition=FormStartPosition.CenterParent;
        BackColor=Color.FromArgb(22,22,24);ForeColor=Color.White;
        MinimizeBox=false;MaximizeBox=false;
        ClientSize=new Size(990,566);MinimumSize=new Size(660,530);
        Orientation=Quaternion.Normalize(input);
        angles=Decompose(input);
        var tools=new Panel{Dock=DockStyle.Right,Width=256};
        view.Dock=DockStyle.Fill;view.Rotation=Orientation;
        Controls.Add(view);Controls.Add(tools);
        void LabelAt(string text,int x,int y)=>tools.Controls.Add(new Label{Left=x,Top=y,AutoSize=true,Text=text});
        Button Make(string name,string text,int x,int y,int width,Color color){
            var b=new Button{Name=name,Text=text,Left=x,Top=y,Width=width,Height=29,BackColor=color,
                FlatStyle=FlatStyle.Flat,ForeColor=Color.White};
            b.FlatAppearance.BorderSize=0;
            tools.Controls.Add(b);return b;
        }
        LabelAt("Set View",12,16);
        string[] names=["Top Down view","Right to Left view","Back to Forward view"];
        void SetCamera(int index){
            for(int i=0;i<3;i++)cameras[i].BackColor=i==index?Color.DarkGoldenrod:Color.FromArgb(54,55,61);
            view.Camera(index,names[index]);
        }
        for(int i=0;i<3;i++){
            int index=i;
            cameras[i]=Make("camera"+i,names[i],12,40+i*35,168,Color.Gray);
            cameras[i].Click+=(_,_)=>SetCamera(index);
        }
        SetCamera(0);
        string[] axes=["Yaw","Pitch","Roll"];
        for(int i=0;i<3;i++){
            int index=i,top=166+i*80;
            LabelAt(axes[i],12,top);LabelAt("degrees",167,top);
            var field=new NumericUpDown{Name="rotation"+axes[i],Left=77,Top=top-3,Width=82,
                DecimalPlaces=2,Maximum=360,Value=angles[i]};
            var slider=new TrackBar{Name="slider"+axes[i],Left=6,Top=top+23,Width=236,Maximum=360,
                Value=(int)Math.Round(angles[i]),TickStyle=TickStyle.None};
            tools.Controls.AddRange([field,slider]);
            bool syncing=false;
            field.ValueChanged+=(_,_)=>{
                syncing=true;
                slider.Value=(int)Math.Round(field.Value);
                syncing=false;
                angles[index]=field.Value;
                Orientation=Compose((double)angles[0],(double)angles[1],(double)angles[2]);
                view.Rotation=Orientation;view.Invalidate();
            };
            slider.ValueChanged+=(_,_)=>{if(!syncing)field.Value=slider.Value;};
        }
        Make("alignGravity","Align to gravity",12,407,224,Color.FromArgb(44,44,46)).Enabled=false;
        var cancel=Make("rotationCancel","Cancel",12,451,108,Color.Firebrick);
        var save=Make("rotationSave","Save",128,451,108,Color.ForestGreen);
        cancel.DialogResult=DialogResult.Cancel;save.DialogResult=DialogResult.OK;
        CancelButton=cancel;AcceptButton=save;
        Shown+=(_,_)=>{
            var area=Screen.FromControl(this).WorkingArea;
            if(Width>area.Width||Height>area.Height)Bounds=Rectangle.Intersect(Bounds,area);
        };
        tools.AutoScroll=true;
        StartWindow.UsePlainNumbers(this);
    }

    private sealed class Viewport : Panel
    {
        System.Windows.Forms.Integration.ElementHost? host;
        object? model;
        Quaternion orientation;
        internal Quaternion Rotation {
            get=>orientation;
            set{
                orientation=value;
                if(model==null)return;
                var r=value*Quaternion.Inverse(Compose(270,0,180));
                try{
                    model.GetType().GetMethod("SetModelRotation")!.Invoke(model,new object[]{
                        new System.Windows.Media.Media3D.Quaternion(r.X,r.Y,r.Z,r.W)});
                }catch(Exception e){ReleaseModel(e);}
            }
        }
        void ReleaseModel(Exception e){
            System.Diagnostics.Trace.WriteLine(e);
            model=null;
            host?.Dispose();
            host=null;
            Invalidate();
        }
        static System.Reflection.Assembly Local(string file,string expected){
            var dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"MaxxECU MTune");
            var path=Path.Combine(dir,file);
            using var stream=File.OpenRead(path);
            using var hash=System.Security.Cryptography.SHA256.Create();
            if(FrameworkApi.ToHexString(hash.ComputeHash(stream))!=expected)throw new InvalidDataException(file);
            return System.Reflection.Assembly.LoadFrom(path);
        }
        void InitModel(){
            // The licensed controls stay in the local installation. Never package them.
            try{
                Local("HelixToolkit.Wpf.dll","A7F99949686B4DD75825F409C0AABB2D9F5AA2703AD815AF567E611E36403A09");
                var type=Local("ECU3dViewControl.dll","22DD53BC9F1D6B0A854D4695B35174B3A4B9E3141E32DC1AB0269CF64DC0474E")
                    .GetType("ECU3dViewControl.UserControl1",true)!;
                model=Activator.CreateInstance(type);
                string file=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".obj");
                try{
                    using(var resource=typeof(RotationSetup).Assembly.GetManifestResourceStream("Tunuino.Proteus.obj")!)
                    using(var output=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                        resource.CopyTo(output);
                    type.GetMethod("LoadModel")!.Invoke(model,new object[]{file});
                }finally{File.Delete(file);}
                type.GetProperty("AllowDragRotation")!.SetValue(model,true);
                type.GetProperty("DragRotatesModel")!.SetValue(model,false);
                host=new System.Windows.Forms.Integration.ElementHost{
                    Dock=DockStyle.Fill,Child=(System.Windows.UIElement)model,Name="ProteusOrientation"};
                Controls.Add(host);
            }catch(Exception e){ReleaseModel(e);}
        }
        private Quaternion camera=Quaternion.Identity;
        private string title="";
        private Point last;
        internal Viewport(){
            InitModel();
            DoubleBuffered=true;ResizeRedraw=true;Cursor=Cursors.SizeAll;
            MouseDown+=(_,e)=>{if(e.Button==MouseButtons.Left){last=e.Location;Capture=true;}};
            MouseUp+=(_,_)=>Capture=false;
            MouseMove+=(_,e)=>{
                if(!Capture||e.Button!=MouseButtons.Left)return;
                camera=Quaternion.Normalize(Quaternion.CreateFromYawPitchRoll((e.X-last.X)*.012f,(e.Y-last.Y)*.012f,0)*camera);
                last=e.Location;title="";Invalidate();
            };
        }
        internal void Camera(int i,string name){
            title=name;
            if(model!=null){
                try{
                    var method=model.GetType().GetMethod("SetCamera")!;
                    var side=Enum.Parse(method.GetParameters()[0].ParameterType,new[]{"TOP","RIGHT","BACK"}[i]);
                    method.Invoke(model,new[]{side});
                }catch(Exception e){ReleaseModel(e);}
            }
            camera=i==1?Quaternion.CreateFromRotationMatrix(new Matrix4x4(0,0,1,0, 1,0,0,0, 0,1,0,0, 0,0,0,1)):
                i==2?Quaternion.CreateFromAxisAngle(Vector3.UnitX,-(float)Math.PI/2):Quaternion.Identity;
            Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e){
            base.OnPaint(e);
            if(Width<2||Height<2)return;
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            using var bg=new LinearGradientBrush(ClientRectangle,Color.FromArgb(52,62,75),Color.FromArgb(20,24,31),90f);
            g.FillRectangle(bg,ClientRectangle);
            g.DrawString("↔  Drag to turn      ↕  Drag to tilt",Font,Brushes.LightGray,12,10);
            g.DrawString(title,Font,Brushes.White,Width-150,10);
            float scale=Math.Min(Width-50,Height-75)/265f;
            if(scale<=0)return;
            var faces=new List<(float depth,PointF[] points,Color color)>();
            var transform=camera*Rotation*Quaternion.Inverse(Compose(270,0,180));
            void Box(float x,float y,float z,float w,float h,float d,Color color){
                var p=Enumerable.Range(0,8).Select(i=>Vector3.Transform(new Vector3(
                    x+((i&1)==0?0:w),y+((i&2)==0?0:h),z+((i&4)==0?0:d)),transform)).ToArray();
                void Face(int a,int b,int c,int f){
                    var normal=Vector3.Normalize(Vector3.Cross(p[b]-p[a],p[c]-p[a]));
                    if(normal.Z<=0)return;
                    float light=.68f+.3f*normal.Z+.12f*normal.Y;
                    var shade=Color.FromArgb((int)(color.R*light),(int)(color.G*light),(int)(color.B*light));
                    var v=new[]{p[a],p[b],p[c],p[f]};
                    faces.Add((v.Average(t=>t.Z),v.Select(t=>new PointF(Width/2f+t.X*scale,Height/2f-t.Y*scale)).ToArray(),shade));
                }
                Face(4,5,7,6);Face(0,2,3,1);Face(0,1,5,4);Face(2,6,7,3);Face(0,4,6,2);Face(1,3,7,5);
            }
            Box(-96,-55,-15,192,110,30,Color.SlateGray);
            for(int i=0;i<6;i++)Box(-92,10+i*7,15,184,3,4,Color.LightSlateGray);
            for(int i=0;i<3;i++){
                float x=-86+59*i;
                Box(x,-43,15,52,30,6,Color.DarkGray);
                Box(x+2,-41,21,48,26,2,Color.FromArgb(38,42,49));
                for(int r=0;r<3;r++)for(int c=0;c<(i==0?8:12);c++){
                    if(r==2&&c==(i==0?7:11))continue;
                    Box(x+5+c*(i==0?5.7f:3.7f),-36+8*r,23,1.6f,1.6f,1,Color.Wheat);
                }
            }
            using var pen=new Pen(Color.FromArgb(110,15,18,23),.8f);
            foreach(var face in faces.OrderBy(f=>f.depth)){
                using var brush=new SolidBrush(face.color);
                g.FillPolygon(brush,face.points);g.DrawPolygon(pen,face.points);
            }
            g.DrawString("Forward ↑",Font,Brushes.White,12,Height-48);
            g.DrawString("Right →",Font,Brushes.White,Width-80,Height-30);
        }
    }
}
