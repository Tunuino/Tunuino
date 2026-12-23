using System.Globalization;

namespace Tunuino;

internal sealed class WheelCalculator : Form
{
    internal decimal Result {get;private set;}
    internal WheelCalculator(){
        Text="Calculate wheel circumference";
        BackColor=Color.FromArgb(30,30,32);
        ForeColor=Color.White;
        FormBorderStyle=FormBorderStyle.FixedDialog;
        StartPosition=FormStartPosition.CenterParent;
        ShowInTaskbar=MaximizeBox=MinimizeBox=false;
        ClientSize=new Size(360,200);
        var frame=new GroupBox{Text=Text,ForeColor=ForeColor,Bounds=new Rectangle(6,4,348,190)};
        Controls.Add(frame);
        Label Note(string caption,int x,int y,int width){
            var l=new Label{Text=caption,Left=x,Top=y,Width=width,Height=22,TextAlign=ContentAlignment.MiddleLeft};
            frame.Controls.Add(l);return l;
        }
        TextBox Input(string id,string initial,int x,int y){
            var box=new TextBox{Name=id,Text=initial,Left=x,Top=y,Width=69,MaxLength=7};
            frame.Controls.Add(box);return box;
        }
        var width=Input("width","295",12,24);
        var aspect=Input("aspect","30",126,24);
        var rim=Input("rim","22",218,24);
        Note("mm /",85,24,40);Note("R",200,24,16);Note("inch",291,24,48);
        Note("Width",15,48,80);Note("Aspect ratio",121,48,95);Note("Rim size",218,48,90);
        var height=Input("height","0",12,80);
        Note("<-- Tire height (inch)",88,80,220);
        Note("Circumference:",12,116,112);
        var display=Note("",128,116,160);
        Button ActionButton(string caption,DialogResult result,int x,Color color){
            var button=new Button{Text=caption,DialogResult=result,BackColor=color,ForeColor=Color.White,
                FlatStyle=FlatStyle.Flat,Left=x,Top=149,Width=76,Height=29};
            button.FlatAppearance.BorderSize=0;frame.Controls.Add(button);return button;
        }
        CancelButton=ActionButton("Cancel",DialogResult.Cancel,175,Color.Firebrick);
        var ok=ActionButton("OK",DialogResult.OK,258,Color.Green);
        AcceptButton=ok;
        decimal Parse(TextBox field)=>decimal.TryParse(field.Text.Replace(',','.'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var number)?number:-1;
        void RefreshValue(){
            decimal h=Parse(height),w=Parse(width),a=Parse(aspect),r=Parse(rim);
            decimal diameter=h>0?h*25.4m:h==0&&w>0&&a>0&&r>0?r*25.4m+w*a/50:0;
            Result=decimal.Round(diameter*3.14m,0,MidpointRounding.AwayFromZero);
            ok.Enabled=Result is >0 and <=99999;
            display.Text=ok.Enabled?$"{Result}mm":"—";
        }
        foreach(var field in new[]{width,aspect,rim,height})field.TextChanged+=(_,_)=>RefreshValue();
        RefreshValue();
    }
}
