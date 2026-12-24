namespace Tunuino;

internal sealed class TableFrame : StartWindow.MatrixCanvas
{
    internal TableFrame()
    {
        DoubleBuffered=true;
        ResizeRedraw=true;
        BackColor=Color.FromArgb(65,67,69);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if(Width<12 || Height<20)return;
        e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        e.Graphics.DrawRoundedRectangle(Pens.LightGray,new Rectangle(1,8,Width-3,Height-10),new Size(7,7));
    }

    internal void Attach(Panel parent,Label title,int top)
    {
        Left=12;Top=top;
        title.AutoSize=true;
        title.BackColor=BackColor;
        title.Padding=new Padding(4,0,4,0);
        Controls.Add(title);
        parent.Controls.Add(this);
        Width=parent.ClientSize.Width-24;
        parent.Resize+=(_,_)=>Width=parent.ClientSize.Width-24;
    }
}
