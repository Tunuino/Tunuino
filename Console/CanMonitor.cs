namespace Tunuino;

internal sealed class CanToolButton : Button
{
    internal CanToolButton(){
        FlatStyle=FlatStyle.Flat;
        FlatAppearance.BorderSize=0;
        ForeColor=Color.White;
        BackColor=Color.FromArgb(60,60,66);
    }
    protected override void OnPaint(PaintEventArgs e){
        if(Enabled){base.OnPaint(e);return;}
        e.Graphics.Clear(BackColor);
        TextRenderer.DrawText(e.Graphics,Text,Font,ClientRectangle,Color.Gainsboro,
            TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
    }
}

internal sealed class CanMonitor : Panel
{
    internal record Frame(int Bus,string Dir,int Id,long TimeUs,byte[] Bytes);
    readonly List<Frame> history=new();
    readonly HashSet<int> hidden=new();
    readonly DataGridView grid=new(){Name="caGrid",ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,SelectionMode=DataGridViewSelectionMode.FullRowSelect,BackgroundColor=Color.FromArgb(28,28,30),BorderStyle=BorderStyle.None,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill};
    readonly Label counter=new(){AutoSize=true,ForeColor=Color.White};
    readonly ComboBox ids=new(){Name="caId",DropDownStyle=ComboBoxStyle.DropDownList};
    readonly ComboBox bytes=new(){Name="caMessage",DropDownStyle=ComboBoxStyle.DropDownList};
    static readonly string[] headers=["Bus","Dir","ID","Count","Time","Len","D0","D1","D2","D3","D4","D5","D6","D7","Period"];
    public CanMonitor(){
        Name="caMonitor";
        grid.DefaultCellStyle.ForeColor=Color.Black;
        grid.ColumnHeadersDefaultCellStyle.ForeColor=Color.Black;
        foreach(string name in headers){
            int index=grid.Columns.Add(name,name);
            grid.Columns[index].MinimumWidth=name.StartsWith("D")?39:45;
        }
        var filter=new ContextMenuStrip();
        filter.Items.Add("Filter selected IDs",null,(_,_)=>{
            foreach(DataGridViewRow row in grid.SelectedRows)if(hidden.Count<128&&row.Tag is int id)hidden.Add(id);
            Render();
        });
        grid.CellMouseDown+=(_,e)=>{
            if(e.Button!=MouseButtons.Right||e.RowIndex<0)return;
            if(!grid.Rows[e.RowIndex].Selected){grid.ClearSelection();grid.Rows[e.RowIndex].Selected=true;}
            filter.Show(Cursor.Position);
        };
        Disposed+=(_,_)=>filter.Dispose();
        Button ActionButton(string text,int x,Action action){
            var b=new CanToolButton{Text=text,Left=x,Width=86,Height=25};
            b.Click+=(_,_)=>action();Controls.Add(b);return b;
        }
        ActionButton("Reset data",0,()=>{history.Clear();Render();});
        ActionButton("Save data",90,()=>{
            using var dialog=new SaveFileDialog{Filter="SKV (*.skv)|*.skv",FileName="CAN.skv"};
            if(dialog.ShowDialog(this)!=DialogResult.OK)return;
            try{File.WriteAllLines(dialog.FileName,Export());}
            catch(Exception e) when(e is IOException or UnauthorizedAccessException){MessageBox.Show(this,e.Message);}
        });
        ActionButton("Clear filter",180,()=>{hidden.Clear();Render();});
        void Choice(string label,int x,ComboBox box,params string[] items){
            Controls.Add(new Label{Text=label,Left=x,Top=4,AutoSize=true,ForeColor=Color.White});
            box.Left=x+(box==ids?26:64);box.Width=103;box.Items.AddRange(items);box.SelectedIndex=0;
            Controls.Add(box);box.SelectedIndexChanged+=(_,_)=>Render();
        }
        Choice("ID:",275,ids,"Hexadecimal","Decimal");
        Choice("Message:",412,bytes,"Hexadecimal","Decimal","Bit");
        Controls.AddRange([counter,grid]);
        Resize+=(_,_)=>LayoutGrid();
        LayoutGrid();Render();
    }
    void LayoutGrid(){
        bool small=Width<830;
        counter.Location=small?new Point(0,30):new Point(590,5);
        int y=small?52:36;
        grid.SetBounds(0,y,Width,Math.Max(1,Height-y));
    }
    internal void Record(Frame f){
        history.Add(f);Render();
    }
    string[] Values(Frame f,int count,long period){
        var fields=new string[15];
        fields[0]=f.Bus.ToString();fields[1]=f.Dir;fields[2]=ids.SelectedIndex==0?$"0x{f.Id:X}":f.Id.ToString();
        fields[3]=count.ToString();fields[4]=f.TimeUs.ToString();fields[5]=f.Bytes.Length.ToString();
        for(int i=0;i<f.Bytes.Length;i++){
            byte b=f.Bytes[i];
            fields[6+i]=bytes.SelectedIndex switch{0=>b.ToString("X2"),1=>b.ToString(),_=>Convert.ToString(b,2).PadLeft(8,'0')};
        }
        fields[14]=period.ToString();return fields;
    }
    internal IEnumerable<string> Export(){
        yield return string.Join(";",headers);
        var previous=new Dictionary<(int,string,int),(int Count,long Time)>();
        foreach(var f in history){
            var key=(f.Bus,f.Dir,f.Id);
            var prior=previous.GetValueOrDefault(key);
            yield return string.Join(";",Values(f,prior.Count+1,prior.Count==0?0:f.TimeUs-prior.Time));
            previous[key]=(prior.Count+1,f.TimeUs);
        }
    }
    void Render(){
        grid.Rows.Clear();
        grid.Columns[2].MinimumWidth=83;
        for(int i=6;i<14;i++)grid.Columns[i].MinimumWidth=bytes.SelectedIndex==2?76:36;
        foreach(var group in history.Where(f=>!hidden.Contains(f.Id)).GroupBy(f=>(f.Bus,f.Dir,f.Id))){
            var last=group.TakeLast(2).ToArray();
            var row=grid.Rows[grid.Rows.Add(Values(last[^1],group.Count(),last[^1].TimeUs-last[0].TimeUs))];
            row.Tag=last[^1].Id;
        }
        counter.Text=$"Saved last {history.Count} CAN messages";
    }
}
