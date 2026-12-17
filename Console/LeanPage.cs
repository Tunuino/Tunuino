using System.Buffers.Binary;

namespace Tunuino;

internal sealed partial class StartWindow
{
    // TNLC0001 matches config/lean_cut.h in the Proteus bench tests.
    private Panel LeanPage()
    {
        var page=new Panel { Name="lcPage",Dock=DockStyle.Fill,Visible=false };
        var title=Caption(L("lcPage"),0,0,500,28);
        title.Padding=new Padding(12,0,0,0);
        title.Font=new Font(Font.FontFamily,11,FontStyle.Bold);
        title.Dock=DockStyle.Top;
        var hint=Caption(L("lcLocal"),0,0,600,26);
        hint.Name="lcStatus";
        hint.Padding=new Padding(14,0,0,0);
        hint.Dock=DockStyle.Bottom;
        var scroll=new Panel {Dock=DockStyle.Fill,AutoScroll=true};
        page.Controls.AddRange([scroll,title,hint]);
        var tips=new ToolTip();
        page.Disposed+=(_,_)=>tips.Dispose();
        // MAP and TPS use tenths, lambda uses thousandths, delays use milliseconds.
        int[] v=[0,1800,4000,800,0,920,40,1,400,1000,0,200,300];
        int[] low=[0,0,0,0,0,1,0,0,0,1,0,0,1];
        int[] high=[1,10000,30000,1000,1,5000,5000,1,60000,60000,1,1000,1000];
        bool Valid(int[] a)=>a.Length==13 && a.Select((x,i)=>x>=low[i] && x<=high[i]).All(ok=>ok)
            && (a[7]==0 || a[8]<a[9]);
        string Notice()=>L(v[0]==1 && v[4]==1?"lcTarget":"lcLocal");
        var file=preferenceFile==null?null:Path.ChangeExtension(preferenceFile,"proteus-lean.bin");
        if(file!=null && File.Exists(file)) {
            try {
                byte[] bytes=File.ReadAllBytes(file);
                if(bytes.Length!=60 || !bytes.AsSpan(0,8).SequenceEqual("TNLC0001"u8)) throw new InvalidDataException();
                var decoded=Enumerable.Range(0,13).Select(i=>BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(8+i*4))).ToArray();
                if(!Valid(decoded)) throw new InvalidDataException();
                v=decoded;
            } catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException) {
                scroll.Enabled=false;
                hint.Text=L("revError"); hint.ForeColor=Color.Gold;
            }
        }
        void Save()
        {
            if(!scroll.Enabled) return;
            hint.ForeColor=Color.Gold;
            if(!Valid(v)) { hint.Text=L("lcInvalid"); return; }
            if(file==null) { hint.Text=Notice(); hint.ForeColor=ForeColor; return; }
            var tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
                using(var writer=new BinaryWriter(File.Create(tmp))) {
                    writer.Write("TNLC0001"u8);
                    foreach(var x in v) writer.Write(x);
                }
                File.Move(tmp,file,true);
                hint.Text=Notice(); hint.ForeColor=ForeColor;
            } catch(Exception ex) when(ex is IOException or UnauthorizedAccessException) {
                hint.Text=L("revError");
            } finally { try { File.Delete(tmp); } catch(IOException) {} catch(UnauthorizedAccessException) {} }
        }
        Panel Section(string key)
        {
            var box=new Panel { Name="lean_"+key+"Group",BackColor=PanelColor };
            var label=Caption(L(key),10,0,200,20);
            label.AutoSize=true;
            label.Padding=new Padding(5,1,7,0);
            box.Controls.Add(label);
            box.Paint+=(_,e)=>{
                using var pen=new Pen(Accent,1.4f);
                e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                e.Graphics.DrawRoundedRectangle(pen,new Rectangle(1,9,box.Width-3,box.Height-11),new Size(7,7));
            };
            box.Resize+=(_,_)=>box.Invalidate();
            scroll.Controls.Add(box);
            return box;
        }


        if(scroll.Enabled) hint.Text=Notice();
        string[] labels=["lcEnable","lcMap","lcRpm","lcTps","lcSource","lcFixed","lcDeviation",
            "lcSoftOn","lcSoftTime","lcTime","bcMode","bcTPS","bcDelta"];
        var groups=new[] { Section("lcPage"),Section("lcActive"),Section("lcThreshold"),
            Section("lcSoft"),Section("lcTotal"),Section("bcReact") };
        int[] boundaries=[0,1,4,7,9,10,13];
        var lines=new Control[13][];
        var mapUnit=Caption("",0,0,90,22);
        var map=new NumericUpDown();
        bool syncing=false;
        void Arrange()
        {
            scroll.SuspendLayout();
            int y=scroll.AutoScrollPosition.Y;
            for(int g=0;g<groups.Length;g++) {
                var group=groups[g];
                group.Visible=g==0 || v[0]==1;
                if(g!=0 && v[0]==0) continue;
                int top=22;
                for(int i=boundaries[g];i<boundaries[g+1];i++) {
                    bool show=i switch {5=>v[4]==0,6=>v[4]==1,8=>v[7]==1,12=>v[10]==1,_=>true};
                    foreach(var control in lines[i]) {
                        control.Visible=show;
                        if(show) control.Top=top;
                    }
                    if(show) top+=26;
                }
                group.SetBounds(10+scroll.AutoScrollPosition.X,y,Math.Max(624,scroll.ClientSize.Width-28),top+6);
                y+=group.Height+4;
            }
            scroll.ResumeLayout();
        }
        void SyncPressure()
        {
            syncing=true;
            mapUnit.Text=prefs["pressureUnit"];
            map.DecimalPlaces=mapUnit.Text switch {"bar"=>3,"psi"=>2,_=>1};
            map.Maximum=high[1]*prefs.PressureFactor/10;
            map.Increment=prefs.PressureFactor/10;
            map.Value=v[1]*prefs.PressureFactor/10;
            syncing=false;
        }
        Control Input(int i)
        {
            if(i is 0 or 4 or 7 or 10) {
                var pick=Selector();
                pick.Width=i==10?338:162;
                string[] options=i switch {
                    4=>["bcFixed","lcTable"],10=>["bcBelow","bcChange"],_=>["disabled","enabled"]
                };
                pick.Items.AddRange(options.Select(L).ToArray());
                pick.DropDownWidth=Math.Max(370,pick.Width);
                pick.SelectedIndex=v[i];
                pick.SelectedIndexChanged+=(_,_)=>{
                    if(pick.SelectedIndex<0) return;
                    v[i]=pick.SelectedIndex;
                    Arrange();
                    Save();
                };
                return pick;
            }
            var n=i==1?map:new NumericUpDown();
            n.Width=112;
            n.BackColor=Color.WhiteSmoke;
            n.BorderStyle=BorderStyle.FixedSingle;
            int digits=i switch { 2=>0,5 or 6 or 8 or 9=>3,_=>1 };
            decimal scale=digits==0?1:digits==1?10:1000;
            n.DecimalPlaces=digits;
            n.Minimum=low[i]/scale; n.Maximum=high[i]/scale;
            n.Increment=1/scale;
            n.Value=v[i]/scale;
            n.ValueChanged+=(_,_)=>{
                if(syncing) return;
                v[i]=(int)Math.Round(i==1?n.Value*10/prefs.PressureFactor:n.Value*scale,MidpointRounding.AwayFromZero);
                Save();
            };
            return n;
        }
        int left=language.Attribute("id")!.Value=="en"?205:255;
        for(int i=0;i<13;i++) {
            var field=Input(i);
            field.Name="lcField"+i;
            field.AccessibleName=L(labels[i]);
            field.Left=left;
            var caption=Caption(L(labels[i]),12,0,left-34,22);
            var q=Caption("?",left-18,0,15,22);
            q.ForeColor=Color.DeepSkyBlue;
            q.Cursor=Cursors.Help;
            string help=L(i==11?"bcH5":i==12?"bcH6":"lcH"+i);
            tips.SetToolTip(q,help);
            tips.SetToolTip(caption,help);
            q.Click+=(_,_)=>tips.Show(help,q,0,q.Height,5000);
            string suffix=i switch { 2=>"rpm",3 or 11 or 12=>"%",6=>L("lcFormula"),8 or 9=>"s",_=>"" };
            var unit=i==1?mapUnit:Caption(suffix,0,0,i==6?250:38,22);
            unit.Left=left+field.Width+6;
            lines[i]=[caption,q,field,unit];
            groups[Array.FindIndex(boundaries,b=>b>i)-1].Controls.AddRange(lines[i]);
        }
        SyncPressure();
        PreferencesChanged+=SyncPressure;
        scroll.Resize+=(_,_)=>Arrange();
        page.VisibleChanged+=(_,_)=>{ if(page.Visible) Arrange(); };
        Arrange();
        return page;
    }
}