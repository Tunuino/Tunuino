namespace Tunuino;

internal sealed partial class StartWindow
{
    private Panel BuildOutputModes(){
        string lang=language.Attribute("id")!.Value;
        string heading=lang switch{"pt"=>"Modos de saída","de"=>"Ausgangsmodi","fr"=>"Modes de sortie",_=>"Output Modes"};
        var page=new Panel{Name="outputModesPage",Text=heading,Dock=DockStyle.Fill,Visible=false};
        var scroll=new Panel{AutoScroll=true,Dock=DockStyle.Fill,Name="modeScroll"};
        var title=Caption(heading,0,0,400,26);
        title.Dock=DockStyle.Top;title.Font=new Font(Font.FontFamily,11,FontStyle.Bold);title.Padding=new Padding(12,0,0,0);
        string info=lang switch{"pt"=>"Modos elétricos indisponíveis na Proteus F4.","de"=>"Elektrische Ausgangsmodi auf Proteus F4 nicht verfügbar.","fr"=>"Modes électriques indisponibles sur Proteus F4.",_=>"Electrical output modes unavailable on Proteus F4."};
        var status=Caption(info,0,0,600,26);status.Dock=DockStyle.Bottom;status.Padding=new Padding(12,0,0,0);
        page.Controls.AddRange([scroll,title,status]);
        var groups=new List<Panel>();
        int top=4;
        Panel Group(string text,int height){
            var box=new Panel{Left=10,Top=top,Height=height,Width=640,BackColor=PanelColor};
            top+=height+6;groups.Add(box);scroll.Controls.Add(box);
            var label=Caption(text,10,0,300,18);label.AutoSize=true;label.Padding=new Padding(5,0,5,0);box.Controls.Add(label);
            box.Paint+=(_,e)=>{using var pen=new Pen(Accent,1.4f);e.Graphics.DrawRoundedRectangle(pen,new Rectangle(1,8,box.Width-3,box.Height-10),new Size(7,7));};
            box.Resize+=(_,_)=>box.Invalidate();
            return box;
        }
        Panel Row(Panel box,int y,string id,string text,string[] choices,string note=""){
            var line=new Panel{Left=8,Top=y,Width=620,Height=26};
            var help=Caption("?",233,0,18,24);help.ForeColor=Color.DeepSkyBlue;BindHelp(help,HelpTopic.OutputModes);
            var list=new ComboBox{Name=id,DropDownStyle=ComboBoxStyle.DropDownList,Enabled=false};
            list.SetBounds(255,0,230,24);list.Items.AddRange(choices);list.SelectedIndex=0;
            line.Controls.AddRange([Caption(text,2,0,230,24),help,list,Caption(note,492,0,125,24)]);
            box.Controls.Add(line);return line;
        }
        var ign=Group("Ignition output modes",392);
        ign.Controls.Add(Caption("Push pull is the standard ignition mode. Switch to ground is for certain older systems and other loads.\nDo not drive coils directly in switch to ground mode. This can damage the ECU.",10,20,625,46));
        for(int i=1;i<=12;i++)Row(ign,68+(i-1)*26,"modeIGN"+i,$"Ignition out {i} mode",["5/12V push pull","Switch to ground"]);
        Row(Group("Ignition output voltage",58),22,"modeVoltage","Output drive voltage",["5V (most coils and modules)","12V (use with caution)"]);
        var bridge=Group("H-bridge Outputs Current Limit",84);
        for(int i=1;i<=2;i++)Row(bridge,22+(i-1)*26,"modeBridge"+i,$"H-Bridge {i} ({11+i*2}/{12+i*2}) Current Limiter",["7.5 A","9.0 A","10.5 A","12.5 A","15.0 A"],"(rev2+ HW only)");
        var fly=Group("Injector output flyback voltage",80);
        fly.Controls.Add(Caption("High closes solenoids quickly. Low can improve operation of some VVT solenoids.\nInjection uses High automatically. Only outputs assigned to other functions are shown.",10,20,625,46));
        var lines=Enumerable.Range(1,16).Select(i=>Row(fly,68,"modeINJ"+i,$"Injector out {i} flyback voltage",["High, 35V (fast close)","Low, 0.5V (slow close)"])).ToArray();
        foreach(var line in lines)line.Visible=false;
        void Fit(){foreach(var box in groups)box.Width=Math.Max(640,scroll.ClientSize.Width-26);}
        scroll.Resize+=(_,_)=>Fit();
        page.VisibleChanged+=(_,_)=>{
            if(!page.Visible)return;
            scroll.AutoScrollPosition=Point.Empty;
            int y=68;
            for(int i=0;i<lines.Length;i++){
                string value=outputAssignments["INJ"+(i+1)];
                bool show=value!="Disabled"&&value!="Injector output"&&!value.StartsWith("Primary injector ",StringComparison.Ordinal)
                    &&!value.StartsWith("Secondary injector ",StringComparison.Ordinal)&&!value.StartsWith("Aux injector ",StringComparison.Ordinal);
                lines[i].Visible=show;
                if(show){lines[i].Top=y;y+=26;}
            }
            fly.Height=y+12;Fit();
        };
        return page;
    }
}
