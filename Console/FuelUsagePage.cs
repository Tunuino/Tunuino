using System.Text.Json;

namespace Tunuino;

internal sealed partial class StartWindow
{
    private Panel FuelUsagePage()
    {
        string lang=language.Attribute("id")!.Value;
        string heading=lang switch{"pt"=>"Consumo de combustível","de"=>"Kraftstoffverbrauch","fr"=>"Consommation de carburant",_=>"Fuel usage"};
        var page=new Panel {Name="fuelUsagePage",Text=heading,Visible=false,Dock=DockStyle.Fill};
        var scroll=new Panel {Dock=DockStyle.Fill,AutoScroll=true};
        var title=Caption(heading,0,0,500,26);
        title.Padding=new Padding(12,0,0,0);
        title.Font=new Font(Font.FontFamily,11,FontStyle.Bold);
        title.Dock=DockStyle.Top;
        string offline=lang switch{
            "pt"=>"Configuração local. Reposição dos contadores indisponível.",
            "de"=>"Lokale Einstellungen. Zurücksetzen der Zähler nicht verfügbar.",
            "fr"=>"Réglages locaux. Réinitialisation des compteurs indisponible.",
            _=>"Local settings only. Counter resets unavailable."};
        var status=Caption(offline,0,0,600,26);
        status.Dock=DockStyle.Bottom;
        status.Padding=new Padding(12,0,0,0);
        page.Controls.AddRange([scroll,title,status]);
        var file=preferenceFile==null?null:Path.ChangeExtension(preferenceFile,"fuel-fuelUsage.json");
        var data=new Dictionary<string,decimal>();
        var source=file;
        if(source!=null && File.Exists(source)){
            try{data=JsonSerializer.Deserialize<Dictionary<string,decimal>>(File.ReadAllText(source))??throw new InvalidDataException();}
            catch(Exception e) when(e is IOException or InvalidDataException or UnauthorizedAccessException or JsonException){
                status.Text=L("revError");scroll.Enabled=false;
            }
        }
        void Save(){
            if(!scroll.Enabled)return;
            status.Text=offline;
            if(file==null)return;
            var tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
                File.WriteAllText(tmp,JsonSerializer.Serialize(data));
                FrameworkApi.Move(tmp,file,true);
            }catch(Exception e) when(e is IOException or UnauthorizedAccessException){status.Text=L("revError");}
            finally{try{File.Delete(tmp);}catch(IOException){}catch(UnauthorizedAccessException){}}
        }
        Panel Group(string text){
            var box=new Panel {BackColor=PanelColor,Width=710};
            var label=Caption(text,10,0,500,18);
            label.AutoSize=true;label.Padding=new Padding(5,0,5,0);
            box.Controls.Add(label);
            box.Paint+=(_,e)=>{
                using var pen=new Pen(Accent,1.4f);
                e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                e.Graphics.DrawRoundedRectangle(pen,new Rectangle(1,8,box.Width-3,box.Height-10),new Size(7,7));
            };
            box.Resize+=(_,_)=>box.Invalidate();
            scroll.Controls.Add(box);
                return box;
        }
        void Help(Panel owner,int x,int y){
            var link=Caption("?",x,y,18,21);link.ForeColor=Color.DeepSkyBlue;
            BindHelp(link,HelpTopic.FuelUsage);owner.Controls.Add(link);
        }
        decimal Read(string key,decimal initial,decimal min,decimal max,int digits){
            decimal n=data.GetValueOrDefault(key,initial);
            if(n<min||n>max||n!=Math.Round(n,digits)){
                scroll.Enabled=false;status.Text=L("revError");return initial;
            }
            return n;
        }
        Panel Section(string text,int top,int height){
            var box=Group(text);
            box.SetBounds(10,top,Math.Max(515,scroll.ClientSize.Width-24),height);
            scroll.Resize+=(_,_)=>box.Width=Math.Max(515,scroll.ClientSize.Width-24);
            box.MinimumSize=new Size(515,height);
            return box;
        }
        void Field(Panel box,string key,string text,int y,bool volume,bool help=true){
            box.Controls.Add(Caption(text,12,y,152,23));
            if(help)Help(box,166,y);
            int digits=volume?2:1;
            decimal min=volume?0:-100,max=volume?10000:100;
            var n=new NumericUpDown{Name=key,Left=190,Top=y,Width=100,DecimalPlaces=digits,
                Minimum=min,Maximum=max,Increment=volume?.01m:.1m,BorderStyle=BorderStyle.FixedSingle,
                Value=Read(key,key=="fuVolume"?60:0,min,max,digits)};
            n.ValueChanged+=(_,_)=>{data[key]=n.Value;Save();};
            box.Controls.Add(n);box.Controls.Add(Caption(volume?"L":"%",296,y,45,23));
        }
        var flow=Section("Fuel flow correction",4,84);
        Field(flow,"fuFlow","Flow correction",23,false);
        Field(flow,"fuLow","Low load flow correction",49,false);
        var tank=Section("Virtual fuel tank",93,110);
        Field(tank,"fuVolume","Virtual tank volume",23,true);
        Field(tank,"fuStep","Inc/Dec volume",49,true,false);
        tank.Controls.Add(Caption("Calculation source",12,75,152,23));Help(tank,166,75);
        var calc=new ComboBox{Name="fuSource",Left=190,Top=75,Width=177,DropDownStyle=ComboBoxStyle.DropDownList};
        calc.Items.AddRange(["Primary+secondary fuel","Primary fuel","Secondary fuel"]);
        calc.SelectedIndex=(int)Read("fuSource",0,0,2,0);
        calc.SelectedIndexChanged+=(_,_)=>{data["fuSource"]=calc.SelectedIndex;Save();};
        tank.Controls.Add(calc);
        var reset=Section("Manual reset",208,92);
        void ResetButton(string key,string text,int top){
            var b=new Button{Name=key,Text=text,Left=20,Top=top,Width=220,Height=25,Enabled=false,FlatStyle=FlatStyle.Flat};
            b.Paint+=(_,e)=>{
                e.Graphics.Clear(PanelColor);
                ControlPaint.DrawBorder(e.Graphics,b.ClientRectangle,Color.Gray,ButtonBorderStyle.Solid);
                TextRenderer.DrawText(e.Graphics,b.Text,b.Font,b.ClientRectangle,Color.LightGray,
                    TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
            };
            reset.Controls.Add(b);
        }
        ResetButton("fuResetUsed","Reset fuel used",24);
        ResetButton("fuResetAverage","Reset average fuel consumption",55);
        return page;
    }
}
