using System.Text.Json;

namespace Tunuino;

internal sealed partial class StartWindow
{
    // Bench units: rpm, percent, kPa, degrees C, volts and seconds.
    internal sealed class AdvancedModel
    {
        public decimal[] Main {get;set;}=[0,0,1,0,0,0,0,0,0,0,0,0];
        public decimal[][] Channels {get;set;}=Enumerable.Range(0,8).Select(_=>new decimal[]{0,1,102,104,0,0}).ToArray();
        readonly decimal[,] elapsed=new decimal[8,3];
        internal bool Ordered()=>Main[0]==0 || Channels.Take((int)Main[2]).All(c=>
            c[1]%2==1?c[2]<=c[3]:c[2]>=c[3]);
        internal void Reset()=>Array.Clear(elapsed);
        internal (int Level,bool Light1,bool Light2,bool Cel,bool Cut) Step(decimal?[] data,decimal run,
            bool launch,bool digital,decimal dt,bool phase)
        {
            var m=Main;
            if(m[0]==0 || run<m[11] || run<=0 || dt<0 || data.Length!=9 || !Ordered()) {
                Reset(); return default;
            }
            bool load=data[1]>=m[4] && data[2]>=m[5] && data[3]>=m[6];
            bool allow=m[7]==1 || m[7]==2 && digital;
            int level=0;
            bool cut=false;
            for(int i=0;i<8;i++) {
                var c=Channels[i];
                int mode=(int)c[1];
                var value=data[(int)c[0]];
                bool active=i<m[2] && value.HasValue && ((mode&2)==0 || load) && ((mode&4)==0 || !launch);
                bool second=false;
                for(int j=0;j<2;j++) {
                    decimal before=elapsed[i,j];
                    bool hit=active && ((mode&1)==1?value>c[2+j]:value<c[2+j]);
                    elapsed[i,j]=hit?Math.Min(120,before+dt):0;
                    if(!hit || elapsed[i,j]<c[4]) continue;
                    level=Math.Max(level,j+1);
                    if(j==1) {
                        second=allow && c[5]==1 && data[1]>m[9] && data[2]>m[10];
                        if(second) {
                            elapsed[i,2]=Math.Min(120,elapsed[i,2]+Math.Max(0,dt-Math.Max(0,c[4]-before)));
                            cut|=elapsed[i,2]>=m[8];
                        }
                    }
                }
                if(!second) elapsed[i,2]=0;
            }
            return (level,m[1]==0?level>=1:level==2 || level==1 && phase,
                m[1]==0 && level==2,m[3]==1 && level>0,cut);
        }
    }

    internal AdvancedModel BenchWarnings {get;private set;}=new();
    private Panel AdvancedPage()
    {
        string A(int id)=>L("aw"+id);
        var page=new Panel {Name="awPage",Visible=false,Dock=DockStyle.Fill};
        var title=Caption(A(0),0,0,540,26);
        title.Padding=new Padding(12,0,0,0);
        title.Font=new Font(Font.FontFamily,11,FontStyle.Bold);
        title.Dock=DockStyle.Top;
        var scroll=new Panel {Dock=DockStyle.Fill,AutoScroll=true};
        var status=Caption(A(37),0,0,640,25);
        status.Padding=new Padding(12,0,0,0);
        status.Dock=DockStyle.Bottom;
        page.Controls.AddRange([scroll,title,status]);
        var file=preferenceFile==null?null:Path.ChangeExtension(preferenceFile,"advanced-warnings.json");
        var model=BenchWarnings;
        decimal[] maximum=[1,1,8,1,30000,100,1000,2,60,30000,100,600];
        bool Valid(AdvancedModel a)=>a.Main is {Length:12} && a.Channels is {Length:8} &&
            a.Main[2]>=1 && a.Main.Select((v,i)=>v>=0 && v<=maximum[i] && (i>3 && i!=7 || v==Math.Truncate(v))).All(x=>x)
            && a.Channels.All(c=>c is {Length:6} && c[0]>=0 && c[0]<=8 && c[0]%1==0 && c[1]>=0 && c[1]<=7 && c[1]%1==0
                && c[2] is >=-100000 and <=100000 && c[3] is >=-100000 and <=100000 && c[4] is >=0 and <=60 && c[5] is 0 or 1)
            && a.Ordered();
        if(file!=null && File.Exists(file)) {
            try {
                var a=JsonSerializer.Deserialize<AdvancedModel>(File.ReadAllText(file));
                if(a==null || !Valid(a)) throw new InvalidDataException();
                BenchWarnings=model=a;
            } catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException) {
                status.Text=L("revError"); scroll.Enabled=false;
            }
        }
        var m=model.Main;
        var sections=new List<(Panel box,Func<bool> show,List<(Control[] items,Func<bool> show)> rows)>();
        bool syncing=false;
        var refresh=new List<Action>();
        void Arrange()
        {
            scroll.SuspendLayout();
            int y=scroll.AutoScrollPosition.Y;
            foreach(var (box,show,rows) in sections) {
                box.Visible=show();
                if(!show()) continue;
                int top=23;
                foreach(var (items,visible) in rows) {
                    bool on=visible();
                    foreach(var item in items) { item.Visible=on; if(on) item.Top=top; }
                    if(on) top+=26;
                }
                box.SetBounds(10+scroll.AutoScrollPosition.X,y,Math.Max(688,scroll.ClientSize.Width-28),top+7);
                y+=box.Height+4;
            }
            scroll.ResumeLayout();
        }
        void Changed(bool layout)
        {
            if(syncing) return;
            model.Reset();
            if(layout) Arrange();
            status.ForeColor=Color.Gold;
            if(!Valid(model)) { status.Text=A(38); return; }
            if(file==null || !scroll.Enabled) return;
            var tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
                File.WriteAllText(tmp,JsonSerializer.Serialize(model));
                File.Move(tmp,file,true);
                status.ForeColor=ForeColor; status.Text=A(37);
            } catch(Exception ex) when(ex is IOException or UnauthorizedAccessException) {status.Text=L("revError");}
            finally {try {File.Delete(tmp);} catch(IOException) {} catch(UnauthorizedAccessException) {}}
        }
        void Section(string name,Func<bool> show)
        {
            var box=new Panel {BackColor=PanelColor};
            var label=Caption(name,10,0,500,18);
            label.AutoSize=true; label.Padding=new Padding(5,0,5,0);
            box.Controls.Add(label);
            box.Paint+=(_,e)=>{
                using var pen=new Pen(Accent,1.4f);
                e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                e.Graphics.DrawRoundedRectangle(pen,new Rectangle(1,8,box.Width-3,box.Height-10),new Size(7,7));
            };
            box.Resize+=(_,_)=>box.Invalidate();
            scroll.Controls.Add(box);
            sections.Add((box,show,new()));
        }
        string Id(decimal[] a,int i)=>a==m?"awMain"+i:"awCh"+Array.IndexOf(model.Channels,a)+"_"+i;
        ComboBox Pick(decimal[] a,int i,string[] options,int width=162,int first=0)
        {
            var p=Selector();
            p.Width=width; p.DropDownWidth=Math.Max(width,380); p.Name=Id(a,i);
            p.Items.AddRange(options); p.SelectedIndex=(int)a[i]-first;
            p.SelectedIndexChanged+=(_,_)=>{
                if(p.SelectedIndex<0) return;
                a[i]=p.SelectedIndex+first;
                Changed(true);
            };
            return p;
        }
        NumericUpDown Number(decimal[] a,int i,int digits=0)
        {
            bool pressure=a==m && i==6;
            var n=new NumericUpDown {Name=Id(a,i),Width=104,BorderStyle=BorderStyle.FixedSingle,BackColor=Color.WhiteSmoke};
            void Sync() {
                decimal scale=pressure?prefs.PressureFactor:1;
                n.DecimalPlaces=pressure?3:digits;
                n.Minimum=a==m || i==4?0:-100000;
                n.Maximum=a==m?maximum[i]*scale:i==4?60:100000;
                n.Increment=n.DecimalPlaces==0?1:0.1m;
                n.Value=a[i]*scale;
            }
            Sync();
            if(pressure) refresh.Add(Sync);
            n.ValueChanged+=(_,_)=>{
                if(syncing) return;
                a[i]=pressure?Math.Round(n.Value/prefs.PressureFactor,3):n.Value;
                Changed(false);
            };
            return n;
        }
        void Row(int key,Control field,string suffix="",Func<bool>? when=null,int extra=-1,Control? second=null)
        {
            int left=language.Attribute("id")!.Value=="en"?182:231;
            var q=Caption("?",left-17,0,15,22); q.ForeColor=Color.DeepSkyBlue;
            var label=Caption(A(key),12,0,left-32,22);
            field.Left=left; field.AccessibleName=A(key);
            var items=new List<Control>{label,q,field};
            if(extra>=0 && second!=null) {
                items.Add(Caption(A(extra),left+211,0,126,22));
                second.Left=left+340; second.AccessibleName=A(extra);
                items.Add(second);
            } else {
                var unit=Caption(suffix,left+field.Width+6,0,140,22);
                if(key==12) refresh.Add(()=>unit.Text=prefs["pressureUnit"]);
                items.Add(unit);
            }
            q.Cursor=Cursors.Help;
            q.Click+=(_,_)=>System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                "https://www.maxxecu.com/webhelp/settings-limits-advanced_warning_outputs.html"){UseShellExecute=true});
            sections[^1].box.Controls.AddRange(items.ToArray());
            sections[^1].rows.Add((items.ToArray(),when??(()=>true)));
        }
        bool active()=>m[0]==1;
        bool cutting()=>m[7]!=0;
        string[] toggle=[A(2),A(3)];
        Section(A(0),()=>true);
        Row(1,Pick(m,0,toggle));
        Row(4,Pick(m,1,[A(5),A(6)],315),when:active);
        Row(7,Pick(m,2,Enumerable.Range(1,8).Select(i=>i.ToString()).ToArray(),112,1),when:active);
        Row(8,Pick(m,3,toggle),when:active);
        Section(A(9),active);
        Row(10,Number(m,4),"rpm"); Row(11,Number(m,5,1),"%"); Row(12,Number(m,6),prefs["pressureUnit"]);
        Section(A(13),active);
        Row(14,Pick(m,7,[A(2),A(3),A(15)],244));
        Row(16,Number(m,8,3),"s",cutting); Row(17,Number(m,9),"rpm",cutting);
        Row(18,Number(m,10,1),"%",cutting); Row(19,Number(m,11,1),"s");
        string[] signals=[A(31),"RPM",A(32),"MAP","Lambda",A(33),A(34),"EGT",A(35)];
        var modes=Enumerable.Range(0,8).Select(i=>A(27+i%2)+((i&2)!=0?" "+A(29):"")+((i&4)!=0?", "+A(30):"")).ToArray();
        for(int j=0;j<8;j++) {
            int index=j;
            var c=model.Channels[j];
            Section(A(20)+" "+(j+1),()=>active() && index<m[2]);
            Row(21,Pick(c,0,signals,194),extra:23,second:Number(c,2,3));
            Row(22,Pick(c,1,modes,194),extra:24,second:Number(c,3,3));
            Row(25,Number(c,4,3),"s");
            Row(26,Pick(c,5,toggle),when:cutting);
        }
        PreferencesChanged+=()=>{syncing=true; foreach(var sync in refresh) sync(); syncing=false;};
        scroll.Resize+=(_,_)=>Arrange();
        page.VisibleChanged+=(_,_)=>{ if(page.Visible) Arrange(); };
        Arrange();
        return page;
    }
}