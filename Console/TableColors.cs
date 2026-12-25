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
        decimal min=0,max=0;
        void PaintCell(NumericUpDown n){
            var color=n.ContainsFocus?Color.FromArgb(189,182,251):
                axis?Color.FromArgb(233,237,245):TableShade(n.Value,min,max);
            if(n.BackColor!=color)n.BackColor=color;
        }
        void Recolor(object? sender,EventArgs args){
            decimal low=0,high=0;
            if(!axis){
                low=high=cells[0].Value;
                for(int i=1;i<cells.Length;i++){
                    var value=cells[i].Value;
                    if(value<low)low=value;
                    if(value>high)high=value;
                }
            }
            if(sender is NumericUpDown changed&&min==low&&max==high){
                PaintCell(changed);
                return;
            }
            min=low;max=high;
            foreach(var n in cells)PaintCell(n);
        }
        foreach(var n in cells){
            n.ForeColor=Color.FromArgb(30,34,41);
            n.TextAlign=HorizontalAlignment.Center;
            n.ValueChanged+=Recolor;
            n.Enter+=(_,_)=>n.BackColor=Color.FromArgb(189,182,251);
            n.Leave+=(_,_)=>PaintCell(n);
            n.LostFocus+=(_,_)=>PaintCell(n);
        }
        Recolor(null,EventArgs.Empty);
    }
}
