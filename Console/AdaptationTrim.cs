using System.Globalization;
namespace Tunuino;
internal sealed partial class StartWindow
{
    private Action BuildAdaptationTrim(TableFrame frame,Dictionary<string,decimal> data,Action save,Action invalid){
        int nx=(int)data.GetValueOrDefault("trimWidth",6),ny=(int)data.GetValueOrDefault("trimHeight",6);
        if(nx is <2 or >6||ny is <2 or >6){invalid();return ()=>{};}
        decimal[] Load(string key,int length,int step)=>Enumerable.Range(0,length).Select(i=>data.GetValueOrDefault(key+i,(i+1)*step)).ToArray();
        var x=Load("trimX",nx,1000);var y=Load("trimY",ny,20);
        var values=Load("trimZ",nx*ny,0);
        if(!AxisMap.Ordered(x)||!AxisMap.Ordered(y)||values.Any(n=>n< -100||n>100)){invalid();return ()=>{};}
        bool nearest=data.GetValueOrDefault("trimNearest")==1;
        string X()=>ChannelGroups.Keys.ElementAtOrDefault((int)data.GetValueOrDefault("trimSourceX",-1))??"RPM";
        string Y()=>ChannelGroups.Keys.ElementAtOrDefault((int)data.GetValueOrDefault("trimSourceY",-1))??"MAP (kPa)";
        var grid=new DataGridView{Name="faTrim",Left=31,Top=39,Width=480,Height=165,RowHeadersVisible=false,ColumnHeadersVisible=false,
            AllowUserToAddRows=false,AllowUserToDeleteRows=false,AllowUserToResizeColumns=false,AllowUserToResizeRows=false,
            SelectionMode=DataGridViewSelectionMode.CellSelect,MultiSelect=true,BackgroundColor=frame.BackColor,BorderStyle=BorderStyle.None,
            DefaultCellStyle=new DataGridViewCellStyle{Alignment=DataGridViewContentAlignment.MiddleCenter,ForeColor=Color.Black,BackColor=Color.WhiteSmoke}};
        var bottom=Caption("",36,204,440,20);bottom.TextAlign=ContentAlignment.MiddleCenter;
        var title=Caption("Fuel trim %",36,16,440,20);title.TextAlign=ContentAlignment.MiddleCenter;
        frame.Controls.AddRange([grid,bottom,title]);
        frame.Paint+=(_,e)=>{var state=e.Graphics.Save();e.Graphics.TranslateTransform(8,201);e.Graphics.RotateTransform(-90);
            e.Graphics.DrawString(Y(),Font,Brushes.White,0,0);e.Graphics.Restore(state);};
        var menu=new ContextMenuStrip();var axis=new ContextMenuStrip();
        grid.Disposed+=(_,_)=>{menu.Dispose();axis.Dispose();};
        bool loading=false,horizontal=false;
        int pos=0;
        void Sync(bool persist=true){
            loading=true;
            grid.ColumnCount=nx+1;grid.RowCount=ny+1;
            foreach(DataGridViewColumn col in grid.Columns){col.Width=col.Index==0?68:63;col.SortMode=DataGridViewColumnSortMode.NotSortable;}
            foreach(DataGridViewRow row in grid.Rows)row.Height=23;
            decimal lo=values.Min(),hi=values.Max();
            for(int j=0;j<=ny;j++)for(int i=0;i<=nx;i++){
                var cell=grid[i,j];
                bool corner=i==0&&j==ny,body=i>0&&j<ny;
                cell.ReadOnly=corner;cell.ContextMenuStrip=corner?null:body?menu:axis;
                cell.Style.Format=body?"F3":j==ny&&X()=="RPM"?"F0":"F1";
                cell.Value=corner?null:body?values[j*nx+i-1]:i==0?y[ny-1-j]:x[i-1];
                cell.Style.BackColor=body?TableShade(values[j*nx+i-1],lo,hi):Color.FromArgb(233,237,245);
            }
            grid.Width=68+nx*63+2;grid.Height=(ny+1)*23+2;
            bottom.Top=grid.Bottom;bottom.Text=X()=="RPM"?"RPM (rpm)":X();bottom.Left=title.Left=grid.Left+68;bottom.Width=title.Width=nx*63;
            frame.Invalidate();loading=false;
            if(!persist)return;
            data["trimWidth"]=nx;data["trimHeight"]=ny;data["trimNearest"]=nearest?1:0;
            void Store(string key,decimal[] a){for(int i=0;i<a.Length;i++)data[key+i]=a[i];}
            Store("trimX",x);Store("trimY",y);Store("trimZ",values);save();
        }
        bool Parse(string? t,out decimal n)=>decimal.TryParse(t?.Replace(',','.'),NumberStyles.Float,CultureInfo.InvariantCulture,out n);
        bool Valid(decimal v)=>v>=-100&&v<=100;
        grid.CellValidating+=(_,e)=>{
            int i=e.ColumnIndex,j=e.RowIndex;
            if(loading||!grid.IsCurrentCellInEditMode||i<0||j<0||i==0&&j==ny)return;
            if(!Parse(e.FormattedValue?.ToString(),out var n)){e.Cancel=true;return;}
            if(i==0||j==ny){
                var a=(i==0?y:x).ToArray();a[i==0?ny-1-j:i-1]=n;e.Cancel=!AxisMap.Ordered(a);
            }else e.Cancel=!Valid(n);
        };
        grid.CellEndEdit+=(_,e)=>{
            int i=e.ColumnIndex,j=e.RowIndex;
            if(loading||i<0||j<0||!Parse(grid[i,j].Value?.ToString(),out var n))return;
            if(i==0)y[ny-1-j]=n;else if(j==ny)x[i-1]=n;else values[j*nx+i-1]=Math.Round(n,3);
            Sync();
        };
        grid.CellMouseDown+=(_,e)=>{
            if(e.Button!=MouseButtons.Right||e.RowIndex<0||e.ColumnIndex<0)return;
            var target=grid[e.ColumnIndex,e.RowIndex];
            horizontal=e.RowIndex==ny;pos=horizontal?e.ColumnIndex-1:ny-1-e.RowIndex;
            if(!target.Selected){grid.ClearSelection();grid.CurrentCell=target;target.Selected=true;}
        };
        int[] Selected()=>grid.SelectedCells.Cast<DataGridViewCell>().Where(c=>c.ColumnIndex>0&&c.RowIndex<ny)
            .Select(c=>c.RowIndex*nx+c.ColumnIndex-1).Order().ToArray();
        void Modify(Func<int,decimal> fn){
            var next=values.ToArray();
            foreach(int i in Selected())next[i]=Math.Round(fn(i),3);
            if(!next.All(Valid)){MessageBox.Show(this,L("fi45"));return;}
            values=next;Sync();
        }
        bool CanMix(int[] ids,bool across,bool down){
            if(ids.Length<3)return false;
            if(across&&down){
                int w=ids.Max(i=>i%nx)-ids.Min(i=>i%nx)+1,d=ids.Max()/nx-ids.Min()/nx+1;
                return w>=2&&d>=2&&ids.Length==w*d;
            }
            return ids.GroupBy(i=>across?i/nx:i%nx).Any(g=>g.Count()>=3);
        }
        void Interpolate(bool across,bool down){
            var ids=Selected();if(!CanMix(ids,across,down))return;
            int l=ids.Min(i=>i%nx),r=ids.Max(i=>i%nx),t=ids.Min()/nx,b=ids.Max()/nx;
            decimal Mix(decimal a,decimal z,decimal ratio)=>a+(z-a)*ratio;
            Modify(i=>{
                int j=i/nx,k=i%nx;
                if(across!=down){
                    var line=ids.Where(p=>across?p/nx==j:p%nx==k).ToArray();
                    if(line.Length<3)return values[i];
                    decimal At(int p)=>across?x[p%nx]:y[ny-1-p/nx];
                    return Mix(values[line[0]],values[line[^1]],(At(i)-At(line[0]))/(At(line[^1])-At(line[0])));
                }
                decimal Row(int row)=>!across||l==r?values[row*nx+k]:Mix(values[row*nx+l],values[row*nx+r],(x[k]-x[l])/(x[r]-x[l]));
                return !down||b==t?Row(j):Mix(Row(t),Row(b),(y[ny-1-j]-y[ny-1-t])/(y[ny-1-b]-y[ny-1-t]));
            });
        }
        for(int op=0;op<3;op++){
            int action=op;
            menu.Items.Add(new[]{"Change value","Add/Subtract value","Add/Subtract %"}[op],null,(_,_)=>{
                var ids=Selected();if(ids.Length==0)return;
                string input=Microsoft.VisualBasic.Interaction.InputBox("Value","Fuel trim %",action==0?values[ids[0]].ToString():"0");
                if(Parse(input,out var n)&&n>=-10000&&n<=10000)Modify(i=>action==0?n:action==1?values[i]+n:values[i]*(1+n/100));
            });
        }
        var h=menu.Items.Add("Interpolate horizontal ('H')",null,(_,_)=>Interpolate(true,false));
        var v=menu.Items.Add("Interpolate vertical ('V')",null,(_,_)=>Interpolate(false,true));
        var area=menu.Items.Add("Interpolate area ('I')",null,(_,_)=>Interpolate(true,true));
        var modes=new ToolStripMenuItem("Table interpolation mode");menu.Items.Add(modes);
        modes.DropDownItems.Add("Full interpolation (default)",null,(_,_)=>{nearest=false;Sync();});
        modes.DropDownItems.Add("No interpolation, use closest cell value",null,(_,_)=>{nearest=true;Sync();});
        menu.Opening+=(_,_)=>{
            var ids=Selected();
            h.Enabled=CanMix(ids,true,false);v.Enabled=CanMix(ids,false,true);area.Enabled=CanMix(ids,true,true);
            ((ToolStripMenuItem)modes.DropDownItems[0]).Checked=!nearest;((ToolStripMenuItem)modes.DropDownItems[1]).Checked=nearest;
        };
        grid.KeyDown+=(_,e)=>{
            if(grid.IsCurrentCellInEditMode||e.Modifiers!=Keys.None||e.KeyCode is not (Keys.H or Keys.V or Keys.I))return;
            Interpolate(e.KeyCode!=Keys.V,e.KeyCode!=Keys.H);e.SuppressKeyPress=true;
        };
        menu.Items.Add("Load from file...",null,(_,_)=>{
            using var open=new OpenFileDialog{Filter="CSV / TSV / TXT|*.csv;*.tsv;*.txt"};
            if(open.ShowDialog(this)!=DialogResult.OK)return;
            try{
                var a=File.ReadAllText(open.FileName).Split(new[]{' ',',',';','\t','\r','\n'},StringSplitOptions.RemoveEmptyEntries);
                if(a.Length!=nx*ny||a.Any(t=>!Parse(t,out var n)||!Valid(n)))throw new InvalidDataException();
                values=a.Select(t=>decimal.Parse(t,NumberStyles.Float,CultureInfo.InvariantCulture)).ToArray();Sync();
            }catch(Exception e)when(e is IOException or UnauthorizedAccessException or InvalidDataException){MessageBox.Show(this,L("fi45"));}
        });
        decimal[] PointsNow()=>horizontal?x:y;
        void SetAxis(decimal[] a){
            if(!AxisMap.Ordered(a)){MessageBox.Show(this,L("fi45"));return;}
            if(horizontal)x=a;else y=a;
            Sync();
        }
        axis.Items.Add("Edit...",null,(_,_)=>{
            var a=PointsNow().ToArray();
            if(Parse(Microsoft.VisualBasic.Interaction.InputBox(horizontal?X():Y(),"Edit...",a[pos].ToString()),out var n)){
                a[pos]=n;SetAxis(a);
            }
        });
        axis.Items.Add("Rescale axis...",null,(_,_)=>{
            if(ScaleChannel(horizontal?X():Y(),PointsNow().Length,PointsNow()) is {} line)SetAxis(line);
        });
        void ResizeTrim(int k,bool remove){
            var a=PointsNow().ToList();
            if(remove){if(a.Count<=2)return;a.RemoveAt(k);}
            else{
                if(a.Count>=6)return;
                a.Insert(k,k==0?2*a[0]-a[1]:k==a.Count?2*a[^1]-a[^2]:(a[k-1]+a[k])/2);
            }
            if(!AxisMap.Ordered(a.ToArray()))return;
            int w=horizontal?a.Count:nx,d=horizontal?ny:a.Count;
            int Old(int n)=>remove?(n>=k?n+1:n):(n>k?n-1:n);
            var next=new decimal[w*d];
            for(int j=0;j<d;j++)for(int i=0;i<w;i++){
                int column=horizontal?Old(i):i,row=horizontal?j:ny-1-Old(d-1-j);
                if(remove||(horizontal?i:d-1-j)!=k)next[j*w+i]=values[row*nx+column];
            }
            nx=w;ny=d;values=next;SetAxis(a.ToArray());
        }
        var removeItem=axis.Items.Add("Remove column/row",null,(_,_)=>ResizeTrim(pos,true));
        var before=axis.Items.Add("Insert column/row before",null,(_,_)=>ResizeTrim(horizontal?pos:pos+1,false));
        var after=axis.Items.Add("Insert column/row after",null,(_,_)=>ResizeTrim(horizontal?pos+1:pos,false));
        axis.Opening+=(_,_)=>{removeItem.Enabled=PointsNow().Length>2;before.Enabled=after.Enabled=PointsNow().Length<6;};
        axis.Items.Add("Change axis source...",null,(_,_)=>{
            if(PickChannel(horizontal?Y():X()) is not string key||ScaleChannel(key,PointsNow().Length) is not {} line)return;
            data[horizontal?"trimSourceX":"trimSourceY"]=ChannelGroups.Keys.ToList().IndexOf(key);SetAxis(line);
        });
        Sync(false);
        return ()=>{Array.Clear(values,0,values.Length);Sync();};
    }
}
