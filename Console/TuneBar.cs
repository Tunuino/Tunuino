using System.Drawing.Drawing2D;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Tunuino;

internal sealed partial class ProteusUsb
{
    volatile bool paused;
    readonly SemaphoreSlim wake=new(0,1);
    internal void Wake(){if(wake.CurrentCount==0)wake.Release();}
    internal bool Paused=>paused;
    internal void SetPaused(bool value){
        lock(gate){
            paused=value;
            if(value)Close();
        }
    }
}

internal sealed partial class StartWindow
{
    // One painted surface keeps the toolbar independent of the native handle count.
    sealed class TuneBar:Control
    {
        static readonly int[] centres=[21,55,89,123,171];
        readonly ToolTip hint=new();
        readonly string[] labels;
        readonly Action<int> run;
        int hover=-1,down=-1,index;
        internal bool Connected,IsCopy;
        internal TuneBar(string[] labels,Action<int> run){
            this.labels=labels;this.run=run;
            Name="TuneBar";Size=new Size(194,38);DoubleBuffered=true;
            BackColor=PanelColor;TabStop=true;AccessibleRole=AccessibleRole.ToolBar;
            AccessibleName=string.Join(", ",labels);
        }
        protected override void Dispose(bool disposing){if(disposing)hint.Dispose();base.Dispose(disposing);}
        int Hit(Point pt)=>ClientRectangle.Contains(pt)?Array.FindIndex(centres,c=>Math.Abs(pt.X-c*Width/194)<16*Width/194):-1;
        protected override void OnMouseMove(MouseEventArgs e){
            int i=Hit(e.Location);
            if(i==hover)return;
            hover=i;Cursor=i<0?Cursors.Default:Cursors.Hand;
            hint.SetToolTip(this,i<0?"":labels[i]);Invalidate();
        }
        protected override void OnMouseLeave(EventArgs e){hover=-1;Invalidate();}
        protected override void OnMouseDown(MouseEventArgs e){
            if(e.Button==MouseButtons.Left && (down=Hit(e.Location))>=0){index=down;Focus();Invalidate();}
        }
        protected override void OnMouseUp(MouseEventArgs e){
            int i=down;down=-1;Invalidate();
            if(i>=0 && e.Button==MouseButtons.Left && Hit(e.Location)==i)run(i);
        }
        protected override bool IsInputKey(Keys k)=>k is Keys.Left or Keys.Right || base.IsInputKey(k);
        protected override void OnKeyDown(KeyEventArgs e){
            if(e.KeyCode is Keys.Left or Keys.Right)index=(index+(e.KeyCode==Keys.Left?4:1))%5;
            else if(e.KeyCode is Keys.Enter or Keys.Space)run(index);
            else {base.OnKeyDown(e);return;}
            e.SuppressKeyPress=true;Invalidate();
        }
        protected override void OnGotFocus(EventArgs e)=>Invalidate();
        protected override void OnLostFocus(EventArgs e)=>Invalidate();
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;
            g.ScaleTransform(Width/194f,Height/38f);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using var font=new Font("Segoe UI",8,FontStyle.Bold,GraphicsUnit.Pixel);
            for(int i=0;i<5;i++){
                var state=g.Save();
                g.TranslateTransform(centres[i]-12,7+(i==down?1:0));
                if(i==hover||Focused&&index==i)g.FillRectangle(Brushes.DimGray,-3,-3,30,30);
                using var metal=new LinearGradientBrush(new Rectangle(0,0,24,24),Color.WhiteSmoke,Color.DimGray,90f);
                if(i==0||i==4){
                    var light=i==4?Color.LightCyan:Connected?Color.PaleGreen:Color.Silver;
                    var dark=i==4?Color.DeepSkyBlue:Connected?Color.Green:Color.FromArgb(65,65,65);
                    using var fill=new LinearGradientBrush(new Rectangle(0,0,24,24),light,dark,55f);
                    g.FillEllipse(fill,1,1,22,22);g.DrawEllipse(i==4?Pens.SkyBlue:Pens.Gray,1,1,22,22);
                    if(i==4)g.FillPolygon(Brushes.White,new Point[]{new(9,5),new(19,12),new(9,19)});
                    else g.FillPolygon(IsCopy?Brushes.Gray:Brushes.WhiteSmoke,new Point[]{new(14,2),new(5,14),new(11,14),new(9,22),new(19,10),new(13,10)});
                }else if(i==1){
                    g.FillRectangle(Brushes.Orange,1,2,10,6);g.FillRectangle(Brushes.Goldenrod,1,5,22,16);
                    using var gold=new LinearGradientBrush(new Rectangle(1,6,22,16),Color.Khaki,Color.Gold,90f);
                    g.FillRectangle(gold,1,7,22,14);
                }else if(i==2){
                    g.FillPolygon(metal,new Point[]{new(1,1),new(19,1),new(23,5),new(23,23),new(1,23)});
                    g.FillRectangle(Brushes.WhiteSmoke,4,2,15,8);g.FillRectangle(Brushes.DimGray,5,14,14,9);
                    g.FillRectangle(Brushes.Silver,8,15,4,7);
                }else{
                    g.FillRectangle(Brushes.PaleVioletRed,2,2,10,20);g.FillRectangle(Brushes.CornflowerBlue,12,2,10,20);
                    g.DrawString("A",font,Brushes.White,2,7);g.DrawString("B",font,Brushes.White,12,7);
                }
                g.Restore(state);
            }
        }
    }

    const string TuneFilter="Tunuino (*.tunuino)|*.tunuino";
    static SortedDictionary<string,JsonElement> Snapshot(string path){
        var result=new SortedDictionary<string,JsonElement>(StringComparer.OrdinalIgnoreCase);
        if(!Directory.Exists(Path.GetDirectoryName(Path.GetFullPath(path))))return result;
        var prefix=Path.GetFileNameWithoutExtension(path)+".";
        foreach(var file in Directory.EnumerateFiles(Path.GetDirectoryName(Path.GetFullPath(path))!,prefix+"*.json")){
            string name=Path.GetFileName(file)[prefix.Length..];
            result.Add(name,JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(file)));
        }
        return result;
    }
    static SortedDictionary<string,JsonElement> ReadTune(string path){
        if(new FileInfo(path).Length>32*1024*1024)throw new InvalidDataException();
        using var doc=JsonDocument.Parse(File.ReadAllBytes(path));
        var root=doc.RootElement;
        if(root.GetProperty("format").GetString()!="Tunuino-F4-1")throw new InvalidDataException();
        var result=new SortedDictionary<string,JsonElement>(StringComparer.OrdinalIgnoreCase);
        foreach(var item in root.GetProperty("settings").EnumerateObject()){
            if(!Regex.IsMatch(item.Name,@"\A[A-Za-z0-9_-][A-Za-z0-9_.-]{0,119}\.json\z")||result.Count>=1024)
                throw new InvalidDataException();
            result.Add(item.Name,item.Value.Clone());
        }
        return result;
    }
    static void WriteTune(string path,SortedDictionary<string,JsonElement> settings){
        string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            File.WriteAllBytes(tmp,JsonSerializer.SerializeToUtf8Bytes(new{format="Tunuino-F4-1",settings}));
            ReadTune(tmp);
            File.Move(tmp,path,true);
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }

    void InstallBar(Panel header,XElement start,string locale,Action log,bool copy){
        string[] labels=locale switch{
            "pt"=>["Ligar / desligar ECU","Abrir afinação","Guardar afinação","Comparar afinações","Abrir registos"],
            "de"=>["ECU verbinden / trennen","Abstimmung öffnen","Abstimmung speichern","Abstimmungen vergleichen","Logdateien öffnen"],
            _=>["Connect / disconnect ECU","Open tune","Save tune","Compare tunes","Open log files"]};
        var bar=new TuneBar(labels,Run){IsCopy=copy};
        header.Controls.Add(bar);
        toolbarState=online=>{bar.Connected=online;bar.Invalidate();};
        void Run(int i){
            if(Flashing || copy && (i==0 || i==1))return;
            try{
                if(i==0){
                    if(copy)return;
                    Usb.SetPaused(target!=null&&!Usb.Paused);
                    if(Usb.Paused)DisplayUsb(new ProteusUsb.State("offlineUsb"));
                    else Usb.Wake();
                    return;
                }
                if(i==4){log();return;}
                if(preferenceFile==null)return;
                Validate();
                if(i==2){
                    using var save=new SaveFileDialog{Title=labels[i],Filter=TuneFilter,DefaultExt="tunuino",FileName="Proteus.tunuino"};
                    if(save.ShowDialog(this)==DialogResult.OK)WriteTune(save.FileName,Snapshot(preferenceFile));
                    return;
                }
                using var open=new OpenFileDialog{Title=labels[i],Filter=TuneFilter};
                if(open.ShowDialog(this)!=DialogResult.OK)return;
                var incoming=ReadTune(open.FileName);
                if(i==3){
                    var current=Snapshot(preferenceFile);
                    using var view=new Form{Text=labels[i]+" · "+open.SafeFileName,Size=new Size(850,510),StartPosition=FormStartPosition.CenterParent,BackColor=Canvas};
                    var list=new ListView{View=View.Details,Dock=DockStyle.Fill,FullRowSelect=true,BackColor=PanelColor,ForeColor=Color.WhiteSmoke};
                    list.Columns.Add("A / B",420);list.Columns.Add("A",185);list.Columns.Add("B",185);
                    void Diff(string key,JsonElement a,JsonElement b){
                        if(a.ValueKind!=JsonValueKind.Undefined && b.ValueKind!=JsonValueKind.Undefined && JsonElement.DeepEquals(a,b))return;
                        if(a.ValueKind==JsonValueKind.Object&&b.ValueKind==JsonValueKind.Object){
                            foreach(string k in a.EnumerateObject().Concat(b.EnumerateObject()).Select(x=>x.Name).Distinct()){
                                a.TryGetProperty(k,out var x);b.TryGetProperty(k,out var y);Diff(key+" / "+k,x,y);
                            }
                        }else if(a.ValueKind==JsonValueKind.Array&&b.ValueKind==JsonValueKind.Array){
                            for(int n=0;n<Math.Max(a.GetArrayLength(),b.GetArrayLength());n++)
                                Diff(key+" ["+n+"]",n<a.GetArrayLength()?a[n]:default,n<b.GetArrayLength()?b[n]:default);
                        }else list.Items.Add(new ListViewItem(new[]{key,a.ToString(),b.ToString()}));
                    }
                    foreach(string k in current.Keys.Union(incoming.Keys,StringComparer.OrdinalIgnoreCase))
                        Diff(k,current.GetValueOrDefault(k),incoming.GetValueOrDefault(k));
                    view.Text+=" · Δ "+list.Items.Count;
                    view.Controls.Add(list);view.ShowDialog(this);return;
                }
                if(copy)return;
                var folder=Directory.CreateTempSubdirectory("Tunuino-");
                try{
                    string local=Path.Combine(folder.FullName,"preferences.xml");
                    foreach(var entry in incoming)File.WriteAllText(Path.ChangeExtension(local,entry.Key),entry.Value.GetRawText());
                    using var project=new StartWindow(start,locale,new Preferences(),local,true);
                    project.Text="Tunuino · "+open.SafeFileName+" · OFFLINE";
                    project.ShowDialog(this);
                }finally{
                    foreach(var file in folder.GetFiles())file.Delete();
                    folder.Delete();
                }
            }catch(Exception ex){MessageBox.Show(this,ex.Message,labels[i],MessageBoxButtons.OK,MessageBoxIcon.Warning);}
        }
    }
    internal static void VerifyToolbar(){
        var folder=Directory.CreateTempSubdirectory("BarCheck-");
        try{
            var path=Path.Combine(folder.FullName,"preferences.xml");
            File.WriteAllText(Path.ChangeExtension(path,"fuel.json"),"{\"rpm\":1200}");
            var file=Path.Combine(folder.FullName,"test.tunuino");
            WriteTune(file,Snapshot(path));
            if(ReadTune(file)["fuel.json"].GetProperty("rpm").GetInt32()!=1200)throw new InvalidDataException();
            File.WriteAllText(file,"{\"format\":\"Tunuino-F4-1\",\"settings\":{\"../bad.json\":{}}}");
            try{ReadTune(file);}catch(InvalidDataException){return;}
            throw new InvalidDataException("Unsafe tune name");
        }finally{foreach(var file in folder.GetFiles())file.Delete();folder.Delete();}
    }
    Action<bool> toolbarState=_=>{};
}
