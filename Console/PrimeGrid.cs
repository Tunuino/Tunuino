using System.Globalization;
namespace Tunuino;
internal sealed partial class StartWindow
{
    private void PrimeGrid(Panel host,Dictionary<string,decimal> data,Action save,Label? iatAxis=null,bool acceleration=false,bool baro=false,bool frequency=false)
    {
        bool iat=iatAxis!=null;
        string prefix=frequency?"lcFreq":baro?"baro":acceleration?"accClt":iat?"iat":"prime",key=frequency?"lcFreq":baro?"baro":acceleration?"accClt":iat?"iat":"wu18";
        decimal minimum=frequency?1:baro?-90:iat?-100:0,maximum=frequency?20:baro?50:1000;
        decimal axisMin=frequency?0:baro?20:-40,axisMax=frequency?18000:baro?120:200;
        bool fahrenheit=!frequency&&!baro&&iat&&prefs["tempUnit"]=="Fahrenheit";
        decimal Display(decimal c)=>fahrenheit?Math.Round(c*1.8m+32,1):c;
        decimal Celsius(decimal t)=>fahrenheit?Math.Round((t-32)/1.8m,1):t;
        string Unit()=>frequency?"rpm":baro?"kPa":fahrenheit?"°F":"°C";
        var grid=new DataGridView{Name=prefix+"Grid",Left=58,Top=iat?34:38,Width=608,Height=68,
            RowHeadersVisible=false,ColumnHeadersVisible=false,AllowUserToAddRows=false,AllowUserToDeleteRows=false,
            AllowUserToResizeRows=false,AllowUserToResizeColumns=false,MultiSelect=true,SelectionMode=DataGridViewSelectionMode.CellSelect,
            ScrollBars=ScrollBars.Horizontal,BackgroundColor=host.BackColor,BorderStyle=BorderStyle.None,
            EditMode=DataGridViewEditMode.EditOnKeystrokeOrF2,DefaultCellStyle=new DataGridViewCellStyle{
                ForeColor=Color.Black,BackColor=Color.WhiteSmoke,Alignment=DataGridViewContentAlignment.MiddleCenter,Format=frequency?"F0":"F1"}};
        host.Controls.Add(grid);
        var x=new List<decimal>();var v=new List<decimal>();var locked=new List<bool>();
        decimal[] dx=[-30,-10,5,20,40,55,75,90],dv=[120,110,100,80,60,30,20,10];
        if(frequency){dx=[1000,2000,3000,4000,5000,6000];dv=[3,4,5,6,6,6];}else if(baro){
            dx=[60,68.2m,76.5m,84.8m,93.1m,101.4m,108.2m,115.1m];
            dv=[-40.8m,-32.7m,-24.5m,-16.3m,-8.2m,0,6.7m,13.4m];
        }else if(acceleration){
            dx=[-40,-20,0,20,40,60,80,100];
            dv=[120,120,100,80,60,40,0,0];
        }else if(iat){
            dx=[-40,-20,0,20,40,50,60,70,80,90,100,110];
            dv=[12,8.7m,5.3m,2,0,-1,-2.2m,-3.3m,-4.5m,-5.7m,-6.8m,-8];
        }
        int count=frequency?6:baro?8:(int)FrameworkApi.Clamp(data.GetValueOrDefault(prefix+"Count",dx.Length),1,64);
        for(int i=0;i<count;i++){
            x.Add(data.GetValueOrDefault(key+"x"+i,i<dx.Length?dx[i]:i+90));
            v.Add(data.GetValueOrDefault(key+"v"+i,i<dv.Length?dv[i]:0));
            locked.Add(!frequency&&!baro&&data.GetValueOrDefault(prefix+"Lock"+i)==1);
        }
        bool Valid(decimal[] a)=>a.Length==x.Count && a.All(t=>t>=axisMin && t<=axisMax) && a.Zip(a.Skip(1)).All(p=>p.First<p.Second);
        void Warn()=>MessageBox.Show(this,L("fi45"),frequency?"Controller frequency":baro?"Baro Trim":acceleration?"Enrichment Correction":iat?"IAT Trim":L("wu18"));
        if(!Valid(x.ToArray()) || v.Any(t=>t<minimum||t>maximum)){host.Enabled=false;host.Controls.Add(Caption(L("revError"),10,10,500,24));return;}
        bool loading=false;
        void Sync(bool persist=true){
            loading=true;
            if(grid.ColumnCount!=x.Count){
                grid.ColumnCount=x.Count;grid.RowCount=2;
                foreach(DataGridViewColumn col in grid.Columns){col.Width=iat?50:75;col.SortMode=DataGridViewColumnSortMode.NotSortable;}
                foreach(DataGridViewRow row in grid.Rows)row.Height=24;
            }
            data[prefix+"Count"]=x.Count;
            for(int i=0;i<x.Count;i++){
                var cell=grid[i,0];cell.Value=data[key+"v"+i]=v[i];data[key+"x"+i]=x[i];grid[i,1].Value=Display(x[i]);
                cell.ReadOnly=locked[i];data[prefix+"Lock"+i]=locked[i]?1:0;
                cell.Style.BackColor=TableShade(v[i],v.Min(),v.Max());
                cell.Style.ForeColor=locked[i]?Color.DarkRed:Color.Black;
                cell.ToolTipText=locked[i]?"Locked":"";
            }
            loading=false;if(persist)save();
        }
        if(iatAxis!=null){
            string caption=iatAxis.Text;
            void UpdateUnits(){
                fahrenheit=!frequency&&!baro&&prefs["tempUnit"]=="Fahrenheit";
                iatAxis.Text=caption+" ("+Unit()+")";
                Sync(false);
            }
            PreferencesChanged+=UpdateUnits;
            UpdateUnits();
        }else Sync(false);
        bool Parse(string? s,out decimal d)=>decimal.TryParse(s?.Replace(',','.'),NumberStyles.AllowDecimalPoint|NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out d);
        decimal Round(decimal d)=>Math.Round(d,frequency?0:1);
        grid.CellValidating+=(_,e)=>{
            if(loading||!grid.IsCurrentCellInEditMode)return;
            bool ok=Parse(e.FormattedValue?.ToString(),out var n);
            var axis=x.ToArray();axis[e.ColumnIndex]=Celsius(n);
            e.Cancel=!ok||Round(n)!=n||(e.RowIndex==1?!Valid(axis):n<minimum||n>maximum);
            grid[e.ColumnIndex,e.RowIndex].ErrorText=e.Cancel?"Invalid value (Esc)":"";
        };
        grid.CellEndEdit+=(_,e)=>{
            var cell=grid[e.ColumnIndex,e.RowIndex];cell.ErrorText="";
            if(!loading && Parse(cell.Value?.ToString(),out var n)){
                if(e.RowIndex==1)x[e.ColumnIndex]=Celsius(n);else v[e.ColumnIndex]=n;Sync();
            }
        };
        decimal? Ask(string title,decimal initial,decimal min=-10000,decimal max=10000,int digits=1){
            using var dialog=new Form{Text=title,StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,
                MinimizeBox=false,MaximizeBox=false,ClientSize=new Size(300,88)};
            var field=new NumericUpDown{Left=12,Top=10,Width=276,Minimum=min,Maximum=max,DecimalPlaces=digits,Value=initial};
            var ok=new Button{Text="OK",Left=126,Top=48,DialogResult=DialogResult.OK};
            var cancel=new Button{Text="Cancel",Left=208,Top=48,DialogResult=DialogResult.Cancel};
            dialog.Controls.AddRange([field,ok,cancel]);dialog.AcceptButton=ok;dialog.CancelButton=cancel;
            UsePlainNumbers(field);field.Select(0,field.Text.Length);return dialog.ShowDialog(this)==DialogResult.OK?field.Value:null;
        }
        bool step=!frequency&&!baro&&data.GetValueOrDefault(prefix+"Step")==1;
        decimal At(decimal t){
            int i=x.FindIndex(a=>a>=t);
            if(i<0)return v[^1];if(i==0||x[i]==t)return v[i];
            return step?v[i-1]:Round(v[i-1]+(v[i]-v[i-1])*(t-x[i-1])/(x[i]-x[i-1]));
        }
        int[] Selection()=>grid.SelectedCells.Cast<DataGridViewCell>().Where(c=>c.RowIndex==0).Select(c=>c.ColumnIndex).Order().ToArray();
        void Apply(Func<int,decimal> transform){
            var next=Selection().Where(i=>!locked[i]).Select(i=>(i,n:Round(transform(i)))).ToArray();
            if(next.Any(p=>p.n<minimum||p.n>maximum)){MessageBox.Show(this,$"{minimum} – {maximum} %");return;}
            foreach(var p in next)v[p.i]=p.n;Sync();
        }
        void Interpolate(){
            var ids=Selection();if(ids.Length<3)return;int a=ids[0],b=ids[^1];
            Apply(i=>v[a]+(v[b]-v[a])*(x[i]-x[a])/(x[b]-x[a]));
        }
        void Smooth()=>Apply(i=>i==0||i==v.Count-1?v[i]:v[i]/2+v[i-1]/4+v[i+1]/4);
        var cells=new ContextMenuStrip();var axisMenu=new ContextMenuStrip();
        grid.Disposed+=(_,_)=>{cells.Dispose();axisMenu.Dispose();};
        int pos=0;
        ToolStripMenuItem Item(ToolStripItemCollection items,string name,Action? action=null){
            var m=new ToolStripMenuItem(name){Enabled=action!=null};
            if(action!=null)m.Click+=(_,_)=>action();items.Add(m);return m;
        }
        void Import(bool axis,bool file){
            try{
                string raw;
                if(file){
                    using var open=new OpenFileDialog{Filter="CSV / TSV / TXT|*.csv;*.tsv;*.txt"};
                    if(open.ShowDialog(this)!=DialogResult.OK)return;raw=File.ReadAllText(open.FileName);
                }else raw=Clipboard.GetText();
                var parts=raw.Trim().Split(new[]{' ','\t','\n','\r',';'},StringSplitOptions.RemoveEmptyEntries);
                if(parts.Length==1 && x.Count>1)parts=parts[0].Split(',');
                var a=new decimal[parts.Length];
                if(a.Length!=x.Count)throw new FormatException();
                for(int i=0;i<a.Length;i++)if(!Parse(parts[i],out a[i])||Round(a[i])!=a[i])throw new FormatException();
                if(axis){a=a.Select(Celsius).ToArray();if(!Valid(a)){Warn();return;}x=a.ToList();}
                else{if(a.Any(t=>t<minimum||t>maximum))throw new FormatException();for(int i=0;i<v.Count;i++)if(!locked[i])v[i]=a[i];}
                Sync();
            }catch(Exception e) when(e is IOException or UnauthorizedAccessException or FormatException or System.Runtime.InteropServices.ExternalException){MessageBox.Show(this,$"Expected {x.Count} numeric values.");}
        }
        void Common(ToolStripItemCollection items){
            var sub=Item(items,"Copy/Import axis",()=>{}).DropDownItems;
            Item(sub,"Copy axis",()=>{try{Clipboard.SetText(string.Join("\t",x.Select(Display)));}catch(System.Runtime.InteropServices.ExternalException e){MessageBox.Show(this,e.Message);}});
            Item(sub,"Import axis",()=>Import(true,false));
        }
        if(baro||frequency){
            host.Controls.Add(new Label{Name=prefix+"Corner",BackColor=Color.WhiteSmoke,Bounds=new Rectangle(9,grid.Top,49,48)});
            var horizontal=Item(cells.Items,"Interpolate horizontal ('H')",Interpolate);
            Item(cells.Items,"Load from file...",()=>Import(false,true));
            cells.Opening+=(_,_)=>horizontal.Enabled=Selection().Length>=3;
            Item(axisMenu.Items,"Edit...",()=>{if(Ask(Unit(),Display(x[pos]),axisMin,Display(axisMax),frequency?0:1) is decimal t){t=Celsius(t);var a=x.ToArray();a[pos]=t;if(!Valid(a)){Warn();return;}x[pos]=t;Sync();}});
            Item(axisMenu.Items,"Rescale axis...",()=>{
                if(ScaleChannel(frequency?"RPM":"Baro pressure (kPa)",count,[axisMin,axisMax],true) is not {} points)return;
                var scaled=points.Select(Round).ToList();
                if(!Valid(scaled.ToArray())){Warn();return;}
                v=scaled.Select(At).ToList();x=scaled;Sync();
            });
            for(int j=0;j<count;j++){
                grid[j,0].ContextMenuStrip=cells;
                grid[j,1].ContextMenuStrip=axisMenu;
            }
            grid.CellMouseDown+=(_,e)=>{
                if(e.Button!=MouseButtons.Right||e.ColumnIndex<0||e.RowIndex<0)return;
                pos=e.ColumnIndex;var target=grid[pos,e.RowIndex];
                if(!target.Selected){grid.ClearSelection();grid.CurrentCell=target;target.Selected=true;}
            };
            grid.KeyDown+=(_,e)=>{
                if(e.KeyCode==Keys.H&&e.Modifiers==Keys.None&&!grid.IsCurrentCellInEditMode){
                    Interpolate();e.SuppressKeyPress=true;
                }
            };
            return;
        }
        var c=cells.Items;
        Item(c,"Change value",()=>{if(Ask("Change value",v[pos],minimum,maximum) is decimal n)Apply(i=>n);});
        Item(c,"Add/Subtract value",()=>{if(Ask("Add/Subtract value",0) is decimal n)Apply(i=>v[i]+n);});
        Item(c,"Add/Subtract %",()=>{if(Ask("Add/Subtract %",0) is decimal n)Apply(i=>v[i]*(1+n/100));});
        var locker=Item(c,"Lock cells",()=>{bool state=!locked[pos];foreach(int i in Selection())locked[i]=state;Sync();});
        Common(c);
        var interp=Item(c,"Interpolate horizontal ('H')",Interpolate);
        Item(c,"Smooth ('S')",Smooth);Item(c,"Value trace line");
        var modes=Item(c,"Table interpolation mode",()=>{}).DropDownItems;
        var linear=Item(modes,"Linear",()=>{step=false;data[prefix+"Step"]=0;Sync();});
        var steps=Item(modes,"Step",()=>{step=true;data[prefix+"Step"]=1;Sync();});
        Item(c,"Load from file...",()=>Import(false,true));Item(c,"4D Axis");Item(c,"Clear and disable table");Item(c,"Convert to RT value (clears table)");
        cells.Opening+=(_,_)=>{locker.Checked=locked[pos];interp.Enabled=Selection().Length>=3;linear.Checked=!step;steps.Checked=step;};
        var ac=axisMenu.Items;
        Item(ac,"Edit...",()=>{if(Ask(Unit(),Display(x[pos]),axisMin,Display(axisMax)) is decimal t){t=Celsius(t);var a=x.ToArray();a[pos]=t;if(!Valid(a)){Warn();return;}x[pos]=t;Sync();}});
        var scale=Item(ac,"Rescale axis...",()=>{
            if(Ask("Minimum "+Unit(),Display(x[0]),axisMin,Display(axisMax)) is not decimal lo || Ask("Maximum "+Unit(),Display(x[^1]),axisMin,Display(axisMax)) is not decimal hi ||
               Ask("Columns",x.Count,2,64,0) is not decimal size)return;
            lo=Celsius(lo);hi=Celsius(hi);
            var a=Enumerable.Range(0,(int)size).Select(i=>Round(lo+(hi-lo)*i/(size-1))).ToList();
            if(a.Zip(a.Skip(1)).Any(p=>p.First>=p.Second)){Warn();return;}
            v=a.Select(At).ToList();x=a;locked=a.Select(_=>false).ToList();Sync();
        });
        void Remove(int i){x.RemoveAt(i);v.RemoveAt(i);locked.RemoveAt(i);Sync();}
        var remove=Item(ac,"Remove column/row",()=>Remove(pos));
        var drop=Item(ac,"Remove axis",()=>{
            if(MessageBox.Show(this,"Keep only the selected column?","Remove axis",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
            x=[x[pos]];v=[v[pos]];locked=[false];Sync();
        });
        void Insert(int i){
            decimal t=i==0?x[0]-1:i==x.Count?x[^1]+1:Round((x[i-1]+x[i])/2);
            if(t<axisMin||t>axisMax||x.Contains(t)){Warn();return;}
            v.Insert(i,At(t));x.Insert(i,t);locked.Insert(i,false);Sync();
        }
        var before=Item(ac,"Insert column/row before",()=>Insert(pos));
        var after=Item(ac,"Insert column/row after",()=>Insert(pos+1));
        Common(ac);Item(ac,"Change axis source...");Item(ac,"4D Axis");
        axisMenu.Opening+=(_,_)=>{
            remove.Enabled=x.Count>1&&!locked[pos];drop.Enabled=x.Count>1&&!locked.Contains(true);
            scale.Enabled=!locked.Contains(true);before.Enabled=after.Enabled=x.Count<64;
        };
        grid.CellMouseDown+=(_,e)=>{
            if(e.Button!=MouseButtons.Right||e.ColumnIndex<0||e.RowIndex<0||!grid.EndEdit())return;
            pos=e.ColumnIndex;var target=grid[pos,e.RowIndex];
            if(!target.Selected){grid.ClearSelection();grid.CurrentCell=target;target.Selected=true;}
            (e.RowIndex==0?cells:axisMenu).Show(Cursor.Position);
        };
        AttachAxes((TableFrame)host,prefix,()=>new AxisMap{
            X=iatAxis?.Text??L("wu25"),Columns=x.Select(Display).ToArray(),Rows=[0],
            Values=[v.ToArray()],Locked=locked.ToArray(),Min=minimum,Max=maximum,Digits=1,Unit="%"
        },new Rectangle(9,grid.Top,49,24),()=>{},[cells,axisMenu]);
        grid.KeyDown+=(_,e)=>{
            if(e.Modifiers!=Keys.None||grid.IsCurrentCellInEditMode)return;
            if(e.KeyCode==Keys.H)Interpolate();else if(e.KeyCode==Keys.S)Smooth();else return;
            e.SuppressKeyPress=true;
        };
    }
}