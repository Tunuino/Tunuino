namespace Tunuino;

internal sealed partial class StartWindow
{
    // Preserve the existing range, menu, persistence and 3D bindings without
    // creating a native spin control and text box for every point on screen.
    private sealed class MatrixNumber : NumericUpDown
    {
        internal NumericUpDown? Column;
        internal MatrixCanvas? Band;
        internal void EnterPoint()=>OnEnter(EventArgs.Empty);
        internal void ExitPoint()=>OnLeave(EventArgs.Empty);
        internal void Pick(MouseButtons button) => OnMouseDown(new MouseEventArgs(button,1,1,1,0));
        internal void Forward(KeyEventArgs e) => OnKeyDown(e);
    }

    internal class MatrixCanvas : Panel
    {
        readonly List<MatrixNumber> points=new();
        NumericUpDown edit=null!;
        void InitEditor(){
            edit=new NumericUpDown(){Visible=false,TextAlign=HorizontalAlignment.Center,
            BorderStyle=BorderStyle.FixedSingle,TabStop=false};

            edit.ValueChanged+=(_,_)=>{
                if(!loading && current is {ReadOnly:false} cell && cell.Value!=edit.Value)
                    cell.Value=edit.Value;
            };
            edit.MouseDown+=(_,e)=>current?.Pick(e.Button);
            edit.KeyDown+=(_,e)=>{
                if(current==null)return;
                current.Forward(e);
                if(e.Handled)return;
                if(e.KeyCode==Keys.Enter){
                    e.SuppressKeyPress=true;
                    Focus();
                }
            };
            edit.Leave+=(_,_)=>{
                if(!IsDisposed && IsHandleCreated)BeginInvoke((Action)(()=>{
                    if(!IsDisposed && !edit.ContainsFocus && edit.ContextMenuStrip?.Visible!=true)CloseEditor();
                }));
            };
            VisibleChanged+=(_,_)=>{if(!Visible && current!=null)CloseEditor();};
            Controls.Add(edit);
            edit.BringToFront();
            edit.MouseWheel+=(_,e)=>{if(edit.ReadOnly && e is HandledMouseEventArgs h)h.Handled=true;};

        }
        
        MatrixNumber? current;
        bool loading;
        internal MatrixCanvas(){DoubleBuffered=true;ResizeRedraw=true;}
        internal static bool Displayed(Control c){
            if(c is MatrixNumber n && n.Column!=null && (n.Band ?? n.Parent) is MatrixCanvas owner)
                return owner.surface?.Visible==true;
            return c.Visible;
        }
        internal static void FocusCell(Control c){
            if(c is MatrixNumber n && n.Column!=null && (n.Band ?? n.Parent) is MatrixCanvas owner){
                var r=owner.DisplayBounds(n);
                owner.ActivatePoint(new Point(r.Left+r.Width/2,r.Top+r.Height/2),MouseButtons.Left);
            }else c.Focus();
        }
        SourceGrid.Grid? surface;
        int columns;
        internal Rectangle DisplayBounds(NumericUpDown item){
            if(item is not MatrixNumber cell || cell.Column==null)return item.Bounds;
            int index=points.IndexOf(cell);
            if(surface==null||index<0)return item.Bounds;
            if(verticalBand)return new Rectangle(0,cell.Top-points[0].Top,Width,surface.Rows[index].Height);
            if(band)return new Rectangle(cell.Left-points[0].Left,0,cell.Width,Height);
            return new Rectangle(cell.Column.Left,surface.Top+cell.Top-points[0].Top,
                cell.Column.Width,surface.Rows[index/columns].Height);
        }
        bool band,verticalBand;
        event Action? detach;
        internal static MatrixCanvas AddBand(Control host,NumericUpDown[] row){
            var canvas=new MatrixCanvas{band=true,Visible=false,Name=row[0].Name+"Band",Font=row[0].Font};
            host.Controls.Add(canvas);
            canvas.Prepare(row,row);
            canvas.SetBandBounds();
            return canvas;
        }
        // SourceGrid rows run top to bottom. Keep the original axis array in
        // calibration order for selection, interpolation and serialization.
        internal static void AddAxisBands(Control host,NumericUpDown[] x,NumericUpDown[] y){
            // ScrollableControl moves visible children, but not hidden backing
            // fields. Wide maps use the native X positions for scrolling and hit tests.
            bool Eligible(NumericUpDown[] axis)=>axis.Length>=4 &&
                axis.All(n=>n.Parent==host && n is MatrixNumber {Column:null,Band:null});
            if(host is not ScrollableControl {AutoScroll:true} && Eligible(x) &&
               x.Select((n,i)=>n.Top==x[0].Top&&(i==0||x[i-1].Right==n.Left)).All(ok=>ok))
                AddBand(host,x).Visible=true;
            if(!Eligible(y))return;
            var ordered=y.OrderBy(n=>n.Top).ToArray();
            int pitch=ordered[1].Top-ordered[0].Top;
            if(pitch<=0||ordered.Where((n,i)=>n.Top!=ordered[0].Top+i*pitch||n.Left!=ordered[0].Left||n.Width!=ordered[0].Width).Any())return;
            var column=new MatrixCanvas{band=true,verticalBand=true,Visible=false,Name=y[0].Name+"Band",Font=y[0].Font};
            host.Controls.Add(column);
            column.Prepare(ordered,new[]{ordered[0]});
            column.SetBounds(ordered[0].Left,ordered[0].Top,ordered[0].Width,pitch*ordered.Length);
            column.surface!.Bounds=column.ClientRectangle;
            column.surface.Columns[0].Width=column.Width;
            for(int i=0;i<ordered.Length;i++)column.surface.Rows[i].Height=pitch;
            column.Visible=true;
        }
        internal void SetBandBounds(){
            var first=points[0];
            Bounds=new Rectangle(first.Left,first.Top,points[^1].Right-first.Left,first.Height);
            surface!.Bounds=ClientRectangle;
            for(int i=0;i<points.Count;i++)surface.Columns[i].Width=points[i].Width;
            surface.Rows[0].Height=Height;
            if(current!=null)edit.Bounds=DisplayBounds(current);
        }
        protected override void Dispose(bool disposing){
            if(disposing && band){
                CloseEditor();
                detach?.Invoke();detach=null;
                foreach(var p in points){p.Band=null;p.Column=null;}
                points.Clear();
            }
            base.Dispose(disposing);
        }
        // UpDownBase delegates the background to its inner edit on .NET Framework.
        internal void RefreshShades(){
            if(surface==null)return;
            for(int i=0;i<points.Count;i++)
                ((SourceGrid.Cells.Views.Cell)surface[i/columns,i%columns].View).BackColor=points[i].BackColor;
            surface.Invalidate();
        }
        internal void Prepare(NumericUpDown[] cells,NumericUpDown[] x){
            if(cells.Length==0)return;
            SuspendLayout();
            try{
                int width=x.Length,height=cells.Length/width;
                var table=new SourceGrid.Grid{Name=Name+"SourceGrid",BorderStyle=BorderStyle.None,TabStop=false};
                surface=table;
                columns=width;
                SourceGrid.GridVirtual grid=table;
                table.Redim(height,width);
                void Place(){
                    var first=x[0];var end=x[width-1];
                    int bottom=x[0].Top;
                    table.SetBounds(first.Left,cells[0].Top,end.Right-first.Left,bottom-cells[0].Top);
                    for(int i=0;i<width;i++)table.Columns[i].Width=x[i].Width;
                    for(int i=0;i<height;i++)table.Rows[i].Height=(i+1<height?cells[(i+1)*width].Top:x[0].Top)-cells[i*width].Top;
                }
                foreach(MatrixNumber point in cells){
                    int row=points.Count/width,col=points.Count%width;
                    var style=new SourceGrid.Cells.Views.Cell{TextAlignment=DevAge.Drawing.ContentAlignment.MiddleCenter};
                    var item=new SourceGrid.Cells.Cell();
                    item.View=style;
                    table[row,col]=item;
                    void UpdatePoint(){
                        style.BackColor=point.BackColor;
                        style.ForeColor=point.ForeColor;
                        var text=point.Value.ToString("F"+point.DecimalPlaces);
                        if(!Equals(item.Value,text))item.Value=text;
                        grid.Invalidate(new Rectangle(col*point.Width,row*point.Height,point.Width,point.Height));
                    }
                    UpdatePoint();
                    point.Column=x[points.Count%x.Length];
                    points.Add(point);
                    point.Visible=false;
                    void Changed(object? sender,EventArgs args){
                        if(current==point && !loading && edit.Value!=point.Value)edit.Value=point.Value;
                        UpdatePoint();
                    }
                    void ColorChanged(object? sender,EventArgs args){
                        if(current==point){edit.ForeColor=point.ForeColor;edit.ReadOnly=point.ReadOnly;}
                        UpdatePoint();
                    }
                    point.ValueChanged+=Changed;
                    point.BackColorChanged+=ColorChanged;
                    point.ForeColorChanged+=ColorChanged;
                    if(band){
                        point.Band=this;
                        detach+=()=>{
                            point.ValueChanged-=Changed;
                            point.BackColorChanged-=ColorChanged;
                            point.ForeColorChanged-=ColorChanged;
                        };
                    }
                }
                Controls.Add(grid);
                grid.SendToBack();
                if(!band){
                    Place();
                    x[0].SizeChanged+=(_,_)=>{if(!table.IsDisposed)Place();};
                }
                grid.MouseDown+=(_,e)=>ActivatePoint(new Point(grid.Left+e.X,grid.Top+e.Y),e.Button);
            }finally{ResumeLayout(true);}
        }
        void CloseEditor(){
            if(current==null)return;
            _=edit.Value;
            current.ExitPoint();
            current=null;
            edit.Visible=false;
            edit.ContextMenuStrip=null;
            edit.Tag=null;
        }
        internal void ActivatePoint(Point at,MouseButtons button){
            if(surface==null||!surface.Bounds.Contains(at))return;
            var position=surface.PositionAtPoint(new Point(at.X-surface.Left,at.Y-surface.Top));
            if(position.Row<0||position.Column<0||position.Row>=points.Count/columns||position.Column>=columns)return;
            var cell=points[position.Row*columns+position.Column];
            if(cell==null||!cell.Enabled)return;
            // A matrix needs one native editor only after its first interaction.
            if(edit==null)InitEditor();
            if(current!=cell){
                CloseEditor();
                loading=true;
                try{
                    current=cell;
                    cell.EnterPoint();
                    edit.Minimum=cell.Minimum;edit.Maximum=cell.Maximum;
                    edit.DecimalPlaces=cell.DecimalPlaces;edit.Increment=cell.Increment;
                    edit.Value=cell.Value;edit.ReadOnly=cell.ReadOnly;
                    edit.ForeColor=cell.ForeColor;edit.BackColor=Color.FromArgb(189,182,251);
                    edit.Bounds=DisplayBounds(cell);
                    edit.Tag=cell;edit.ContextMenuStrip=cell.ContextMenuStrip;
                    edit.Visible=true;
                }finally{loading=false;}
            }
            cell.Pick(button);
            edit.Focus();edit.Select(0,edit.Text.Length);
            if(button==MouseButtons.Right)cell.ContextMenuStrip?.Show(edit,edit.PointToClient(PointToScreen(at)));
        }
        protected override void OnMouseDown(MouseEventArgs e){
            base.OnMouseDown(e);
            if(e.Button is MouseButtons.Left or MouseButtons.Right)ActivatePoint(e.Location,e.Button);
        }
        protected override bool ProcessDialogKey(Keys keyData){
            if(current!=null && (keyData==Keys.Tab || keyData==(Keys.Shift|Keys.Tab))){
                int next=points.IndexOf(current)+(keyData==Keys.Tab?1:-1);
                if(next>=0 && next<points.Count){
                    var point=points[next];
                    ActivatePoint(DisplayBounds(point).Location,MouseButtons.Left);
                    ScrollControlIntoView(edit);
                    return true;
                }
            }
            return base.ProcessDialogKey(keyData);
        }
    }
}