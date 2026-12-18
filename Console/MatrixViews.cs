namespace Tunuino;
internal sealed partial class StartWindow
{
    private void MatrixViews(string prefix,Panel frame,Panel grid,Panel graph,
        NumericUpDown[] matrix,NumericUpDown[] revBreaks,NumericUpDown[] throttleAxis,
        Func<string> title,Func<string> horizontal,Func<string> vertical,Action LayoutRows)
    {
        int view=0;
        var buttons=new List<Button>();
        void ArrangeView(){
            bool stacked=view==2 && frame.Width<845;
            frame.Height=view==0?208:stacked?456:view==1?302:278;
            grid.Visible=view!=1;graph.Visible=view!=0;
            int x=view==2&&!stacked?460:8,y=stacked?207:37;
            graph.SetBounds(x,y,Math.Max(300,frame.Width-x-8),frame.Height-y-9);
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
        frame.Resize+=(_,_)=>{ArrangeView();LayoutRows();};
        ArrangeView();
        foreach(var n in matrix.Concat(revBreaks).Concat(throttleAxis))n.ValueChanged+=(_,_)=>graph.Invalidate();
        graph.Paint+=(_,e)=>{
            var g=e.Graphics;g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            decimal lo=matrix.Min(n=>n.Value),hi=matrix.Max(n=>n.Value);
            float width=graph.Width-114,height=graph.Height-76;
            float Fraction(NumericUpDown[] a,int i)=>(float)((a[i].Value-a[0].Value)/Math.Max(0.00001m,a[^1].Value-a[0].Value));
            var ys=throttleAxis;int ny=ys.Length,nx=revBreaks.Length;
            PointF PointAt(int i,int j,decimal z){
                float x=Fraction(revBreaks,i),y=Fraction(ys,j);
                return new PointF(60+width*(x*.78f+y*.22f),25+height*(1-y*.36f-.64f*(float)((z-lo)/Math.Max(0.00001m,hi-lo))));
            }
            decimal Z(int i,int j)=>matrix[(ny-1-j)*nx+i].Value;
            for(int j=ny-1;j>=0;j--){
                var p=PointAt(0,j,lo);
                g.DrawLine(Pens.Gray,p,PointAt(nx-1,j,lo));

            }
            for(int i=0;i<nx;i++){
                var p=PointAt(i,0,lo);g.DrawLine(Pens.Gray,p,PointAt(i,ny-1,lo));
                g.DrawString(revBreaks[i].Value.ToString(),Font,Brushes.White,p.X-8,p.Y+4);
            }
            for(int j=ny-2;j>=0;j--)for(int i=0;i<nx-1;i++){
                PointF[] poly=[PointAt(i,j,Z(i,j)),PointAt(i+1,j,Z(i+1,j)),PointAt(i+1,j+1,Z(i+1,j+1)),PointAt(i,j+1,Z(i,j+1))];
                using var brush=new SolidBrush(TableShade((Z(i,j)+Z(i+1,j)+Z(i,j+1)+Z(i+1,j+1))/4,lo,hi));
                g.FillPolygon(brush,poly);g.DrawPolygon(Pens.DimGray,poly);
            }
            for(int j=0;j<ny;j++){
                var p=PointAt(0,j,lo);
                g.DrawString(ys[j].Value.ToString("0.###"),Font,Brushes.White,1,p.Y-6);
            }
            g.DrawString($"{title()}   {lo:0.###} – {hi:0.###}    /    {vertical()}",Font,Brushes.White,8,1);
            g.DrawString(horizontal(),Font,Brushes.White,55,graph.Height-23);
        };
    }
}
