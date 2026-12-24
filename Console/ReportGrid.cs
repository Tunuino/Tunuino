namespace Tunuino;

// Fixed header and read-only rows for diagnostics and summaries.
internal sealed class ReportGrid : SourceGrid.Grid
{
    internal sealed class Entry
    {
        internal readonly string?[] Values;
        internal object? Tag;
        internal Entry(string?[] values)=>Values=values;
    }
    internal bool ReadOnly=>this[0,0].Editor==null && Items.Select((item,index)=>index+1).All(r=>Enumerable.Range(0,Headers.Length).All(c=>this[r,c].Editor==null));
    internal readonly List<Entry> Items=new();
    internal readonly string[] Headers;
    internal readonly int[] Widths;
    internal readonly int ActionColumn;
    readonly bool stretch,wrap;
    readonly Color header;
    readonly int line;
    internal event Action<int>? Invoked;
    internal ReportGrid(string[] headings,int[] widths,int action=-1,bool fill=false,bool multiline=false,Color? headingColor=null,int height=21){
        Headers=headings;Widths=widths;ActionColumn=action;stretch=fill;wrap=multiline;
        header=headingColor??Color.Silver;line=height;
        BorderStyle=BorderStyle.None;
        Redim(1,Headers.Length);FixedRows=1;
        for(int i=0;i<Headers.Length;i++){
            this[0,i]=new SourceGrid.Cells.Cell(Headers[i]){View=View(header)};
        }
        Rows[0].Height=line;
        Resize+=(_,_)=>Fit();
        MouseClick+=(_,e)=>{
            if(e.Button!=MouseButtons.Left)return;
            var p=PositionAtPoint(e.Location);
            if(p.Column==ActionColumn&&p.Row>0)InvokeRow(p.Row-1);
        };
        KeyDown+=(_,e)=>{
            var p=Selection.ActivePosition;
            if(p.Column==ActionColumn&&p.Row>0&&e.KeyCode is Keys.Space or Keys.Enter){
                e.SuppressKeyPress=true;InvokeRow(p.Row-1);
            }
        };
        Fit();
    }
    internal void InvokeRow(int index){
        if(ActionColumn>=0&&index>=0&&index<Items.Count)Invoked?.Invoke(index);
    }
    SourceGrid.Cells.Views.Cell View(Color color)=>new(){
        BackColor=color,ForeColor=Color.Black,WordWrap=wrap,
        TextAlignment=DevAge.Drawing.ContentAlignment.MiddleLeft};
    bool fitting;
    void Fit(){
        if(fitting||IsDisposed||Disposing)return;
        fitting=true;
        try{
            int total=Widths.Sum();
            int available=ClientSize.Width-(Rows.Count*line>ClientSize.Height?SystemInformation.VerticalScrollBarWidth:0);
            for(int i=0;i<Widths.Length;i++){
                int width=Widths[i];
                if(stretch)width=Math.Max(wrap?new[]{130,185,76,68}[i]:width,available*width/total);
                Columns[i].Width=width;
            }
            if(wrap)for(int r=1;r<Rows.Count&&r<=Items.Count;r++){
                int h=line;
                for(int c=0;c<Headers.Length;c++)
                    h=Math.Max(h,TextRenderer.MeasureText(Items[r-1].Values[c]??"",Font,new Size(Columns[c].Width-8,int.MaxValue),TextFormatFlags.WordBreak).Height+6);
                Rows[r].Height=h;
            }
        }finally{fitting=false;}
    }
    internal Entry Add(params string?[] values){
        var entry=new Entry(values);Items.Add(entry);return entry;
    }
    internal void RenderRows(){
        Selection.ResetSelection(false);
        Redim(Items.Count+1,Headers.Length);
        var normal=View(Color.WhiteSmoke);
        for(int i=0;i<Items.Count;i++){
            Rows[i+1].Height=line;
            for(int c=0;c<Headers.Length;c++){
                string? value=Items[i].Values[c];
                if(c==ActionColumn)this[i+1,c]=new SourceGrid.Cells.Button(value);
                else this[i+1,c]=new SourceGrid.Cells.Cell(value){View=normal};
            }
        }
        Fit();Invalidate();
    }
}
