namespace Tunuino;
internal sealed partial class StartWindow
{
    private void MatrixViews(string prefix,Panel frame,Panel grid,Panel graph,
        NumericUpDown[] matrix,NumericUpDown[] revBreaks,NumericUpDown[] throttleAxis,
        Func<string> title,Func<string> horizontal,Func<string> vertical,Action LayoutRows,Action? axesSaved=null)
    {
        var canvas=(MatrixCanvas)grid;
        canvas.Prepare(matrix,revBreaks);
        if(frame is TableFrame)MatrixCanvas.AddAxisBands(canvas,revBreaks,throttleAxis);
        var surface=(SurfacePanel)graph;
        var info=new GroupBox{Name=prefix+"Selected",Text="Selected cell",Left=10,Width=448,Height=46,ForeColor=Color.White};
        var value=Caption("",7,16,430,23);
        info.Controls.Add(value);frame.Controls.Add(info);
        int nx=revBreaks.Length,ny=throttleAxis.Length,first=(ny-1)*nx,last=first;
        bool full=prefix!="fuelVE"&&prefix!="igMain"&&prefix!="lambdaMain"&&!(prefix.StartsWith("extraFuel")||prefix.StartsWith("extraIgnition"));
        bool Inside(int v,int a,int b)=>v>=Math.Min(a,b)&&v<=Math.Max(a,b);
        bool Selected(int i)=>Inside(i%nx,first%nx,last%nx)&&Inside(i/nx,first/nx,last/nx);
        IEnumerable<int> Range()=>Enumerable.Range(0,matrix.Length).Where(Selected);
        var tuned=new HashSet<int>();
        void RefreshValue(){
            int x=last%nx,y=ny-1-last/nx;
            value.Text=$"{revBreaks[x].Value:0.###} {horizontal()},  {throttleAxis[y].Value:0.###} {vertical()},  {matrix[last].Value:0.###} {title()}";
            graph.Invalidate();
        }
        void RefreshSelection(){
            RefreshValue();
            for(int i=0;i<matrix.Length;i++)
                matrix[i].ForeColor=matrix[i].ReadOnly?Color.DarkRed:Selected(i)?Color.Blue:tuned.Contains(i)?Color.DarkMagenta:Color.FromArgb(30,34,41);
        }
        void SelectPoint(int i,bool extend){
            if(i<0)return;
            if(!extend)first=i;
            last=i;
            for(int row=Math.Min(first/nx,last/nx);row<=Math.Max(first/nx,last/nx);row++){
                var rowMenu=(RowMenu)matrix[row*nx].ContextMenuStrip!;
                rowMenu.SelectCells(first%nx,false);
                rowMenu.SelectCells(last%nx,true);
            }
            RefreshSelection();
        }
        surface.SelectVertex=SelectPoint;
        for(int k=0;k<matrix.Length;k++){
            int i=k;
            var cell=matrix[i];
            cell.Enter+=(_,_)=>{if((Control.ModifierKeys&Keys.Shift)==0)SelectPoint(i,false);};
            void Pick(object? sender,MouseEventArgs e){
                if(e.Button==MouseButtons.Left)SelectPoint(i,(Control.ModifierKeys&Keys.Shift)!=0);
            }
            cell.MouseDown+=Pick;
            foreach(Control child in cell.Controls)child.MouseDown+=Pick;
        }
        void Lock(bool state){
            foreach(int i in Range()){
                var row=(RowMenu)matrix[i].ContextMenuStrip!;
                row.SetLocked(i%nx,state);
            }
            RefreshSelection();
        }
        void Interpolate(bool across){
            int a=across?first%nx:first/nx,b=across?last%nx:last/nx;
            if(Math.Abs(a-b)<2)return;
            decimal Axis(int j)=>across?revBreaks[j].Value:throttleAxis[ny-1-j].Value;
            decimal span=Axis(b)-Axis(a);
            if(span==0)return;
            var edits=new List<(NumericUpDown cell,decimal next)>();
            foreach(int i in Range()){
                int j=across?i%nx:i/nx;
                if(j==a||j==b||matrix[i].ReadOnly)continue;
                decimal End(int n)=>matrix[across?i-j+n:n*nx+i%nx].Value;
                var cell=matrix[i];
                decimal next=Math.Round(End(a)+(End(b)-End(a))*(Axis(j)-Axis(a))/span,cell.DecimalPlaces);
                if(next<cell.Minimum||next>cell.Maximum)return;
                edits.Add((cell,next));
            }
            foreach(var edit in edits)edit.cell.Value=edit.next;
        }
        if(prefix=="fuelVE"||prefix=="igMain"||prefix=="lambdaMain"||(prefix.StartsWith("extraFuel")||prefix.StartsWith("extraIgnition"))){
            void Area(){
                int x0=first%nx,x1=last%nx,y0=first/nx,y1=last/nx;
                decimal X(int col)=>revBreaks[col].Value;
                decimal Y(int row)=>throttleAxis[ny-1-row].Value;
                if(X(x0)==X(x1)||Y(y0)==Y(y1))return;
                var pending=new List<(NumericUpDown cell,decimal next)>();
                foreach(int index in Range()){
                    var target=matrix[index];
                    if(target.ReadOnly)continue;
                    decimal u=(X(index%nx)-X(x0))/(X(x1)-X(x0)),v=(Y(index/nx)-Y(y0))/(Y(y1)-Y(y0));
                    decimal Edge(int row)=>(1-u)*matrix[row*nx+x0].Value+u*matrix[row*nx+x1].Value;
                    decimal result=Math.Round((1-v)*Edge(y0)+v*Edge(y1),target.DecimalPlaces);
                    if(result<target.Minimum||result>target.Maximum)return;
                    pending.Add((target,result));
                }
                foreach(var edit in pending)edit.cell.Value=edit.next;
            }
            foreach(var popup in matrix.Select(n=>n.ContextMenuStrip!).Distinct()){
                var items=popup.Items;
                if(prefix=="fuelVE")items.Insert(Math.Min(4,items.Count),new ToolStripMenuItem("Apply fuel adaptation table"){Enabled=false});
                int pos=items.Cast<ToolStripItem>().TakeWhile(t=>t.Text?.StartsWith("Smooth")!=true).Count();
                items.Insert(pos,new ToolStripMenuItem("Interpolate vertical ('V')",null,(_,_)=>Interpolate(false)));
                items.Insert(pos+1,new ToolStripMenuItem("Interpolate area ('I')",null,(_,_)=>Area()));
            }
            foreach(var input in matrix)input.KeyDown+=(_,e)=>{
                if(e.KeyData==Keys.V)Interpolate(false);else if(e.KeyData==Keys.I)Area();else return;
                e.SuppressKeyPress=true;
            };
        }
        var menu=new ContextMenuStrip{Name=prefix+"SurfaceMenu"};
        graph.ContextMenuStrip=menu;
        graph.Disposed+=(_,_)=>menu.Dispose();
        ToolStripMenuItem Item(string text,Action? action=null){
            var item=new ToolStripMenuItem(text){Enabled=action!=null};
            if(action!=null)item.Click+=(_,_)=>action();
            menu.Items.Add(item);return item;
        }
        void Toggle(string text,bool initial,Action<bool> apply){
            var item=new ToolStripMenuItem(text){Checked=initial,CheckOnClick=true};
            item.CheckedChanged+=(_,_)=>{apply(item.Checked);graph.Invalidate();};
            menu.Items.Add(item);
        }
        var h=Item("Interpolate horizontal (H)",()=>Interpolate(true));
        var v=Item("Interpolate vertical (V)",()=>Interpolate(false));
        var pin=Item("Lock cells",()=>Lock(true));
        var unpin=Item("Unlock cells",()=>Lock(false));
        var clearTuned=Item("Clear tuned markers");
        Item("Extended RT items");
        Toggle("Wire surface (less colors)",false,b=>surface.Wire=b);
        Item("Force Follow (CTRL)");
        Toggle("Enable full rotation",full,b=>{full=b;if(!b)surface.Angle=FrameworkApi.Clamp(surface.Angle,-1.45f,1.45f);});
        Toggle("Inverted load axis",false,b=>surface.Invert=b);
        if(prefix=="fuelVE")BindAutoTune(graph,menu,clearTuned,matrix,revBreaks,throttleAxis,(i,extend)=>SelectPoint(i,extend),RefreshSelection,tuned);
        else Item("Live autotune settings");
        Toggle("Show debug",false,b=>surface.DebugView=b);
        Item("Value traceline");
        menu.Opening+=(_,_)=>{
            pin.Enabled=Range().Any(i=>!matrix[i].ReadOnly);
            unpin.Enabled=Range().Any(i=>matrix[i].ReadOnly);
            h.Enabled=Math.Abs(first%nx-last%nx)>=2;
            v.Enabled=Math.Abs(first/nx-last/nx)>=2;
        };
        bool rotating=false;
        Point previous=Point.Empty;
        graph.MouseDown+=(_,e)=>{
            int i=surface.Hit(e.Location);
            if(e.Button==MouseButtons.Right){if(i>=0&&!Selected(i))SelectPoint(i,false);return;}
            if(e.Button!=MouseButtons.Left)return;
            graph.Focus();graph.Capture=true;previous=e.Location;
            rotating=i<0;
            if(!rotating)SelectPoint(i,(Control.ModifierKeys&Keys.Shift)!=0);
        };
        graph.MouseMove+=(_,e)=>{
            if(!graph.Capture||e.Button!=MouseButtons.Left)return;
            if(!rotating){SelectPoint(surface.Hit(e.Location),true);return;}
            float angle=surface.Angle+(e.X-previous.X)*.009f;
            surface.Angle=full?angle:FrameworkApi.Clamp(angle,-1.45f,1.45f);
            surface.Tilt=FrameworkApi.Clamp(surface.Tilt+(e.Y-previous.Y)*.009f,.06f,1.52f);
            previous=e.Location;graph.Invalidate();
        };
        graph.MouseUp+=(_,_)=>graph.Capture=false;
        graph.PreviewKeyDown+=(_,e)=>{if(e.KeyCode is Keys.Left or Keys.Right or Keys.Up or Keys.Down)e.IsInputKey=true;};
        graph.KeyDown+=(_,e)=>{
            int i=last;
            switch(e.KeyCode){
                case Keys.H:Interpolate(true);break;
                case Keys.V:Interpolate(false);break;
                case Keys.Left:if(i%nx>0)i--;break;
                case Keys.Right:if(i%nx<nx-1)i++;break;
                case Keys.Up:if(i>=nx)i-=nx;break;
                case Keys.Down:if(i<matrix.Length-nx)i+=nx;break;
                default:return;
            }
            if(i!=last)SelectPoint(i,e.Shift);
            e.SuppressKeyPress=true;
        };
        graph.Paint+=(_,e)=>surface.Render(e.Graphics,matrix,revBreaks,throttleAxis,Selected,horizontal(),vertical());
        var buttons=new List<Button>();
        int view=0,sectionIndex=-1;
        bool alongX=true;
        var section=new Panel{Name=prefix+"Section",Visible=false,Left=8,Height=208};
        frame.Controls.Add(section);
        section.Paint+=(_,e)=>{
            if(sectionIndex<0)return;
            var axis=alongX?revBreaks:throttleAxis;
            var data=axis.Select((n,i)=>matrix[alongX?(ny-1-sectionIndex)*nx+i:(ny-1-i)*nx+sectionIndex].Value).ToArray();
            decimal low=Math.Min(0,data.Min()),high=Math.Max(0,data.Max());
            if(low==high)high=low+1;
            high+=(high-low)*.02m;
            var g=e.Graphics;
            int w=section.Width-105;
            if(w<30||axis.Zip(axis.Skip(1)).Any(p=>p.First.Value>=p.Second.Value))return;
            void LabelAt(string text,float x,float y)=>g.DrawString(text,section.Font,Brushes.White,x,y);
            LabelAt("Section graph view",66,0);
            LabelAt(title(),0,0);
            LabelAt(alongX?horizontal():vertical(),65+w/3,184);
            g.FillRectangle(Brushes.DarkGray,65,20,w,140);
            for(int j=0;j<=6;j++){
                float y=160-j*140f/6;
                g.DrawLine(Pens.Gray,65,y,65+w,y);
                LabelAt((low+(high-low)*j/6).ToString("0.0"),6,y-7);
            }
            var line=new PointF[axis.Length];
            float edge=-1;
            for(int j=0;j<axis.Length;j++){
                float x=65+w*(float)((axis[j].Value-axis[0].Value)/(axis[^1].Value-axis[0].Value));
                line[j]=new PointF(x,160-140*(float)((data[j]-low)/(high-low)));
                g.DrawLine(Pens.Gray,x,20,x,160);
                string tick=axis[j].Value.ToString("0.###");
                float width=g.MeasureString(tick,section.Font).Width;
                if(x-width/2>edge){LabelAt(tick,x-width/2,162);edge=x+width/2;}
            }
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var red=new Pen(Color.Red,2);
            g.DrawLines(red,line);
            foreach(var pt in line)g.DrawEllipse(red,pt.X-3,pt.Y-3,6,6);
        };
        void ShowSlice(int index,bool row){
            if(view!=0)return;
            alongX=row;sectionIndex=index;ArrangeView();section.Invalidate();LayoutRows();
        }
        void BindSlice(NumericUpDown[] axis,bool row){
            for(int j=0;j<axis.Length;j++){
                int k=j;
                axis[j].Enter+=(_,_)=>ShowSlice(k,row);
                axis[j].MouseDown+=(_,e)=>{if(e.Button==MouseButtons.Left)ShowSlice(k,row);};
            }
        }
        BindSlice(throttleAxis,true);BindSlice(revBreaks,false);
        foreach(var cell in matrix)cell.Enter+=(_,_)=>{if(sectionIndex>=0)ShowSlice(-1,true);};
        foreach(var cell in matrix.Concat(revBreaks).Concat(throttleAxis))cell.ValueChanged+=(_,_)=>section.Invalidate();
        
        void ArrangeView(){
            if(frame.Controls.ContainsKey(prefix+"ExtraPanel"))return;
            section.SetBounds(8,grid.Bottom,FrameworkApi.Clamp(frame.Width-16,200,530),208);
            section.Visible=view==0&&sectionIndex>=0;
            frame.Height=view==0?grid.Bottom+5+(sectionIndex>=0?208:0):view==2?FrameworkApi.Clamp(ClientSize.Height-296,grid.Bottom+250,Math.Max(640,grid.Bottom+250)):405;
            grid.Visible=view!=1;graph.Visible=view!=0;
            info.Visible=view!=0;info.Top=view==2?grid.Bottom:32;
            int y=info.Bottom+3;
            graph.SetBounds(8,y,Math.Max(300,frame.Width-16),Math.Max(100,frame.Height-y-9));
            int right=frame.Width-10;
            for(int i=2;i>=0;i--){
                var b=buttons[i];right-=b.Width;b.Left=right;right-=4;
                b.BackColor=i==view?Color.FromArgb(95,102,107):PanelColor;
            }
            graph.Invalidate();frame.Invalidate();
        }
        foreach(string name in new[]{"2D","3D","2D+3D"}){
            int index=buttons.Count;
            var button=new Button{Name=prefix+"View"+index,Text=name,Width=index==2?63:36,Height=23,Top=11,FlatStyle=FlatStyle.Flat,ForeColor=Color.White};
            button.FlatAppearance.BorderSize=0;
            button.Click+=(_,_)=>{view=index;ArrangeView();LayoutRows();};
            buttons.Add(button);frame.Controls.Add(button);button.BringToFront();
        }
        void ResizeSurface(object? sender,EventArgs e){if(view==2&&!frame.IsDisposed)ArrangeView();}
        Resize+=ResizeSurface;
        frame.Disposed+=(_,_)=>Resize-=ResizeSurface;
        frame.Resize+=(_,_)=>{ArrangeView();LayoutRows();};
        ArrangeView();
        foreach(var n in matrix.Concat(revBreaks).Concat(throttleAxis))n.ValueChanged+=(_,_)=>RefreshValue();
        graph.VisibleChanged+=(_,_)=>{if(graph.Visible)RefreshSelection();};
        RefreshSelection();
        if(frame is TableFrame original)
            AttachAxes(original,prefix,()=>Snapshot(matrix,revBreaks,horizontal(),title(),throttleAxis,vertical()),
                Rectangle.Empty,LayoutRows,matrix.Concat(revBreaks).Concat(throttleAxis).Select(n=>n.ContextMenuStrip),matrix:true,accX:(prefix=="cyKnock"||prefix=="igAcc"||prefix=="igDwell"||prefix.StartsWith("cyTrim")||prefix.StartsWith("cyFuel")||prefix=="acc"||prefix.StartsWith("lc")||prefix=="faRate"||prefix=="slMap"||prefix=="tsSlip"||prefix=="fuelVE"||prefix=="igMain"||prefix=="lambdaMain"||(prefix.StartsWith("extraFuel")||prefix.StartsWith("extraIgnition")))?revBreaks:null,accY:(prefix=="cyKnock"||prefix=="igAcc"||prefix=="igDwell"||prefix.StartsWith("cyTrim")||prefix.StartsWith("cyFuel")||prefix=="acc"||prefix.StartsWith("lc")||prefix=="faRate"||prefix=="slMap"||prefix=="tsSlip"||prefix=="fuelVE"||prefix=="igMain"||prefix=="lambdaMain"||(prefix.StartsWith("extraFuel")||prefix.StartsWith("extraIgnition")))?throttleAxis:null,axesSaved:axesSaved);
    }
}
