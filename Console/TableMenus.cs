using System.Globalization;
namespace Tunuino;
internal sealed partial class StartWindow
{
    internal sealed class RowMenu : ContextMenuStrip
    {
        internal Func<int> ActiveIndex=null!;
        internal Action<int,bool> SelectCells=null!;
        internal Action<int,bool> SetLocked=null!;
    }
    // Fixed-size curves share the existing field validation, units and persistence.
    private static void EditRow(IEnumerable<NumericUpDown> fields,bool axis=false,NumericUpDown[]? positions=null,Action<ToolStripMenuItem>? sourceMenu=null,bool calibration=false)
    {
        var row=fields.ToArray();
        if(row.Length==0)return;
        var menu=new RowMenu{Name=axis?"axisMenu":"cellMenu"};
        menu.SuspendLayout();
        row[0].Disposed+=(_,_)=>menu.Dispose();
        int anchor=-1,left=0,right=0,active=0;
        var locked=new HashSet<int>();
        var fixedCells=row.Select(n=>n.ReadOnly||n.Minimum==n.Maximum).ToArray();
        void SelectRange(int i,bool extend){
            if(!extend||anchor<0)anchor=i;
            active=i;left=Math.Min(anchor,i);right=Math.Max(anchor,i);
            for(int j=0;j<row.Length;j++)
                row[j].ForeColor=locked.Contains(j)?Color.DarkRed:j>=left&&j<=right?Color.Blue:Color.FromArgb(30,34,41);
        }
        decimal? Ask(string title,decimal initial,decimal min,decimal max,int digits){
            using var form=new Form{Text=title,StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,
                MinimizeBox=false,MaximizeBox=false,ClientSize=new Size(292,86)};
            var field=new NumericUpDown{Left=12,Top=10,Width=268,Minimum=min,Maximum=max,DecimalPlaces=digits,Value=initial};
            var ok=new Button{Text="OK",Left=120,Top=47,DialogResult=DialogResult.OK};
            var cancel=new Button{Text="Cancel",Left=202,Top=47,DialogResult=DialogResult.Cancel};
            form.Controls.AddRange([field,ok,cancel]);form.AcceptButton=ok;form.CancelButton=cancel;
            UsePlainNumbers(field);field.Select(0,field.Text.Length);
            return form.ShowDialog(row[active])==DialogResult.OK?field.Value:null;
        }
        void Apply(Func<int,decimal> edit,bool all=false){
            var next=row.Select((n,i)=>locked.Contains(i)||fixedCells[i]||(!all&&(i<left||i>right))?
                n.Value:Math.Round(edit(i),n.DecimalPlaces)).ToArray();
            if(row.Where((n,i)=>next[i]<n.Minimum||next[i]>n.Maximum).Any()||
               axis&&next.Zip(next.Skip(1)).Any(p=>p.First>=p.Second)&&
               !(calibration&&next.Zip(next.Skip(1)).All(p=>p.First>p.Second))){
                MessageBox.Show(row[active],calibration?"Check limits and axis order.":"Check limits and ascending axis values.");return;
            }
            // Move decreasing points first to avoid crossing neighbouring breakpoints.
            foreach(int i in Enumerable.Range(0,row.Length).Where(i=>next[i]<row[i].Value))row[i].Value=next[i];
            for(int i=row.Length-1;i>=0;i--)if(next[i]>row[i].Value)row[i].Value=next[i];
        }
        ToolStripMenuItem Add(string label,Action? action=null,ToolStripItemCollection? parent=null){
            var item=new ToolStripMenuItem(label){Enabled=action!=null};
            if(action!=null)item.Click+=(_,_)=>action();
            (parent??menu.Items).Add(item);return item;
        }
        void Transfer(bool file){
            try{
                string input;
                if(file){
                    using var open=new OpenFileDialog{Filter="CSV / TSV / TXT|*.csv;*.tsv;*.txt"};
                    if(open.ShowDialog(row[active])!=DialogResult.OK)return;
                    input=File.ReadAllText(open.FileName);
                }else input=Clipboard.GetText();
                var parts=input.Trim().Split(new[]{' ','\t','\n','\r',';'},StringSplitOptions.RemoveEmptyEntries);
                if(parts.Length==1&&row.Length>1)parts=parts[0].Split(',');
                if(parts.Length!=row.Length)throw new FormatException();
                var values=parts.Select(t=>decimal.Parse(t.Replace(',','.'),NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture)).ToArray();
                Apply(i=>values[i],true);
            }catch(Exception e) when(e is IOException or UnauthorizedAccessException or FormatException or OverflowException or System.Runtime.InteropServices.ExternalException){
                MessageBox.Show(row[active],$"Expected {row.Length} numeric values.");
            }
        }
        void CopyAxis(){
            var sub=Add("Copy/Import axis",()=>{}).DropDownItems;
            Add("Copy axis",()=>{try{Clipboard.SetText(string.Join("\t",row.Select(n=>n.Value)));}catch(System.Runtime.InteropServices.ExternalException e){MessageBox.Show(e.Message);}},sub);
            Add("Import axis",()=>Transfer(false),sub);
        }
        void Interpolate(){
            if(right-left<2)return;
            decimal X(int i)=>positions!=null&&positions.Length==row.Length?positions[i].Value:i;
            decimal span=X(right)-X(left);
            if(span==0||span<0&&!calibration)return;
            Apply(i=>row[left].Value+(row[right].Value-row[left].Value)*(X(i)-X(left))/span);
        }
        void Smooth()=>Apply(i=>i==0||i==row.Length-1?row[i].Value:
            (row[i-1].Value+2*row[i].Value+row[i+1].Value)/4);
        Add(axis?"Edit...":"Change value",()=>{
            var n=row[active];
            if(Ask(axis?"Edit...":"Change value",n.Value,n.Minimum,n.Maximum,n.DecimalPlaces) is decimal t)
                Apply(i=>axis&&i!=active?row[i].Value:t);
        });
        if(axis){
            Add("Rescale axis...",()=>{
                var first=row[0];var last=row[^1];
                if(row.Length>1&&Ask("Minimum",first.Value,first.Minimum,first.Maximum,first.DecimalPlaces) is decimal a&&
                    Ask("Maximum",last.Value,last.Minimum,last.Maximum,last.DecimalPlaces) is decimal b)
                    Apply(i=>a+(b-a)*i/(row.Length-1),true);
            });
            Add("Remove column/row");Add("Remove axis");Add("Insert column/row before");Add("Insert column/row after");
            CopyAxis();
            var change=Add("Change axis source...");
            sourceMenu?.Invoke(change);
            Add("4D Axis");
        }else{
            Add("Add/Subtract value",()=>{if(Ask("Add/Subtract value",0,-100000,100000,row[active].DecimalPlaces) is decimal t)Apply(i=>row[i].Value+t);});
            Add("Add/Subtract %",()=>{if(Ask("Add/Subtract %",0,-1000,1000,2) is decimal t)Apply(i=>row[i].Value*(1+t/100));});
            menu.SetLocked=(i,state)=>{
                if(fixedCells[i])return;
                if(state)locked.Add(i);else locked.Remove(i);
                row[i].ReadOnly=state;
                foreach(Control child in row[i].Controls)if(child is not TextBoxBase)child.Enabled=!state;
                row[i].ForeColor=state?Color.DarkRed:Color.Blue;
            };
            var toggle=Add("Lock cells",()=>{
                bool state=!locked.Contains(active);
                for(int i=left;i<=right;i++)menu.SetLocked(i,state);
            });
            if(positions!=null&&positions.Length==row.Length){
                var sub=Add("Copy/Import axis",()=>{}).DropDownItems;
                foreach(string label in new[]{"Copy axis","Import axis"})
                    Add(label,()=>{
                        var source=positions[0].ContextMenuStrip!;
                        var group=source.Items.OfType<ToolStripMenuItem>().Single(m=>m.Text=="Copy/Import axis");
                        group.DropDownItems.OfType<ToolStripMenuItem>().Single(m=>m.Text==label).PerformClick();
                    },sub);
            }
            var interp=Add("Interpolate horizontal ('H')",Interpolate);
            Add("Smooth ('S')",Smooth);Add("Value trace line");Add("Table interpolation mode");
            Add("Load from file...",()=>Transfer(true));Add("4D Axis");Add("Clear and disable table");Add("Convert to RT value (clears table)");
            menu.Opening+=(_,_)=>{toggle.Checked=locked.Contains(active);interp.Enabled=right-left>=2;};
        }
        for(int j=0;j<row.Length;j++){
            int i=j;var n=row[i];n.ContextMenuStrip=menu;
            void Mouse(object? sender,MouseEventArgs e){
                if(e.Button==MouseButtons.Right&&i>=left&&i<=right)active=i;
                else SelectRange(i,(Control.ModifierKeys&Keys.Shift)!=0);
            }
            n.MouseDown+=Mouse;
            foreach(Control child in n.Controls){
                child.ContextMenuStrip=menu;child.MouseDown+=Mouse;
            }
            n.KeyDown+=(_,e)=>{
                if(i<left||i>right)SelectRange(i,e.Shift);
                if(locked.Contains(i)&&e.KeyCode is Keys.Up or Keys.Down)e.SuppressKeyPress=true;
                if(axis||e.Modifiers!=Keys.None)return;
                if(e.KeyCode==Keys.H)Interpolate();else if(!calibration&&e.KeyCode==Keys.S)Smooth();else return;
                e.SuppressKeyPress=true;
            };
            n.MouseWheel+=(_,e)=>{if(locked.Contains(i)&&e is HandledMouseEventArgs h)h.Handled=true;};
        }
        menu.ResumeLayout(false);
        menu.ActiveIndex=()=>active;
        menu.SelectCells=SelectRange;
        menu.Opening+=(_,e)=>{
            var control=menu.SourceControl;
            if(control?.Tag is MatrixNumber target)control=target;
            else if(control?.Parent?.Tag is MatrixNumber parentTarget)control=parentTarget;
            int i=Array.FindIndex(row,n=>n==control||control?.Parent==n);
            if(i<0){e.Cancel=true;return;}
            if(i<left||i>right)SelectRange(i,false);else active=i;
        };
    }
}