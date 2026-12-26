using System.Text.Json;

namespace Tunuino;

internal sealed partial class StartWindow
{
    // Proteus F427 v0.7, config/proteus_pins.inc. Indexed by cylinder, never firing order.
    private static readonly string[] InjectorPads = ["PD7","PG9","PG10","PG11","PG12","PG13","PG14","PB4","PB5","PB6","PB7","PB8"];
    private static readonly int[] InjectorJ102 = [3,15,4,16,5,6,7,19,8,20,9,21];
    private static readonly string[] IgnitionPads = ["PD4","PD3","PC9","PC8","PC7","PG8","PG7","PG6","PG5","PG4","PG3","PG2"];
    private static readonly int[] IgnitionJ102 = [35,34,22,33,32,31,30,29,28,27,26,25];
    internal static string ProteusDefault(string bank,int number,int cylinders){
        if(number<1 || number>12 || number>cylinders || cylinders>12)return "Disabled";
        return bank switch{"INJ"=>"Injector output","IGN"=>"Ignition output",_=>"Disabled"};
    }
    internal static string ProteusLabel(string bank,int number){
        int i=number-1;
        if(i<0 || i>=12)return $"{bank} out {number}";
        return bank=="INJ"?$"LS{number}  {InjectorPads[i]}  J102/{InjectorJ102[i]}":$"IGN{number}  {IgnitionPads[i]}  J102/{IgnitionJ102[i]}";
    }
    private static readonly (string Group,string[] Entries)[] OutputCatalog = [
        ("Disabled", []),
        ("Tach output", []),
        ("Actuator Control", ["Actuator 1 Close/Negative/-", "Actuator 1 Open/Positive/+"]),
        ("Boost control", ["Air Bleed, Motor-", "Air Bleed, Solenoid/Motor+", "Boost solenoid (closed loop)", "Boost solenoid (closed loop) decrease solenoid", "Boost solenoid (closed loop) inverted", "Boost solenoid (simple/open loop)", "Boost solenoid (simple/open loop) inverted"]),
        ("Diagnostics/Warnings", ["Check engine light (CEL)", "Launch control light", "Shift light", "Traction control light", "Warning light", "Warning system light level 1", "Warning system light level 2"]),
        ("Edge-Triggered Pulse output", ["Edge-Triggered Pulse output 1", "Edge-Triggered Pulse output 2", "Edge-Triggered Pulse output 3", "Edge-Triggered Pulse output 4"]),
        ("E-throttle", ["E-Throttle motor 1 -", "E-Throttle motor 1 +", "E-Throttle motor 2 -", "E-Throttle motor 2 +"]),
        ("Fans", ["Radiator Fan 1", "Radiator Fan 2", "Radiator Fan PWM"]),
        ("Fuel", ["Aux injector 1", "Aux injector 2", "Aux injector 3", "Aux injector 4", "Aux injector 5", "Aux injector 6", "Aux injector 7", "Aux injector 8", "Primary injector 1", "Primary injector 2", "Primary injector 3", "Primary injector 4", "Primary injector 5", "Primary injector 6", "Primary injector 7", "Primary injector 8", "Primary injector 9", "Primary injector 10", "Primary injector 11", "Primary injector 12", "Secondary injector 1", "Secondary injector 2", "Secondary injector 3", "Secondary injector 4", "Secondary injector 5", "Secondary injector 6", "Secondary injector 7", "Secondary injector 8", "Secondary injector 9", "Secondary injector 10", "Secondary injector 11", "Secondary injector 12"]),
        ("Fuel pump", ["Fuel pump relay", "PWM fuel pump control", "PWM fuel pump control inverted"]),
        ("Idle control", ["Idle PWM solenoid", "Idle PWM solenoid inverted", "Idle stepper motor A", "Idle stepper motor B", "Idle stepper motor C", "Idle stepper motor D"]),
        ("Ignition", ["Ignition output cylinder 1", "Ignition output cylinder 2", "Ignition output cylinder 3", "Ignition output cylinder 4", "Ignition output cylinder 5", "Ignition output cylinder 6", "Ignition output cylinder 7", "Ignition output cylinder 8", "Ignition output cylinder 9", "Ignition output cylinder 10", "Ignition output cylinder 11", "Ignition output cylinder 12", "Trailing ignition output 1", "Trailing ignition output 2", "Trailing ignition output 3", "Trailing ignition output 4", "Trailing ignition output 5", "Trailing ignition output 6"]),
        ("Internal lambda sensor", ["Lambda sensor 1 heater", "Lambda sensor 2 heater"]),
        ("Misc", ["AC magnetic clutch", "Alternator voltage control", "Anti-lag air solenoid", "BMW BSD Bus 1 Output", "ECU power hold relay", "Electric waterpump control (on/off)", "Electric waterpump control (PWM)", "Engine starter motor", "Lambda module relay", "LIN Bus 1 Output (GEN2 ONLY)", "PWM test (20Hz 50%)", "Speedometer output", "Sync Pulse Output 1 [GEN2 only]", "Sync Pulse Output 2 [GEN2 only]", "TDC Pulse", "Throttle blip solenoid", "Water/Methanol injection system"]),
        ("Nitrous", ["Nitrous purge solenoid", "Nitrous stage 1 Solenoid", "Nitrous stage 2 Solenoid", "Nitrous stage 3 Solenoid", "Nitrous stage 4 Solenoid", "Nitrous stage 5 Solenoid", "Nitrous stage 6 Solenoid"]),
        ("OEM Functions", ["Honda S2000 (AP1) CLT Signal", "Supra 2JZ-GTE fuel pump control"]),
        ("Stepper motor control", ["User Stepper 1 A (microstep)", "User Stepper 1 B (microstep)", "User Stepper 1 C (microstep)", "User Stepper 1 D (microstep)", "User Stepper 2 A (high speed)", "User Stepper 2 B (high speed)", "User Stepper 2 C (high speed)", "User Stepper 2 D (high speed)"]),
        ("Transmission", ["Sequential transmission DOWN shift solenoid", "Sequential transmission UP shift solenoid"]),
        ("Transmission/Automatic", ["Transbrake solenoid", "Transmission, 4L60E 3-2 acc solenoid", "Transmission, line pressure solenoid", "Transmission, shift accumulator solenoid", "Transmission, shift solenoid A", "Transmission, shift solenoid B", "Transmission, shift solenoid C", "Transmission, shift solenoid D", "Transmission, TCC/lockup PWM solenoid", "Transmission, TCC/lockup solenoid"]),
        ("Transmission/Liberty", ["Liberty, solenoid 1", "Liberty, solenoid 2", "Liberty, solenoid 3", "Liberty, solenoid 4", "Liberty, solenoid 5", "Liberty, solenoid 6", "Liberty, solenoid 7", "Liberty, solenoid Reverse"]),
        ("Trigger Pattern Generator", ["Trigger Pattern Generator, Cam 1", "Trigger Pattern Generator, Trigger"]),
        ("User direct outputs", ["Direct ECU Output control 1", "Direct ECU Output control 2", "Direct ECU Output control 3", "Direct ECU Output control 4", "Direct Output control 1 from PDM1", "Direct Output control 2 from PDM1", "Direct Output control 3 from PDM1", "Direct Output control 4 from PDM1", "Direct Output control 5 from PDM1", "Direct Output control 6 from PDM1"]),
        ("User outputs", ["User Output 1", "User Output 2", "User Output 3", "User Output 4", "User Output 5", "User Output 6", "User Output 7", "User Output 8", "User Output 9", "User Output 10", "User Output 11", "User Output 12", "User Output 13", "User Output 14", "User Output 15", "User Output 16"]),
        ("User PID", ["User PID 1 Negative", "User PID 1 Positive", "User PID 2 Negative", "User PID 2 Positive", "User PID 3 Negative", "User PID 3 Positive", "User PID 4 Negative", "User PID 4 Positive"]),
        ("User PWM outputs", ["User Frequency/Duty 1", "User Frequency/Duty 1 inverted", "User Frequency/Duty 2", "User Frequency/Duty 2 inverted", "User Pulse/Frequency 1", "User Pulse/Frequency 2", "User PWM 1", "User PWM 1 inverted", "User PWM 2", "User PWM 2 inverted", "User PWM 3", "User PWM 3 inverted", "User PWM 4", "User PWM 4 inverted", "User PWM 5", "User PWM 5 inverted", "User PWM 6", "User PWM 6 inverted"]),
        ("User Script", ["LUA Script Out 1 [GEN2 only]", "LUA Script Out 2 [GEN2 only]", "LUA Script Out 3 [GEN2 only]", "LUA Script Out 4 [GEN2 only]", "LUA Script Out 5 [GEN2 only]", "LUA Script Out 6 [GEN2 only]", "LUA Script Out 7 [GEN2 only]", "LUA Script Out 8 [GEN2 only]", "LUA Script Out 9 [GEN2 only]", "LUA Script Out 10 [GEN2 only]", "Mini Script Output 1", "Mini Script Output 2", "Mini Script Output 3", "Mini Script Output 4"]),
        ("VVT", ["VVT exhaust cam 1 advance / single solenoid", "VVT exhaust cam 1 retard", "VVT exhaust cam 2 advance / single solenoid", "VVT exhaust cam 2 retard", "VVT intake cam 1 advance / single solenoid", "VVT intake cam 1 retard", "VVT intake cam 2 advance / single solenoid", "VVT intake cam 2 retard"]),
    ];

    internal static IEnumerable<(string Group,string Value)> OutputChoices(string bank,string filter="")
    {
        filter=filter.Trim();
        if(bank=="GP"&&"Always on".Contains(filter,StringComparison.OrdinalIgnoreCase))yield return ("","Always on");
        foreach(var (group,entries) in OutputCatalog){
            IEnumerable<string> values=entries.Length==0 ? new[]{group} : entries;
            if(bank=="INJ" && group=="Fuel")values=entries.Take(8).Append("Injector output").Concat(entries.Skip(8));
            if(bank=="IGN" && group=="Ignition")values=entries.Prepend("Ignition output");
            foreach(string value in values)
                if(group.Contains(filter,StringComparison.OrdinalIgnoreCase)||value.Contains(filter,StringComparison.OrdinalIgnoreCase))
                    yield return (entries.Length==0?"":group,value);
        }
    }

    internal sealed class OutputPicker:Form
    {
        internal readonly TreeView Choices=new(){CheckBoxes=true,BorderStyle=BorderStyle.None,HideSelection=false,Name="outputChoices"};
        internal readonly TextBox Search=new CueBox(){PlaceholderText="search",Name="outputSearch"};
        internal string Choice {get;private set;}
        internal OutputPicker(string bank,string current){
            Choice=current;
            Text="Select output function";StartPosition=FormStartPosition.CenterParent;
            FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;
            BackColor=PanelColor;ForeColor=Color.White;ClientSize=new Size(398,510);
            Search.SetBounds(18,30,190,24);
            Choices.SetBounds(16,62,366,395);Choices.BackColor=PanelColor;Choices.ForeColor=Color.White;
            var ok=new Button{Text="OK",BackColor=Color.Green,FlatStyle=FlatStyle.Flat,DialogResult=DialogResult.OK};
            var cancel=new Button{Text="Cancel",BackColor=Color.Firebrick,FlatStyle=FlatStyle.Flat,DialogResult=DialogResult.Cancel};
            ok.SetBounds(294,468,88,30);cancel.SetBounds(198,468,88,30);
            ok.FlatAppearance.BorderSize=cancel.FlatAppearance.BorderSize=0;
            Controls.AddRange([Search,Choices,cancel,ok]);CancelButton=cancel;AcceptButton=ok;
            Paint+=(_,e)=>{
                e.Graphics.DrawRectangle(Pens.Red,2,12,ClientSize.Width-5,ClientSize.Height-15);
                TextRenderer.DrawText(e.Graphics,Text,Font,new Point(15,3),ForeColor,BackColor);
            };
            bool busy=false;
            void Populate(){
                busy=true;Choices.BeginUpdate();
                try{
                    Choices.Nodes.Clear();
                    TreeNode? active=null;
                    foreach(var group in OutputChoices(bank,Search.Text).GroupBy(x=>x.Group)){
                        var parent=group.Key==""?null:Choices.Nodes.Add(group.Key);
                        foreach(var (_,value) in group){
                            var leaf=(parent?.Nodes??Choices.Nodes).Add(value);
                            leaf.Tag=value;
                            if(value==Choice){leaf.Checked=true;active=leaf;if(parent!=null)parent.Checked=true;}
                        }
                        if(Search.Text.Trim().Length>0||parent?.Checked==true)parent?.Expand();
                    }
                    Choices.SelectedNode=active??Choices.Nodes.Cast<TreeNode>().Select(n=>n.FirstNode??n).FirstOrDefault();
                    active?.EnsureVisible();
                    ok.Enabled=Choices.Nodes.Count>0;
                }finally{Choices.EndUpdate();busy=false;}
            }
            void Choose(TreeNode node){
                if(node.Tag is not string value){node.Toggle();return;}
                Choice=value;busy=true;
                try{
                    foreach(TreeNode root in Choices.Nodes){
                        root.Checked=root==node||root==node.Parent;
                        foreach(TreeNode child in root.Nodes)child.Checked=child==node;
                    }
                    Choices.SelectedNode=node;
                }finally{busy=false;}
            }
            Choices.BeforeCheck+=(_,e)=>{if(!busy&&e.Node?.Tag==null)e.Cancel=true;};
            Choices.AfterCheck+=(_,e)=>{if(!busy&&e.Node!=null)Choose(e.Node);};
            Choices.NodeMouseClick+=(_,e)=>{
                if(e.Button==MouseButtons.Left&&e.Node!=null&&Choices.HitTest(e.Location).Location==TreeViewHitTestLocations.Label)Choose(e.Node);
            };
            Search.TextChanged+=(_,_)=>Populate();
            Search.KeyDown+=(_,e)=>{if(e.KeyCode==Keys.Down){Choices.Focus();e.SuppressKeyPress=true;}};
            ok.Click+=(_,_)=>{if(Choices.SelectedNode is {Tag:string value})Choice=value;};
            Shown+=(_,_)=>Search.Focus();
            Populate();
        }
    }

    private readonly Dictionary<string,string> outputAssignments=new();
    private Action<string,string>? assignOutput;
    internal HelpTopic OutputHelpTopic(string id)=>
        outputAssignments.GetValueOrDefault(id) is "Sync Pulse Output 1 [GEN2 only]" or "Sync Pulse Output 2 [GEN2 only]"?HelpTopic.SyncPulse:
        outputAssignments.GetValueOrDefault(id)=="Throttle blip solenoid"?HelpTopic.BlipSolenoid:
        outputAssignments.GetValueOrDefault(id)=="Nitrous purge solenoid"?HelpTopic.NitrousPurge:
        outputAssignments.GetValueOrDefault(id)=="Water/Methanol injection system"?HelpTopic.WaterMeth:
        outputAssignments.GetValueOrDefault(id)=="TDC Pulse"?HelpTopic.TdcPulse:
        outputAssignments.GetValueOrDefault(id)=="Speedometer output"?HelpTopic.Speedometer:
        outputAssignments.GetValueOrDefault(id)=="PWM test (20Hz 50%)"?HelpTopic.PwmTest:
        outputAssignments.GetValueOrDefault(id)=="LIN Bus 1 Output (GEN2 ONLY)"?HelpTopic.LinOutput:
        outputAssignments.GetValueOrDefault(id)=="Lambda module relay"?HelpTopic.LambdaRelay:
        outputAssignments.GetValueOrDefault(id)=="Engine starter motor"?HelpTopic.StarterMotor:
        outputAssignments.GetValueOrDefault(id)=="Electric waterpump control (PWM)"?HelpTopic.PumpPwm:
        outputAssignments.GetValueOrDefault(id)=="Electric waterpump control (on/off)"?HelpTopic.PumpRelay:
        outputAssignments.GetValueOrDefault(id)=="ECU power hold relay"?HelpTopic.PowerHold:
        outputAssignments.GetValueOrDefault(id)=="BMW BSD Bus 1 Output"?HelpTopic.Bsd:
        outputAssignments.GetValueOrDefault(id)=="Anti-lag air solenoid"
            ?HelpTopic.AntiLagSolenoid:HelpTopic.OutputConfig;

    internal void AssignOutput(string id,string value)=>assignOutput!(id,value);
    private Panel BuildOutputConfig(Action changed,ComboBox cylinderCount){
        string lang=language.Attribute("id")!.Value;
        string heading=lang switch{"pt"=>"Configuração de saídas","de"=>"Ausgangskonfiguration","fr"=>"Configuration des sorties",_=>"Output Config"};
        var page=new Panel{Name="outputConfigPage",Text=heading,Dock=DockStyle.Fill,Visible=false};
        var scroll=new Panel{AutoScroll=true,Dock=DockStyle.Fill};
        var title=Caption(heading,0,0,400,26);
        title.Dock=DockStyle.Top;title.Font=new Font(Font.FontFamily,11,FontStyle.Bold);title.Padding=new Padding(12,0,0,0);
        string offline=lang switch{"pt"=>"Proteus v0.7 · Configuração local. Saídas físicas bloqueadas.","de"=>"Proteus v0.7 · Lokale Konfiguration. Physische Ausgänge gesperrt.","fr"=>"Proteus v0.7 · Configuration locale. Sorties physiques verrouillées.",_=>"Proteus v0.7 · Local configuration. Physical outputs locked."};
        var status=Caption(offline,0,0,600,26);status.Dock=DockStyle.Bottom;status.Padding=new Padding(12,0,0,0);
        page.Controls.AddRange([scroll,title,status]);
        var file=preferenceFile==null?null:Path.ChangeExtension(preferenceFile,"outputs.json");
        var rows=new Dictionary<string,(string Bank,Label Value,Button Clear,Button Test)>();
        var boxes=new List<Panel>();
        int top=4;
        Button Command(string text,int x,int y,int width){
            var b=new Button{Text=text,FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(48,48,52),ForeColor=Color.White};
            b.FlatAppearance.BorderColor=Color.DimGray;b.SetBounds(x,y,width,23);return b;
        }
        void AddBank(string bank,string name,int count,string initial){
            var box=new Panel{BackColor=PanelColor,Left=10,Top=top,Height=32+count*26,Width=688};
            boxes.Add(box);scroll.Controls.Add(box);top+=box.Height+6;
            var caption=Caption(name,10,0,220,18);caption.AutoSize=true;caption.Padding=new Padding(5,0,5,0);box.Controls.Add(caption);
            box.Paint+=(_,e)=>{using var pen=new Pen(Accent,1.4f);e.Graphics.DrawRoundedRectangle(pen,new Rectangle(1,8,box.Width-3,box.Height-10),new Size(7,7));};
            box.Resize+=(_,_)=>box.Invalidate();
            // Keep assignment models and scroll extents intact. Create child windows
            // only as each four-row block approaches the visible region.
            Panel block=null!;
            for(int i=1;i<=count;i++){
                if((i-1)%4==0){
                    var part=new Panel{Left=0,Top=22+(i-1)*26,Width=680,Height=26*Math.Min(4,count-i+1),Visible=false};
                    block=part;
                    box.Controls.Add(part);
                    void Reveal(object? sender,EventArgs args){
                        if(!scroll.Visible||part.Visible||part.IsDisposed)return;
                        int y0=box.Top+part.Top;
                        if(y0>=scroll.ClientSize.Height+26||y0+part.Height<=-26)return;
                        box.LocationChanged-=Reveal;
                        scroll.Resize-=Reveal;
                        scroll.VisibleChanged-=Reveal;
                        part.Visible=true;
                    }
                    box.LocationChanged+=Reveal;
                    scroll.Resize+=Reveal;
                    scroll.VisibleChanged+=Reveal;
                }
                string id=bank+i;
                int y=((i-1)%4)*26;
                string label=bank switch{"Virtual"=>$"Virtual Output {i} function","GP"=>$"GP Out {i}",_=>ProteusLabel(bank,i)};
                var pinLabel=Caption(label,10,y,148,23);pinLabel.Name="outPin"+id;block.Controls.Add(pinLabel);
                if(bank!="Virtual"){
                    var hint=Caption("?",160,y,18,23);hint.ForeColor=Color.DeepSkyBlue;BindHelp(hint,HelpTopic.OutputConfig);block.Controls.Add(hint);
                }
                var value=Caption(initial,180,y,254,23);value.Name="outValue"+id;value.BackColor=Color.WhiteSmoke;value.ForeColor=Color.Black;
                value.AutoEllipsis=true;value.Cursor=Cursors.Hand;
                var clear=Command("×",434,y,22);clear.Name="outClear"+id;clear.ForeColor=Color.Red;clear.BackColor=Color.WhiteSmoke;clear.FlatAppearance.BorderSize=0;
                var select=Command("select...",461,y,70);select.Name="outSelect"+id;
                var test=Command("Test",572,y,48);test.Name="outTest"+id;test.Enabled=false;
                var help=Command("Help",624,y,49);
                block.Controls.AddRange([value,clear,select,Caption("---",537,y,32,23),test,help]);
                rows.Add(id,(bank,value,clear,test));outputAssignments.Add(id,ProteusDefault(bank,i,cylinderCount.SelectedIndex+1));
                void Pick(object? sender,EventArgs args){
                    using var dialog=new OutputPicker(bank,outputAssignments[id]);
                    if(dialog.ShowDialog(this)==DialogResult.OK)AssignOutput(id,dialog.Choice);
                }
                value.Click+=Pick;select.Click+=Pick;clear.Click+=(_,_)=>AssignOutput(id,"Disabled");
                help.Click+=(_,_)=>OpenDocumentation(OutputHelpTopic(id));
            }
        }
        AddBank("GP","GP Output Functions",16,"Disabled");
        AddBank("INJ","INJ Output Functions",16,"Injector output");
        AddBank("IGN","IGN Output Functions",12,"Ignition output");
        AddBank("Virtual","Virtual Outputs",12,"Disabled");
        void Fit(){foreach(var box in boxes)box.Width=Math.Max(686,scroll.ClientSize.Width-26);}
        scroll.Resize+=(_,_)=>Fit();page.VisibleChanged+=(_,_)=>Fit();
        bool Allowed(string id,string value)=>rows.TryGetValue(id,out var row)&&OutputChoices(row.Bank).Any(x=>x.Value==value);
        void Render(string id){
            var row=rows[id];string value=outputAssignments[id];row.Value.Text=value;
            row.Clear.Visible=value!="Disabled";row.Value.Width=value=="Disabled"?276:254;
            row.Test.Visible=value=="Disabled";
        }
        var overrides=new Dictionary<string,string>();
        if(file!=null&&File.Exists(file)){
            try{
                var saved=JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(file));
                if(saved==null||saved.Any(p=>!Allowed(p.Key,p.Value)))throw new InvalidDataException();
                foreach(var pair in saved)overrides[pair.Key]=outputAssignments[pair.Key]=pair.Value;
            }catch(Exception e) when(e is IOException or UnauthorizedAccessException or JsonException or InvalidDataException){
                scroll.Enabled=false;status.Text=L("revError");
            }
        }
        foreach(var id in rows.Keys)Render(id);
        cylinderCount.SelectedIndexChanged+=(_,_)=>{
            foreach(var bank in new[]{"INJ","IGN"})for(int n=1;n<=12;n++){
                string id=bank+n;
                if(overrides.ContainsKey(id))continue;
                outputAssignments[id]=ProteusDefault(bank,n,cylinderCount.SelectedIndex+1);
                Render(id);
            }
            changed();
        };
        bool Persist(Dictionary<string,string> next){
            if(file!=null){
                var tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
                try{
                    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
                    File.WriteAllText(tmp,JsonSerializer.Serialize(next));
                    FrameworkApi.Move(tmp,file,true);
                }catch(Exception e) when(e is IOException or UnauthorizedAccessException){status.Text=L("revError");return false;}
                finally{try{File.Delete(tmp);}catch(IOException){}catch(UnauthorizedAccessException){}}
            }
            return true;
        }
        bool busy=false;
        string Tx(string en,string pt,string de,string fr)=>lang switch{"pt"=>pt,"de"=>de,"fr"=>fr,_=>en};
        offline=Tx("Ctrl+S save to ECU · Ctrl+R load from ECU",
            "Ctrl+S gravar na ECU · Ctrl+R ler da ECU",
            "Strg+S in ECU speichern · Strg+R aus ECU laden",
            "Ctrl+S enregistrer dans le calculateur · Ctrl+R lire");
        var defaultsButton=new Button{Text="GP / INJ / IGN · Auto",Width=175,Dock=DockStyle.Right,
            FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(48,48,52),ForeColor=Color.White,Font=Font};
        title.Controls.Add(defaultsButton);
        defaultsButton.Click+=(_,_)=>{
            if(busy||!scroll.Enabled||MessageBox.Show(this,
                "Restore automatic GP / INJ / IGN assignments on this PC? Virtual outputs are preserved. Ctrl+S writes the ECU.",
                heading,MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            var keep=overrides.Where(pair=>pair.Key.StartsWith("Virtual",StringComparison.Ordinal)).ToDictionary(pair=>pair.Key,pair=>pair.Value);
            if(!Persist(keep))return;
            overrides=keep;
            foreach(var (bank,n) in new[]{("GP",16),("INJ",16),("IGN",12)})
                for(int i=1;i<=n;i++){
                    string id=bank+i;outputAssignments[id]=ProteusDefault(bank,i,cylinderCount.SelectedIndex+1);Render(id);
                }
            status.Text="Automatic · PC only · Ctrl+S to write ECU";changed();
        };
        if(scroll.Enabled)status.Text=offline;
        KeyDown+=async (_,e)=>{
            if(!page.Visible||!page.Enabled||!scroll.Enabled||!e.Control||e.Alt||e.Shift||e.KeyCode is not (Keys.S or Keys.R))return;
            e.SuppressKeyPress=true;
            if(busy||Flashing)return;
            var board=target;
            if(board==null||!Version.TryParse(board.Firmware,out var version)||version<new Version(0,1,42)){
                MessageBox.Show(this,"Proteus v0.7 · Firmware 0.1.42+ USB",heading);return;
            }
            busy=true;
            bool save=e.KeyCode==Keys.S;
            bool Current()=>!IsDisposed&&!page.IsDisposed&&page.Visible&&target==board&&!Flashing;
            try{
                var codec=new OutputCodec();
                var record=await Task.Run(()=>Usb.ExchangeOutputs(board));
                if(!Current())return;
                bool empty=record.Data.All(v=>v==0);
                if(!save&&empty){
                    MessageBox.Show(this,Tx("No stored assignments.","Sem configuração gravada.","Keine Zuordnung gespeichert.","Aucune configuration enregistrée."),heading);return;
                }
                var stored=empty?new Dictionary<string,string>():codec.Decode(record.Data);
                string question=save?Tx("Engine stopped on bench. Replace ECU output assignments?",
                    "Motor parado em bancada. Substituir a configuração de saídas da ECU?",
                    "Motor aus, Prüfstand. ECU-Ausgänge überschreiben?","Moteur arrêté au banc. Remplacer les affectations du calculateur ?"):
                    Tx("Replace local assignments?","Substituir as atribuições locais?","Lokale Zuordnungen ersetzen ?","Remplacer les affectations locales ?");
                if(MessageBox.Show(this,board.Serial+" · "+record.Revision+"\n"+question,heading,MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes||!Current())return;
                if(save){
                    var data=codec.Encode(overrides);
                    var check=await Task.Run(()=>Usb.ExchangeOutputs(board,new(record.Revision,data)));
                    if(!IsDisposed)MessageBox.Show(this,Tx("Saved and verified","Gravado e verificado","Gespeichert und geprüft","Enregistré et vérifié")+" · "+board.Serial+" · "+check.Revision,heading);
                }else{
                    if(!Persist(stored))return;
                    overrides=stored;
                    foreach(var (bank,n) in new[]{("GP",16),("INJ",16),("IGN",12),("Virtual",12)})
                        for(int i=1;i<=n;i++){
                            string id=bank+i;
                            outputAssignments[id]=stored.TryGetValue(id,out var v)?v:ProteusDefault(bank,i,cylinderCount.SelectedIndex+1);
                            Render(id);
                        }
                    status.Text=offline;changed();
                }
            }catch(Exception ex){
                if(!IsDisposed)MessageBox.Show(this,Tx("Operation not confirmed","Operação não confirmada","Vorgang nicht bestätigt","Opération non confirmée")+"\n"+ex.Message,heading);
            }finally{busy=false;}
        };
        assignOutput=(id,value)=>{
            if(busy||!scroll.Enabled||!Allowed(id,value)||outputAssignments[id]==value)return;
            if(!Persist(new Dictionary<string,string>(overrides){[id]=value}))return;
            overrides[id]=outputAssignments[id]=value;Render(id);status.Text=offline;changed();
        };
        return page;
    }
}
