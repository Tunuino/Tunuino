namespace Tunuino;

internal sealed partial class StartWindow
{
    // Preserve the existing range, menu, persistence and 3D bindings without
    // creating a native spin control and text box for every point on screen.
    private sealed class MatrixNumber : NumericUpDown
    {
        internal NumericUpDown? Column;
        internal void Pick(MouseButtons button) => OnMouseDown(new MouseEventArgs(button,1,1,1,0));
        internal void Forward(KeyEventArgs e) => OnKeyDown(e);
    }

    internal sealed class MatrixCanvas : Panel
    {
        readonly List<MatrixNumber> points=new();
        readonly NumericUpDown edit=new(){Visible=false,TextAlign=HorizontalAlignment.Center,
            BorderStyle=BorderStyle.FixedSingle,TabStop=false};
        MatrixNumber? current;
        bool loading;
        internal MatrixCanvas(){
            DoubleBuffered=true;
            ResizeRedraw=true;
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
        }
        
        internal Rectangle DisplayBounds(NumericUpDown item){
            if(item is not MatrixNumber cell || cell.Column==null)return item.Bounds;
            return new Rectangle(cell.Column.Left,cell.Top,cell.Column.Width,cell.Height);
        }
        internal void Prepare(NumericUpDown[] cells,NumericUpDown[] x){
            if(cells.Length<36){edit.Dispose();return;}
            SuspendLayout();
            try{
                foreach(MatrixNumber point in cells){
                    point.Column=x[points.Count%x.Length];
                    points.Add(point);
                    point.Visible=false;
                    point.ValueChanged+=(_,_)=>{
                        if(current==point && !loading && edit.Value!=point.Value)edit.Value=point.Value;
                        Invalidate(DisplayBounds(point));
                    };
                    point.BackColorChanged+=(_,_)=>Invalidate(DisplayBounds(point));
                    point.ForeColorChanged+=(_,_)=>{
                        if(current==point){edit.ForeColor=point.ForeColor;edit.ReadOnly=point.ReadOnly;}
                        Invalidate(DisplayBounds(point));
                    };
                }
                Controls.Add(edit);
                edit.BringToFront();
                edit.MouseWheel+=(_,e)=>{if(edit.ReadOnly && e is HandledMouseEventArgs h)h.Handled=true;};
            }finally{ResumeLayout(true);}
        }
        protected override void OnPaint(PaintEventArgs e){
            base.OnPaint(e);
            using var brush=new SolidBrush(Color.White);
            foreach(var p in points){
                var r=DisplayBounds(p);
                if(!r.IntersectsWith(e.ClipRectangle))continue;
                brush.Color=p.BackColor;
                e.Graphics.FillRectangle(brush,r);
                e.Graphics.DrawRectangle(Pens.DarkGray,r.X,r.Y,r.Width-1,r.Height-1);
                TextRenderer.DrawText(e.Graphics,p.Value.ToString("F"+p.DecimalPlaces),p.Font,r,p.ForeColor,
                    TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding|
                    TextFormatFlags.SingleLine|TextFormatFlags.PreserveGraphicsClipping);
            }
        }
        void CloseEditor(){
            if(current==null)return;
            _=edit.Value;
            current=null;
            edit.Visible=false;
            edit.ContextMenuStrip=null;
            edit.Tag=null;
        }
        internal void ActivatePoint(Point at,MouseButtons button){
            var cell=points.Find(p=>DisplayBounds(p).Contains(at));
            if(cell==null||!cell.Enabled)return;
            if(current!=cell){
                CloseEditor();
                loading=true;
                try{
                    current=cell;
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