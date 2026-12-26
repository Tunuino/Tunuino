using System.Text.Json;

namespace Tunuino;

internal sealed partial class StartWindow
{
    // Both injector pages live for the lifetime of the window. Keep idle
    // preparation out of inactive sections and hidden numeric backing fields.
    readonly HashSet<Control> inactiveInjectionControls=new();
    void SetInjectionVisibility(Control control,bool visible){
        if(visible)inactiveInjectionControls.Remove(control);
        else inactiveInjectionControls.Add(control);
        control.Visible=visible;
    }
    internal int StagedLayouts {get;private set;}
    private Panel InjectionPage(bool secondary,Action<bool>? onStaging=null)
    {
        string F(int id)=>L("fi"+id);
        var page=new Panel {Name=secondary?"stagedPage":"injectionPage",Visible=false,Dock=DockStyle.Fill};
        var scroll=new Panel {Dock=DockStyle.Fill,AutoScroll=true};
        var title=Caption(F(secondary?6:63),0,0,500,26);
        title.Padding=new Padding(12,0,0,0);
        title.Font=new Font(Font.FontFamily,11,FontStyle.Bold);
        title.Dock=DockStyle.Top;
        var status=Caption(F(44),0,0,600,26);
        status.Dock=DockStyle.Bottom;
        status.Padding=new Padding(12,0,0,0);
        page.Controls.AddRange([scroll,title,status]);
        var file=preferenceFile==null?null:Path.ChangeExtension(preferenceFile,secondary?"secondary-injection.json":"injection.json");
        var data=new Dictionary<string,decimal>();
        if(file!=null && File.Exists(file)) {
            try {
                data=JsonSerializer.Deserialize<Dictionary<string,decimal>>(File.ReadAllText(file))??throw new InvalidDataException();
            } catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException) {
                status.Text=L("revError"); scroll.Enabled=false;
            }
        }
        var groups=new List<(Panel box,List<(Control[] fields,Func<bool> show)> rows)>();
        var catalog=InjectorProfile.All;
        const string prefix="injector:";
        var current=data.Keys.FirstOrDefault(k=>k.StartsWith(prefix,StringComparison.Ordinal));
        var profile=catalog.FirstOrDefault(p=>prefix+p.Name==current);
        if(current!=null && profile==null){status.Text=L("revError");scroll.Enabled=false;}
        var axes=new List<(string key,int count)>();
        bool legacy=!data.ContainsKey("tableVersion") && data.ContainsKey("angleR4") && !data.ContainsKey("angleR5");
        bool oldDead=legacy && Enumerable.Range(0,5).Any(i=>data.GetValueOrDefault("deadMs"+i)!=0 || data.GetValueOrDefault("deadV"+i)!=8+i*2 || Enumerable.Range(1,5).Any(j=>data.GetValueOrDefault("deadP"+j+"_"+i)!=0));
        bool oldFlow=legacy && Enumerable.Range(0,5).Any(i=>data.GetValueOrDefault("flowP"+i)!=100+i*100 || data.GetValueOrDefault("flowV"+i)!=0 || data.GetValueOrDefault("flowT"+i)!=0);
        bool oldAngles=legacy && Enumerable.Range(0,5).Any(i=>data.GetValueOrDefault("angleR"+i)!=new int[]{1000,2000,4000,6000,8000}[i] || data.GetValueOrDefault("angleY"+i)!=0);
        bool oldPulse=legacy && Enumerable.Range(0,5).Any(i=>data.GetValueOrDefault("pulseX"+i)!=i || data.GetValueOrDefault("pulseY"+i)!=0);
        if(legacy){
            foreach(var key in data.Keys.ToArray()){
                if(!oldDead && key.StartsWith("dead") || !oldFlow && key.StartsWith("flow") ||
                    !oldAngles && key.StartsWith("angle") || !oldPulse && key.StartsWith("pulse"))data.Remove(key);
            }
            if(data.GetValueOrDefault("inj25")==0)data.Remove("inj25");
            if(data.GetValueOrDefault("inj30")==0)data.Remove("inj30");
        }
        bool Keep(string key,bool flag){
            if(flag)data[key]=1;
            return data.ContainsKey(key);
        }
        oldDead=Keep("keepDead",oldDead);oldFlow=Keep("keepFlow",oldFlow);
        oldPulse=Keep("keepPulse",oldPulse);oldAngles=Keep("keepAngles",oldAngles);
        bool customMin=Keep("keepMin",Enumerable.Range(0,5).Any(i=>data.GetValueOrDefault("minMs"+i)!=0 ||
            data.TryGetValue("minV"+i,out var volts) && volts!=8+i*2));
        data["tableVersion"]=1;
        var units=new List<Action>();
        bool syncing=false;
        Action<int>? fitPulse=null;
        var layouts=new List<Action>();
        // A hidden AutoScroll panel can temporarily drop its scrollbar. Reserve
        // its width on the secondary page so showing it cannot rewrap the pulse rows.
        // Both injector editors can gain a scrollbar during the first layout.
        // Reserve it up front so the first show never reflows all injector bands.
        int LayoutWidth()=>Math.Max(680,page.ClientSize.Width-SystemInformation.VerticalScrollBarWidth-28);
        int arrangedWidth=-1;
        bool arranging=false;
        void Arrange(){
            if(arranging)return;
            arranging=true;
            try{
                // Adding the vertical scrollbar can change the usable width once.
                for(int pass=0;pass<2;pass++){
                    var before=LayoutWidth();
                    if(secondary)StagedLayouts++;
                    scroll.SuspendLayout();
                    try{ArrangeRows();}
                    finally{scroll.ResumeLayout(true);}
                    if(LayoutWidth()==before)break;
                }
                arrangedWidth=LayoutWidth();
            }finally{arranging=false;}
        }
        void ArrangeRows()
        {
            fitPulse?.Invoke(LayoutWidth()-24);
            foreach(var layout in layouts)layout();
            int y=scroll.AutoScrollPosition.Y;
            foreach(var (box,rows) in groups) {
                int top=23,minimumWidth=0;
                foreach(var (fields,show) in rows) {
                    bool visible=show();
                    foreach(var c in fields){
                        SetInjectionVisibility(c,visible);
                        if(!visible)continue;
                        c.Top=top;
                        if(c is NumericUpDown)minimumWidth=Math.Max(minimumWidth,c.Right+10);
                    }
                    if(visible) top+=Math.Max(27,fields.Max(c=>c.Height)+3);
                }
                SetInjectionVisibility(box,top>23);
                if(top==23)continue;
                box.SetBounds(10+scroll.AutoScrollPosition.X,y,Math.Max(LayoutWidth(),minimumWidth),top+6);
                y+=box.Height+4;
            }
        }
        Action? menuChanged=null;
        void Save()
        {
            if(file==null || !scroll.Enabled) return;
            if(axes.Any(a=>Enumerable.Range(1,a.count-1).Any(i=>data[a.key+i]<=data[a.key+(i-1)]))){
                status.Text=F(45);return;
            }
            var tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
                File.WriteAllText(tmp,JsonSerializer.Serialize(data));
                FrameworkApi.Move(tmp,file,true);status.Text=F(44);menuChanged?.Invoke();
            } catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){status.Text=L("revError");}
            finally {try {File.Delete(tmp);} catch(IOException){} catch(UnauthorizedAccessException){}}
        }
        void Group(int id)
        {
            var box=new Panel {BackColor=PanelColor};
            var label=Caption(F(secondary && id==13?59:id),10,0,500,18);
            label.AutoSize=true; label.Padding=new Padding(5,0,5,0);
            box.Controls.Add(label);
            box.Paint+=(_,e)=>{
                using var pen=new Pen(Accent,1.4f);
                e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                e.Graphics.DrawRoundedRectangle(pen,new Rectangle(1,8,box.Width-3,box.Height-10),new Size(7,7));
            };
            box.Resize+=(_,_)=>box.Invalidate();
            scroll.Controls.Add(box);groups.Add((box,new()));
        }
        bool manualOnly=false;
        void Add(Control[] fields,Func<bool>? show=null){
            groups[^1].box.Controls.AddRange(fields);
            bool custom=manualOnly;
            groups[^1].rows.Add((fields,()=> (!custom || profile==null) && (show?.Invoke()??true)));
        }
        var bindAxes=new List<Action>();
        void FrameRows(int count,string title,string unit,bool afr=false)
        {
            var (owner,rows)=groups[^1];
            var source=rows.GetRange(rows.Count-count,count);
            rows.RemoveRange(rows.Count-count,count);
            var frame=new TableFrame();
            frame.Attach(owner,Caption(title,12,0,180,18),0);
            var help=Caption("?",9,15,16,20);
            help.ForeColor=Color.DeepSkyBlue;
            BindHelp(help,secondary?HelpTopic.Secondary:HelpTopic.Injection);
            var heading=Caption(unit,0,16,200,20);
            heading.TextAlign=ContentAlignment.MiddleCenter;
            frame.Controls.AddRange([help,heading]);
            foreach(var (fields,_) in source){
                frame.Controls.AddRange(fields);
                if(secondary)foreach(var c in fields)if(c.Name.Length>0)c.Name="sec_"+c.Name;
            }
            var bands=new Dictionary<Control,MatrixCanvas>();
            layouts.Add(()=>{
                if(frame.Controls.OfType<Panel>().Any(p=>p.Name.EndsWith("ExtraPanel")&&p.Visible))return;
                int y=37;
                int left=afr?124:source.Any(r=>r.show() && r.fields.Any(c=>c.Name.Contains("deadP")))?160:42;
                int span=0;
                foreach(var (fields,show) in source){
                    bool active=show();
                    if(bands.TryGetValue(fields[0],out var band))SetInjectionVisibility(band,active);
                    foreach(var c in fields)SetInjectionVisibility(c,active && c is not MatrixNumber {Band:not null});
                    if(!active)continue;
                    var label=fields[0];
                    var cells=fields.OfType<NumericUpDown>().ToArray();
                    bool pressure=cells.Any(c=>c.Name.Contains("deadP"));
                    bool axis=cells.Length==0 || cells[0].Name.Contains("deadV") || cells[0].Name.Contains("stageVolts")
                        || cells[0].Name.Contains("angleR") || cells[0].Name.Contains("flowP") || cells[0].Name.Contains("minV");
                    SetInjectionVisibility(label,pressure||axis||afr);
                    label.SetBounds(axis?left:14,y,axis?Math.Max(200,span):left-18,22);
                    if(label is Label caption)caption.TextAlign=axis?ContentAlignment.MiddleCenter:ContentAlignment.MiddleRight;
                    if(axis && cells.Length>0)label.Top=y+24;
                    int x=left;
                    foreach(var cell in cells){
                        cell.Location=new Point(x,y);
                        x+=cell.Width;
                    }
                    if(!axis){
                        if(band==null){
                            band=MatrixCanvas.AddBand(frame,cells);
                            bands.Add(label,band);
                            band.Visible=true;
                        }else band.SetBandBounds();
                    }
                    span=Math.Max(span,x-left);
                    y+=axis && cells.Length>0?47:24;
                }
                heading.Left=left;heading.Width=Math.Max(span,100);
                frame.Height=y+7;
            });
            if(!afr){
                var fields=source.Select(r=>r.fields.OfType<NumericUpDown>().ToArray()).ToArray();
                var values=fields[0];
                var xs=fields.Last();
                bool single=values.Length==1;
                string id=(secondary?"secondary":"primary")+values[0].Name;
                bindAxes.Add(()=>{
                    bool Available()=>source[0].show()||values[0].Name.Contains("flow");
                    NumericUpDown[] Current()=>values[0].Name.Contains("flow")&&!source[0].show()?fields[1]:values;
                    if(secondary&&values[0].Name.Contains("deadMs"))xs=fields[^2];
                    AttachAxes(frame,id,()=>Snapshot(Current(),single?[]:xs,source.Last().fields[0].Text,unit),
                        new Rectangle(8,37,34,23),Arrange,fields.SelectMany(r=>r).Select(n=>n.ContextMenuStrip),single,active:Available);
                });
            }
            rows.Add(([frame],()=>source.Any(r=>r.show())));
        }
        Label? driverNote=null;
        void Row(int id,Control field,string suffix="",Func<bool>? show=null)
        {
            int x=language.Attribute("id")!.Value=="en"?182:225;
            field.Left=x; field.AccessibleName=F(id);
            var help=Caption("?",x-18,0,16,22);
            help.ForeColor=Color.DeepSkyBlue; help.Cursor=Cursors.Help;
            BindHelp(help,secondary?HelpTopic.Secondary:HelpTopic.Injection);
            var label=Caption(suffix,x+field.Width+6,0,Math.Max(30,670-x-field.Width),22);
            if(id==16)driverNote=label;
            if(id==30) units.Add(()=>label.Text=prefs["pressureUnit"]);
            Add([Caption(F(id),12,0,x-32,22),help,field,label],show);
        }
        decimal Read(string key,decimal value,decimal min,decimal max,int digits){
            decimal v=data.GetValueOrDefault(key,value);
            if(v<min || v>max || Math.Round(v,digits)!=v){
                scroll.Enabled=false;status.Text=L("revError");v=value;
            }
            return data[key]=v;
        }
        ComboBox Pick(int id,string[] options,int width=162,bool locked=false){
            var p=Selector();p.Width=width;p.Name="inj"+id;p.Enabled=!locked;
            p.Items.AddRange(options);
            // Existing settings store MAP use as 1, while Yes is the first visible item.
            int first=id is 18 or 19?1:0;
            int initial=id switch {3=>4,4 or 5=>1,36 when secondary=>1,_=>first};
            int saved=locked?0:(int)Read(p.Name,initial,first,options.Length-1+first,0);
            p.SelectedIndex=id==5?1-saved:saved-first;
            p.DropDownWidth=Math.Max(width,options.Max(t=>TextRenderer.MeasureText(t,p.Font).Width)+32);
            if(!locked) p.SelectedIndexChanged+=(_,_)=>{
                if(p.SelectedIndex<0)return;
                data["inj"+id]=id==5?1-p.SelectedIndex:p.SelectedIndex+first;Arrange();Save();
            };
            Row(id,p,id switch {16=>F(17),18 or 19=>"("+F((secondary?76:74)+id-18)+")",_=>""});
            return p;
        }
        NumericUpDown Number(string key,decimal value,int digits,decimal min=0,decimal max=50000,bool pressure=false)
        {
            var n=new MatrixNumber {Name=key,Width=108,BorderStyle=BorderStyle.FixedSingle};
            Read(key,value,min,max,pressure?5:digits);
            void Sync(){
                decimal scale=pressure?prefs.PressureFactor:1;
                n.Minimum=min*scale;n.Maximum=max*scale;
                n.DecimalPlaces=scale<1?3:digits;
                n.Increment=n.DecimalPlaces==0?1:0.1m;
                n.Value=data[key]*scale;
            }
            Sync();if(pressure)units.Add(Sync);
            n.ValueChanged+=(_,_)=>{
                if(syncing)return;
                data[key]=pressure?FrameworkApi.Clamp(Math.Round(n.Value/prefs.PressureFactor,5),min,max):n.Value;
                Save();
            };
            return n;
        }
        var curves=new Dictionary<string,NumericUpDown[]>();
        void Line(string key,string name,decimal[] values,int digits,Func<bool>? show=null,bool axis=false,decimal min=0,bool pressure=false)
        {
            int count=values.Length;
            if(axis)axes.Add((key,count));
            var caption=Caption(pressure?prefs["pressureUnit"]:name,12,0,207,22);
            if(pressure)units.Add(()=>caption.Text=prefs["pressureUnit"]);
            var fields=new List<Control>{caption};
            int width=count<=6?74:count<=8?59:62;
            for(int i=0;i<count;i++){
                var n=Number(key+i,values[i],digits,min,pressure?5000:50000,pressure);
                n.Left=(count<=6?225:188)+width*i;n.Width=width;n.ThousandsSeparator=false;
                if(count>6)caption.Width=173;n.AccessibleName=name+" "+(i+1);
                fields.Add(n);
            }
            curves[key]=fields.OfType<NumericUpDown>().ToArray();
            if(axis)EditRow(curves[key],true);
            ShadeCells(curves[key],axis);
            if(key is not ("pulseY" or "pulseX"))Add(fields.ToArray(),show);
        }
        string[] toggle=[L("oil2"),L("oil3")];
        if(secondary){
            Group(61);
            var warning=Caption(F(62),12,0,650,40);
            warning.ForeColor=Color.Gold;warning.AutoEllipsis=false;
            Add([warning]);
            Group(53);
            var stageMode=Pick(54,[F(55),F(56),F(57)],438);
            stageMode.DropDownWidth=550;
            Add([Caption(F(60),12,0,650,30)],()=>stageMode.SelectedIndex!=0);
            Row(58,Number("stageMin",0,3),"ms");
        }else{
        Group(1);
        Pick(2,["VE","DUAL VE"]);
        Pick(3,[F(46)+" 720",F(47)+" 720",F(47)+" 360",F(47)+" 180",F(48)+" 360° ("+F(66)+")",
            F(48)+" 360° ("+F(67)+")",F(48)+" 720",F(48)+" 720 "+F(49)],320);
        string[] switches=[L("aw2"),L("aw3")];
        Pick(4,switches);
        Pick(5,[F(64),F(65)],380);
        var staged=Pick(6,switches);
        onStaging?.Invoke(staged.SelectedIndex==1);
        staged.SelectedIndexChanged+=(_,_)=>onStaging?.Invoke(staged.SelectedIndex==1);
        }
        Group(7);
        var type=Pick(8,[F(9)+" (14.7)","E100 (9.0)","E85 (9.7)","E75 (10.2)",F(10)+" (6.4)","Flex fuel",F(11)],225);
        if(secondary){
            Row(8,Number("secondaryAfr",14.7m,2,0.01m,100),"AFR",()=>type.SelectedIndex==6);
        }else{
        var afrCells=new List<NumericUpDown>();
        foreach(int rpm in new[]{18000,0}){
            var fields=new List<Control>{Caption("RPM "+rpm,12,0,200,22)};
            for(int i=0;i<2;i++){
                var n=Number("afr"+rpm+"_"+i,14.7m,2,0.01m,100);
                afrCells.Add(n);n.Left=225+i*110;fields.Add(n);
            }
            Add(fields.ToArray(),()=>type.SelectedIndex==6);
        }
        Add([Caption("DIN 1 Active       0                         1",130,0,350,22)],()=>type.SelectedIndex==6);
        FrameRows(3,F(8),"AFR",true);
        ShadeCells(afrCells);
        foreach(var row in afrCells.Chunk(2))EditRow(row);
        }
        Pick(12,toggle);
        if(!secondary){
            void Spec(string label,string key,string unit,int digits,decimal high){
                var field=Number(key,0,digits,0,high);field.Left=225;
                Add([Caption(label,12,0,202,22),field,Caption(unit,345,0,220,22)]);
            }
            Spec("Fuel density","fuelDensity","g/L",0,5000);
            Spec("Max injector pulse","injMaxPulse","ms",3,65.535m);
            Spec("Min injector off time","injOff","ms",3,65.535m);
        }
        Group(13);
        var injector=Selector();
        injector.Name="inj14";injector.Width=408;injector.MaxDropDownItems=18;
        injector.DropDownStyle=ComboBoxStyle.DropDown;
        var names=new[]{F(15)}.Concat(catalog.Select(p=>p.Name)).ToArray();
        injector.Items.AddRange(names);
        injector.SelectedItem=profile?.Name??names[0];
        Row(14,injector);
        var displays=new Dictionary<int,SourceGrid.Grid>();
        void Display(int field)
        {
            var grid=new SourceGrid.Grid{Name="preset"+field,Left=12,Width=650,Height=78,
                BackColor=PanelColor,BorderStyle=BorderStyle.None,TabStop=false};
            displays.Add(field,grid);
            Add([grid],()=>profile!=null && grid.Columns.Count>0);
        }
        void RenderProfile()
        {
            if(driverNote!=null)driverNote.ForeColor=profile?.ExternalDriver==true?Color.Gold:ForeColor;
            foreach(var (id,grid) in displays) {
                grid.Redim(0,0);
                if(profile==null)continue;
                var curve=profile.Curves.SingleOrDefault(t=>t.Field==id);
                var header=Color.FromArgb(233,237,245);
                void Put(int r,int c,object value,Color color){
                    grid[r,c]=new SourceGrid.Cells.Cell(value){View=new SourceGrid.Cells.Views.Cell{
                        BackColor=color,ForeColor=Color.Black,TextAlignment=DevAge.Drawing.ContentAlignment.MiddleCenter}};
                }
                string pressure(decimal v)=>(v*prefs.PressureFactor).ToString("0.###");
                if(curve==null){
                    if(id!=25)continue;
                    grid.Redim(2,1);grid.Columns[0].Width=320;
                    grid.Rows[0].Height=grid.Rows[1].Height=23;
                    Put(0,0,F(25)+" (cc/min @ 3 bar)",header);
                    Put(1,0,profile.Flow,TableShade(profile.Flow,profile.Flow,profile.Flow));
                    grid.Height=51;continue;
                }
                bool hasPressure=curve.Y.Length>1 || curve.Y[0]!=0;
                grid.Redim(curve.Y.Length+1,curve.X.Length+1);
                grid.Columns[0].Width=130;grid.Rows[0].Height=23;
                Put(0,0,(hasPressure?prefs["pressureUnit"]+" / ":"")+(id==25?prefs["pressureUnit"]:id==35?"V":"ms"),header);
                int width=FrameworkApi.Clamp(512/curve.X.Length,65,112);
                for(int i=0;i<curve.X.Length;i++){
                    grid.Columns[i+1].Width=width;
                    Put(0,i+1,id==25?pressure(curve.X[i]):curve.X[i].ToString(),header);
                }
                var lo=curve.Values.Min();var hi=curve.Values.Max();
                for(int r=0;r<curve.Y.Length;r++){
                    grid.Rows[r+1].Height=23;
                    Put(r+1,0,hasPressure?pressure(curve.Y[r]):id==25?"cc/min":"ms",header);
                    for(int i=0;i<curve.X.Length;i++){
                        var value=curve.Values[r*curve.X.Length+i];
                        Put(r+1,i+1,value,TableShade(value,lo,hi));
                    }
                }
                grid.Height=30+23*curve.Y.Length+
                    (130+width*curve.X.Length>640?SystemInformation.HorizontalScrollBarHeight:0);
                grid.AccessibleName=F(id);
            }
        }
        bool filtering=false;
        void Filter(string query)
        {
            filtering=true;
            try{
                injector.BeginUpdate();
                injector.Items.Clear();
                string compact(string s)=>string.Concat(s.Where(char.IsLetterOrDigit));
                var token=compact(query);
                injector.Items.AddRange(names.Where(n=>compact(n).Contains(token,StringComparison.OrdinalIgnoreCase)).ToArray());
                injector.Text=query;
                injector.SelectionStart=query.Length;
                injector.SelectionLength=0;
            }finally{injector.EndUpdate();filtering=false;}
        }
        void Restore(){
            Filter("");
            injector.SelectedItem=profile?.Name??names[0];
        }
        injector.TextUpdate+=(_,_)=>{
            if(filtering)return;
            var query=injector.Text;
            Filter(query);
            injector.DroppedDown=injector.Items.Count>0;
            Cursor.Current=Cursors.Default;
            injector.SelectionStart=query.Length;injector.SelectionLength=0;
        };
        injector.SelectedIndexChanged+=(_,_)=>{
            if(filtering || injector.SelectedItem is not string item)return;
            var selected=catalog.FirstOrDefault(p=>p.Name==item);
            if(selected==profile)return;
            if(profile!=null)data.Remove(prefix+profile.Name);
            profile=selected;
            if(profile!=null)data[prefix+profile.Name]=1;
            RenderProfile();Arrange();Save();
        };
        injector.Leave+=(_,_)=>Restore();
        injector.DropDownClosed+=(_,_)=>{
            if(!filtering && injector.IsHandleCreated)injector.BeginInvoke(new Action(()=>{
                if(!injector.IsDisposed && !injector.DroppedDown && injector.SelectedIndex>=0)Restore();
            }));
        };
        injector.KeyDown+=(_,e)=>{
            if(e.KeyCode==Keys.Escape){Restore();e.SuppressKeyPress=true;}
            if(e.KeyCode==Keys.Enter && injector.Items.Count==1){
                injector.SelectedIndex=0;injector.DroppedDown=false;Restore();e.SuppressKeyPress=true;
            }
        };
        Pick(16,[toggle[0]],136,true);
        foreach(int countId in new[]{18,19})
            Pick(countId,Enumerable.Range(1,16).Select(n=>n+" "+F(n==1?68:69)+" "+F(countId==18?70:71)).ToArray(),188);
        Group(20);
        Display(25);manualOnly=true;
        var flow=Pick(21,[F(22),F(23),F(24)],385);
        Row(25,Number("inj25",secondary?1690:819,2),F(73),()=>flow.SelectedIndex==0);
        Line("flowV","cc/min",oldFlow?new decimal[5]:[1000,1100,1200,1300,1400,1500],2,()=>flow.SelectedIndex==1);
        Line("flowT","cc/min",oldFlow?new decimal[5]:[1000,1100,1200,1300,1400,1500],2,()=>flow.SelectedIndex==2);
        Line("flowP","kPa",oldFlow?[100,200,300,400,500]:[300,400,500,600,700,800],1,()=>flow.SelectedIndex!=0,true,0,true);
        FrameRows(3,F(25),"cc/min");
        manualOnly=false;
        var tracking=Pick(26,[F(72),F(28),F(29)+" 1",F(29)+" 2"],385);
        Row(30,Number("inj30",300,1,0,5000,true),prefs["pressureUnit"],()=>tracking.SelectedIndex<2);
        Group(31);
        Display(35);manualOnly=true;
        var method=Pick(32,[F(33),F(34)],310);
        Line("deadMs",F(35)+" (ms)",secondary ? [1.63m,1.30m,1.03m,0.91m,0.80m,0.71m]:oldDead?new decimal[5]:[2.68m,1.83m,1.39m,1.14m,0.98m,0.83m],2,()=>method.SelectedIndex==0);
        decimal[][] times=[[2.68m,2.31m,1.94m,1.57m,1.2m,0.83m],[3.002m,2.588m,2.173m,1.759m,1.344m,0.93m],[3.323m,2.864m,2.405m,1.947m,1.488m,1.029m],[3.645m,3.142m,2.639m,2.135m,1.632m,1.129m],[3.966m,3.418m,2.871m,2.323m,1.776m,1.228m],[4.288m,3.696m,3.104m,2.512m,1.92m,1.328m]];
        for(int j=1;j<=(oldDead?5:6);j++){
            int kpa=(oldDead?j:j+2)*100;
            string PressureLabel()=>(kpa*prefs.PressureFactor).ToString("0.###")+" "+prefs["pressureUnit"]+" (ms)";
            Line("deadP"+j+"_",PressureLabel(),secondary ? [1.1m,1.1m,1.1m,1.1m,1.1m]:oldDead?new decimal[5]:times[j-1],3,()=>method.SelectedIndex==1);
            var label=groups[^1].rows[^1].fields[0];
            units.Add(()=>label.Text=PressureLabel());
        }
        Line("deadV",F(50)+" (V)",oldDead?[8,10,12,14,16]:[8,10,12,14,16,18],2,()=>!secondary || method.SelectedIndex==0,true);
        if(secondary)Line("stageVolts",F(50)+" (V)",[8,10,12,14,16],2,()=>method.SelectedIndex==1,true);
        FrameRows((oldDead?5:6)+(secondary?3:2),F(35),F(35)+" (ms)");
        manualOnly=false;Group(36);Display(36);manualOnly=true;
        var pulse=Pick(36,[F(51),F(52)]);
        Line("pulseY",F(36)+" (ms)",oldPulse?new decimal[5]:[0m,0.291m,0.239m,0.193m,0.151m,0.116m,0.086m,0.063m,0.044m,0.03m,0.02m,0.013m,0.009m,0.007m,0.006m,0.006m,0.006m,0.007m,0.007m,0.007m,0.007m,0.006m,0.005m,0.003m,0.002m,0.001m,0m,0m,0m],3,()=>pulse.SelectedIndex==1,false,-100);
        Line("pulseX","ms",oldPulse?[0,1,2,3,4]:[0m,0.125m,0.25m,0.375m,0.5m,0.625m,0.75m,0.875m,1m,1.125m,1.25m,1.375m,1.5m,1.625m,1.75m,1.875m,2m,2.125m,2.25m,2.375m,2.5m,2.625m,2.75m,2.875m,3m,3.125m,3.25m,3.375m,3.5m],3,()=>pulse.SelectedIndex==1,true);
        var pulseBox=new TableFrame{Name="pulseBox",Left=12};
        var pulseValues=curves["pulseY"];var pulseTimes=curves["pulseX"];
        var lang=language.Attribute("id")!.Value;
        var legend=Caption(lang switch{"pt"=>"Tempo adicional","de"=>"Zusatzzeit",_=>"Added time"},12,0,180,18);
        legend.AutoSize=true;
        var pulseUnit=Caption("(ms)",0,13,200,20);
        var pulseAxis=Caption(lang switch{
            "pt"=>secondary?"Impulso efetivo secundário (ms)":"Impulso efetivo primário (ms)",
            "de"=>secondary?"Effektive Impulsdauer sekundär (ms)":"Effektive Impulsdauer primär (ms)",
            _=>secondary?"Fuel pulse effective secondary (ms)":"Fuel pulse effective primary (ms)"},0,0,300,20);
        pulseUnit.TextAlign=pulseAxis.TextAlign=ContentAlignment.MiddleCenter;
        var pulseHelp=Caption("?",9,15,16,20);pulseHelp.ForeColor=Color.DeepSkyBlue;
        BindHelp(pulseHelp,secondary?HelpTopic.Secondary:HelpTopic.Injection);
        pulseBox.Controls.AddRange([legend,pulseUnit,pulseAxis,pulseHelp]);
        var pulseFont=new Font(pulseTimes[0].Font.FontFamily,8f);
        pulseBox.Disposed+=(_,_)=>pulseFont.Dispose();
        foreach(var n in pulseValues.Concat(pulseTimes)){
            n.Font=pulseFont;
            if(secondary)n.Name="sec_"+n.Name;
            pulseBox.Controls.Add(n);
        }
        var pulseBands=new List<MatrixCanvas>();
        int lastColumns=0;
        fitPulse=width=>{
            const int start=26;
            int available=width-start-10;
            int minimum=TextRenderer.MeasureText("0.000",pulseTimes[0].Font,new Size(int.MaxValue,int.MaxValue),TextFormatFlags.NoPadding|TextFormatFlags.SingleLine).Width+14;
            int count=pulseTimes.Length;
            int bands=(int)Math.Ceiling(count/(double)Math.Max(1,available/minimum));
            int columns=(count+bands-1)/bands;
            int cellWidth=Math.Min(66,available/columns);
            int h=Math.Max(23,pulseTimes[0].PreferredHeight);
            pulseBox.SuspendLayout();
            if(lastColumns!=columns){
                foreach(var old in pulseBands)old.Dispose();
                pulseBands.Clear();
                lastColumns=columns;
            }
            for(int i=0;i<count;i++){
                int x=start+i%columns*cellWidth,y=34+i/columns*(2*h+6);
                pulseValues[i].SetBounds(x,y,cellWidth,h);
                pulseTimes[i].SetBounds(x,y+h,cellWidth,h);
            }
            pulseUnit.Left=pulseAxis.Left=start;
            pulseUnit.Width=pulseAxis.Width=columns*cellWidth;
            pulseAxis.Top=pulseTimes[^1].Bottom+1;
            pulseBox.Size=new Size(width,pulseAxis.Bottom+7);
            if(pulseBands.Count==0){
                foreach(var row in pulseValues.Chunk(columns)){
                    var band=MatrixCanvas.AddBand(pulseBox,row);
                    pulseBands.Add(band);
                    band.Visible=true;
                }
            }else foreach(var band in pulseBands)band.SetBandBounds();
            pulseBox.ResumeLayout();pulseBox.Invalidate();
        };
        Add([pulseBox],()=>pulse.SelectedIndex==1);
        manualOnly=false;
        if(!secondary){
        manualOnly=false;Group(37);Display(37);manualOnly=true;
        var minimum=Pick(37,[F(51),F(52)]);
        Line("minMs","ms",new decimal[customMin?5:1],3,()=>minimum.SelectedIndex==1);
        Line("minV",F(50)+" (V)",[8,10,12,14,16],1,()=>customMin && minimum.SelectedIndex==1,true);
        FrameRows(2,F(37),"(ms)");
        manualOnly=false;
        Group(38);
        Pick(39,["° BTDC","° ATDC"]);Pick(40,[F(41),F(42)]);
        Group(43);
        Line("angleY","°",new decimal[oldAngles?5:8],1,null,false,-720);
        Line("angleR","RPM",oldAngles?[1000,2000,4000,6000,8000]:[1000,2000,3000,4000,5000,6000,7000,8000],0,null,true);
        FrameRows(2,F(43),"°");
        }else{
            foreach(var section in groups)
                foreach(Control field in section.box.Controls)
                    if(field.Name.Length>0 && !field.Name.StartsWith("topicHelp"))field.Name="sec_"+field.Name;
        }
        foreach(var (key,row) in curves){
            if(row[0].ContextMenuStrip!=null)continue;
            string source=key switch{
                "flowV" or "flowT"=>"flowP","pulseY"=>"pulseX","angleY"=>"angleR",
                "minMs"=>"minV","deadMs"=>"deadV",_=>secondary?"stageVolts":"deadV"
            };
            EditRow(row,false,curves.GetValueOrDefault(source));
        }
        foreach(var bind in bindAxes)bind();
        AttachAxes(pulseBox,secondary?"secondaryPulse":"primaryPulse",
            ()=>Snapshot(pulseValues,pulseTimes,pulseAxis.Text,"ms"),new Rectangle(3,34,23,23),
            Arrange,pulseValues.Concat(pulseTimes).Select(n=>n.ContextMenuStrip));
        RenderProfile();
        PreferencesChanged+=()=>{syncing=true;try{foreach(var sync in units)sync();RenderProfile();Arrange();}finally{syncing=false;}};
        void FitWidth(){if(arrangedWidth!=LayoutWidth())Arrange();}
        page.ClientSizeChanged+=(_,_)=>FitWidth();
        page.VisibleChanged+=(_,_)=>{
            // Settings, units and resize already trigger layout. Do not rebuild
            // an unchanged injection page when returning to the same viewport.
            if(page.Visible)FitWidth();
        };
        if(!secondary && file!=null && scroll.Enabled)
            menuChanged=BindSettingsSync(6,page,scroll,status,file,data);
        Arrange();return page;
    }
}
