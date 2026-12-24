namespace Tunuino;

internal sealed partial class StartWindow
{
    internal static Color TableShade(decimal value,decimal low,decimal high)
    {
        if(high==low)return Color.FromArgb(255,244,198);
        decimal t=FrameworkApi.Clamp((value-low)/(high-low),0,1);
        Color a=t<0.5m?Color.FromArgb(155,230,123):Color.FromArgb(255,245,168);
        Color b=t<0.5m?Color.FromArgb(255,245,168):Color.FromArgb(255,147,152);
        decimal f=t<0.5m?t*2:t*2-1;
        int Mix(int x,int y)=>(int)(x+(y-x)*f);
        return Color.FromArgb(Mix(a.R,b.R),Mix(a.G,b.G),Mix(a.B,b.B));
    }
    static void ShadeCells(IEnumerable<NumericUpDown> fields,bool axis=false)
    {
        var cells=fields.ToArray();
        if(cells.Length==0)return;
        void PaintCells(){
            decimal min=cells.Min(n=>n.Value),max=cells.Max(n=>n.Value);
            foreach(var n in cells)n.BackColor=n.ContainsFocus?Color.FromArgb(189,182,251):
                axis?Color.FromArgb(233,237,245):TableShade(n.Value,min,max);
        }
        foreach(var n in cells){
            n.ForeColor=Color.FromArgb(30,34,41);
            n.TextAlign=HorizontalAlignment.Center;
            n.ValueChanged+=(_,_)=>PaintCells();
            n.Enter+=(_,_)=>n.BackColor=Color.FromArgb(189,182,251);
            n.LostFocus+=(_,_)=>PaintCells();
        }
        PaintCells();
    }
}
