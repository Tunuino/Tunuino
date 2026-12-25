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
        string T(string en,string pt,string de,string fr)=>lang switch{"pt"=>pt,"de"=>de,"fr"=>fr,_=>en};
        string info=T("Fixed hardware · Ctrl+S save profile · Ctrl+R verify ECU",
            "Hardware fixo · Ctrl+S gravar perfil · Ctrl+R verificar ECU",
            "Feste Hardware · Strg+S Profil speichern · Strg+R ECU prüfen",
            "Matériel fixe · Ctrl+S enregistrer le profil · Ctrl+R vérifier le calculateur");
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
        ign.Controls.Add(Caption(T("Proteus v0.7 · MIC4427 · 5 V logic only. Do not drive coil primaries directly.",
            "Proteus v0.7 · MIC4427 · Sinal lógico de 5 V. Não ligar diretamente ao primário da bobina.",
            "Proteus v0.7 · MIC4427 · 5 V Logik. Keine direkte Ansteuerung der Primärwicklung.",
            "Proteus v0.7 · MIC4427 · Logique 5 V. Ne pas piloter le primaire directement."),10,20,625,46));
        for(int i=1;i<=12;i++)Row(ign,68+(i-1)*26,"modeIGN"+i,$"Ignition out {i} mode",["5 V push-pull"]);
        Row(Group("Ignition output voltage",58),22,"modeVoltage","Output drive voltage",["5 V"]);
        var bridge=Group("H-bridge Outputs Current Limit",84);
        for(int i=1;i<=2;i++)Row(bridge,22+(i-1)*26,"modeBridge"+i,$"H-Bridge {i} Current Limiter",["TLE9201SG"],T("Fixed","Fixo","Fest","Fixe"));
        var fly=Group("Injector output flyback voltage",80);
        fly.Controls.Add(Caption(T("VNLD5160 · Fixed hardware clamp. Only non-injection assignments are listed.",
            "VNLD5160 · Proteção fixa. Só aparecem saídas atribuídas a outras funções.",
            "VNLD5160 · Feste Begrenzung. Nur Ausgänge ohne Einspritzfunktion.",
            "VNLD5160 · Limitation fixe. Seules les autres affectations sont affichées."),10,20,625,46));
        var lines=Enumerable.Range(1,16).Select(i=>Row(fly,68,"modeINJ"+i,$"Injector out {i} flyback voltage",["VNLD5160"],T("Fixed","Fixo","Fest","Fixe"))).ToArray();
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
        bool busy=false;
        KeyDown+=async (_,e)=>{
            if(!page.Visible||!page.Enabled||!e.Control||e.Alt||e.Shift||e.KeyCode is not (Keys.S or Keys.R))return;
            e.SuppressKeyPress=true;
            if(busy||Flashing)return;
            var board=target;
            if(board==null||!Version.TryParse(board.Firmware,out var version)||version<new Version(0,1,43)){
                MessageBox.Show(this,"Proteus v0.7 · Firmware 0.1.43+ USB",heading);return;
            }
            bool save=e.KeyCode==Keys.S;
            bool Current()=>!IsDisposed&&!page.IsDisposed&&page.Visible&&target==board&&!Flashing;
            busy=true;
            try{
                var result=await Task.Run(()=>Usb.ExchangeModes(board));
                if(!Current())return;
                if(save&&!result.Stored){
                    string prompt=T("Engine stopped on bench. Save fixed output profile?",
                        "Motor parado em bancada. Gravar o perfil fixo das saídas?",
                        "Motor aus, Prüfstand. Festes Ausgangsprofil speichern?",
                        "Moteur arrêté au banc. Enregistrer le profil fixe ?");
                    if(MessageBox.Show(this,board.Serial+"\n"+prompt,heading,MessageBoxButtons.YesNo,
                        MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes||!Current())return;
                    uint revision=result.Revision;
                    result=await Task.Run(()=>Usb.ExchangeModes(board,revision));
                }
                if(Current())MessageBox.Show(this,board.Serial+" · OM01 · "+result.Revision+"\n"+
                    (result.Stored?T("Stored profile verified","Perfil gravado e verificado","Gespeichertes Profil geprüft","Profil enregistré vérifié"):
                    T("Factory profile, not stored","Perfil de fábrica por gravar","Werksprofil nicht gespeichert","Profil usine non enregistré")),heading);
            }catch(Exception ex){
                if(Current())MessageBox.Show(this,T("Operation not confirmed","Operação não confirmada","Vorgang nicht bestätigt","Opération non confirmée")+"\n"+ex.Message,heading);
            }finally{busy=false;}
        };
        return page;
    }
}
