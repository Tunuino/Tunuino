using System.Text.Json;

namespace Tunuino;

internal sealed partial class StartWindow
{
    private Panel BaroPage()
    {
        string lang=language.Attribute("id")!.Value;
        string heading=lang switch{"pt"=>"Correção Baro","de"=>"Baro-Korrektur","fr"=>"Correction Baro",_=>"Baro Trim"};
        var page=new Panel {Name="baroPage",Text=heading,Visible=false,Dock=DockStyle.Fill};
        var scroll=new Panel {Dock=DockStyle.Fill,AutoScroll=true};
        var title=Caption(heading,0,0,500,26);
        title.Padding=new Padding(12,0,0,0);
        title.Font=new Font(Font.FontFamily,11,FontStyle.Bold);
        title.Dock=DockStyle.Top;
        var status=Caption(L("fi44"),0,0,600,26);
        status.Dock=DockStyle.Bottom;
        status.Padding=new Padding(12,0,0,0);
        page.Controls.AddRange([scroll,title,status]);
        var file=preferenceFile==null?null:Path.ChangeExtension(preferenceFile,"baro-trim.json");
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
            status.Text=L("fi44");
            if(file==null)return;
            var tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
                File.WriteAllText(tmp,JsonSerializer.Serialize(data));
                FrameworkApi.Move(tmp,file,true);
            }catch(Exception e) when(e is IOException or UnauthorizedAccessException){status.Text=L("revError");}
            finally{try{File.Delete(tmp);}catch(IOException){}catch(UnauthorizedAccessException){}}
        }
        var box=new Panel {BackColor=PanelColor,Left=10,Top=4,Width=710,Height=56};
        var label=Caption(lang=="en"?"Fuel baro trim":heading,10,0,500,18);
        label.AutoSize=true;label.Padding=new Padding(5,0,5,0);
        box.Controls.Add(label);
        box.Paint+=(_,e)=>{
            using var pen=new Pen(Accent,1.4f);
            e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            e.Graphics.DrawRoundedRectangle(pen,new Rectangle(1,8,box.Width-3,box.Height-10),new Size(7,7));
        };
        box.Resize+=(_,_)=>box.Invalidate();
        scroll.Controls.Add(box);
        var frame=new TableFrame{Height=129};
        frame.Attach(box,Caption(lang=="en"?"Baro Fuel Trim":heading,12,0,180,18),50);
        var help=Caption("?",10,17,20,20);
        help.ForeColor=Color.DeepSkyBlue;
        BindHelp(help,HelpTopic.Baro);
        var trim=Caption("Trim (+/- %)",40,15,400,18);
        var axis=Caption(lang switch{"pt"=>"Pressão barométrica","de"=>"Luftdruck","fr"=>"Pression barométrique",_=>"Baro pressure"},40,102,400,20);
        trim.TextAlign=axis.TextAlign=ContentAlignment.MiddleCenter;
        frame.Controls.AddRange([help,trim,axis]);
        var enable=Selector();enable.Name="baroEnable";enable.SetBounds(196,22,150,24);
        enable.Items.AddRange(lang switch{
            "pt"=>new string[]{"Desativado","Ativado"},"de"=>new string[]{"Deaktiviert","Aktiviert"},
            "fr"=>new string[]{"Désactivé","Activé"},_=>new string[]{"Disabled","Enabled"}});
        enable.SelectedIndex=data.GetValueOrDefault("enabled")==1?1:0;
        var hint=Caption("?",174,22,20,22);hint.ForeColor=Color.DeepSkyBlue;BindHelp(hint,HelpTopic.Baro);
        box.Controls.AddRange([Caption(lang switch{"pt"=>"Ativar correção barométrica","de"=>"Baro-Korrektur aktivieren","fr"=>"Activer la correction",_=>"Enable baro trim"},9,22,164,22),hint,enable]);
        frame.Visible=enable.SelectedIndex==1;
        void Fit()=>box.Height=enable.SelectedIndex==1?frame.Bottom+8:56;
        frame.SizeChanged+=(_,_)=>Fit();
        PrimeGrid(frame,data,Save,axis,baro:true);
        enable.SelectedIndexChanged+=(_,_)=>{
            data["enabled"]=enable.SelectedIndex;
            frame.Visible=enable.SelectedIndex==1;Fit();Save();
        };
        Fit();
        scroll.Resize+=(_,_)=>box.Width=Math.Max(710,scroll.ClientSize.Width-28);
        return page;
    }
}
