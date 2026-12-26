using System.Text.Json;

namespace Tunuino;

internal sealed partial class StartWindow
{
    // Fixed captions share the row's paint pass. Interactive help and editors
    // remain real child controls with their original keyboard and mouse events.
    private readonly Dictionary<(Font font,string text),int> optionWidths=new();
    private int OptionWidth(string text,Font font){
        var key=(font,text);
        if(!optionWidths.TryGetValue(key,out var width)){
            width=TextRenderer.MeasureText(text,font).Width;
            if(optionWidths.Count>=4096)optionWidths.Clear();
            optionWidths[key]=width;
        }
        return width;
    }

    // Control.Visible inherits false from a hidden parent. Track the local
    // request so idle preparation skips controls disabled by the configuration.
    private class EditorPanel : Panel
    {
        internal bool RequestedVisible {get;private set;}=true;
        protected override void SetVisibleCore(bool value){
            RequestedVisible=value;
            base.SetVisibleCore(value);
        }
    }
    private sealed class SettingRow : EditorPanel
    {
        readonly string caption,unit;
        readonly int unitX;
        internal int CaptionWidth;
        internal SettingRow(string caption,string unit,bool wide,int? unitLeft=null){
            this.caption=caption;this.unit=unit;
            CaptionWidth=wide?218:174;
            unitX=unitLeft??(wide?350:306);
            AccessibleName=caption;
            AccessibleDescription=unit;
            DoubleBuffered=true;
        }
        protected override void OnPaint(PaintEventArgs e){
            base.OnPaint(e);
            const TextFormatFlags flags=TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis;
            if(caption.Length>0)TextRenderer.DrawText(e.Graphics,caption,Font,new Rectangle(0,0,CaptionWidth,23),ForeColor,flags);
            if(unit.Length>0)TextRenderer.DrawText(e.Graphics,unit,Font,new Rectangle(unitX,0,315,23),ForeColor,flags);
        }
    }
    private sealed class ScriptValueRow : Panel
    {
        private readonly string caption;
        readonly Action showHelp;
        internal Action? CreateFields;
        internal string InitialName="",InitialUnit="",InitialScale="";
        internal void Edit(){
            if(CreateFields is not {} build)return;
            CreateFields=null;
            build();
            TabStop=false;
            Invalidate();
        }
        protected override void OnGotFocus(EventArgs e){
            base.OnGotFocus(e);
            Edit();
            if(HasChildren)Controls[(ModifierKeys&Keys.Shift)!=0?2:0].Focus();
        }
        protected override void OnMouseDown(MouseEventArgs e){
            int index=e.X switch{>=137 and <237=>0,>=295 and <395=>1,>=470 and <675=>2,_=>-1};
            if(index>=0&&e.Y<23){
                Edit();
                var field=Controls[index];
                field.Focus();
                if(field is TextBox box){
                    box.SelectionStart=box.GetCharIndexFromPosition(new Point(e.X-field.Left,e.Y));
                    if(e.X-field.Left>=TextRenderer.MeasureText(box.Text,box.Font).Width-3)box.SelectionStart=box.TextLength;
                    box.SelectionLength=0;
                }else if(field is ComboBox pick&&e.Button==MouseButtons.Left)pick.DroppedDown=true;
            }
            base.OnMouseDown(e);
        }
        static readonly Rectangle NameHelp=new(116,0,18,21),ScaleHelp=new(451,0,18,21);
        static bool IsHelp(Point p)=>NameHelp.Contains(p)||ScaleHelp.Contains(p);
        protected override void OnMouseMove(MouseEventArgs e){
            base.OnMouseMove(e);
            Cursor=IsHelp(e.Location)?Cursors.Hand:Cursors.Default;
            // Prepare native fields under the pointer for normal selection, dragging and context menus.
            if(e.Y<23&&e.X is >=137 and <237 or >=295 and <395 or >=470 and <675)Edit();
        }
        protected override void OnMouseClick(MouseEventArgs e){
            base.OnMouseClick(e);
            if(e.Button==MouseButtons.Left&&IsHelp(e.Location))showHelp();
        }
        public ScriptValueRow(int slot,Action showHelp){
            SetStyle(ControlStyles.Selectable,true);
            TabStop=true;
            TabIndex=slot;
            this.showHelp=showHelp;
            DoubleBuffered=true;
            caption=$"RT-Val {slot} name";
            AccessibleName=caption;
        }
        protected override void OnPaint(PaintEventArgs e){
            base.OnPaint(e);
            void Draw(string value,int x,int width)=>TextRenderer.DrawText(e.Graphics,value,Font,
                new Rectangle(x,0,width,23),ForeColor,TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);
            if(!HasChildren){
                void Preview(int x,int width,string value,bool list=false){
                    var rect=new Rectangle(x,0,width,23);
                    e.Graphics.FillRectangle(list?SystemBrushes.Control:SystemBrushes.Window,rect);
                    ControlPaint.DrawBorder(e.Graphics,rect,SystemColors.WindowFrame,ButtonBorderStyle.Solid);
                    if(list)ControlPaint.DrawComboButton(e.Graphics,x+width-18,1,17,21,ButtonState.Flat);
                    TextRenderer.DrawText(e.Graphics,value,Font,new Rectangle(x+2,1,width-(list?21:4),21),
                        SystemColors.WindowText,TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
                }
                Preview(137,100,InitialName);
                Preview(295,100,InitialUnit);
                Preview(470,205,InitialScale,true);
            }
            Draw(caption,0,115);
            Draw("Unit:",251,41);
            Draw("Scale:",405,45);
            const TextFormatFlags flags=TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine;
            TextRenderer.DrawText(e.Graphics,"?",Font,NameHelp,Color.DeepSkyBlue,flags);
            TextRenderer.DrawText(e.Graphics,"?",Font,ScaleHelp,Color.DeepSkyBlue,flags);
        }
    }
    private sealed class OpenBoostData
    {
        public Dictionary<string,decimal> Values {get;set;}=new();
        public Dictionary<string,string> Labels {get;set;}=new();
    }
    private string OpenBoostTitle()=>language.Attribute("id")!.Value switch{"pt"=>"Pressão em malha aberta","de"=>"Ladedrucksteuerung (Open Loop)","fr"=>"Pression en boucle ouverte",_=>"Open loop Boost"};
    private string PidBoostTitle()=>language.Attribute("id")!.Value switch{"pt"=>"Pressão em malha fechada, PID","de"=>"Ladedruckregelung, PID","fr"=>"Pression en boucle fermée, PID",_=>"Closed Loop Boost, PID"};
    private string SolenoidTitle()=>language.Attribute("id")!.Value switch{"pt"=>"Pressão em malha fechada, solenoides","de"=>"Ladedruckregelung, Magnetventile","fr"=>"Pression en boucle fermée, électrovannes",_=>"Closed Loop Boost, Solenoids"};
    private string BoostTargetsTitle()=>language.Attribute("id")!.Value switch{"pt"=>"Pressão em malha fechada, objetivos","de"=>"Ladedruckregelung, Sollwerte","fr"=>"Pression en boucle fermée, consignes",_=>"Closed Loop Boost, Targets"};
    // Only the selected channel is needed to paint a closed selector. Populate
    // the native list before keyboard or mouse input and preserve its model index.
    internal sealed class ChannelSelector : ComboBox
    {
        string[]? choices;
        int saved;
        internal void Bind(string[] options,int selected,Action<int> changed){
            choices=options;saved=selected;
            Items.Add(options[selected]);SelectedIndex=0;
            SelectedIndexChanged+=(_,_)=>{if(choices==null && SelectedIndex>=0)changed(SelectedIndex);};
        }
        internal void SelectSaved(int index){
            if(choices==null){SelectedIndex=index;return;}
            saved=index;
            Items[0]=choices[index];
            SelectedIndex=0;
        }
        internal void LoadChoices(){
            if(choices is not {} options)return;
            BeginUpdate();
            try{
                Items.Clear();Items.AddRange(options);SelectedIndex=saved;
                AutoCompleteSource=AutoCompleteSource.ListItems;
                AutoCompleteMode=AutoCompleteMode.SuggestAppend;
                choices=null;
            }finally{EndUpdate();}
        }
        protected override void OnEnter(EventArgs e){LoadChoices();base.OnEnter(e);}
        protected override void OnDropDown(EventArgs e){LoadChoices();base.OnDropDown(e);}
        protected override void OnMouseWheel(MouseEventArgs e){LoadChoices();base.OnMouseWheel(e);}
    }

    private Panel OpenBoostPage(bool pid=false,bool solenoids=false,bool targetMode=false,bool antiLag=false,bool launch=false,bool rolling=false,bool shiftcut=false,bool blip=false,bool power=false,bool speedGear=false,bool wheelSetup=false,bool sensorSetup=false,bool speedLimit=false,bool distanceCounters=false,bool tractionSetup=false,bool targetSlip=false,bool canSettings=false,Action<int,int>? moduleTree=null,Action<string?,string[]>? protocolTree=null,bool obdInput=false,int canTool=-1,int canInput=0,int canOutput=0,bool sensorCalibration=false,bool engineCounters=false,bool filterCodes=false,int internalIndex=0,int mathIndex=0,int scriptPage=0,int userTable=0,bool ecuSupply=false,bool triggerHome=false,ComboBox? lambdaCount=null,int pulseInput=0,int analogInput=0,bool accelerometer=false,bool egtSensors=false,bool airCon=false,bool alternator=false,bool bsd=false,int extraIgnition=0,int extraFuel=0,bool lambdaTable=false,bool ignitionTable=false,bool fuelTable=false,bool dualVe=false,bool injectorResistance=false,int shutoffCylinders=0,int testCylinders=0,bool waterMeth=false,bool tdcPulse=false,int syncNumber=0,bool speedometer=false,bool starterMotor=false,bool powerHold=false,bool pumpPwm=false,bool pumpRelay=false,bool waterpump=false,Action<int,string>? pulseChanged=null,Action<bool>? pumpChanged=null){
        bool lambdaSensors=lambdaCount!=null;
        string lang=language.Attribute("id")!.Value;
        bool modules=moduleTree!=null,protocols=protocolTree!=null;
        bool syncPulse=syncNumber>0;
        string heading=extraIgnition>0?"Extra Ignition table "+extraIgnition:extraFuel>0?"Extra Fuel table "+extraFuel:lambdaTable?"Lambda table":ignitionTable?"Ignition angle table":fuelTable?"Fuel table":injectorResistance?"Injector resistance":shutoffCylinders>0?"Temporary cylinder shutoff":testCylinders>0?"Injection and ignition output test":waterMeth?"Water/Methanol Injection":tdcPulse?"TDC Pulse":syncPulse?$"Sync Pulse Out {syncNumber}":speedometer?"Speedometer output":starterMotor?"Starter motor control":powerHold?"Power hold":bsd?"BSD Protocol Input 1":waterpump?"Waterpump Control":alternator?"Alternator control":airCon?"AirCon Control":egtSensors?"EGT sensors":accelerometer?"Accelerometer":analogInput>0?$"AIN {analogInput}":pulseInput>0?$"Pulse {pulseInput}":lambdaSensors?"Lambda Sensors":triggerHome?"Trigger/Home inputs":ecuSupply?"ECU Supply":userTable>0?$"User table {userTable}":scriptPage>0?ScriptPages[scriptPage-1]:mathIndex>13?$"Rate of change {mathIndex-13}":mathIndex>10?$"Bit Builder {mathIndex-10}":mathIndex>0?$"Math channel {mathIndex}":internalIndex==25?"Virtual digital inputs":internalIndex>0?$"Internal output {internalIndex}":filterCodes?"Filters/error codes":engineCounters?"Engine counters":sensorCalibration?"Calibration":canOutput>0?$"CAN Output {canOutput}":canInput>0?$"CAN input value {canInput}":canTool==0?"CAN Analyzer":canTool>0?$"CAN Test Output {canTool}":obdInput?"CAN OBD2 input":protocols?"CAN Protocols":modules?"CAN Modules":canSettings?"CAN Bus Settings":targetSlip?"Traction control Target Slip":tractionSetup?"Traction control setup":distanceCounters?"Distance counters":speedLimit?"Speed limiter":sensorSetup?"Sensor setup":wheelSetup?"Wheel setup":speedGear?"Speed/Gear":power?"Power management":blip?"Throttle Blip":shiftcut?"Shiftcut":rolling?"Rolling Launch Ctrl":launch?"Launch control":(power||antiLag)?"Anti-lag":targetMode?BoostTargetsTitle():solenoids?SolenoidTitle():pid?PidBoostTitle():OpenBoostTitle();
        var page=new Panel{Name=extraIgnition>0?"extraIgnitionPage"+extraIgnition:extraFuel>0?"extraFuelPage"+extraFuel:lambdaTable?"lambdaTablePage":ignitionTable?"ignitionTablePage":fuelTable?"fuelTablePage":injectorResistance?"injectorResistancePage":shutoffCylinders>0?"cylinderShutoffPage":testCylinders>0?"injectionTestPage":waterMeth?"waterMethPage":tdcPulse?"tdcPulsePage":syncPulse?"syncPulsePage":speedometer?"speedometerPage":starterMotor?"starterMotorPage":powerHold?"powerHoldPage":bsd?"bsdPage":waterpump?"waterpumpPage":alternator?"alternatorPage":airCon?"airConPage":egtSensors?"egtSensorsPage":accelerometer?"accelerometerPage":analogInput>0?"analogInputPage":pulseInput>0?"pulseInputPage":lambdaSensors?"lambdaSensorsPage":triggerHome?"triggerHomePage":ecuSupply?"ecuSupplyPage":userTable>0?"userTablePage":scriptPage>0?"userScriptsPage":mathIndex>0?"mathPage":internalIndex>0?"internalOutputsPage":filterCodes?"filterCodesPage":engineCounters?"engineCountersPage":sensorCalibration?"sensorCalibrationPage":canOutput>0?"canOutputPage":canInput>0?"canInputPage":canTool>=0?"canToolPage":obdInput?"obdInputPage":protocols?"canProtocolsPage":modules?"canModulesPage":canSettings?"canSettingsPage":targetSlip?"targetSlipPage":tractionSetup?"tractionSetupPage":distanceCounters?"distanceCountersPage":speedLimit?"speedLimitPage":sensorSetup?"sensorSetupPage":wheelSetup?"wheelSetupPage":speedGear?"speedGearPage":power?"powerPage":blip?"blipPage":shiftcut?"shiftcutPage":rolling?"rollingPage":launch?"launchPage":(power||antiLag)?"antiLagPage":targetMode?"boostTargetsPage":solenoids?"boostSolenoidsPage":pid?"pidBoostPage":"openBoostPage",Text=heading,Visible=false,Dock=DockStyle.Fill};
        // Keep inherited styles stable across attach, parking and restore.
        page.Font=Font;
        page.ForeColor=ForeColor;
        page.BackColor=workspace.BackColor;
        var scroll=new Panel {Dock=DockStyle.Fill,AutoScroll=true};
        scroll.SuspendLayout();
        var title=Caption(heading,0,0,500,26);
        title.Padding=new Padding(12,0,0,0);title.Font=new Font(Font.FontFamily,11,FontStyle.Bold);title.Dock=DockStyle.Top;
        string offline=(antiLag||launch||rolling||shiftcut||blip||power||speedGear||wheelSetup||sensorSetup||speedLimit||distanceCounters||tractionSetup||targetSlip||canSettings||modules||protocols||obdInput||canTool>=0||canInput>0||canOutput>0||sensorCalibration||engineCounters||filterCodes||internalIndex>0||mathIndex>0||scriptPage>0||userTable>0||ecuSupply||triggerHome||lambdaSensors||pulseInput>0||analogInput>0||accelerometer||egtSensors||airCon||alternator||bsd||waterpump||powerHold||starterMotor||speedometer||syncPulse||extraIgnition>0||extraFuel>0||lambdaTable||ignitionTable||fuelTable||injectorResistance||shutoffCylinders>0||testCylinders>0||waterMeth||tdcPulse)?(lang switch{"pt"=>"As alterações nesta página ficam no PC e não são enviadas à ECU.","de"=>"Änderungen auf dieser Seite bleiben auf dem PC und werden nicht an das Steuergerät gesendet.","fr"=>"Les modifications de cette page restent sur le PC et ne sont pas envoyées au calculateur.",_=>"Changes on this page stay on the PC and are not sent to the ECU."}):lang switch{"pt"=>"Configuração local. Sem comando da válvula de pressão.","de"=>"Lokale Einstellungen ohne Ventilansteuerung.","fr"=>"Configuration locale sans commande de l’électrovanne.",_=>"Local settings only. No boost solenoid control."};
        // Keep status stable across channel changes and saves. USB connectivity
        // is displayed independently in the header and does not imply actuation.
        if(analogInput>0||lambdaSensors)offline=lang switch{
            "pt"=>"MAP + Wideband · Ler/gravar na ECU em Proteus v0.7 → AutoTune · Restantes campos locais",
            "de"=>"MAP + Wideband · ECU lesen/speichern unter Proteus v0.7 → AutoTune · Andere Felder lokal",
            "fr"=>"MAP + Wideband · Lecture/écriture ECU dans Proteus v0.7 → AutoTune · Autres champs locaux",
            _=>"MAP + Wideband · Read/write ECU under Proteus v0.7 → AutoTune · Other fields stay on PC"};
        if(triggerHome)offline=lang switch{
            "pt"=>"PMS · Ctrl+S gravar na ECU · Ctrl+R ler da ECU · Sem comando físico do motor",
            "de"=>"OT · Strg+S im Steuergerät speichern · Strg+R lesen · Keine Motoransteuerung",
            "fr"=>"PMH · Ctrl+S enregistrer dans le calculateur · Ctrl+R lire · Commande moteur inactive",
            _=>"TDC · Ctrl+S save to ECU · Ctrl+R read from ECU · Physical engine control inactive"};
        if(fuelTable||lambdaTable||ignitionTable)offline=lang switch{
            "pt"=>"Ctrl+S gravar mapa na ECU · Ctrl+R ler da ECU · Saídas físicas inativas",
            "de"=>"Strg+S Tabelle speichern · Strg+R aus Steuergerät lesen · Ausgänge inaktiv",
            "fr"=>"Ctrl+S enregistrer la table · Ctrl+R lire le calculateur · Sorties inactives",
            _=>"Ctrl+S save map to ECU · Ctrl+R load from ECU · Physical outputs inactive"};
        var status=Caption(offline,0,0,600,26);
        status.Dock=DockStyle.Bottom;
        status.Padding=new Padding(12,0,0,0);
        page.Controls.AddRange([scroll,title,status]);
        var file=injectorResistance||shutoffCylinders>0||testCylinders>0||engineCounters||preferenceFile==null?null:Path.ChangeExtension(preferenceFile,extraIgnition>0?$"extra-ignition-{extraIgnition}.json":extraFuel>0?$"extra-fuel-{extraFuel}.json":lambdaTable?"lambda-target.json":ignitionTable?"ignition-angle.json":fuelTable?"fuel-ve.json":waterMeth?"water-methanol.json":tdcPulse?"tdc-pulse.json":syncPulse?$"sync-pulse-{syncNumber}.json":speedometer?"speedometer.json":starterMotor?"starter-motor.json":powerHold?"power-hold.json":bsd?"bsd.json":waterpump?"waterpump.json":alternator?"alternator.json":airCon?"aircon.json":egtSensors?"egt-sensors.json":accelerometer?"accelerometer.json":analogInput>0?$"analog-input-{analogInput}.json":pulseInput>0?$"pulse-input-{pulseInput}.json":lambdaSensors?"lambda-sensors.json":triggerHome?"trigger-home.json":ecuSupply?"ecu-supply.json":userTable>0?$"user-table-{userTable}.json":scriptPage>0?$"user-scripts-{scriptPage}.json":mathIndex>0?$"math-channel-{mathIndex}.json":internalIndex>0?$"internal-output-{internalIndex}.json":filterCodes?"advanced-filters.json":sensorCalibration?"advanced-calibration.json":canOutput>0?$"can-output-{canOutput}.json":canInput>0?$"can-input-{canInput}.json":canTool>=0?$"can-tool-{canTool}.json":obdInput?"can-obd2-input.json":protocols?"can-protocols.json":modules?"can-modules.json":canSettings?"can-bus-settings.json":targetSlip?"target-slip.json":tractionSetup?"traction-control-setup.json":distanceCounters?"distance-counters.json":speedLimit?"speed-limiter.json":sensorSetup?"sensor-setup.json":wheelSetup?"wheel-setup.json":speedGear?"speed-gear.json":power?"power-management.json":blip?"throttle-blip.json":shiftcut?"shiftcut.json":rolling?"rolling-launch.json":launch?"launch.json":(power||antiLag)?"anti-lag.json":targetMode?"boost-targets.json":solenoids?"boost-solenoids.json":pid?"boost-pid.json":"boost-open.json");
        var model=new OpenBoostData();
        var source=file;
        if(source!=null && File.Exists(source)){
            try{model=JsonSerializer.Deserialize<OpenBoostData>(File.ReadAllText(source))??throw new InvalidDataException();}
            catch(Exception e) when(e is IOException or InvalidDataException or UnauthorizedAccessException or JsonException){
                status.Text=L("revError");scroll.Enabled=false;
            }
        }
        var data=model.Values;
        var axes=new List<NumericUpDown[]>();
        void Save(){
            if(axes.Any(row=>!((tractionSetup||blip||targetMode&&(row[0].Name.StartsWith("bt2")||row[0].Name.StartsWith("bt3")))&&row.All(n=>n.Value==0))&&row.Zip(row.Skip(1)).Any(pair=>pair.First.Value>=pair.Second.Value))){
                status.Text=L("fi45");return;
            }
            if(!scroll.Enabled)return;
            status.Text=offline;
            if(file==null)return;
            var tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
                File.WriteAllText(tmp,JsonSerializer.Serialize(model));
                FrameworkApi.Move(tmp,file,true);
            }catch(Exception e) when(e is IOException or UnauthorizedAccessException){status.Text=L("revError");}
            finally{try{File.Delete(tmp);}catch(IOException){}catch(UnauthorizedAccessException){}}
        }
        Panel Group(string text){
            var box=new EditorPanel {Font=Font,ForeColor=ForeColor,BackColor=PanelColor,Width=710,Visible=false};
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
            BindHelp(link,extraIgnition>0?HelpTopic.ExtraIgnition:extraFuel>0?HelpTopic.ExtraFuel:lambdaTable?HelpTopic.Lambda:ignitionTable?HelpTopic.IgnitionSettings:fuelTable?HelpTopic.Injection:shutoffCylinders>0?HelpTopic.CylinderShutoff:testCylinders>0?HelpTopic.InjectionTest:waterMeth?HelpTopic.WaterMeth:tdcPulse?HelpTopic.TdcPulse:syncPulse?HelpTopic.SyncPulse:speedometer?HelpTopic.Speedometer:starterMotor?HelpTopic.StarterMotor:pumpPwm?HelpTopic.PumpPwm:pumpRelay?HelpTopic.PumpRelay:powerHold?HelpTopic.PowerHold:bsd||waterpump?HelpTopic.Bsd:alternator?HelpTopic.Alternator:airCon?HelpTopic.AirCon:egtSensors?HelpTopic.EgtSensors:accelerometer?HelpTopic.Accelerometer:analogInput>0?HelpTopic.AnalogInputs:pulseInput>0?HelpTopic.PulseInputs:lambdaSensors?HelpTopic.LambdaSensors:triggerHome?HelpTopic.TriggerHome:userTable>0?HelpTopic.UserTables:scriptPage>0?ScriptHelp[scriptPage-1]:mathIndex>13?HelpTopic.RateChange:mathIndex>10?HelpTopic.BitBuilder:mathIndex>0?HelpTopic.MathChannels:internalIndex>0?HelpTopic.InternalOutputs:filterCodes?HelpTopic.FilterCodes:sensorCalibration?HelpTopic.SensorCalibration:canOutput>0?HelpTopic.CanOutput:canInput>0?HelpTopic.CanInput:canTool==0?HelpTopic.CanAnalyzer:canTool>0?HelpTopic.CanTest:obdInput?HelpTopic.ObdInput:protocols?HelpTopic.CanProtocols:modules?HelpTopic.CanModules:canSettings?HelpTopic.CanSettings:targetSlip?HelpTopic.TargetSlip:tractionSetup?HelpTopic.TractionSetup:distanceCounters?HelpTopic.DistanceCounters:speedLimit?HelpTopic.SpeedLimit:sensorSetup?HelpTopic.SensorSetup:wheelSetup?HelpTopic.WheelSetup:speedGear?HelpTopic.SpeedGear:power?HelpTopic.PowerManagement:blip?HelpTopic.ThrottleBlip:shiftcut?HelpTopic.Shiftcut:rolling?HelpTopic.RollingLaunch:launch?HelpTopic.Launch:(power||antiLag)?HelpTopic.AntiLag:targetMode?HelpTopic.BoostTargets:solenoids?HelpTopic.BoostSolenoids:pid?HelpTopic.BoostPid:HelpTopic.OpenBoost);owner.Controls.Add(link);
        }
        Label Center(Panel owner,string text,int x,int y,int width){
            var label=Caption(text,x,y,width,20);label.TextAlign=ContentAlignment.MiddleCenter;
            owner.Controls.Add(label);return label;
        }
        decimal Read(string key,decimal initial,decimal min,decimal max){
            decimal n=data.GetValueOrDefault(key,initial);
            if(n<min||n>max){scroll.Enabled=false;status.Text=L("revError");return initial;}
            return data[key]=n;
        }
        bool bindingChannel=false;
        var reloadFields=alternator||mathIndex is >=1 and <=10||canInput>0||canOutput>0||analogInput>0||canTool>0||internalIndex is >=1 and <=24?new List<Action>():null;
        ChannelSelector ChannelPick(Panel row,string key,string[] options){
            var box=new ChannelSelector{Name=key,DropDownStyle=ComboBoxStyle.DropDownList,
                Left=scriptPage==2?244:200,Width=415};
            box.Bind(options,(int)Read(key,0,0,options.Length-1),index=>{if(bindingChannel)return;data[key]=index;Save();});
            reloadFields?.Add(()=>box.SelectSaved((int)Read(key,0,0,options.Length-1)));
            row.Controls.Add(box);return box;
        }
        void BindChannels(int current,string prefix,Action<int> update){
            var cache=new Dictionary<int,(OpenBoostData settings,bool enabled,string message)>();
            page.Tag=(Action<int>)(next=>{
                if(next==current)return;
                cache[current]=(model,scroll.Enabled,status.Text);
                var nextFile=preferenceFile==null?null:Path.ChangeExtension(preferenceFile,$"{prefix}-{next}.json");
                if(!cache.TryGetValue(next,out var state)){
                    state=(new OpenBoostData(),true,offline);
                    try{
                        if(nextFile!=null&&File.Exists(nextFile)){
                            var saved=JsonSerializer.Deserialize<OpenBoostData>(File.ReadAllText(nextFile));
                            if(saved?.Values==null||saved.Labels==null)throw new InvalidDataException();
                            state.settings=saved;
                        }
                    }catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException){
                        state=(new OpenBoostData(),false,L("revError"));
                    }
                }
                bindingChannel=true;
                scroll.SuspendLayout();
                try{
                    current=next;file=nextFile;model=state.settings;data=model.Values;
                    scroll.Enabled=state.enabled;status.Text=state.message;
                    scroll.AutoScrollPosition=Point.Empty;
                    update(next);
                }finally{bindingChannel=false;scroll.ResumeLayout(true);}
            });
        }
        static void SearchOnFocus(ComboBox selector){
            void Activate(object? sender,EventArgs args){
                selector.Enter-=Activate;
                selector.AutoCompleteSource=AutoCompleteSource.ListItems;
                selector.AutoCompleteMode=AutoCompleteMode.SuggestAppend;
            }
            selector.Enter+=Activate;
        }
        ComboBox Pick(Panel row,string key,int initial,params string[] items){
            var c=new ComboBox{Name=key,Left=(triggerHome||scriptPage==2||filterCodes||protocols||sensorSetup||speedGear||power||antiLag||powerHold||waterpump||speedometer)?244:200,Width=(antiLag||launch)?130:165,DropDownStyle=ComboBoxStyle.DropDownList};
            c.Items.AddRange(items);
            bool decoderChoice=triggerHome && key=="trDecoder";
            bool multiChoice=triggerHome && key=="trMulti";
            int Index(int fallback)=>decoderChoice?DecoderIndex((int)Read(key,fallback,-1,Trigger_decs.Length-1)):multiChoice?MultiIndex((int)Read(key,fallback,0,7)):(int)Read(key,fallback,0,c.Items.Count-1);
            c.SelectedIndex=Index(initial);
            c.SelectedIndexChanged+=(_,_)=>{
                if(bindingChannel || ((multiChoice || decoderChoice) && c.SelectedIndex<0))return;
                data[key]=decoderChoice?DecoderId(c.SelectedIndex):multiChoice?MultiId(c.SelectedIndex):c.SelectedIndex;Save();
            };
            reloadFields?.Add(()=>c.SelectedIndex=Index(key=="ioAOperator"?(internalIndex<=6?2:0):initial));
            row.Controls.Add(c);return c;
        }
        NumericUpDown Cell(Panel owner,string key,decimal initial,int digits,decimal min,decimal max,int x=200,int y=0,int width=100){
            var n=new MatrixNumber{Name=key,Minimum=min,Maximum=max,DecimalPlaces=digits,
                Increment=digits==0?1:digits==1?.1m:digits==2?.01m:.001m,Value=Read(key,initial,min,max),
                Left=(triggerHome||sensorSetup||speedGear||power||waterpump||speedometer)&&x==200&&y==0?244:x,Top=y,Width=width,TextAlign=HorizontalAlignment.Center,BorderStyle=BorderStyle.FixedSingle};
            reloadFields?.Add(()=>n.Value=Read(key,key=="ctLength"?(canTool==1?8:1):key=="ioAValue"?(internalIndex==1?2000:0):initial,min,max));
            n.ValueChanged+=(_,_)=>{if(bindingChannel)return;data[key]=n.Value;Save();};
            owner.Controls.Add(n);return n;
        }
        
        var groups=new List<(Panel box,List<(Panel field,Func<bool> show)> fields)>();
        var conditions=new Dictionary<Panel,Func<bool>>();
        // Keep the frame in its original layout slot. Build optional table controls
        // once, when both the section and the row are enabled (including on restore).
        var pendingTables=new Dictionary<Panel,Action>();
        bool arranging=false,ready=false;
        void Section(string text,Func<bool>? condition=null){
            var box=Group(text);
            if(!ready)box.SuspendLayout();
            conditions[box]=condition??(()=>true);
            groups.Add((box,new()));
        }
        void SensorCalibrationRow(){
            Section("Proteus v0.7 · AutoTune");
            var holder=Row("MAP + Wideband");
            var open=new Button{Text=lang=="pt"?"Calibração e memória da ECU…":"Calibration and ECU storage…",Left=200,Width=260,Height=24,FlatStyle=FlatStyle.Flat,ForeColor=Color.White};
            open.Click+=(_,_)=>SensorDialog(lang=="pt");
            holder.Controls.Add(open);
        }
        Panel Row(string text,string unit="",Func<bool>? show=null){
            bool wide=triggerHome||scriptPage==2||filterCodes||protocols||sensorSetup||speedGear||power||antiLag||powerHold||waterpump||speedometer;
            bool multiline=launch&&unit.Length>50;
            var row=new SettingRow(text,multiline?"":unit,wide){Font=Font,ForeColor=ForeColor,Left=10,Width=680,Height=25};
            if(!ecuSupply&&(!accelerometer||text=="Exponential smoothing alpha")&&(canOutput==0||text!="Description")&&(!modules||!text.StartsWith("Expansion module ")))Help(row,wide?220:176,0);
            if(multiline){
                row.Height=41;
                var note=Caption(unit,306,0,370,40);
                note.AutoEllipsis=false;
                note.TextAlign=ContentAlignment.TopLeft;
                row.Controls.Add(note);
            }
            groups[^1].box.Controls.Add(row);groups[^1].fields.Add((row,show??(()=>true)));return row;
        }
        TableFrame Table(string text,int height,Func<bool>? show=null){
            var t=new TableFrame{Height=height};
            t.Attach(groups[^1].box,Caption(text,12,0,270,18),22);
            groups[^1].fields.Add((t,show??(()=>true)));
            return t;
        }
        // Keep row models available to persistence and keyboard navigation. Limit
        // native controls to the viewport plus a margin for tab and wheel movement.
        var buildRows=new Dictionary<Panel,Action>();
        bool windowRows=scriptPage==2 || scriptPage==4;
        bool updatingRows=false;
        void RevealRows(){
            if(!windowRows||!ready||arranging||updatingRows||scroll.IsDisposed||scroll.Disposing)return;
            updatingRows=true;
            try{
                foreach(var (box,fields) in groups){
                    box.SuspendLayout();
                    try{
                        foreach(var (field,_) in fields){
                            int top=box.Top+field.Top;
                            bool show=top<scroll.ClientSize.Height+52 && top+field.Height>=-52;
                            if(!show&&field.ContainsFocus)continue;
                            // Keep tab entry at both ends of the viewport available.
                            if(show&&field is ScriptValueRow rt&&(top<53||top+52>=scroll.ClientSize.Height))rt.Edit();
                            if(show&&buildRows.TryGetValue(field,out var create)){
                                field.SuspendLayout();
                                try{create();buildRows.Remove(field);}
                                finally{field.ResumeLayout(true);}
                            }
                            field.Visible=show;
                        }
                    }finally{box.ResumeLayout(false);}
                }
            }finally{updatingRows=false;}
        }
        Size arrangedSize=Size.Empty;
        void Arrange(){
            if(!ready||arranging)return;
            arrangedSize=scroll.ClientSize;
            arranging=true;
            scroll.SuspendLayout();
            try{
                int top=scroll.AutoScrollPosition.Y+4;
                foreach(var (box,fields) in groups){
                    if(!conditions[box]()){box.Visible=false;continue;}
                    box.SuspendLayout();
                    try{
                        int y=23;
                    foreach(var (field,show) in fields){
                        bool on=show();
                        if(!on){if(!windowRows)field.Visible=false;continue;}
                        if(pendingTables.TryGetValue(field,out var populate)){
                            field.SuspendLayout();
                            try{populate();pendingTables.Remove(field);}
                            finally{field.ResumeLayout(true);}
                        }
                        field.Top=y;
                        if(!windowRows)field.Visible=true;
                        y+=field.Height+(field is TableFrame?8:1);
                    }
                    box.SetBounds(10+scroll.AutoScrollPosition.X,top,Math.Max(710,scroll.ClientSize.Width-28),y+7);
                    }finally{box.ResumeLayout(true);}
                    box.Visible=true;
                    top=box.Bottom+5;
                }
            }finally{
                try{scroll.ResumeLayout(true);}
                finally{arranging=false;}
            }
            RevealRows();
        }
        void Curve(string key,string name,string axisName,string unit,decimal[] temps,decimal[] limits,int digits,Func<bool> show){
            int cw=power?44:52;
            var frame=Table(name,106,show);
            if(pid||speedLimit||key.EndsWith("Blend")||key.StartsWith("ob")||targetMode&&key.EndsWith("Extra")){pendingTables.Add(frame,Populate);return;}
            Populate();
            void Populate(){
                if(extraIgnition>0||extraFuel>0||filterCodes||tractionSetup||launch||power&&key!="pmRpm")Help(frame,8,16);
                Center(frame,unit,98,15,cw*temps.Length);Center(frame,axisName,98,82,cw*temps.Length);
                var section=new Panel{Name=key+"Section",Visible=false,Left=8,Top=106,Width=520,Height=208};
                frame.Controls.AddRange([section,new Panel{Left=40,Top=59,Width=58,Height=23,BackColor=Color.White}]);
                var xs=temps.Select((v,i)=>Cell(frame,key+"X"+i,v,power?3:digits,(pid||targetMode)?-2500:0,filterCodes?65535:2500,98+cw*i,59,cw)).ToArray();
                axes.Add(xs);
                var cells=limits.Select((v,i)=>Cell(frame,key+"Value"+i,v,(filterCodes||targetMode||launch||power)?digits:1,power?(key=="pmMin"?-5000:0):launch&&digits==1?-180:targetMode&&digits==1?-5000:0,(extraIgnition>0||extraFuel>0||tractionSetup||speedLimit)?100:power?(key=="pmRpm"?30000:key=="pmMax"?5000:key=="pmTimeCut"?100:1000):launch?(digits==0?30000:180):targetMode?5000:1000,98+cw*i,36,cw)).ToArray();
                section.Paint+=(_,e)=>{
                    var axis=xs;
                    var data=cells.Select(c=>c.Value).ToArray();
                    decimal low=Math.Min(0,data.Min()-10),high=Math.Max(0,data.Max())+10;
                    if(data.Min()>=0)low=0;
                    var g=e.Graphics;
                    int w=section.Width-105;
                    if(w<30||axis.Zip(axis.Skip(1)).Any(p=>p.First.Value>=p.Second.Value))return;
                    void LabelAt(string text,float x,float y)=>g.DrawString(text,section.Font,Brushes.White,x,y);
                    LabelAt("Section graph view",66,0);
                    var state=g.Save();
                    g.TranslateTransform(0,145);g.RotateTransform(-90);
                    LabelAt(unit,0,0);
                    g.Restore(state);
                    LabelAt(axisName,65+(w-g.MeasureString(axisName,section.Font).Width)/2,184);
                    g.FillRectangle(Brushes.DarkGray,65,20,w,140);
                    for(int j=0;j<=6;j++){
                        float y=160-j*140f/6;
                        g.DrawLine(Pens.Gray,65,y,65+w,y);
                        LabelAt((low+(high-low)*j/6).ToString("0.0"),16,y-7);
                    }
                    var line=new PointF[axis.Length];
                    float edge=-1;
                    for(int j=0;j<axis.Length;j++){
                        float x=65+w*(float)((axis[j].Value-axis[0].Value)/(axis[^1].Value-axis[0].Value));
                        line[j]=new PointF(x,160-140*(float)((data[j]-low)/(high-low)));
                        g.DrawLine(Pens.Gray,x,20,x,160);
                        string tick=axis[j].Value.ToString("0.##");
                        float width=g.MeasureString(tick,section.Font).Width;
                        if(x-width/2>edge){LabelAt(tick,x-width/2,162);edge=x+width/2;}
                    }
                    g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    using var red=new Pen(Color.Red,2);
                    g.DrawLines(red,line);
                    foreach(var pt in line)g.DrawEllipse(red,pt.X-3,pt.Y-3,6,6);
                };
                void ShowSection(bool on){
                    section.Visible=on;
                    frame.Height=on?320:106;
                    Arrange();
                }
                foreach(var n in cells.Concat(xs)){
                    n.Enter+=(_,_)=>ShowSection(false);
                    n.ValueChanged+=(_,_)=>section.Invalidate();
                }
                ShadeCells(xs,true);ShadeCells(cells);
                EditRow(xs,true);EditRow(cells,false,xs);
                ((MatrixCanvas)cells[0].Parent!).Prepare(cells,xs);
                AttachAxes(frame,key,()=>Snapshot(cells,xs,axisName,unit),new Rectangle(40,36,58,23),Arrange,
                        new[]{cells[0].ContextMenuStrip,xs[0].ContextMenuStrip},accX:xs);
                    var slot=frame.Controls.Find(key+"ExtraYSlot",false).Single();
                    slot.MouseDown+=(_,e)=>{if(e.Button==MouseButtons.Left){section.Visible=true;frame.Height=320;Arrange();}};
            }
        }

        void AntiMap(string key,string name,string unit,decimal[] values,decimal min,decimal max){
            bool air=key=="alAir";

            string yLabel=air?"MAP (kPa)":"Throttle position (%)";
            decimal[] xs=air ? [80,90,105,110] : [1000,2000,3000,4000];
            decimal[] ys=air ? [99.9m,133,166.8m,199.9m] : [0,3.3m,6.7m,10];
            MotorsportMap(key,name,unit,xs,ys,values,1,min,max,yLabel,air:air);
        }
        void MotorsportMap(string key,string name,string unit,decimal[] xs,decimal[] ys,decimal[] values,int digits,decimal min,decimal max,string yLabel,Func<bool>? show=null,bool air=false,string? horizontal=null,int xDigits=0,int yDigits=1){
            int cw=(lambdaTable||ignitionTable||fuelTable)?54:power?48:56;
            int nx=xs.Length,ny=ys.Length,width=nx*cw,baseline=23*(ny+1);
            if(values.Length!=nx*ny)throw new ArgumentException(name);
            string xLabel=horizontal??(air?"Coolant temp (°C)":"RPM (rpm)");
            var frame=Table(name,baseline+94,show);
            if(speedLimit){pendingTables.Add(frame,Populate);return;}
            Populate();
            void Populate(){
                var grid=new MatrixCanvas{Name=key+"Grid",Left=7,Top=39,Width=90+width,Height=baseline+50};
                grid.SuspendLayout();
                try{
                    var graph=new SurfacePanel{Name=key+"Graph",Visible=false};
                    frame.Controls.AddRange([grid,graph]);
                    if(!air)Help(frame,8,15);
                    Center(grid,unit,90,0,width);Center(grid,xLabel,90,baseline+24,width);
                    grid.Paint+=(_,e)=>{
                        var state=e.Graphics.Save();e.Graphics.TranslateTransform(0,baseline-1);e.Graphics.RotateTransform(-90);
                        e.Graphics.DrawString(yLabel,grid.Font,Brushes.White,0,0);e.Graphics.Restore(state);
                    };

                    var x=xs.Select((v,i)=>Cell(grid,key+"X"+i,v,air?1:xDigits,air?-100:0,air?300:30000,90+cw*i,baseline,cw)).ToArray();
                    var y=ys.Select((v,i)=>Cell(grid,key+"Y"+i,v,blip?0:yDigits,power?-5000:key=="scTime"?-100:0,(extraIgnition==3||power||fuelTable||lambdaTable||ignitionTable)?5000:(extraFuel==3||blip||speedLimit)?30000:(air||shiftcut)?5000:100,24,baseline-23*(i+1),66)).ToArray();
                    foreach(var axis in new[]{x,y}){axes.Add(axis);EditRow(axis,true);ShadeCells(axis,true);}
                    var cells=values.Select((v,i)=>Cell(grid,key+"Value"+i,v,digits,min,max,90+cw*(i%nx),23+23*(i/nx),cw)).ToArray();
                    foreach(var row in cells.Chunk(nx))EditRow(row,false,x);
                    ShadeCells(cells);
                    if((power||fuelTable||lambdaTable||ignitionTable)&&nx>13){
                        grid.AutoScroll=true;
                        grid.Height+=SystemInformation.HorizontalScrollBarHeight+2;
                        frame.Resize+=(_,_)=>grid.Width=90+cw*FrameworkApi.Clamp((frame.Width-106)/cw,1,nx);
                    }
                    MatrixViews(key,frame,grid,graph,cells,x,y,()=>unit,()=>xLabel,()=>yLabel,Arrange);
                    if(key is "fuelVE" or "lambdaMain" or "igMain"){
                        BindMainTable(page,scroll,status,lang,name,key=="fuelVE"?0:key=="lambdaMain"?1:2,x,y,cells,next=>{
                            var fields=x.Concat(y).Concat(cells).ToArray();
                            for(int i=0;i<fields.Length;i++)
                                if(next[i]<fields[i].Minimum||next[i]>fields[i].Maximum)throw new InvalidDataException(name);
                            bindingChannel=true;
                            try{
                                for(int i=0;i<fields.Length;i++){
                                    fields[i].Value=next[i];data[fields[i].Name]=next[i];
                                }
                            }finally{bindingChannel=false;}
                            ShadeCells(cells);grid.Invalidate(true);graph.Invalidate();Save();
                        });
                    }
                }finally{grid.ResumeLayout(true);}
                grid.LocationChanged+=(_,_)=>{if(grid.Top<39)grid.Top=39;};
                grid.Top=39;
            }
        }
        void Map(string key,bool extra,Func<bool> show){
            bool blankTarget=targetMode&&key!="bt1";
            int nx=blankTarget?2:targetMode?4:pid?8:extra?6:11,ny=blankTarget?2:targetMode?5:extra?6:8;
            int width=nx*48,baseline=23*(ny+1);
            string xLabel="RPM (rpm)",yLabel=blankTarget?xLabel:targetMode?"Throttle position (%)":pid?"Boost Target MAP (kPa)":extra?"VSS Speed (km/h)":"MAP (kPa)",unit=targetMode?"Target (kPa)":extra?"adjustment (%)":"% duty";
            var frame=Table(targetMode?"Target Boost table "+key[^1]:pid?"Open loop duty":extra?"Extra adjustment table":"Boost duty",baseline+94,show);
            if(extra){pendingTables.Add(frame,Populate);return;}
            Populate();
            void Populate(){
                var grid=new MatrixCanvas{Name=key+"Grid",Left=7,Top=39,Width=90+width,Height=baseline+50};
                grid.SuspendLayout();
                try{
                    var graph=new SurfacePanel{Name=key+"Graph",Visible=false};
                    frame.Controls.AddRange([grid,graph]);
                    if(!extra&&!pid)Help(grid,0,0);
                    Center(grid,unit,90,0,width);Center(grid,xLabel,90,baseline+24,width);
                    grid.Paint+=(_,e)=>{
                        var state=e.Graphics.Save();e.Graphics.TranslateTransform(0,baseline-3);e.Graphics.RotateTransform(-90);
                        e.Graphics.DrawString(yLabel,Font,Brushes.White,0,0);e.Graphics.Restore(state);
                    };
                    decimal[] ys=blankTarget ? [0,0] : targetMode ? [0,25,50,75,100] : pid ? [99.9m,142.7m,185.4m,228.9m,271.6m,314.4m,357.1m,399.9m] : extra ? [0,50.1m,99.9m,150,200,249.9m]:[100,120,140,160,180,200,220,240];
                    var x=Enumerable.Range(0,nx).Select(i=>Cell(grid,key+"X"+i,blankTarget?0:targetMode?new[]{3000,4667,6333,8000}[i]:pid?1000*(i+1):extra?1000+1400*i:3000+500*i,0,0,30000,90+48*i,baseline,48)).ToArray();
                    var y=ys.Select((v,i)=>Cell(grid,key+"Y"+i,v,blankTarget?0:1,0,blankTarget?30000:targetMode?100:5000,24,baseline-23*(i+1),66)).ToArray();
                    foreach(var axis in new[]{x,y}){axes.Add(axis);EditRow(axis,true);ShadeCells(axis,true);}
                    var cells=Enumerable.Range(0,nx*ny).Select(i=>{
                        int row=i/nx;
                        decimal v=blankTarget?0:targetMode?new decimal[]{200,200,175,137.5m,100}[row]:pid?(row switch{7=>0m,6=>26.7m,5=>53.3m,_=>80m}):extra?(row<4?100:80):(row<5?35:90);
                        return Cell(grid,key+"Value"+i,v,1,extra?-100:0,targetMode?5000:extra?1000:100,90+48*(i%nx),23+23*row,48);
                    }).ToArray();
                    foreach(var row in cells.Chunk(nx))EditRow(row,false,x);
                    ShadeCells(cells);
                    MatrixViews(key,frame,grid,graph,cells,x,y,()=>unit,()=>xLabel,()=>yLabel,Arrange);
                }finally{grid.ResumeLayout(true);}
                grid.LocationChanged+=(_,_)=>{if(grid.Top<39)grid.Top=39;};
                grid.Top=39;
            }
        }
        void Scalar(string key,string name,string unit,decimal initial,Func<bool> show,int digits=1,decimal min=0,decimal max=5000,bool help=false){
                var frame=Table(name,106,show);
            if(pid||key.EndsWith("Blend")||targetMode&&key.Contains("Extra")){pendingTables.Add(frame,Populate);return;}
            Populate();
            void Populate(){
                    if(help)Help(frame,8,16);
                    Center(frame,unit,98,15,160);
                    var value=Cell(frame,key+"Value",initial,digits,min,max,98,36,58);
                    EditRow([value]);ShadeCells([value]);
                    frame.Controls.Add(new Panel{Left=40,Top=59,Width=58,Height=23,BackColor=Color.White});
                    AttachAxes(frame,key,()=>Snapshot([value],[],"",unit),new Rectangle(40,36,58,23),Arrange,[value.ContextMenuStrip],scalar:true);
                    frame.Controls.Find(key+"ExtraXSlot",false).Single().SetBounds(value.Left,value.Bottom,value.Width,value.Height);
            }
            }
        void OfflineButton(Panel row,string text,string id="",int left=478,int width=155){
            var button=new Button{Name=id,Text=text,Left=left,Width=width,Height=24,Enabled=false,FlatStyle=FlatStyle.Flat};
            button.Paint+=(_,e)=>{
                var bounds=button.ClientRectangle;
                e.Graphics.Clear(Color.FromArgb(49,49,51));
                e.Graphics.DrawRectangle(Pens.Gray,0,0,bounds.Width-1,bounds.Height-1);
                TextRenderer.DrawText(e.Graphics,text,button.Font,bounds,Color.LightGray,
                    TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
            };
            foreach(Control item in row.Controls)
                if(item.Left==350)item.Width=122;
            row.Controls.Add(button);
            button.BringToFront();
        }
        void OutputSource(Panel row,string key,string initial){
            var display=new TextBox{Name=key,ReadOnly=true,Text=model.Labels.GetValueOrDefault(key,initial),Left=speedometer?244:200,Width=speedometer?190:260};
            var choose=new Button{Name=key+"Pick",Left=speedometer?436:462,Width=32,Height=23,Text="...",FlatStyle=FlatStyle.Flat,ForeColor=Color.White};
            choose.Click+=(_,_)=>{
                if(PickChannel() is string channel){
                    display.Text=channel;model.Labels[key]=channel;Save();
                }
            };
            reloadFields?.Add(()=>display.Text=model.Labels.GetValueOrDefault(key,initial));
            row.Controls.AddRange([display,choose]);
        }
        if(extraIgnition>0){
            string eiKey="extraIgnition"+extraIgnition,eiTitle="Extra ignition table "+extraIgnition;
            Section(eiTitle);
            var eiDescription=new TextBox{Name=eiKey+"Description",Left=200,Width=110,Text=model.Labels.GetValueOrDefault(eiKey,"")};
            eiDescription.TextChanged+=(_,_)=>{model.Labels[eiKey]=eiDescription.Text;Save();};
            Row("Description").Controls.Add(eiDescription);
            string[] eiModes=[
                "No function","Add +/- degrees to main Ignition table",
                "Add +/- degrees to main Ignition table when input active",
                "Add +/- degrees to main Ignition table with blending table",
                $"Blend Main Ignition table to Extra table {extraIgnition} with blending table"];
            var eiMode=Pick(Row($"Extra ign table {extraIgnition} function"),eiKey+"Mode",0,extraIgnition<=3?eiModes:eiModes.Take(2).ToArray());
            eiMode.Width=extraIgnition<=3?420:290;
            if(extraIgnition<=3){
                decimal[] eiX=extraIgnition switch{
                    1=>[0,2000,4000,6000,8000],2=>[0,1750,3500,5250,7000],_=>[0,1500,3000,4500,6000]};
                decimal[] eiY=extraIgnition switch{
                    1=>[0,20,40,60,80,100],2=>[0,33.3m,66.7m,100],_=>[20,246.8m,473.6m,699.8m]};
                MotorsportMap(eiKey,eiTitle,"Adjustment (degrees)",eiX,eiY,new decimal[eiX.Length*eiY.Length],1,-180,180,
                    extraIgnition==3?"MAP (kPa)":"Throttle position (%)");
                bool EiBlending()=>eiMode.SelectedIndex is 3 or 4;
                Section("Blending",EiBlending);
                if(extraIgnition<=2)Curve(eiKey+"Blend",eiTitle+" blending","Ethanol concentration (%)","% of extra table to apply",
                    [0,17,34,51,68,85],[0,25.7m,51.4m,73.6m,89.3m,100],1,EiBlending);
                else Scalar(eiKey+"Blend",eiTitle+" blending","% of extra table to apply",0,EiBlending,max:100,help:true);
                eiMode.SelectedIndexChanged+=(_,_)=>Arrange();
                if(extraIgnition==1){
                    Section("Ramping");
                    var eiRamp=Pick(Row("Ramping"),eiKey+"Ramp",0,"No ramping","Ramp in positive direction","Ramp in negative direction","Ramp in both directions");
                    eiRamp.Width=215;
                    Scalar(eiKey+"Positive","Positive ramp rate","degrees/sec (0=hold)",100,()=>eiRamp.SelectedIndex is 1 or 3,help:true);
                    Scalar(eiKey+"Negative","Negative ramp rate","degrees/sec (0=hold)",100,()=>eiRamp.SelectedIndex is 2 or 3,help:true);
                    eiRamp.SelectedIndexChanged+=(_,_)=>Arrange();
                }
            }else Scalar(eiKey,eiTitle,"Adjustment (degrees)",0,()=>true,min:-180,max:180,help:true);
        }else if(extraFuel>0){
            string efKey="extraFuel"+extraFuel,efTitle="Extra fuel table "+extraFuel;
            Section(efTitle);
            var efDescription=new TextBox{Name=efKey+"Description",Left=200,Width=110,Text=model.Labels.GetValueOrDefault(efKey,"")};
            efDescription.TextChanged+=(_,_)=>{model.Labels[efKey]=efDescription.Text;Save();};
            Row("Description").Controls.Add(efDescription);
            string[] efModes=[
                "No function","Add % to main fuel table","Add % to main fuel table when input active",
                "Add % to main fuel table with blending table","Add % to lambda table",
                "Multiply % to main fuel table","Multiply % to main fuel table when input active",
                "Multiply % to main fuel table with blending table","Multiply % to lambda table",
                $"Blend Main VE table to Extra table {extraFuel} with blending table",
                "Secondary injector fuel amount (% of theoretically required)",
                "Primary/secondary injector distribution (0% = primary, 100% = secondary"];
            if(extraFuel>3)efModes=[efModes[0],efModes[1],efModes[4],efModes[5],efModes[8]];
            else if(extraFuel>1)efModes=efModes.Take(10).ToArray();
            var efMode=Pick(Row($"Extra table {extraFuel} function"),efKey+"Mode",0,efModes);
            efMode.Width=extraFuel==1?470:extraFuel<=3?405:265;
            if(extraFuel<=3){
                decimal[] efX=extraFuel switch{
                    1=>[0,889,1778,2667,3556,4444,5333,6222,7111,8000],
                    2=>[0,727,1455,2182,2909,3636,4364,5091,5818,6545,7273],
                    _=>[1000,2000,3000,4000]};
                decimal[] efY=extraFuel switch{
                    1=>[0,14.3m,28.6m,42.9m,57.1m,71.4m,85.7m,100],
                    2=>[0,10,20,30,40,50,60,70,80,90,100],
                    _=>[1000,3333,5667,8000]};
                MotorsportMap(efKey,efTitle,"Adjustment (%)",efX,efY,new decimal[efX.Length*efY.Length],1,-1000,1000,
                    extraFuel==3?"RPM (rpm)":"Throttle position (%)",yDigits:extraFuel==3?0:1);
                bool EfBlending()=>efMode.SelectedIndex is 3 or 7 or 9;
                Section("Blending",EfBlending);
                string efBlend=$"Extra Fuel table {extraFuel} blending";
                if(extraFuel==1)Curve(efKey+"Blend",efBlend,"Ethanol concentration (%)","% of extra table to apply",
                    [0,17,34,51,68,85],[0,25.7m,51.4m,73.6m,89.3m,100],1,EfBlending);
                else Scalar(efKey+"Blend",efBlend,"% of extra table to apply",0,EfBlending,max:100,help:true);
                efMode.SelectedIndexChanged+=(_,_)=>Arrange();
            }else Scalar(efKey,efTitle,"Adjustment (%)",0,()=>true,min:-1000,max:1000,help:true);
        }else if(lambdaTable){
            Section("Lambda Target");
            decimal[] targetRows=[.840m,.840m,.840m,.840m,.850m,.880m,.900m,.960m,.980m,.980m,.980m,.980m];
            MotorsportMap("lambdaMain","Lambda table 1","Lambda",
                Enumerable.Range(1,15).Select(i=>500m*i).ToArray(),
                [20,40,60,80,99.9m,119.9m,139.9m,159.9m,179.9m,199.9m,219.9m,239.9m],
                targetRows.SelectMany(v=>Enumerable.Repeat(v,15)).ToArray(),3,.5m,1.5m,"MAP (kPa)");
            Section("Lambda Target Limits");
            var targetLimits=Pick(Row("Lambda Target Limits"),"lambdaTargetLimits",0,"Disabled","Enabled");
            bool LimitsOn()=>targetLimits.SelectedIndex==1;
            Scalar("lambdaMin","Min Lambda Target","Lambda (0.5-1.5)",.800m,LimitsOn,3,.5m,1.5m,true);
            Scalar("lambdaMax","Max Lambda Target","Lambda (0.5-1.5)",1.200m,LimitsOn,3,.5m,1.5m,true);
            targetLimits.SelectedIndexChanged+=(_,_)=>Arrange();
        }else if(ignitionTable){
            Section("Ignition angle");
            MotorsportMap("igMain","Ignition angle table 1","degrees BTDC",
                [800,1000,1200,1600,2000,2500,3000,3500,4000,4500,5000,5500,6000,6500,7000],
                [20,40,60,80,99.9m,119.9m,139.9m,159.9m,179.9m,199.9m,219.9m],
                [
                10,10,10,12,12,12,12,12.2m,12.5m,12.8m,13,13.2m,13.5m,13.8m,14,
                10,10,10,12,13,13.4m,14.4m,14.6m,14.9m,15.2m,15.4m,15.6m,15.9m,16.2m,16.4m,
                10,10,10,12,14,14.8m,16.8m,17,17.3m,17.6m,17.8m,18,18.3m,18.6m,18.8m,
                10,10,10,12,15,16.2m,19.2m,19.5m,19.7m,20,20.2m,20.5m,20.7m,21,21.2m,
                10,10,10,12,16,17.6m,21.6m,21.8m,22.1m,22.4m,22.6m,22.8m,23.1m,23.4m,23.6m,
                10,10,10,12,17,19,24,24.2m,24.5m,24.8m,25,25.2m,25.5m,25.8m,26,
                10,10,10,12,18,20.4m,26.4m,26.6m,26.9m,27.2m,27.4m,27.6m,27.9m,28.2m,28.4m,
                10,10,10,12,19,21.8m,28.8m,29,29.3m,29.6m,29.8m,30,30.3m,30.6m,30.8m,
                10,10,10,12,20,23.2m,31.2m,31.4m,31.7m,32,32.2m,32.4m,32.7m,33,33.2m,
                10,10,10,12,20,24.6m,33.6m,33.8m,34.1m,34.4m,34.6m,34.8m,35.1m,35.4m,35.6m,
                10,10,10,12,20,26,36,36.2m,36.5m,36.8m,37,37.2m,37.5m,37.8m,38
                ],1,-180,180,"MAP (kPa)");
        }else if(fuelTable){
            Section("Fuel table");
            MotorsportMap("fuelVE","VE Table 1","VE (%)",
                [200,800,1000,1200,1600,2000,2500,3000,3500,4000,4500,5000,5500,6000,6500,7000],
                [20,40,50.3m,60,80,99.9m,119.9m,139.9m,159.9m,179.9m,199.9m],
                [
                88,93.2m,95,96.7m,100.2m,103.7m,108,114,116,116,116,116,116,116,116,116,
                84,90.3m,92.3m,94.4m,98.6m,102.8m,108,110,112,114,114,114,114,114,114,114,
                80,87.3m,89.7m,92.2m,97,101.9m,108,110,110,110,110,110,110,110,110,110,
                76,82.3m,84.3m,86.4m,90.6m,94.8m,100,102,102,102,102,102,102,102,102,102,
                72,76.7m,78.3m,79.8m,83,86.1m,90,90,90,92,92,92,92,92,92,92,
                68,76,76,76,76,80,80,80,80,82,82,82,82,82,82,82,
                64,70,70,70,70,70,73,76,76,78,78,78,78,78,78,78,
                60,60,60,60,60,60,60,60,66,68,68,68,68,68,68,68,
                46,46,46,48,54,54,56,60,62,64,64,64,64,64,64,64,
                40,40,40,42,48,48,48,48,54,56,56,56,56,56,56,56,
                28,28,28,28,30,30,30,30,32,34,34,34,34,34,34,34
                ],1,0,1000,"MAP (kPa)");
            if(dualVe)Scalar("fuelBank2","VE Table 2","VE (%)",50,()=>true,max:1000,help:true);
        }else if(injectorResistance){
            Section("Injector resistance measurement");
            var measurement=new Panel{Left=18,Width=680,Height=62};
            OfflineButton(measurement,"Measure","measureInjectors",0,86);
            measurement.Controls.Add(Caption("All injector outputs are pulsed, even outputs not configured as injectors.",2,28,668,16));
            measurement.Controls.Add(Caption("Disconnect any outputs that can cause problems if they are pulsed (nitrous solenoids for example).",2,44,674,17));
            groups[^1].box.Controls.Add(measurement);
            groups[^1].fields.Add((measurement,()=>true));
            Section("Results");
            var resultsPanel=new Panel{Left=18,Width=300,Height=342};
            var readings=new ReportGrid(["Output","Resistance"],[137,137],headingColor:Color.LightGreen,height:20){
                Name="injectorResistanceResults",Dock=DockStyle.Fill,BackColor=Color.White,BorderStyle=BorderStyle.FixedSingle};
            for(int n=1;n<=16;n++)readings.Add($"INJ {n}",null);
            readings.RenderRows();
            readings.Resize+=(_,_)=>readings.Columns[1].Width=Math.Max(65,readings.ClientSize.Width-137);
            resultsPanel.Controls.Add(readings);
            groups[^1].box.Controls.Add(resultsPanel);
            groups[^1].fields.Add((resultsPanel,()=>true));
        }else if(shutoffCylinders>0){
            Section("Temporary cylinder shutoff");
            Pick(Row("Outputs to shut off"),"shutoffMode",0,"Fuel","Ignition","Fuel+Ignition");
            Section("Hold button to temporarily shut off a cylinder");
            for(int n=1;n<=shutoffCylinders;n++){
                var line=new Panel{Left=10,Width=680,Height=25};
                line.Controls.Add(Caption($"Cylinder {n}",0,0,174,23));
                OfflineButton(line,"Hold to shut off","shutoffCylinder"+n,200,130);
                groups[^1].box.Controls.Add(line);
                groups[^1].fields.Add((line,()=>true));
            }
        }else if(testCylinders>0){
            Section("Test settings");
            var sequence=Pick(Row("Test sequence"),"iotMode",0,"Selected outputs","Pulse single output","Ignition in output order","Ignition in firing order","Injectors in output order","Injectors in firing order");
            sequence.DropDownWidth=235;
            var rateIo=Cell(Row("Pause between pulses","s",()=>sequence.SelectedIndex!=1),"iotPause",2.2m,1,2.2m,10);
            var widthIo=Cell(Row("Injector pulse width","ms"),"iotWidth",.1m,3,.1m,.1m);
            var dwellIo=Cell(Row("Ignition test pulse","ms"),"iotDwell",.1m,3,.1m,.1m);
            Panel TestRow(string label,Func<bool>? show=null){
                var line=new Panel{Left=10,Width=680,Height=25};
                if(label.Length>0)line.Controls.Add(Caption(label,0,0,198,23));
                groups[^1].box.Controls.Add(line);
                groups[^1].fields.Add((line,show??(()=>true)));
                return line;
            }
            TestRow("").Controls.Add(Caption("Physical pins · One pulse per channel per pass · Disconnect all loads and vehicle wiring",0,0,655,23));
            var padsButton=BenchButton(TestRow("Proteus v0.7"),"iotObserve",200,"Check outputs");
            padsButton.Width=180;
            Section("Start/Stop Test",()=>sequence.SelectedIndex!=1);
            Button BenchButton(Panel line,string id,int x,string title){
                var button=new Button{Name=id,Left=x,Width=145,Height=24,Text=title,Enabled=false,FlatStyle=FlatStyle.Flat,ForeColor=Color.White,BackColor=Color.FromArgb(50,50,50)};
                line.Controls.Add(button);
                return button;
            }
            var cyclic=new CheckBox{Name="iotContinuous",Text="Repeat until Stop · Proteus 0.1.59+",AutoSize=true,Top=3,Left=200};
            TestRow("Unloaded bench").Controls.Add(cyclic);
            var runIo=BenchButton(TestRow(""),"iotStart",0,"Start physical test");
            var ioRows=new List<(CheckBox box,Button button,int bit)>();
            foreach(string bank in new[]{"INJ","IGN"}){
                bool inj=bank=="INJ";
                string kind=inj?"Injector":"Ignition";
                Section(kind+" outputs to test",()=>sequence.SelectedIndex<2);
                for(int n=1;n<=Math.Min(testCylinders,inj?16:12);n++){
                    string id=bank+n,label=$"{kind} output/cylinder {n}";
                    var check=TestRow(label);
                    check.Height=22;
                    check.Controls.Add(new CheckBox{Name="iotSelect"+id,Left=200,Top=4,AutoSize=true,
                        AccessibleName=label,Enabled=outputAssignments.GetValueOrDefault(id)==kind+" output"});
                    var pulse=check;
                    ioRows.Add((check.Controls.OfType<CheckBox>().Single(),BenchButton(pulse,"iotPulse"+id,200,"Physical pulse"),2*(n-1)+(inj?0:1)));

                    void ModeChanged(){
                        bool single=sequence.SelectedIndex==1;
                        check.Height=single?25:22;
                        foreach(Control item in check.Controls)
                            if(item.Left>=200)item.Visible=item is CheckBox?!single:single;
                    }
                    ModeChanged();
                    sequence.SelectedIndexChanged+=(_,_)=>ModeChanged();
                }
            }
            sequence.SelectedIndexChanged+=(_,_)=>Arrange();
            BindPhysicalOutputs(page,status,sequence,rateIo,widthIo,dwellIo,testCylinders,runIo,ioRows,padsButton,cyclic);
        }else if(waterMeth){
            Section("Water/Methanol Injection");
            Pick(Row("Enable system"),"wmEnable",0,"Disable","Enable","Enabled by digital input").Width=190;
            Cell(Row("Start MAP","kPa"),"wmMap",150,1,0,5000);
            Pick(Row("Level sensor"),"wmLevel",2,"Disable","Error code","Error code, Base boost and Stop pump").Width=278;
            Section("Fuel correction");
            var wmCorrection=Pick(Row("Fuel correction"),"wmCorrection",0,"Disable","Enable");
            bool CorrectFuel()=>wmCorrection.SelectedIndex==1;
            Cell(Row("Fuel correction delay","sec",CorrectFuel),"wmDelay",.20m,2,0,999);
            Scalar("wmFlow","Methanol flow","L/h",30,CorrectFuel,help:true);
            wmCorrection.SelectedIndexChanged+=(_,_)=>Arrange();
        }else if(tdcPulse){
            Section("TDC Pulse Output");
            Pick(Row("Signal for cylinder"),"tdcCylinder",0,Enumerable.Range(1,12).Select(n=>$"Cylinder {n}").ToArray());
        }else if(syncPulse){
            Section($"Sync Pulse Output {syncNumber}");
            var pulseName=new TextBox{Name="syncDescription",Text=model.Labels.GetValueOrDefault("syncDescription",""),Left=200,Width=110};
            pulseName.TextChanged+=(_,_)=>{model.Labels[pulseName.Name]=pulseName.Text;Save();};
            Row("Description").Controls.Add(pulseName);
            Pick(Row("Output enabled"),"syncEnabled",0,"Disabled","Enabled");
            Section("Output settings");
            Pick(Row("Output polarity"),"syncPolarity",0,"Idle off","Idle on (inverted)");
            var cycleCount=Pick(Row("Pulses per cycle"),"syncCount",0,["One pulse per cylinder/720° (use engine TDC angles)","1 pulse per 720°","2 pulses per 720°","3 pulses per 720°","4 pulses per 720°","5 pulses per 720°","6 pulses per 720°","7 pulses per 720°","8 pulses per 720°","9 pulses per 720°","10 pulses per 720°","11 pulses per 720°","12 pulses per 720°"]);
            cycleCount.Width=370;
            Pick(Row("Start angle direction"),"syncDirection",0,"After base angle","Before base angle");
            var pulseUnits=Pick(Row("Duration mode"),"syncUnits",0,"Time","Angle");
            Section("Base angles",()=>cycleCount.SelectedIndex>0);
            for(int i=1;i<=12;i++){
                int pulseNumber=i;
                Cell(Row($"Base angle pulse {i}","degrees after TDC Cyl 1",()=>cycleCount.SelectedIndex>=pulseNumber),"syncBase"+i,0,1,0,720);
            }
            void PulseTable(string title,string id,string unit,int digits,decimal min,decimal max,Func<bool>? show=null){
                var frame=Table(title,124,show);
                bool loaded=false;
                void LoadSelected(){
                    if(loaded||show!=null&&!show())return;
                    AttachAxes(frame,syncNumber==1?id:id+"2",()=>new AxisMap{Columns=[0],Rows=[0],Values=[[0m]],Locked=[false],
                        Unit=unit,Digits=digits,Min=min,Max=max},Rectangle.Empty,Arrange,[],matrix:true,mapHelp:HelpTopic.SyncPulse);
                    loaded=true;
                }
                LoadSelected();
                if(!loaded)pulseUnits.SelectedIndexChanged+=(_,_)=>LoadSelected();
            }
            Section("Offset Angle");
            PulseTable("Offset Angle","syncOffset","degrees after/before base angle",1,-720,720);
            Section("Duration");
            PulseTable("Duration time","syncTime","ms",3,0,32,()=>pulseUnits.SelectedIndex==0);
            PulseTable("Duration angle","syncAngle","degrees",1,0,720,()=>pulseUnits.SelectedIndex==1);
            cycleCount.SelectedIndexChanged+=(_,_)=>Arrange();
            pulseUnits.SelectedIndexChanged+=(_,_)=>Arrange();
        }else if(speedometer){
            Section("Speedometer output");
            var speedoMode=Pick(Row("Enable Speedometer output"),"speedoMode",0,"Disabled","Enabled","Test mode");
            bool SpeedoOn()=>speedoMode.SelectedIndex>0;
            Cell(Row("Pulses per km","",SpeedoOn),"speedoPulses",1000,0,0,65535);
            Pick(Row("Output frequency multiplier","",SpeedoOn),"speedoMultiplier",0,"1x","10x");
            var speedoCalibration=Pick(Row("Calibration mode","",SpeedoOn),"speedoCalibration",0,"Single value","Table");
            Cell(Row("Speedometer adjustment","+/- %",()=>SpeedoOn()&&speedoCalibration.SelectedIndex==0),"speedoFixed",0,1,-3276.8m,3276.7m);
            var speedoTable=Table("Speedometer adjustment table",124,()=>SpeedoOn()&&speedoCalibration.SelectedIndex==1);
            AttachAxes(speedoTable,"speedoAdjust",()=>new AxisMap{Columns=[0],Rows=[0],Values=[[0m]],Locked=[false],
                Unit="(+/- %)",Digits=1,Min=-3276.8m,Max=3276.7m},Rectangle.Empty,Arrange,[],matrix:true,mapHelp:HelpTopic.Speedometer);
            Section("Speedometer Test",()=>speedoMode.SelectedIndex==2);
            var speedoTestRow=Row("Output Speed","km/h");
            speedoTestRow.Controls.OfType<Label>().First(l=>l.Text=="?").Visible=false;
            Cell(speedoTestRow,"speedoTest",0,1,0,6553.5m);
            Section("Speedometer Sweep",SpeedoOn);
            var speedoSweep=Pick(Row("Sweep Speedometer"),"speedoSweep",0,["Disabled","Enabled","Enabled with a 1.5 sec activation delay","Enabled with a 3 sec activation delay","Enabled with a 5 sec activation delay"]);
            speedoSweep.Width=290;
            Cell(Row("Sweep Max Speed","km/h",()=>speedoSweep.SelectedIndex!=0),"speedoMax",0,1,0,6553.5m);
            Section("Speedometer Value Presentation",SpeedoOn);
            var presentations=new List<ComboBox>();
            for(int i=1;i<=3;i++)
                presentations.Add(Pick(Row($"Value Presentation {i}"),$"speedoShow{i}",0,["Disabled","Enabled, by value change","Enabled, by digital input"]));
            foreach(var selector in presentations){
                var key=selector.Name;
                Section("Speedometer Value Presentation "+key[^1],()=>SpeedoOn()&&selector.SelectedIndex!=0);
                Cell(Row("Hold Time","sec"),key+"Hold",1,1,0,6553.5m);
                OutputSource(Row("RealTime Data Value"),key+"Source","Tune Selector");
                Cell(Row("Min RealTime Data Value"),key+"Min",1,0,int.MinValue,int.MaxValue);
                Cell(Row("Max RealTime Data Value"),key+"Max",10,0,int.MinValue,int.MaxValue);
                Cell(Row("Speed for MIN RealTime Data Value","km/h"),key+"Low",10,1,0,6553.5m);
                Cell(Row("Speed for MAX RealTime Data Value","km/h"),key+"High",100,1,0,6553.5m);
            }
            foreach(var option in presentations.Append(speedoMode).Append(speedoCalibration).Append(speedoSweep))
                option.SelectedIndexChanged+=(_,_)=>Arrange();
        }else if(starterMotor){
            Section("Starter motor control");
            var starterMode=Pick(Row("Control mode"),"starterMode",1,"Manual starter control","Auto engine start button");
            starterMode.Width=220;
            Pick(Row("Safety input"),"starterSafety",0,"None","Brake input","Clutch input","Neutral switch input").Width=220;
            Cell(Row("Stop over RPM","rpm"),"starterRpm",300,0,0,65535);
            Cell(Row("Duration","sec",()=>starterMode.SelectedIndex==1),"starterDuration",4,1,0,6553.5m);
            Pick(Row("Input stops engine"),"starterStop",1,"Disabled","Enabled");
            starterMode.SelectedIndexChanged+=(_,_)=>Arrange();
            Section("Starter test");
            var starterLine=Row("Test starter");
            starterLine.Controls.OfType<Label>().First(l=>l.Text=="?").Visible=false;
            OfflineButton(starterLine,"Test starter","starterTest",200,165);
        }else if(powerHold){
            Section("ECU Power Hold");
            Pick(Row("Abort power hold by throttle"),"holdAbort",1,"Disable","Enable");
            const string durationLabel="Additional ECU power hold duration";
            var holdMode=Pick(Row(durationLabel),"holdDurationMode",0,"Fixed value","Table");
            var durationRow=Row(durationLabel,"sec",()=>holdMode.SelectedIndex==0);
            durationRow.Controls.OfType<Label>().First(l=>l.Text=="?").Visible=false;
            Cell(durationRow,"holdDurationFixed",10,1,0,6553.5m,244);
            var durationTable=Table(durationLabel,124,()=>holdMode.SelectedIndex==1);
            AttachAxes(durationTable,"holdDuration",()=>new AxisMap{Columns=[0],Rows=[0],Values=[[0m]],Locked=[false],
                Unit="(sec)",Digits=1,Min=0,Max=6553.5m},Rectangle.Empty,Arrange,[],matrix:true,mapHelp:HelpTopic.PowerHold);
            holdMode.SelectedIndexChanged+=(_,_)=>Arrange();
        }else if(bsd||waterpump){
            void BsdTarget(string selector,string label,string key,string unit,decimal initial,int digits){
                var mode=Pick(Row(selector),key+"Mode",0,"Fixed value","Table");
                var fixedRow=Row(label,unit,()=>mode.SelectedIndex==0);
                fixedRow.Controls.OfType<Label>().First(l=>l.Text=="?").Visible=false;
                Cell(fixedRow,key+"Fixed",initial,1,bsd?0:-273.1m,bsd?655.35m:3276.7m);
                var frame=Table(label,124,()=>mode.SelectedIndex==1);
                bool loaded=false;
                void LoadTarget(){
                    if(loaded||mode.SelectedIndex!=1)return;
                    AttachAxes(frame,key,()=>new AxisMap{Columns=[0],Rows=[0],Values=[[0m]],Locked=[false],
                        Unit=bsd?"(V)":unit,Digits=digits,Min=bsd?0:-273.1m,Max=bsd?655.35m:3276.7m},
                        Rectangle.Empty,Arrange,[],matrix:true,mapHelp:pumpPwm?HelpTopic.PumpPwm:pumpRelay?HelpTopic.PumpRelay:HelpTopic.Bsd);
                    loaded=true;
                }
                LoadTarget();
                mode.SelectedIndexChanged+=(_,_)=>{LoadTarget();Arrange();};
            }
            if(bsd){
                Section("Oil Level Sensor");
                Pick(Row("Oil Sensor Communication"),"bsdOil",0,"Disabled","Enabled");
                Section("Alternator");
                Pick(Row("Alternator Communication"),"bsdAlternator",0,"Disabled","Enabled");
                BsdTarget("Target Voltage","Target Voltage","bsdVoltage","V",0,2);
                Section("Waterpump");
                var pumpSwitch=Pick(Row("Waterpump Communication"),"bsdPump",0,"Disabled","Enabled");
                pumpSwitch.SelectedIndexChanged+=(_,_)=>pumpChanged?.Invoke(pumpSwitch.SelectedIndex==1);
            }else{
                Section("Waterpump Control");
                BsdTarget("Target","Target temperature","pumpTarget","°C",80,1);
                Cell(Row("Control band","+/- °C"),"pumpBand",3,1,0,3276.7m);
                if(!pumpRelay){
                    var pumpType=Pick(Row("PWM Output Type"),"pumpType",0,"Regular PWM","Pierburg CWA400","Pierburg CWA400 Inverted","BSD-bus control");
                    pumpType.Width=220;
                    Cell(Row("PWM Frequency","Hz",()=>pumpType.SelectedIndex==0),"pumpHz",150,0,1,65535);
                    pumpType.SelectedIndexChanged+=(_,_)=>Arrange();
                    Cell(Row("Min PWM duty","%"),"pumpMin",40,1,0,100);
                    Cell(Row("Max PWM duty","%"),"pumpMax",100,1,0,100);
                }
                Section("Warmup");
                Pick(Row("Warmup method"),"pumpWarmup",0,"Pulse on/off","Constant duty");
                if(!pumpRelay)Cell(Row("Warmup PWM duty","%"),"pumpDuty",60,1,0,100);
                Cell(Row("Off Below CLT","°C"),"pumpOff",0,1,-273.1m,3276.7m);
                Cell(Row("Off Below CLT, engine not running","°C"),"pumpStopped",0,1,-273.1m,3276.7m);
                Section("Bleeding");
                void BleedButton(string title,string id){
                    var line=Row("");
                    line.Controls.Clear();
                    OfflineButton(line,title,id,0,175);
                }
                BleedButton("Start bleeding routine","pumpStart");
                BleedButton("Stop bleeding routine","pumpStop");
            }
        }else if(alternator){
            var altVBinding=new AltMapBinding();
            var altDBinding=new AltMapBinding();
            offline=lang switch{
                "pt"=>"Ctrl+S gravar na ECU · Ctrl+R ler da ECU · PWM físico bloqueado",
                "de"=>"Strg+S in ECU speichern · Strg+R aus ECU laden · PWM gesperrt",
                "fr"=>"Ctrl+S enregistrer · Ctrl+R lire le calculateur · PWM verrouillé",
                _=>"Ctrl+S save to ECU · Ctrl+R load from ECU · Physical PWM locked"};
            if(scroll.Enabled)status.Text=offline;
            Section("Alternator Voltage Control");
            Pick(Row("Voltage control"),"altEnabled",0,["Disabled","Enabled"]);
            Pick(Row("Output type"),"altPolarity",0,["Normal, high duty = high power","Inverted, low duty = high power"]).Width=265;
            void AlternatorTarget(string selector,string label,string key,string unit,string tableUnit,decimal initial,int digits,decimal max){
                var choice=Pick(Row(selector),key+"Mode",0,["Fixed value","Table"]);
                var fixedRow=Row(label,unit,()=>choice.SelectedIndex==0);
                fixedRow.Controls.OfType<Label>().First(l=>l.Text=="?").Visible=false;
                Cell(fixedRow,key+"Fixed",initial,digits,0,max);
                var frame=Table(label,124,()=>choice.SelectedIndex==1);
                AttachAxes(frame,key,()=>new AxisMap{Columns=[0],Rows=[0],Values=[[0m]],Locked=[false],
                    Unit=tableUnit,Digits=digits,Min=0,Max=max},Rectangle.Empty,Arrange,[],matrix:true,mapHelp:HelpTopic.Alternator,altBinding:key=="altVoltage"?altVBinding:altDBinding);
                choice.SelectedIndexChanged+=(_,_)=>Arrange();
            }
            AlternatorTarget("Target Voltage","Target Voltage","altVoltage","V","(V)",14.20m,2,655.35m);
            Cell(Row("PWM frequency","Hz"),"altFrequency",1000,0,1,65535);
            Cell(Row("P Gain","%/V"),"altP",20,1,0,6553.5m);
            Cell(Row("I Gain","%/s/v"),"altI",20,1,0,6553.5m);
            Cell(Row("Min control duty","%"),"altMin",0,1,0,100);
            AlternatorTarget("Max duty","Max control duty","altDuty","%","(max duty %)",90,1,100);
            BindAlternator(page,scroll,lang,heading,file,model,altVBinding,altDBinding,()=>{
                bindingChannel=true;
                try{foreach(var altReload in reloadFields!)altReload();}
                finally{bindingChannel=false;}
                Arrange();
            });
        }else if(airCon){
            Section("AC Magnetic Clutch");
            Cell(Row("Disable above TPS","%"),"acCutTps",85,1,0,100);
            Cell(Row("Min Engine RPM","rpm"),"acMinRpm",0,0,0,65535);
            Cell(Row("Max Engine RPM","rpm"),"acMaxRpm",8000,0,0,65535);
            Cell(Row("Activation delay","sec"),"acDelay",0,1,0,6553.5m);
            Cell(Row("Reactivation delay","sec"),"acRestart",2,1,0,6553.5m);
            Cell(Row("Min AC pressure"),"acMinPressure",0,1,0,6553.5m);
            Cell(Row("Max AC pressure"),"acMaxPressure",0,1,0,6553.5m);
        }else if(egtSensors){
            offline="Local settings only. Proteus F4 requires an external EGT module.";
            if(scroll.Enabled)status.Text=offline;
            var channels=new List<ComboBox>();
            for(int i=1;i<=8;i++){
                string key="egtInput"+i;
                Section($"EGT Sensor {i}");
                var modeBox=Pick(Row($"EGT input {i}"),key,0,["Not used","EGT Sensor","User input"]);
                channels.Add(modeBox);
                bool UserInput()=>modeBox.SelectedIndex==2;
                var typeRow=Row($"Sensor {i} type","",()=>modeBox.SelectedIndex>0);
                typeRow.Controls.OfType<Label>().First(l=>l.Text=="?").Visible=false;
                Pick(typeRow,key+"Type",0,["Thermocouple Type K (standard)","Thermocouple Type N"]).Width=248;
                var fieldName=key+"Name";
                var nameBox=new TextBox{Name=fieldName,Left=200,Width=210,Text=model.Labels.GetValueOrDefault(fieldName,"")};
                nameBox.TextChanged+=(_,_)=>{model.Labels[fieldName]=nameBox.Text;Save();};
                Row($"EGT input {i} name","",UserInput).Controls.Add(nameBox);
                var classRow=Row($"EGT input {i} class","",UserInput);
                classRow.Controls.OfType<Label>().First(l=>l.Text=="?").Visible=false;
                Pick(classRow,key+"Class",0,["User defined/Not used as AIN","Coolant temperature sensor (deg C)","Differential Temperature","EGT External Cold Junction Temp Sensor","Engine Compartment temperature sensor","Engine Oil Temperature (deg C)","Fuel Temperature","Intake temperature sensor (deg C)","Transmission Temperature (deg C)"]).Width=340;
                modeBox.SelectedIndexChanged+=(_,_)=>Arrange();
            }
            Section("Sensor filter");
            Pick(Row("EGT Filter"),"egtSensorFilter",0,["None","1","2","3"]);
            Section("Sensor error checking");
            Pick(Row("Sensor error check"),"egtSensorCheck",0,["Disable","Enable"]);
            Section("Sensor calibration");
            var calibrationMode=Pick(Row("Sensor calibration"),"egtSensorCalibration",0,["Default","User settings, common offset","User settings, individual"]);
            calibrationMode.Width=252;
            calibrationMode.SelectedIndexChanged+=(_,_)=>Arrange();
            Cell(Row("Offset adjustment","°C",()=>calibrationMode.SelectedIndex==1),"egtCommonOffset",0,0,-32768,32767);
            for(int i=1;i<=8;i++){
                var channelBox=channels[i-1];
                bool Individual()=>calibrationMode.SelectedIndex==2&&channelBox.SelectedIndex>0;
                var offsetRow=Row($"Sensor {i} offset","°C",Individual);
                var gainRow=Row($"Sensor {i} gain","% of normal",Individual);
                offsetRow.Controls.OfType<Label>().First(l=>l.Text=="?").Visible=false;
                gainRow.Controls.OfType<Label>().First(l=>l.Text=="?").Visible=false;
                Cell(offsetRow,"egtInput"+i+"Offset",0,0,-32768,32767);
                Cell(gainRow,"egtInput"+i+"Gain",100,1,0,6553.5m);
            }
        }else if(accelerometer){
            offline="Local settings only. No onboard accelerometer data.";
            status.Text=offline;
            Section("Accelerometer Orientation");
            var rotationButton=new Button{Name="accRotation",Text="Rotation setup...",Width=142,Height=24,
                FlatStyle=FlatStyle.Flat,ForeColor=Color.White};
            Row("").Controls.Add(rotationButton);
            Row("").Controls.Add(Caption("Use the setup tool to enter these values.",0,0,490,23));
            decimal[] initialQ=[-.707m,.707m,0,0];
            var qFields="XYZW".Select((axis,i)=>Cell(Row("Quaternation "+axis),"accQ"+axis,initialQ[i],3,-1,1)).ToArray();
            rotationButton.Click+=(_,_)=>{
                var values=qFields.Select(n=>(float)n.Value).ToArray();
                var q=new System.Numerics.Quaternion(values[0],values[1],values[2],values[3]);
                if(q.LengthSquared()<1e-8f){
                    MessageBox.Show(page,"Enter a non-zero quaternion.","ECU Rotation Setup");
                    return;
                }
                using var dialog=new RotationSetup(q);
                if(dialog.ShowDialog(page.FindForm())!=DialogResult.OK)return;
                var result=dialog.Orientation;
                float[] parts=[result.X,result.Y,result.Z,result.W];
                bool enabledBefore=scroll.Enabled;
                try{
                    scroll.Enabled=false;
                    for(int i=0;i<4;i++)qFields[i].Value=decimal.Round((decimal)parts[i],3);
                }finally{scroll.Enabled=enabledBefore;}
                Save();
            };
            Section("Accelerometer Filter");
            Cell(Row("Exponential smoothing alpha"),"accAlpha",.88m,2,0,1);
            foreach(string direction in new[]{"Forward","Right","Up"}){
                Section("Accelerometer Calibration "+direction);
                Cell(Row(direction+" Offset adjustment","+/- g"),"acc"+direction,0,3,-32.768m,32.767m);
            }
        }else if(analogInput>0){
            void AiText(string title,string key,string initial,Func<bool>? show=null){
                var r=Row(title,"",show);
                r.Controls.OfType<Label>().First(l=>l.Text=="?").Visible=false;
                var field=new TextBox{Name=key,Left=200,Width=155,Text=model.Labels.GetValueOrDefault(key,initial)};
                reloadFields!.Add(()=>field.Text=model.Labels.GetValueOrDefault(key,initial));
                field.TextChanged+=(_,_)=>{if(bindingChannel)return;model.Labels[key]=field.Text;Save();};
                r.Controls.Add(field);
            }
            Button AiButton(Panel owner,string title,int x,Action? action){
                var button=new Button{Text=title,Left=x,Width=155,Height=24,Enabled=action!=null,FlatStyle=FlatStyle.Flat,ForeColor=Color.White};
                button.Click+=(_,_)=>action?.Invoke();
                owner.Controls.Add(button);
                return button;
            }
            ComboBox AiList(string title,string key,string[] list,bool digital=false,Func<bool>? show=null){
                var r=Row(title,"",show);
                var box=Pick(r,key,0,list);
                box.Width=410;
                box.DropDownWidth=Math.Max(410,list.Max(s=>OptionWidth(s,box.Font))+32);
                SearchOnFocus(box);
                if(digital)AiButton(r,"Help",615,()=>OpenDocumentation(HelpTopic.AnalogInputs)).Width=60;
                return box;
            }
            var ainPin=AnalogPins[analogInput-1];
            Section($"Analog input {analogInput}     {ainPin}");
            var inputTitle=groups[^1].box.Controls.OfType<Label>().First();
            AiText("Description","aiDescription","");
            var aiMode=Pick(Row("Use as"),"aiMode",0,["Analog input","Digital input"]);
            var fixedPull=new ComboBox{Name="aiPull",Left=200,Width=200,Enabled=false,DropDownStyle=ComboBoxStyle.DropDownList};
            fixedPull.Items.Add(ainPin.IsTemperature?"Fixed 2.7k pullup":"No pullup resistor");
            fixedPull.SelectedIndex=0;
            Row("Pullup resistor").Controls.Add(fixedPull);
            Section("Digital input settings",()=>aiMode.SelectedIndex==1);
            Pick(Row("Active Level"),"aiActive",0,["Active Low (Falling Edge)","Active High (Rising Edge)"]).Width=220;
            AiList("Function","aiDigital",AnalogDigital,true);
            bool second=data.GetValueOrDefault("aiLatch")==3;
            AiList("Function 2","aiDigital2",AnalogDigital,true,()=>second);
            var aiLatch=AiList("Latch","aiLatch",["None (active while the input is active)","Push: on, Push: off","Push: on, Long push: off","Push: on, Long push: function 2 on, Push: both off"]);
            aiLatch.SelectedIndexChanged+=(_,_)=>{second=aiLatch.SelectedIndex==3;if(!bindingChannel)Arrange();};
            Section("Analog input",()=>aiMode.SelectedIndex==0);
            var aiFunction=AiList("Function","aiFunction",AnalogFunctions);
            bool Assigned()=>aiMode.SelectedIndex==0&&aiFunction.SelectedIndex>0;
            var aiSensor=AiList("Sensor","aiSensor",AnalogSensors,false,Assigned);
            var aiSmooth=Pick(Row("Smoothing","",Assigned),"aiSmooth",0,["None","5ms","10ms","30ms","60ms","120ms","250ms","500ms","1 sec"]);
            var aiResolution=Pick(Row("Resolution","",()=>aiFunction.SelectedIndex==1),"aiResolution",1,["1 (-32768 to 32767)","0.1 (-3276.8 to 3276.7)","0.01 (-327.68 to 327.67)","0.001 (-32.768 to 32.767)"]);
            aiResolution.Width=220;
            var aiOffsetRow=Row("Offset adjustment","",Assigned);
            var aiOffset=Cell(aiOffsetRow,"aiOffset",0,1,-3276.8m,3276.7m);
            AiButton(aiOffsetRow,"Zero Value",370,null);
            var aiUnitRow=Row("Unit type","",Assigned);
            aiUnitRow.Controls.OfType<Label>().First(l=>l.Text=="?").Visible=false;
            var aiUnit=Pick(aiUnitRow,"aiUnit",1,["General purpose/No value conversion","Temperature","Absolute pressure, enter kPa, display localized (kPa or PSI)","Relative pressure, enter kPa, display localized (kPa or PSI)"]);
            aiUnit.Width=396;
            AiText("Unit","aiCustomUnit","C",()=>Assigned()&&aiUnit.SelectedIndex==0);
            string Units()=>aiUnit.SelectedIndex switch{0=>model.Labels.GetValueOrDefault("aiCustomUnit","C"),1=>"°C",_=>"kPa"};
            var aiSuffix=Caption(Units(),305,0,62,23);
            aiOffsetRow.Controls.Add(aiSuffix);
            Section("Sensor calibration",()=>Assigned()&&aiSensor.SelectedIndex==0);
            bool Ntc()=>aiUnit.SelectedIndex==1;
            var aiNtcRow=Row("NTC sensor calibration","",Ntc);
            var aiLinearRow=Row("Linear sensor calibration","",()=>!Ntc());
            decimal[] temperatures=Enumerable.Range(0,18).Select(i=>10m*i-40).ToArray();
            decimal[] ohms=[100771,52561,28564,16110,9396,5658,3512,2240,1465,980,671,469,334,242,178,133,101,77];
            decimal[] volts=[4.795m,4.693m,4.524m,4.264m,3.897m,3.429m,2.895m,2.348m,1.840m,1.405m,1.057m,.790m,.590m,.442m,.333m,.253m,.195m,.150m];
            var ntcFrame=Table("Sensor resistance table:",132,Ntc);
            var linearFrame=Table("Sensor voltage to value table:",132,()=>!Ntc());
            (NumericUpDown[] x,NumericUpDown[] y,Label title) AiCurve(bool ntc){
                string prefix=ntc?"aiNtc":"aiLinear";
                var frame=ntc?ntcFrame:linearFrame;
                Help(frame,6,16);
                var pane=new Panel{Left=26,Top=17,Height=110,AutoScroll=true};

                const int w=72;
                var title=Center(pane,ntc?"Resistance (ohm)":$"Value ({Units()})",w,0,w*18);
                Center(pane,ntc?$"User AIN{analogInput} (°C)":$"USER AIN{analogInput} input voltage (V)",w,69,w*18);
                pane.Controls.Add(new Panel{Left=0,Top=22,Width=w,Height=46,BackColor=Color.White});
                var x=(ntc?temperatures:volts).Select((v,i)=>Cell(pane,prefix+"X"+i,v,ntc?1:3,ntc?-273:0,ntc?2000:5,w*(i+1),45,w)).ToArray();
                var y=(ntc?ohms:temperatures).Select((v,i)=>Cell(pane,prefix+"Y"+i,v,ntc?0:1,ntc?0:-32768,ntc?9999999:32767,w*(i+1),22,w)).ToArray();
                ShadeCells(x,true);ShadeCells(y);EditRow(x,true,calibration:true);EditRow(y,false,x,calibration:true);
                MatrixCanvas.AddBand(pane,y).Visible=true;
                foreach(var field in new[]{x[0],y[0]}){
                    foreach(ToolStripItem item in field.ContextMenuStrip!.Items)
                        item.Available=field==x[0]?item.Text is "Edit..." or "Rescale axis...":item.Text is "Interpolate horizontal ('H')" or "Load from file...";
                }
                pane.Width=Math.Max(100,frame.ClientSize.Width-34);
                frame.Resize+=(_,_)=>pane.Width=Math.Max(100,frame.ClientSize.Width-34);
                frame.Controls.Add(pane);
                return (x,y,title);
            }
            // Only allocate the 36 backing fields and menus for a requested calibration.
            var ntcCurve=new Lazy<(NumericUpDown[] x,NumericUpDown[] y,Label title)>(()=>AiCurve(true));
            var linearCurve=new Lazy<(NumericUpDown[] x,NumericUpDown[] y,Label title)>(()=>AiCurve(false));
            AiButton(aiNtcRow,"NTC sensor setup",200,()=>AnalogFit(ntcCurve.Value.x,ntcCurve.Value.y,0));
            foreach(int points in new[]{2,3})AiButton(aiLinearRow,$"{points} point calibration",200+160*(points-2),()=>AnalogFit(linearCurve.Value.x,linearCurve.Value.y,points));
            Section("Error detection",Assigned);
            var aiErrors=Pick(Row("Error detection"),"aiError",0,["Disabled","Failsafe value","Set error code","Failsafe value+Error code"]);
            aiErrors.Width=235;
            Cell(Row("Error below voltage","V",()=>aiErrors.SelectedIndex>0),"aiLow",.1m,3,0,5);
            Cell(Row("Error above voltage","V",()=>aiErrors.SelectedIndex>0),"aiHigh",4.9m,3,0,5);
            var aiFailRow=Row("Fail safe output value","",()=>aiErrors.SelectedIndex is 1 or 3);
            var aiFail=Cell(aiFailRow,"aiFail",25,1,-3276.8m,3276.7m);
            var aiFailUnit=Caption(Units(),305,0,130,23);
            aiFailRow.Controls.Add(aiFailUnit);
            void AiRefresh(bool loading=false){
                if(bindingChannel&&!loading)return;
                aiSuffix.Text=aiFailUnit.Text=Units();
                if(Assigned()&&aiSensor.SelectedIndex==0){
                    // Never rebind a live calibration grid to another pin.
                    page.Tag=null;
                    reloadFields=null;
                    if(Ntc())_=ntcCurve.Value;
                    else _=linearCurve.Value;
                }
                if(linearCurve.IsValueCreated)linearCurve.Value.title.Text=$"Value ({Units()})";
                int digits=aiFunction.SelectedIndex==1?aiResolution.SelectedIndex:1;
                foreach(var n in (linearCurve.IsValueCreated?linearCurve.Value.y:Array.Empty<NumericUpDown>()).Append(aiOffset).Append(aiFail)){
                    n.DecimalPlaces=digits;n.Increment=digits switch{0=>1,1=>.1m,2=>.01m,_=>.001m};
                }
                Arrange();
            }
            aiFunction.SelectedIndexChanged+=(_,_)=>{
                if(bindingChannel)return;
                int f=aiFunction.SelectedIndex;
                aiSmooth.SelectedIndex=f==1?0:2;
                aiUnit.SelectedIndex=f is 1 or 16 or 19 or (>=26 and <=34) or 36 or 37 or 44 or 48 or 70?1:0;
                AiRefresh();
            };
            foreach(var field in new[]{aiMode,aiSensor,aiResolution,aiUnit,aiErrors})field.SelectedIndexChanged+=(_,_)=>AiRefresh();
            if(page.Controls.Find("aiCustomUnit",true).FirstOrDefault() is TextBox unitText)unitText.TextChanged+=(_,_)=>AiRefresh();
            BindChannels(analogInput,"analog-input",next=>{
                analogInput=next;
                var pin=AnalogPins[next-1];
                page.Text=title.Text=$"AIN {next}";
                inputTitle.Text=$"Analog input {next}     {pin}";
                fixedPull.Items[0]=pin.IsTemperature?"Fixed 2.7k pullup":"No pullup resistor";
                fixedPull.SelectedIndex=0;
                foreach(var reload in reloadFields!)reload();
                AiRefresh(true);
            });
            AiRefresh();
            SensorCalibrationRow();
        }else if(pulseInput>0){
            var pulsePin=PulsePins[pulseInput-1];
            Section($"{heading} Settings     {pulsePin}");
            var bankTitle=groups[^1].box.Controls.OfType<Label>().First();
            var description=new TextBox{Name="pulseDescription",Left=200,Width=110,Text=model.Labels.GetValueOrDefault("pulseDescription","")};
            description.TextChanged+=(_,_)=>{if(bindingChannel)return;model.Labels[description.Name]=description.Text;Save();};
            Row("Description").Controls.Add(description);
            var functionRow=Row("Function");
            var choices=PulseFunctions.Where(s=>PulseAllowed(pulsePin,s)).ToArray();
            var storedFunction=data.GetValueOrDefault("pulseFunction");
            int activeId=PulseIndex(pulsePin,storedFunction);
            var function=new ComboBox{Name="pulseFunction",Left=200,DropDownStyle=ComboBoxStyle.DropDownList};
            function.Items.AddRange(choices);
            function.SelectedItem=PulseFunctions[activeId];
            functionRow.Controls.Add(function);
            if(activeId==0&&storedFunction!=0)status.Text="Saved function incompatible with this input. Inactive. "+offline;
            function.SelectedIndexChanged+=(_,_)=>{
                if(bindingChannel||function.SelectedItem is not string selected)return;
                data["pulseFunction"]=Array.IndexOf(PulseFunctions,selected);
                Save();pulseChanged?.Invoke(pulseInput,selected);
            };
            function.Width=380;
            function.DropDownWidth=Math.Max(380,PulseFunctions.Max(s=>OptionWidth(s,function.Font))+32);
            SearchOnFocus(function);
            var pulseHelp=new Button{Text="Help",Name="pulseHelp",Left=593,Width=66,Height=23,FlatStyle=FlatStyle.Flat,ForeColor=Color.White};
            pulseHelp.Click+=(_,_)=>OpenDocumentation(function.Text=="Starter motor input"?HelpTopic.StarterMotor:function.Text=="Ignition key"?HelpTopic.PowerHold:function.Text=="BMW BSD bus 1 Input"?HelpTopic.Bsd:HelpTopic.PulseInputs);
            functionRow.Controls.Add(pulseHelp);
            var level=Pick(Row("Active level"),"pulseLevel",0,["Active Low/Falling Edge","Active High/Rising Edge"]);
            level.Width=206;
            Section("Input Settings");
            // The input stage is wired on this board. No software VR threshold or supply selection.
            var fixedType=new ComboBox{Name="pulseType",Left=200,Width=165,Enabled=false,DropDownStyle=ComboBoxStyle.DropDownList};
            fixedType.Items.Add(pulsePin.IsVr?"VR input":"Digital input");
            fixedType.SelectedIndex=0;
            Row("Input type").Controls.Add(fixedType);
            // Reuse the native editor between adjacent pulse channels. Each channel
            // retains its own model, error state and destination file.
            var channels=new Dictionary<int,(OpenBoostData settings,bool enabled,string message)>();
            page.Tag=(Action<int>)(next=>{
                if(next==pulseInput)return;
                channels[pulseInput]=(model,scroll.Enabled,status.Text);
                var nextFile=preferenceFile==null?null:Path.ChangeExtension(preferenceFile,$"pulse-input-{next}.json");
                if(!channels.TryGetValue(next,out var state)){
                    state=(new OpenBoostData(),true,offline);
                    try{
                        if(nextFile!=null&&File.Exists(nextFile)){
                            var saved=JsonSerializer.Deserialize<OpenBoostData>(File.ReadAllText(nextFile));
                            if(saved?.Values==null||saved.Labels==null)throw new InvalidDataException();
                            state.settings=saved;
                        }
                    }catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException){
                        state=(new OpenBoostData(),false,L("revError"));
                    }
                }
                bindingChannel=true;
                function.BeginUpdate();
                try{
                    pulseInput=next;file=nextFile;model=state.settings;data=model.Values;
                    scroll.Enabled=state.enabled;status.Text=state.message;
                    var pin=PulsePins[next-1];
                    page.Text=title.Text=$"Pulse {next}";
                    bankTitle.Text=$"Pulse {next} Settings     {pin}";
                    description.Text=model.Labels.GetValueOrDefault("pulseDescription","");
                    var allowed=PulseFunctions.Where(x=>PulseAllowed(pin,x)).ToArray();
                    if(!choices.SequenceEqual(allowed)){
                        function.Items.Clear();function.Items.AddRange(allowed);choices=allowed;
                    }
                    var stored=data.GetValueOrDefault("pulseFunction");
                    int id=PulseIndex(pin,stored);
                    function.SelectedItem=PulseFunctions[id];
                    if(id==0&&stored!=0&&scroll.Enabled)status.Text="Saved function incompatible with this input. Inactive. "+offline;
                    level.SelectedIndex=(int)Read("pulseLevel",0,0,1);
                    fixedType.Items[0]=pin.IsVr?"VR input":"Digital input";
                    fixedType.SelectedIndex=0;
                    scroll.AutoScrollPosition=Point.Empty;
                }finally{function.EndUpdate();bindingChannel=false;}
            });
        }else if(lambdaCount!=null){
            ComboBox LambdaPick(string label,string id,int initial,string[] options,int width,Func<bool>? show=null,bool help=true){
                var row=Row(label,"",show);
                if(!help)row.Controls.OfType<Label>().First(l=>l.Text=="?").Visible=false;
                var pick=Pick(row,id,initial,options);
                pick.Width=width;
                pick.DropDownWidth=Math.Max(width,options.Max(s=>OptionWidth(s,pick.Font))+32);
                pick.SelectedIndexChanged+=(_,_)=>Arrange();
                return pick;
            }
            Section("Lambda Control Groups");
            var banks=LambdaPick("Lambda Control Groups","lsGroups",0,["Single sensor","2 sensors/Dual VE","3 sensors","4 sensors","5 sensors","6 sensors","7 sensors","8 sensors"],164);
            var sensors=new List<ComboBox>();
            foreach(int i in Enumerable.Range(0,8))
                sensors.Add(LambdaPick($"Lambda Sensor {(char)('A'+i)}","lsSource"+i,i<2?i+1:0,LambdaSources[i],i<2?396:370,()=>banks.SelectedIndex>=i,i<2));
            Section("Cylinder Control Group Assignment");
            foreach(int cyl in Enumerable.Range(1,lambdaCount.Items.Count)){
                LambdaPick($"Cylinder {cyl} Lambda Sensor","lsCylinder"+cyl,0,["Lambda Sensor/Control Group A","Lambda Sensor/Control Group B","Lambda Sensor/Control Group C","Lambda Sensor/Control Group D","Lambda Sensor/Control Group E","Lambda Sensor/Control Group F","Lambda Sensor/Control Group G","Lambda Sensor/Control Group H","Not used"],235,
                    ()=>cyl<=(int.TryParse(lambdaCount.Text,out int count)?count:lambdaCount.SelectedIndex+1));
            }
            lambdaCount.SelectedIndexChanged+=(_,_)=>Arrange();
            Section("User sensor setup",()=>sensors.Take(banks.SelectedIndex+1).Any(s=>s.Text=="External User Defined Analog External Wideband Controller"));
            Cell(Row("Voltage point 1","V"),"lsVolt1",0.5m,3,0,5);
            Cell(Row("Lambda point 1","lambda"),"lsLam1",0.7m,3,0,65.535m);
            Cell(Row("Voltage point 2","V"),"lsVolt2",4.5m,3,0,5);
            Cell(Row("Lambda point 2","lambda"),"lsLam2",1.7m,3,0,65.535m);
            Section("Sensor Startup");
            var warm=LambdaPick("Sensor warmup","lsWarm",1,["ECU startup","Engine startup","Delayed startup"],160);
            LambdaPick("Sensor shutdown","lsStop",0,["120 seconds after engine stops","Keep sensor on when engine stops"],260);
            var delayFrame=Table("Sensor Start Delay",124,()=>warm.SelectedIndex==2);
            AttachAxes(delayFrame,"lsDelay",()=>new AxisMap{Columns=[0],Rows=[0],Values=[[10m]],Locked=[false],
                Unit="(seconds after engine start)",Digits=1,Min=0,Max=6553.5m},Rectangle.Empty,Arrange,[],matrix:true,mapHelp:HelpTopic.LambdaSensors);
            Section("Internal Wideband Sensor");
            var lsu=LambdaPick("Sensor type","lsType",2,["LSU 4.2 (default)","LSU 4.9","LSU 5.2"],150,null,false);
            lsu.Parent!.Controls.Add(Caption("Incorrect setting may damage the sensor!",360,0,310,23));
            var calibration=LambdaPick("Calibration mode","lsCal",0,["Default automatic calibration","Manual calibration adjustment"],230);
            bool ManualOxygen()=>calibration.SelectedIndex==1;
            LambdaPick("Calibration mode","lsCalMode",1,["Legacy Calibration","Default Calibration"],175,ManualOxygen);
            var info=Row("","",ManualOxygen);
            info.Controls.Clear();
            info.Controls.Add(Caption("Free-air calibration requires a connected, supported wideband controller.",10,0,640,23));
            for(int i=1;i<=2;i++){
                var row=Row("","",ManualOxygen);row.Controls.Clear();row.Height=30;
                row.Controls.Add(new Button{Name="lsCalibrate"+i,Text="Calibrate sensor "+i,Left=10,Width=164,Height=28,Enabled=false});
            }
            Cell(Row("O2 Calibration gain","%",ManualOxygen),"lsGain1",100,1,0,6553.5m);
            Cell(Row("O2 Calibration gain sensor 2","%",ManualOxygen),"lsGain2",100,1,0,6553.5m);
            Section("Broken sensor lean error");
            var leanError=LambdaPick("Lean Sensor Error","lsLean",0,["Disabled","Enabled"],155);
            Cell(Row("Lean threshold","lambda",()=>leanError.SelectedIndex==1),"lsThreshold",0,3,0,65.535m);
            Cell(Row("Error delay","sec",()=>leanError.SelectedIndex==1),"lsErrorDelay",0,1,0,6553.5m);
            Section("Pressure correction");
            var correction=LambdaPick("Lambda Correction","lsCorrection",0,["No correction","Enable correction (backpressure sensor required)"],320);
            var corrections=new List<ComboBox>();
            foreach(int i in Enumerable.Range(0,8))
                corrections.Add(LambdaPick($"Sensor {(char)('A'+i)} correction","lsCorrect"+i,1,["None","User Correction table 1","LSU 4.2 Sensor:Exhaust Backpressure Post Turbo","LSU 4.9 Sensor:Exhaust Backpressure Post Turbo","LSU 5.2 Sensor:Exhaust Backpressure Post Turbo","LSU 4.2 Sensor:Exhaust Backpressure","LSU 4.9 Sensor:Exhaust Backpressure","LSU 5.2 Sensor:Exhaust Backpressure"],335,
                    ()=>correction.SelectedIndex==1&&banks.SelectedIndex>=i));
            var pressureFrame=Table("Lambda correction",210,()=>correction.SelectedIndex==1&&corrections.Take(banks.SelectedIndex+1).Any(c=>c.SelectedIndex==1));
            AttachAxes(pressureFrame,"lsPressure",()=>new AxisMap{
                X="Exhaust Backpressure (kPa)",Y="Lambda ()",Columns=[50,70,90,110,130,150,170,190,210,230,250],Rows=[0.900m,1.100m],
                Values=[[-28,-12.2m,-3.4m,2.2m,6,8.9m,11,12.2m,13.5m,14.8m,16,
                    -26.3m,-11.5m,-3.2m,2,5.7m,8.3m,9.2m,10.2m,11.1m,12.1m,13]],
                Locked=new bool[22],Unit="+/- %",Digits=1,Min=-3276.8m,Max=3276.7m},Rectangle.Empty,Arrange,[],matrix:true,mapHelp:HelpTopic.LambdaSensors);
            SensorCalibrationRow();
        }else if(triggerHome){
            ComboBox TriggerChoice(string label,string id,int initial,string[] options,int width,Func<bool>? show=null){
                var choice=Pick(Row(label,"",show),id,initial,options);
                choice.Width=width;
                choice.DropDownWidth=Math.Max(width,options.Max(s=>OptionWidth(s,choice.Font))+32);
                if(options.Length>15){
                    SearchOnFocus(choice);
                }
                choice.SelectedIndexChanged+=(_,_)=>Arrange();
                return choice;
            }
            Section("Trigger decoder");
            var decoder=TriggerChoice("Trigger system","trDecoder",0,DecoderIds.Select(i=>Trigger_decs[i]).ToArray(),300);
            int Decoder()=>DecoderId(decoder.SelectedIndex);
            bool MissingHome()=>Decoder() is 0 or 2;
            TriggerChoice("Home signal","trLotusHome",0,["On crank","On cam"],320,()=>Decoder()==39);
            var homeSignal=TriggerChoice("Home signal","trHome",0,Trigger_homes,320,MissingHome);
            TriggerChoice("Home signal","trMulti",1,Trigger_multi,260,()=>Decoder()==3);
            bool DecelSync()=>MissingHome()&&homeSignal.SelectedIndex==20;
            bool MapSync()=>MissingHome()&&homeSignal.SelectedIndex is 41 or 42;
            Cell(Row("Tooth offset 1","",DecelSync),"trOffset1",-8,0,-32768,32767);
            Cell(Row("Tooth offset 2","",DecelSync),"trOffset2",-12,0,-32768,32767);
            Cell(Row("Min difference","%",DecelSync),"trDiff",50,0,0,65535);
            Cell(Row("MAP Dip Threshold","kPa",MapSync),"trDip",0,1,0,6553.5m);
            TriggerChoice("Cam signal position","trPosition",0,["Before TDC cylinder 1","After TDC cylinder 1 (360 degree offset)"],290,()=>Decoder() is >=0 and <=3);
            Cell(Row("Teethcount","",()=>Decoder() is >=0 and <=3),"trCount",60,0,1,65535);
            Cell(Row("Missing teeth","",()=>Decoder() is >=0 and <=2),"trMissing",2,0,0,65535);
            Cell(Row("Sync window size","",()=>Decoder() is 59 or 60 or 61),"trWindow",24,0,0,65535);
            TriggerChoice("CAS error detection","trCas",0,["Normal","Accept some sync window errors"],260,()=>Decoder()==59);
            Section("Advanced trigger options",()=>Decoder() is 0 or 1);
            TriggerChoice("Unsynchronized start","trUnsync",0,Trigger_unsync,430,()=>Decoder()==0&&homeSignal.SelectedIndex>0&&!DecelSync()&&!MapSync());
            var advancedTrigger=TriggerChoice("Advanced trigger options","trAdvanced",0,["Default (recommended)","User settings"],200);
            bool CustomTrigger()=>advancedTrigger.SelectedIndex==1;
            var tolerance=TriggerChoice("Trigger time tolerance","trTolerance",1,Trigger_tols,330,CustomTrigger);
            bool Thresholds()=>CustomTrigger()&&tolerance.SelectedIndex==6;
            Cell(Row("Missing tooth tolerance","% (of longest tooth)",()=>CustomTrigger()&&!Thresholds()),"trPercent",90,1,0,6553.5m);
            TriggerChoice("Ignore second missing gap","trIgnore",0,["Disabled (default)","Enabled"],165,CustomTrigger);
            Cell(Row("Missing tooth threshold, cranking","min % of normal tooth",Thresholds),"trCrank",0,0,0,65535);
            Cell(Row("Missing tooth threshold, running","min % of normal tooth",Thresholds),"trRun",0,0,0,65535);
            var gating=TriggerChoice("Missing gap gating","trGate",0,["Disabled (default)","Enabled"],165,CustomTrigger);
            bool Gated()=>CustomTrigger()&&gating.SelectedIndex==1;
            Cell(Row("Min window count","teeth after cam signal",Gated),"trMin",0,0,0,65535);
            Cell(Row("Max window count","teeth after cam signal",Gated),"trMax",0,0,0,65535);
            Section("Trigger angle");
            Cell(Row("First tooth angle","Degrees BTDC cyl1"),"trFirst",90,1,-3276.8m,3276.7m);
            Section("Trigger angle options");
            foreach(string option in new[]{"Disable fuel","Disable ignition","Lock ignition angle"}){
                var flag=new CheckBox{Name="tr"+option.Replace(" ",""),Left=244,Top=3,AutoSize=true};
                Row(option).Controls.Add(flag);
            }
            Cell(Row("Ignition lock angle","degrees BTDC"),"trLock",0,1,-3276.8m,3276.7m);
        }else if(ecuSupply){
            Section("ECU Supply Settings");
            const string ignitionSupply="Ignition Key 12V Supply (power hold)";
            const string constantSupply="Constant 12V Supply";
            var supply2=Pick(Row("12V 2 Supply Function"),"supply2",0,"Not used/Optional ECU Supply","ECU Supply",ignitionSupply,constantSupply);
            var supply3=Pick(Row("12V 3 Supply Function"),"supply3",0,"Not used",ignitionSupply,constantSupply);
            foreach(var supply in new[]{supply2,supply3}){
                supply.Left=174;
                supply.Width=Math.Max(216,TextRenderer.MeasureText(ignitionSupply,supply.Font).Width+30);
            }
        }else if(userTable>0){
            Section(heading+" settings");
            Panel Plain(string title,Func<bool>? when=null){
                var r=Row(title,"",when);r.Controls.OfType<Label>().First(l=>l.Text=="?").Visible=false;return r;
            }
            var utEnable=Pick(Plain("Enable"),"utEnable",0,"Disabled","Enabled");
            bool UtActive()=>utEnable.SelectedIndex==1;
            foreach(string utLabel in new[]{"Name","Unit"}){
                string key="ut"+utLabel;
                var field=new TextBox{Name=key,Left=200,Width=110,Text=model.Labels.GetValueOrDefault(key,"")};
                field.TextChanged+=(_,_)=>{model.Labels[key]=field.Text;Save();};
                Row(utLabel,"",UtActive).Controls.Add(field);
            }
            var resolution=Selector();resolution.Name="utResolution";resolution.SetBounds(200,0,200,23);
            resolution.Items.AddRange(["1 (-32768 to 32767)","0.1 (-3276.8 to 3276.7)","0.01 (-327.68 to 327.67)","0.001 (-32.768 to 32.767)"]);
            Plain("Resolution",UtActive).Controls.Add(resolution);
            var smoothing=Pick(Plain("Smoothing",UtActive),"utSmooth",0,"Disabled","Enabled");
            Cell(Row("Smoothing Alpha","%",()=>UtActive()&&smoothing.SelectedIndex==1),"utAlpha",0,1,0,100);
            Pick(Row("Use as analog input function","",UtActive),"utAnalog",0,ScriptAnalog).Width=320;
            Section(heading,UtActive);
            var frame=Table($"Usertable {userTable}",230);
            AxisMap DefaultUserMap(){
                bool standard=userTable<=6,special=userTable==18;
                decimal[] cols=standard?[0,1750,3500,5250,7000]:special?[100,120]:[0];
                decimal[] rows=userTable==1?[20,64.8m,110.3m,155.1m,199.9m]:standard?[0,25,50,75,100]:special?[0,100]:[0];
                int size=cols.Length*rows.Length;
                decimal[] values=special?[50,100,0,50]:new decimal[size];
                return new AxisMap{X=standard?"RPM":special?"MAP (kPa)":"",
                    Y=userTable==1?"MAP (kPa)":standard||special?"Throttle position (%)":"",
                    Columns=cols,Rows=rows,Values=[values],Locked=new bool[size],
                    Unit="(output value)",Digits=1,Min=-3276.8m,Max=3276.7m};
            }
            AttachAxes(frame,"ut"+userTable,DefaultUserMap,Rectangle.Empty,Arrange,[],matrix:true,userResolution:resolution);
            utEnable.SelectedIndexChanged+=(_,_)=>Arrange();
            smoothing.SelectedIndexChanged+=(_,_)=>Arrange();
        }else if(scriptPage>0){
            void ScriptField(Panel row,string id,int x=200,int width=200){
                var field=new TextBox{Name=id,Left=x,Width=width,Text=model.Labels.GetValueOrDefault(id,"")};
                field.TextChanged+=(_,_)=>{model.Labels[id]=field.Text;Save();};
                row.Controls.Add(field);
            }
            if(scriptPage==1){
                for(int n=1;n<=4;n++){
                    int slot=n;
                    Section($"User Script {slot}");
                    Pick(Row($"Run User Script {slot}"),"usRun"+slot,0,"Disabled","Enabled");
                    ScriptField(Row("Description"),"usDesc"+slot);
                    var row=Row("Edit User Script");
                    row.Controls.OfType<Label>().First(l=>l.Text=="?").Visible=false;
                    var edit=new Button{Name="usEdit"+slot,Text="Edit Script",Left=200,Width=150,Height=24,
                        FlatStyle=FlatStyle.Flat,ForeColor=Color.White};
                    row.Controls.Add(edit);
                    edit.Click+=(_,_)=>{
                        var key="usLua"+slot;
                        using var dialog=LuaEditor(slot,model.Labels.GetValueOrDefault(key,""),code=>{
                            var previous=model.Labels.GetValueOrDefault(key,"");
                            model.Labels[key]=code;Save();
                            if(file!=null&&status.Text==offline)return true;
                            model.Labels[key]=previous;return false;
                        });
                        dialog.ShowDialog(page);
                    };
                }
            }else if(scriptPage==2){
                foreach(string kind in new[]{"DIN","AIN"}){
                    Section($"User Script {kind} Function Control");
                    for(int i=1;i<=12;i++){
                        ChannelPick(Row($"Script controlled {kind} Function {i}"),"us"+kind+i,kind=="DIN"?CanDigitalFunctions:ScriptAnalog);
                    }
                }
            }else if(scriptPage==3){
                Section("User Script Outputs");
                for(int i=1;i<=10;i++)ScriptField(Row($"Script out {i} name"),"usOut"+i);
            }else{
                Section("User Script RealTime Data Values");
                string[] scales=["1 (-32768 to 32767)","0.1 (-3276.8 to 3276.7)","0.01 (-327.68 to 327.67)","0.001 (-32.768 to 32.767)"];
                for(int i=1;i<=96;i++){
                    int slot=i;
                    var row=new ScriptValueRow(slot,()=>OpenDocumentation(ScriptHelp[3])){Left=10,Width=680,Height=25,Visible=false};
                    groups[^1].box.Controls.Add(row);
                    groups[^1].fields.Add((row,()=>true));
                    row.Name="scriptValueRow"+slot;
                    row.InitialName=model.Labels.GetValueOrDefault("usName"+slot,"");
                    row.InitialUnit=model.Labels.GetValueOrDefault("usUnit"+slot,"");
                    row.InitialScale=scales[(int)Read("usScale"+slot,1,0,scales.Length-1)];
                    row.CreateFields=()=>{
                        row.SuspendLayout();
                        try{
                            ScriptField(row,"usName"+slot,137,100);
                            ScriptField(row,"usUnit"+slot,295,100);
                            var scale=Pick(row,"usScale"+slot,1,scales);
                            scale.SetBounds(470,scale.Top,205,scale.Height);
                        }finally{row.ResumeLayout(true);}
                    };
                }
            }
        }else if(mathIndex>0){
            void MathText(string label,string id){
                var field=new TextBox{Name=id,Left=200,Width=130,Text=model.Labels.GetValueOrDefault(id,"")};
                reloadFields?.Add(()=>field.Text=model.Labels.GetValueOrDefault(id,""));
                field.TextChanged+=(_,_)=>{if(bindingChannel)return;model.Labels[id]=field.Text;Save();};
                Row(label).Controls.Add(field);
            }
            TextBox MathSource(Panel row,string id,string initial,int x=200,int width=210){
                var field=new TextBox{Name=id,ReadOnly=true,Left=x,Width=width,Text=model.Labels.GetValueOrDefault(id,initial)};
                var choose=new Button{Name=id+"Pick",Left=x+width+1,Text="...",Width=34,Height=23,FlatStyle=FlatStyle.Flat,ForeColor=Color.White};
                choose.Click+=(_,_)=>{
                    if(PickChannel() is string channel){
                        field.Text=channel;model.Labels[id]=channel;Save();
                    }
                };
                reloadFields?.Add(()=>field.Text=model.Labels.GetValueOrDefault(id,initial));
                row.Controls.AddRange([field,choose]);
                return field;
            }
            void RefreshOnChange(ComboBox selector)=>selector.SelectedIndexChanged+=(_,_)=>{if(!bindingChannel)Arrange();};
            if(mathIndex<=10){
                Section(heading);
                var mathTitle=groups[^1].box.Controls.OfType<Label>().First();
                MathText("Name","mcName");MathText("Unit","mcUnit");
                Pick(Row("Output Resolution"),"mcResolution",1,"1 (-32768 to 32767)","0.1 (-3276.8 to 3276.7)","0.01 (-327.68 to 327.67)","0.001 (-32.768 to 32.767)").Width=205;
                Cell(Row("Smoothing Alpha","%"),"mcAlpha",0,1,0,100);
                string[] formulas=["Not used","Mini Scripts","A+B","A-B","A+B+C","A+B+C+D","A+B+C+D+E","(A*B)+C","(A*B)/C","(A-B)*C","(A+B)*C","(A*B*C)/D","(A+B)*C/D","(A*B)/(C*D)","((A*B)/C)+D","((A/B)+C)*D","(A*B+C)/D+E","(A+B)/(C*D)+E","((A*B)/(C*D))*E","A*B*C*D*E"];
                var formula=Pick(Row("Function"),"mcFunction",0,formulas);
                Section("Mini Scripts",()=>formula.SelectedIndex==1);
                var editor=new Panel{Left=12,Width=680,Height=445,BackColor=Color.FromArgb(43,43,48)};
                var parentBox=groups[^1].box;
                parentBox.Controls.Add(editor);
                parentBox.Resize+=(_,_)=>editor.Width=Math.Max(650,parentBox.Width-24);
                groups[^1].fields.Add((editor,()=>true));
                // Retain undo, selection and uncompiled drafts per channel.
                var scripts=new Dictionary<int,Panel>();
                editor.Disposed+=(_,_)=>{
                    foreach(var panel in scripts.Values)if(!panel.IsDisposed)panel.Dispose();
                };
                void EnsureScript(){
                    if(formula.SelectedIndex!=1||editor.HasChildren)return;
                    if(!scripts.TryGetValue(mathIndex,out var panel)){
                        int owner=mathIndex;
                        panel=new Panel{Size=editor.ClientSize,Dock=DockStyle.Fill,BackColor=editor.BackColor};
                        scripts.Add(owner,panel);
                        BuildMathEditor(panel,model.Labels,()=>{if(owner==mathIndex&&!bindingChannel)Save();},()=>owner==mathIndex&&status.Text==offline);
                    }
                    editor.Controls.Add(panel);
                }
                EnsureScript();
                formula.SelectedIndexChanged+=(_,_)=>{if(!bindingChannel){EnsureScript();Arrange();}};
                void Term(char letter){
                    var key="mc"+letter;
                    Section("Term "+letter,()=>letter<='B'||formula.SelectedIndex==1||formulas[formula.SelectedIndex].Contains(letter));
                    var type=Pick(Row("Term Type"),key+"Type",0,"Constant","Variable");
                    RefreshOnChange(type);
                    Cell(Row("Constant "+letter,"",()=>type.SelectedIndex==0),key+"Constant",0,1,-1000000000,1000000000);
                    MathSource(Row("Variable "+letter,"",()=>type.SelectedIndex==1),key+"Source","User table 1");
                }
                foreach(char letter in "ABCDE")Term(letter);
                BindChannels(mathIndex,"math-channel",next=>{
                    editor.Controls.Clear();
                    mathIndex=next;
                    page.Text=title.Text=mathTitle.Text=$"Math channel {next}";
                    foreach(var reload in reloadFields!)reload();
                    EnsureScript();
                    Arrange();
                });
            }else if(mathIndex<=13){
                Section(heading);
                var enableBits=Pick(Row("Enable"),"bbEnable",0,"Disabled","Enabled");
                RefreshOnChange(enableBits);
                string[] operators=["== (equal to)","!= (not equal to)","> (greater than)","< (less than)",">= (greater than or equal to)","<= (less than or equal to)","& mask != 0 (bitmask any set)","& mask == mask (bitmask all set)","& mask == 0 (bitmast none set)"];
                void Bit(int n){
                    Section($"Bit {n}",()=>enableBits.SelectedIndex==1);
                    var id="bb"+n;
                    var stateBox=Pick(Row("Bit state"),id+"State",0,"Always 0","Always 1","User condition");
                    RefreshOnChange(stateBox);
                    var row=Row("Variable","",()=>stateBox.SelectedIndex==2);
                    ((SettingRow)row).CaptionWidth=78;row.Controls.OfType<Label>().First(l=>l.Text=="?").Left=78;
                    var field=MathSource(row,id+"Source","RPM",97,118);
                    Help(row,252,0);
                    var compare=Pick(row,id+"Operator",0,operators);
                    compare.Left=272;compare.Width=195;compare.DropDownWidth=275;
                    var value=Cell(row,id+"Value",0,0,-1000000000,1000000000,472,0,86);
                    var unit=Caption("",560,0,49,22);
                    var inactive=Caption("[Inactive]",610,0,68,22);inactive.ForeColor=Color.IndianRed;
                    row.Controls.AddRange([unit,inactive]);
                    void SetUnit(){
                        string name=field.Text;int p=name.LastIndexOf('(');
                        unit.Text=name=="RPM"?"rpm":name.EndsWith("voltage",StringComparison.OrdinalIgnoreCase)?"V":p>=0&&name.EndsWith(")")?name[(p+1)..^1]:"";
                        value.DecimalPlaces=name=="RPM"?0:3;
                    }
                    field.TextChanged+=(_,_)=>SetUnit();SetUnit();
                }
                for(int bit=0;bit<8;bit++)Bit(bit);
            }else{
                Section($"Rate of change channel {mathIndex-13}");
                MathText("Name","rcName");MathText("Unit","rcUnit");
                var enableRate=Pick(Row("Enable"),"rcEnable",0,"Disabled","Enable");
                RefreshOnChange(enableRate);
                bool RateActive()=>enableRate.SelectedIndex==1;
                MathSource(Row("Variable","",RateActive),"rcVariable","Battery voltage");
                Pick(Row("Unit","",RateActive),"rcScale",0,"Change per second","Change per 100ms","Change per 10ms").Width=190;
                Cell(Row("Exponential smoothing alpha","",RateActive),"rcAlpha",88,0,0,100);
            }
        }else if(internalIndex>0){
            void InputAction(string id,Func<bool>? show=null){
                var row=Row("Input function","",show);
                ChannelPick(row,id,CanDigitalFunctions).Width=383;
                var help=new Button{Text="Help",Left=592,Width=65,Height=23,FlatStyle=FlatStyle.Flat,ForeColor=Color.White};
                help.Click+=(_,_)=>OpenDocumentation(HelpTopic.InternalOutputs);
                row.Controls.Add(help);
            }
            if(internalIndex==25){
                Section("Deprecated function.");
                var message=new Panel{Left=10,Width=650,Height=26};
                message.Controls.Add(Caption("Use \"Internal Outputs\" instead.",0,0,640,23));
                groups[^1].box.Controls.Add(message);
                groups[^1].fields.Add((message,()=>true));
                var sources=Enumerable.Range(1,10).Select(n=>$"User output function {n}").Prepend("Disabled").ToArray();
                for(int n=1;n<=6;n++){
                    Section($"Virtual Input {n}");
                    var sourceBox=Pick(Row("User output function"),"viSource"+n,0,sources);
                    sourceBox.Width=200;
                    sourceBox.SelectedIndexChanged+=(_,_)=>Arrange();
                    InputAction("viAction"+n,()=>sourceBox.SelectedIndex>0);
                }
            }else{
                void InternalText(Panel row,string id){
                    var field=new TextBox{Name=id,Left=200,Width=300,Text=model.Labels.GetValueOrDefault(id,"")};
                    reloadFields!.Add(()=>field.Text=model.Labels.GetValueOrDefault(id,""));
                    field.TextChanged+=(_,_)=>{if(bindingChannel)return;model.Labels[id]=field.Text;Save();};
                    row.Controls.Add(field);
                }
                TextBox ChannelField(Panel row,string id,string initial,int x,int width){
                    var display=new TextBox{Name=id,Left=x,Width=width,ReadOnly=true,Text=model.Labels.GetValueOrDefault(id,initial)};
                    var browse=new Button{Name=id+"Pick",Text="...",Left=x+width+1,Width=31,Height=23,FlatStyle=FlatStyle.Flat,ForeColor=Color.White};
                    browse.Click+=(_,_)=>{
                        if(PickChannel() is string channel){
                            model.Labels[id]=channel;
                            display.Text=channel;
                            Save();
                        }
                    };
                    reloadFields!.Add(()=>display.Text=model.Labels.GetValueOrDefault(id,id=="ioASource"?(internalIndex<=6?"RPM":"TPS input voltage"):initial));
                    row.Controls.AddRange([display,browse]);
                    return display;
                }
                Section("Function");
                InternalText(Row("Description"),"ioDescription");
                Pick(Row("Output Enabled"),"ioEnabled",1,"Disabled","Enabled");
                string[] comparisons=["== (equal to)","!= (not equal to)","> (greater than)","< (less than)",">= (greater than or equal to)","<= (less than or equal to)","> (greater than) with hysteresis","< (less than) with hysteresis","== variable","!= variable","> variable","< variable",">= variable","<= variable","> variable, with hysteresis","< variable, with hysteresis","& mask != 0 (bitmask any set)","& mask == mask (bitmask all set)","& mask == 0 (bitmast none set)"];
                string[] functions=["A","A or B","A and B","A or B or C","A and B and C","(A and B) or C","(A or B) and C","A = set, B = reset","A or B or C or D","A and B and C and D","(A or B) and C and D","(A or B or C) and D","A or B or C or D or E","A and B and C and D and E","(A or B) and C and D and E","(A or B or C) and D and E","(A or B or C or D) and E","Custom Expression, 2 variables","Custom Expression, 3 variables","Custom Expression, 4 variables","Custom Expression, 5 variables"];
                ComboBox? logic=null;
                int CountInputs()=> (logic?.SelectedIndex??0) switch {
                    0=>1,1 or 2 or 7 or 17=>2,3 or 4 or 5 or 6 or 18=>3,8 or 9 or 10 or 11 or 19=>4,_=>5
                };
                bool buildingConditions=false;
                void Condition(int index){
                    string key="io"+(char)('A'+index);
                    bool rpm=index==0&&internalIndex<=6;
                    Section("Condition "+(char)('A'+index),()=>CountInputs()>index);
                    var row=Row("Variable");
                    ((SettingRow)row).CaptionWidth=75;
                    row.Controls.OfType<Label>().First(l=>l.Text=="?").Left=76;
                    var channel=ChannelField(row,key+"Source",rpm?"RPM":"TPS input voltage",96,132);
                    Help(row,262,0);
                    var comparison=Pick(row,key+"Operator",rpm?2:0,comparisons);
                    comparison.Left=280;comparison.Width=192;comparison.DropDownWidth=270;
                    var value=Cell(row,key+"Value",rpm&&internalIndex==1?2000:0,rpm?0:3,-1000000000,1000000000,478,0,85);
                    var second=ChannelField(row,key+"Other","TPS input voltage",478,111);
                    var unit=Caption("",566,0,49,22);
                    var inactive=Caption("[Inactive]",616,0,64,23);
                    inactive.ForeColor=Color.IndianRed;
                    row.Controls.AddRange([unit,inactive]);
                    var hystRow=Row("Hysteresis","",()=>comparison.SelectedIndex is 6 or 7 or 14 or 15);
                    var hyst=Cell(hystRow,key+"Hyst",0,rpm?0:3,0,1000000000);
                    var hystUnit=Caption("",306,0,100,23);
                    hystRow.Controls.Add(hystUnit);
                    void RefreshCondition(){
                        bool variable=comparison.SelectedIndex is >=8 and <=15;
                        second.Visible=row.Controls[key+"OtherPick"]!.Visible=variable;
                        value.Visible=unit.Visible=!variable;
                        inactive.Left=variable?624:616;
                        string name=channel.Text;
                        int pos=name.LastIndexOf('(');
                        unit.Text=hystUnit.Text=name=="RPM"?"rpm":name.EndsWith("voltage",StringComparison.OrdinalIgnoreCase)?"V":
                            pos>=0&&name.EndsWith(")")?name[(pos+1)..^1]:"";
                        value.DecimalPlaces=hyst.DecimalPlaces=unit.Text=="rpm"?0:3;
                        if(!buildingConditions&&!bindingChannel)Arrange();
                    }
                    comparison.SelectedIndexChanged+=(_,_)=>RefreshCondition();
                    channel.TextChanged+=(_,_)=>RefreshCondition();
                    RefreshCondition();
                }
                int conditionStart=groups.Count,conditionCount=0;
                void EnsureConditions(){
                    buildingConditions=true;
                    try{
                        while(conditionCount<CountInputs()){
                            Condition(conditionCount);
                            var added=groups[^1];
                            groups.RemoveAt(groups.Count-1);
                            groups.Insert(conditionStart+conditionCount,added);
                            added.box.TabIndex=conditionStart+conditionCount++;
                        }
                        for(int i=conditionStart+conditionCount;i<groups.Count;i++)groups[i].box.TabIndex=i;
                    }finally{buildingConditions=false;}
                    Arrange();
                }
                Section("Output configuration");
                logic=Pick(Row("Output function"),"ioLogic",0,internalIndex<=5?functions:functions.Take(17).ToArray());
                logic.Width=265;
                logic.SelectedIndexChanged+=(_,_)=>{if(!bindingChannel)EnsureConditions();};
                InternalText(Row("Expression","",()=>logic.SelectedIndex>=17),"ioExpression");
                Cell(Row("Turn on delay","s"),"ioOn",0,1,0,65535);
                Cell(Row("Turn off delay","s"),"ioOff",0,1,0,65535);
                Pick(Row("Output"),"ioOutput",0,"Normal","Inverted","Latch, Push: on, Push: off","Latch, Push: on, Long push: off").Width=250;
                Pick(Row("Output flash"),"ioFlash",0,"No","Slow flash when output active","Fast flash when output active","Slow flash when output inactive","Fast flash when output inactive").Width=250;
                Section("Input to control");
                InputAction("ioInput");
                Section("Additional input to control");
                InputAction("ioAdditional");
                EnsureConditions();
                BindChannels(internalIndex,"internal-output",next=>{
                    internalIndex=next;
                    page.Text=title.Text=$"Internal output {next}";
                    if(logic.Items.Count!=(next<=5?functions.Length:17)){
                        logic.BeginUpdate();
                        try{
                            logic.Items.Clear();
                            logic.Items.AddRange(next<=5?functions:functions.Take(17).ToArray());
                        }finally{logic.EndUpdate();}
                    }
                    foreach(var reload in reloadFields!)reload();
                    EnsureConditions();
                });
            }
        }else if(filterCodes){
            Section("Filters/error codes");
            var caution=new Panel{Left=10,Width=675,Height=46};
            caution.Controls.Add(Caption("This feature filters erratic input values.\r\nTHIS SHOULD NORMALLY NOT BE USED.\r\nFilters can cause bad engine transient response.",8,0,660,46));
            groups[^1].box.Controls.Add(caution);
            groups[^1].fields.Add((caution,()=>true));
            ComboBox FilterChoice(string label,string id,int selected,int width,params string[] options){
                var choice=Pick(Row(label),id,selected,options);
                choice.Width=width;
                choice.SelectedIndexChanged+=(_,_)=>Arrange();
                return choice;
            }
            const string none="None (recommended)";
            var mapFilter=FilterChoice("MAP filter level","fcMap",0,226,none,"4 samples","8 samples","16 samples","32 samples","64 samples","Engine synchronized","Engine synchronized, odd-fire","Custom filter settings");
            FilterChoice("RPM filter level","fcRpm",0,165,none,"2 samples","4 samples","8 samples","16 samples","32 samples","64 samples");
            FilterChoice("TPS filter level","fcTps",0,165,none,"4 samples","8 samples","16 samples","32 samples","64 samples");
            FilterChoice("Lambda filter","fcLambda",0,135,"None","Low","Medium","High");
            FilterChoice("TPS rate filter","fcTpsRate",0,135,"Normal","Medium","Maximum");
            FilterChoice("MAP rate filter","fcMapRate",0,135,"Normal","Medium","Maximum");
            FilterChoice("Battery voltage filter","fcBattery",0,185,"None","Enabled (recommended)");
            Section("Custom MAP filter settings",()=>mapFilter.SelectedIndex==8);
            Curve("fcAvg","Average filtering","RPM (rpm)","sample count",[0,2000,4000,6000,8000],[4,11,18,25,32],0,()=>true);
            Section("Advanced settings");
            FilterChoice("Debounce digital inputs","fcDebounce",1,135,"Disable","Enable");
            FilterChoice("Disable EMI warning","fcEmi",0,180,"No","Disable EMI warnings");
            FilterChoice("Hide some trigger errors","fcHide",1,185,"No","Hide some trigger errors");
            FilterChoice("Over voltage engine cut","fcVoltage",1,205,"Disabled","Enabled, 18V (12V batteries)","Enabled, 22V (16V batteries)");
            FilterChoice("Lambda Sensor Overheating","fcHeat",0,265,"Set error code","Ignore lambda sensor overtemperature");
            Section("Trigger Filters");
            void PulseFilter(string sensor,string id){
                var selection=FilterChoice($"Filter short {sensor} pulses",id,0,200,"Disable","Enable","Enable, with RPM threshold");
                bool Threshold()=>selection.SelectedIndex==2;
                Cell(Row(sensor+" Threshold RPM","rpm",Threshold),id+"Rpm",0,0,0,65535,244);
                Cell(Row("Min "+sensor+" Pulse","us",()=>selection.SelectedIndex!=0),id+"Min",40,0,0,65535,244);
                Cell(Row("Min "+sensor+" Pulse Above RPM","us",Threshold),id+"Above",0,0,0,65535,244);
            }
            PulseFilter("Trigger","fcTrigger");
            PulseFilter("Home/Cam","fcCam");
        }else if(engineCounters){
            Section("Engine Counters");
            // Separate ECU reset commands, unavailable in the Proteus USB protocol.
            void CounterButton(string caption,string id){
                var line=new Panel{Left=10,Width=275,Height=29};
                groups[^1].box.Controls.Add(line);
                groups[^1].fields.Add((line,()=>true));
                OfflineButton(line,caption,id,8,255);
            }
            CounterButton("Reset Engine max values","ecResetMax");
            CounterButton("Reset Engine run time counter","ecResetRuntime");
        }else if(sensorCalibration){
            void CalibrationField(string label,string key,string unit,int digits){
                var culture=System.Globalization.CultureInfo.CurrentCulture;
                decimal value=Read(key,0,decimal.MinValue,decimal.MaxValue);
                string Formatted()=>value.ToString("F"+digits,culture);
                var input=new TextBox{Name=key,Left=200,Width=100,Text=Formatted()};
                Row(label,unit).Controls.Add(input);
                void Commit(){
                    if(decimal.TryParse(input.Text.Trim().Replace(',','.'),System.Globalization.NumberStyles.AllowLeadingSign|System.Globalization.NumberStyles.AllowDecimalPoint,System.Globalization.CultureInfo.InvariantCulture,out var parsed)){
                        decimal next=Math.Round(parsed,digits,MidpointRounding.AwayFromZero);
                        if(next!=value){value=next;data[key]=value;Save();}
                    }
                    input.Text=Formatted();
                }
                input.Leave+=(_,_)=>Commit();
                input.KeyDown+=(_,e)=>{
                    if(e.KeyCode==Keys.Enter){Commit();e.SuppressKeyPress=true;}
                    if(e.KeyCode==Keys.Escape){input.Text=Formatted();e.SuppressKeyPress=true;}
                };
            }
            Section("MAP/BARO Calibration");
            CalibrationField("MAP Sensor Offset","calMap","kPa",1);
            CalibrationField("BARO Sensor Offset","calBaro","kPa",1);
            Section("Voltage Calibration");
            CalibrationField("VBAT Calibration","calVbat","+/- %",2);
        }else if(canOutput>0){
            Section($"CAN output Value {canOutput}");
            var outputTitle=groups[^1].box.Controls.OfType<Label>().First();
            Pick(Row("Enable"),"coEnable",0,"Disabled","Enable");
            var description=new TextBox{Name="coDescription",Left=200,Width=155,Text=model.Labels.GetValueOrDefault("coDescription","")};
            description.TextChanged+=(_,_)=>{if(bindingChannel)return;model.Labels["coDescription"]=description.Text;Save();};
            Row("Description").Controls.Add(description);
            Pick(Row("CAN Bus"),"coBus",0,"CAN 1","CAN 2");
            var idType=Pick(Row("CAN Message ID Type"),"coIdType",0,"Standard","Extended");
            int IdMax()=>idType.SelectedIndex==0?0x7ff:0x1fffffff;
            int messageId=(int)Read("coId",123,0,IdMax());
            var idBox=new TextBox{Name="coId",Text=$"0x{messageId:X}",Left=200,Width=110};
            Row("CAN Message ID").Controls.Add(idBox);
            void CommitId(){
                string raw=idBox.Text.Trim();
                bool hex=raw.StartsWith("0x",StringComparison.OrdinalIgnoreCase);
                if(int.TryParse(hex?raw[2..]:raw,hex?System.Globalization.NumberStyles.HexNumber:System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out int next)&&next>=0&&next<=IdMax()&&messageId!=next){
                    messageId=next;data["coId"]=next;Save();
                }
                idBox.Text=$"0x{messageId:X}";
            }
            idBox.Leave+=(_,_)=>CommitId();
            idBox.KeyDown+=(_,e)=>{if(e.KeyCode==Keys.Enter){CommitId();e.SuppressKeyPress=true;}};
            idType.SelectedIndexChanged+=(_,_)=>{if(!bindingChannel&&messageId>IdMax())idType.SelectedIndex=1;};
            Pick(Row("Endian"),"coEndian",0,"Little endian","Big endian");
            var countBox=Pick(Row("Values in this package"),"coCount",0,"1","2","3","4","5","6","7","8");
            string[] rates=["1Hz","5Hz","10Hz","20Hz","50Hz","100Hz","200Hz","1Hz when trigger value > 0","5Hz when trigger value > 0","10Hz when trigger value > 0","20Hz when trigger value > 0","50Hz when trigger value > 0","100Hz when trigger value > 0","200Hz when trigger value > 0","When trigger value changes",
                ..Enumerable.Range(1,10).Where(n=>n!=canOutput).Select(n=>$"Compound message, after CAN Output {n}")];
            var rateBox=Pick(Row("Message rate"),"coRate",2,rates);
            rateBox.Width=300;
            SearchOnFocus(rateBox);
            OutputSource(Row("Trigger RT-value","",()=>rateBox.SelectedIndex is >=7 and <=14),"coTrigger","TPS input voltage");
            string[] formats=["Variable - signed 8 bit","Variable - unsigned 8 bit","Variable - signed 16 bit","Variable - unsigned 16 bit","Variable - signed 32 bit","Variable - unsigned 32 bit","Fixed value - signed 8 bit","Fixed value - unsigned 8 bit","Fixed value - signed 16 bit","Fixed value - unsigned 16 bit","Fixed value - signed 32 bit","Fixed value - unsigned 32 bit"];
            int builtValues=0;
            void AddValue(int j){
                int position=j;
                string prefix=$"co{j}";
                Section($"Data value {j}",()=>countBox.SelectedIndex>=position-1);
                var kind=Pick(Row("Type"),prefix+"Type",3,formats);
                kind.Width=220;
                bool Variable()=>kind.SelectedIndex<6;
                OutputSource(Row("Variable","",Variable),prefix+"Source","RPM");
                var biasRow=Row("Offset","",Variable);
                Cell(biasRow,prefix+"Offset",0,0,int.MinValue,int.MaxValue);
                biasRow.Controls.Add(Caption("Output = (Indata*Multiplier/Divider) + Offset",310,0,355,23));
                Cell(Row("Multiplier","",Variable),prefix+"Multiplier",1,0,int.MinValue,int.MaxValue);
                Cell(Row("Divider","",Variable),prefix+"Divider",1,0,1,int.MaxValue);
                var fixedRow=Row("Value","",()=>!Variable());
                var fixedFields=new Dictionary<int,NumericUpDown>();
                void DisplayFormat(){
                    int f=kind.SelectedIndex-6;
                    if(f>=0&&!fixedFields.ContainsKey(f)){
                        int bits=8<<(f/2);
                        long half=1L<<(bits-1);
                        fixedFields.Add(f,Cell(fixedRow,prefix+"Fixed"+f,0,0,f%2==0?-half:0,f%2==0?half-1:2*half-1,width:140));
                    }
                    foreach(var pair in fixedFields)pair.Value.Visible=pair.Key==f;
                }
                DisplayFormat();
                reloadFields!.Add(DisplayFormat);
                kind.SelectedIndexChanged+=(_,_)=>{if(!bindingChannel){DisplayFormat();Arrange();}};
            }
            void EnsureValues(){
                while(builtValues<=countBox.SelectedIndex)AddValue(++builtValues);
                Arrange();
            }
            EnsureValues();
            countBox.SelectedIndexChanged+=(_,_)=>{if(!bindingChannel)EnsureValues();};
            rateBox.SelectedIndexChanged+=(_,_)=>{if(!bindingChannel)Arrange();};
            BindChannels(canOutput,"can-output",next=>{
                canOutput=next;
                page.Text=title.Text=$"CAN Output {next}";
                outputTitle.Text=$"CAN output Value {next}";
                description.Text=model.Labels.GetValueOrDefault("coDescription","");
                rateBox.BeginUpdate();
                try{
                    int item=15;
                    for(int n=1;n<=10;n++)if(n!=next)rateBox.Items[item++]=$"Compound message, after CAN Output {n}";
                    foreach(var reload in reloadFields!.ToArray())reload();
                }finally{rateBox.EndUpdate();}
                messageId=(int)Read("coId",123,0,IdMax());
                idBox.Text=$"0x{messageId:X}";
                EnsureValues();
            });
        }else if(canInput>0){
            bool full=canInput<=12;
            Section(heading);
            var canInputTitle=groups[^1].box.Controls.OfType<Label>().First();
            var enableInput=Pick(Row("Enable"),"ciEnable",0,full
                ?new[]{"Disabled","Enable, CAN Message Input","Enable, OBD2 Input (mode 01)","Enable, OBD2 Input (mode 22)"}
                :new[]{"Disabled","Enable, CAN Message Input"});
            enableInput.Width=255;
            bool Active()=>enableInput.SelectedIndex>0;
            bool ObdMode()=>enableInput.SelectedIndex>=2;
            void Number(string label,string id,long initial,long max,bool hex,Func<bool>? show=null,bool offset=false){
                var row=Row(label,offset?"(0-7 = byteoffset, 100-163 = bitoffset)":"",show);
                long current=(long)Read(id,initial,0,max);
                string Display()=>hex?$"0x{current:X}":current.ToString();
                var edit=new TextBox{Name=id,Left=200,Width=102,Text=Display()};
                row.Controls.Add(edit);
                reloadFields!.Add(()=>{
                    current=(long)Read(id,initial,0,max);
                    edit.Text=Display();
                });
                void ApplyNumber(){
                    string value=edit.Text.Trim();
                    bool prefixed=value.StartsWith("0x",StringComparison.OrdinalIgnoreCase);
                    if(long.TryParse(prefixed?value[2..]:value,prefixed?System.Globalization.NumberStyles.HexNumber:System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out long n)
                        &&n>=0&&n<=max&&(!offset||n<=7||n>=100)&&n!=current){
                        current=n;data[id]=n;Save();
                    }
                    edit.Text=Display();
                }
                edit.Leave+=(_,_)=>ApplyNumber();
                edit.KeyDown+=(_,e)=>{if(e.KeyCode==Keys.Enter){ApplyNumber();e.SuppressKeyPress=true;}};
            }
            Pick(Row("CAN Bus","",Active),"ciBus",0,"CAN 1","CAN 2");
            Number("CAN Message ID","ciId",full?123:0,0x1fffffff,true,()=>enableInput.SelectedIndex==1);
            if(full){
                Number("OBD2 PID","ciPid",0,255,true,()=>enableInput.SelectedIndex==2);
                Number("OBD2 Extended PID","ciExt",0,65535,true,()=>enableInput.SelectedIndex==3);
                Pick(Row("OBD2 ECU","",ObdMode),"ciEcu",0,"ECU 1 (0x7E0/0x7E8)",
        "ECU 2 (0x7E1/0x7E9)",
        "ECU 3 (0x7E2/0x7EA)",
        "ECU 4 (0x7E3/0x7EB)",
        "ECU 5 (0x7E4/0x7EC)",
        "ECU 6 (0x7E5/0x7ED)",
        "ECU 7 (0x7E6/0x7EE)",
        "ECU 8 (0x7E7/0x7EF)",
        "Broadcast (0x7DF/0x7E8-0x7EF)").Width=250;
                Pick(Row("OBD2 Request Rate","",ObdMode),"ciRate",0,"Listen only","1Hz","5Hz","10Hz","20Hz","50Hz");
            }
            Section("Timeout",Active);
            var timeoutInput=Pick(Row("Timeout"),"ciTimeout",0,"Disabled","Enable");
            Cell(Row("Timeout Time","sec",()=>timeoutInput.SelectedIndex==1),"ciTime",0,2,0,655.35m);
            Section("Match",Active);
            for(int j=1;j<=2;j++){
                var filter=Pick(Row($"Match {j}"),$"ciMatch{j}",0,"Not used","Must match 8-bit","Must match 16-bit","Must NOT match 8-bit","Must NOT match 16-bit");
                filter.Width=205;
                bool Used()=>filter.SelectedIndex!=0;
                Number("Byte Offset",$"ciByte{j}",0,163,false,Used,true);
                Number("Mask Value",$"ciMask{j}",0,65535,true,Used);
                Number("Match Value",$"ciValue{j}",0,65535,true,Used);
                filter.SelectedIndexChanged+=(_,_)=>{if(!bindingChannel)Arrange();};
            }
            Section("Data",Active);
            Number("Byte/Bit Offset","ciOffset",0,163,false,offset:true);
            Pick(Row("Endian"),"ciEndian",0,"Little endian","Big endian");
            Pick(Row("Type"),"ciType",full?3:0,"signed 8 bit","unsigned 8 bit","signed 16 bit","unsigned 16 bit","signed 32 bit","unsigned 32 bit","unsigned 4 bit (low bits)","unsigned 4 bit (high bits)").Width=212;
            if(full)Number("Mask","ciMask",0,uint.MaxValue,false);
            Section("Value conversion (analog)",Active);
            Cell(Row("Offset"),"ciBias",0,0,int.MinValue,int.MaxValue);
            Cell(Row("Multiplier"),"ciMultiplier",1,0,-32768,32767);
            Cell(Row("Divider"),"ciDivider",1,0,1,65535);
            Pick(Row("Resolution"),"ciResolution",1,"1 (-32768 to 32767)","0.1 (-3276.8 to 3276.7)","0.01 (-327.68 to 327.67)","0.001 (-32.768 to 32.767)").Width=215;
            var formula=new Panel{Left=10,Width=670,Height=24};
            formula.Controls.Add(Caption("Value = Resolution*(Indata+Offset)*Multiplier/Divider",0,0,650,23));
            groups[^1].box.Controls.Add(formula);groups[^1].fields.Add((formula,()=>true));
            Section("Value usage (analog)",Active);
            foreach(string caption in new[]{"Name","Unit"}){
                string key="ci"+caption;
                var entry=new TextBox{Name=key,Left=200,Width=220,Text=model.Labels.GetValueOrDefault(key,"")};
                reloadFields!.Add(()=>entry.Text=model.Labels.GetValueOrDefault(key,""));
                entry.TextChanged+=(_,_)=>{if(bindingChannel)return;model.Labels[key]=entry.Text;Save();};
                Row(caption).Controls.Add(entry);
            }
            void Channel(string label,string key,string[] choices){
                ChannelPick(Row(label),key,choices);
            }
            Channel("Destination","ciDestination",CanAnalogDestinations);
            Row("Current value").Controls.Add(Caption("Disconnected",200,0,220,23));
            for(int j=1;j<=2;j++){
                Section($"Value usage, Digital input {j}",Active);
                Number($"Bit mask {j}",$"ciBits{j}",0,uint.MaxValue,true);
                Pick(Row($"Mode {j}"),$"ciMode{j}",0,"Momentary","Inverted Momentary","Latching","Latching, keep state at power off").Width=265;
                Channel($"Input function {j}",$"ciFunction{j}",CanDigitalFunctions);
            }
            enableInput.SelectedIndexChanged+=(_,_)=>{if(!bindingChannel)Arrange();};
            timeoutInput.SelectedIndexChanged+=(_,_)=>{if(!bindingChannel)Arrange();};
            BindChannels(canInput,"can-input",next=>{
                canInput=next;
                page.Text=title.Text=canInputTitle.Text=$"CAN input value {next}";
                foreach(var reload in reloadFields!)reload();
                Arrange();
            });
        }else if(canTool>=0){
            void ToolPanel(Panel panel){
                groups[^1].box.Controls.Add(panel);
                groups[^1].fields.Add((panel,()=>true));
            }
            if(canTool==0){
                Section("CAN Analyzer");
                var modeRow=Row("CAN Analyzer Enable");
                var captureMode=Pick(modeRow,"caMode",0,"Disabled","Enabled, CAN incoming data only","Enabled, CAN outgoing data only","Enabled, CAN incoming+outgoing data","Enabled, BSD/LIN");
                captureMode.Width=252;
                var hint=Caption("Turn off when not used. Logging includes filtered IDs.",458,0,215,36);
                hint.AutoEllipsis=false;modeRow.Height=38;modeRow.Controls.Add(hint);
                var monitor=new CanMonitor{Left=10,Width=690,Height=455};
                ToolPanel(monitor);
                var container=groups[^1].box;
                container.Resize+=(_,_)=>monitor.Width=Math.Max(690,container.Width-20);
            }else{
                Section($"CAN Test Output package {canTool}");
                var packageTitle=groups[^1].box.Controls.OfType<Label>().First();
                var frequency=Pick(Row("Auto send"),"ctRate",0,"Manual","1Hz","5Hz","10Hz","20Hz","50Hz","100Hz","200Hz");
                Pick(Row("CAN Bus"),"ctBus",0,"CAN 1","CAN 2");
                var format=Pick(Row("CAN Message ID Type"),"ctType",0,"Standard","Extended");
                TextBox Hex(Panel row,string key,int initial,Func<int> max){
                    var value=(int)Read(key,initial,0,max());
                    var input=new TextBox{Name=key,Text=$"0x{value:X}",Left=200,Width=105};
                    row.Controls.Add(input);
                    void Commit(){
                        var raw=input.Text.Trim();
                        bool hex=raw.StartsWith("0x",StringComparison.OrdinalIgnoreCase);
                        if(int.TryParse(hex?raw[2..]:raw,hex?System.Globalization.NumberStyles.HexNumber:System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out int next)&&next>=0&&next<=max()&&value!=next){
                            value=next;data[key]=value;Save();
                        }
                        input.Text=$"0x{value:X}";
                    }
                    reloadFields!.Add(()=>{
                        value=(int)Read(key,key=="ctId"?canTool:initial,0,max());
                        input.Text=$"0x{value:X}";
                    });
                    input.Leave+=(_,_)=>Commit();
                    input.KeyDown+=(_,e)=>{if(e.KeyCode==Keys.Enter){Commit();e.SuppressKeyPress=true;}};
                    return input;
                }
                Hex(Row("CAN Message ID"),"ctId",canTool,()=>format.SelectedIndex==0?0x7ff:0x1fffffff);
                format.SelectedIndexChanged+=(_,_)=>{
                    if(!bindingChannel&&format.SelectedIndex==0&&data.GetValueOrDefault("ctId")>0x7ff)format.SelectedIndex=1;
                };
                Section("Data");
                var length=Cell(Row("Length"),"ctLength",canTool==1?8:1,0,1,8);
                for(int i=0;i<8;i++){
                    int offset=i;
                    Hex(Row($"D{i}","",()=>length.Value>offset),$"ctD{i}",0,()=>255);
                }
                Section("Send",()=>frequency.SelectedIndex==0);
                var actions=new Panel{Left=16,Width=180,Height=30};
                actions.Controls.Add(new CanToolButton{Name="ctSend",Text="Send package",Width=140,Height=26,Enabled=false,FlatStyle=FlatStyle.Flat});
                ToolPanel(actions);
                frequency.SelectedIndexChanged+=(_,_)=>{if(!bindingChannel)Arrange();};
                length.ValueChanged+=(_,_)=>{if(!bindingChannel)Arrange();};
                BindChannels(canTool,"can-tool",next=>{
                    canTool=next;
                    page.Text=title.Text=$"CAN Test Output {next}";
                    packageTitle.Text=$"CAN Test Output package {next}";
                    foreach(var reload in reloadFields!)reload();
                    Arrange();
                });
            }
        }else if(obdInput){
            Section("Read engine data from OBD2");
            var warning=Caption("Used in piggyback applications to read data from the OEM ECU.\nDisconnect the Proteus ECU when using diagnostic instruments on the OEM ECU.",10,0,670,40);
            var warningRow=new Panel{Width=685,Height=40};
            warningRow.Controls.Add(warning);
            groups[^1].box.Controls.Add(warningRow);
            groups[^1].fields.Add((warningRow,()=>true));
            Section("CAN OBD2 ID Setup");
            string[] FunctionalIds(int start)=>Enumerable.Range(0,8).Select(i=>$"Functional {i} (0x{start+i:X3})").ToArray();
            Pick(Row("Request ECU ID"),"obdRequest",0,FunctionalIds(0x7E0).Prepend("Broadcast (0x7DF)").ToArray());
            Pick(Row("Response ECU ID"),"obdResponse",0,FunctionalIds(0x7E8));
            Section("CAN OBD2 Input Values");
            void ObdSignal(string signal)=>Pick(Row($"Get {signal} from OBD2"),"obd"+signal,0,"Disabled","Enabled").Width=145;
            ObdSignal("CLT");
            ObdSignal("IAT");
            Pick(Row("Get TPS from OBD2"),"obdTPS",0,
                "Disabled",
                "Enabled, Throttle position (11)",
                "Enabled, Relative throttle position (45)",
                "Enabled, Relative accelerator pedal position (5A)",
                "Enabled, Absolute throttle position B (47)",
                "Enabled, Absolute throttle position C (48)",
                "Enabled, Accelerator pedal position D (49)",
                "Enabled, Accelerator pedal position E (4A)",
                "Enabled, Accelerator pedal position F (4B)").Width=355;
            ObdSignal("MAP");
            ObdSignal("Speed");
            Pick(Row("Get Lambda from OBD2"),"obdLambda",0,"Disabled","Enabled, Narrowband","Enabled, Wideband PID 36","Enabled, Wideband PID 52").Width=230;
            ObdSignal("Torque");
            var rpmRow=Row("Get RPM from OBD2");
            Pick(rpmRow,"obdRPM",0,"Disabled","Enabled").Width=145;
            rpmRow.Controls.Add(Caption("Only RPM reading, not for fuel/ignition control",355,0,320,23));
        }else if(protocolTree!=null){
            ComboBox Protocol(string label,string id,int width,params string[] choices){
                var choice=Pick(Row(label),id,0,choices);
                choice.Width=width;
                choice.DropDownWidth=Math.Max(width,choices.Max(t=>OptionWidth(t,choice.Font))+42);
                return choice;
            }
            void Bus(string label,string id)=>Protocol($"CAN Bus ({label})",id,145,"CAN 1","CAN 2");
            Section("Generic CAN");
            Protocol("Output Protocol","cpOutput",185,"Disabled","MaxxECU Default v1.2","MaxxECU Default v1.3","KMS CAN display");
            Bus("Output Protocol","cpOutputBus");
            Section("OBD-II");
            Protocol("OBD-II over CAN","cpObd",145,"Disabled","Enabled");
            Bus("OBD-II","cpObdBus");
            Section("Vehicle CAN Integration");
            foreach(var (label,id) in new[]{("Brake Switch","Brake"),("Clutch Switch","Clutch"),("Vehicle/Wheel Speed","Speed"),("ESP/DSC Button","Esp"),("AC Switch","Ac"),("Cruise Buttons","Cruise")})
                Pick(Row("Use "+label),"cp"+id,1,"Disabled","Enabled").Width=145;
            Protocol("Vehicle Model Integration","cpVehicle",420,
                "Disabled",
                "Audi A4 B7 VAG PL47 2006 (MED 9.1) (500kbit)",
                "Audi S3 1.8T 2003 VAG PQ34 (ME 7.5) (500kbit)",
                "Audi S3 8P VAG PQ35/36 2010 (MED 9.1) (500kbit)",
                "Audi S4 B6 VAG PL46 (ME 7.1.1) (500kbit)",
                "Audi RS6 C5 VAG PL45 (ME 7.1.1) (500kbit)",
                "BMW E39 M5 1999 (MSS52) (500kbit)",
                "BMW E46 328i (MS42) (500kbit)",
                "BMW E46 330i (MS43) (500kbit)",
                "BMW E9x 335/M3 (MSD80/81 / MSS60) (500kbit)",
                "CAN-AM maverick x3 xrs turbo rr 2020 (500kbit)",
                "Corvette C6 Z06 2006 (GM E38 ECM) (500kbit)",
                "Ford Focus RS 2009-2011 (ME 9.0) (500kbit)",
                "Ford Focus ST 2005-2012 (ME 9.0) (500kbit)",
                "Ford Mustang S197 (2005-2009) (500kbit)",
                "Ford Mustang S197 GT500 (2010) (500kbit)",
                "Ford Mustang S197 (2011-2014) (500kbit)",
                "Ford Mustang S550 (2015-2017) (500kbit)",
                "GM Epsilon CAN (Opel Vectra C / Signum, Saab 9-3 (2003-) (500kbit/s)",
                "GM PPEI (Opel Corsa D OPC / VXR) (500kbit/s)",
                "Honda S2000 AP2 2006-2009 (DBW / VSA) F-CAN (500kbit/s)",
                "KTM Quickshift (500kbit)",
                "Lotus Elise/Exige 2007 (1Mbit)",
                "Lotus Elise/Exige 2009 (500kbit)",
                "Lotus Elise/Exige 2010 (500kbit)",
                "Lotus Elise/Exige 2017 (500kbit)",
                "Mazda RX8 (500kbit)",
                "Mercedes-Benz W203/W209/W211 generation (500kbit)",
                "Nissan 350Z (ECCS 2) (500kbit)",
                "Nissan Patrol TB48 (500kbit)",
                "PSA Peugeot / Citroën (206, 207, 307, C2, C3, C4) (250 or 500kbit/s)",
                "Porsche Boxster 2003 with PSM (ME 7.8) (500kbit)",
                "Porsche 996 2000 (ME 7.8) (500kbit)",
                "Suzuki Jimny 2018 (500kbit)",
                "Suzuki Swift (ZC32S) (500kbit)",
                "Volvo C30 (ME9.0) BETA (500kbit)",
                "Volvo S60 (ME 7.0.1) (250kbit)",
                "VW Passat 3C (R36) VAG PQ36 2008 (MED 9.1) (500kbit)",
                "VW Golf MK5 R32 MT VAG PL46 (ME 7.1.1) (500kbit)",
                "VW Polo IV (9N3) GTI Cup 1.8T 150HP PQ34(ME7.5) (500kbit)",
                "VW Polo IV (9N3) GTI Cup 1.8T 180HP PQ34(ME7.5) (500kbit)",
                "Skidoo 900T 2019-2022 (Bosch ME17.8.5) (500kbit)",
                "Skidoo 900R 2022/2023 (Bosch MG1C) (500kbit)",
                "Skidoo 900R 2024 (Bosch MG1C) (500kbit)",
                "Toyota GT86 ZN6 (2012-2016) (500kbit)",
                "BETA: Volvo ME 7.01 2005+ (P2, 500kbit/s)",
                "BETA: Mazda BT-50 / Ford Ranger (2006–2011) (500kbit/s))",
                "BETA: Fiat 500 / Abarth (ME 17.3 312 platform) 2018 (500kbit/s)",
                "BETA: Renault Clio II / Thalia / Kangoo (2001-2012) (250kbit/s)",
                "BETA: Toyota Auris/Corolla E150 (ZR)",
                "BETA: Land Rover Defender (L316) Puma",
                "BETA: Ford Falcon FG / FG X (2008-2016)",
                "BETA: Ford Fiesta / Fusion (B256/B226, 2002-2008)",
                "Development 56 (use only if instructed)",
                "Development 60 (use only if instructed)",
                "Development 62 (use only if instructed)",
                "Development 63 (use only if instructed)",
                "Development 64 (use only if instructed)",
                "Development 65 (use only if instructed)");
            Bus("Vehicle Model","cpVehicleBus");
            var transmission=Protocol("Powertrain Integration","cpPowertrain",420,
                "Disabled",
                "BMW DCT (GEN1/GEN2)(500kbit)",
                "CANTCU V1.1 TCU control(base id 0x450)",
                "Dodge 8HP TCU control (500kbit)",
                "External TCU control V1",
                "External TCU control V2",
                "Turbolamik ZF 6HP/8HP TCU control (base id 0x450)",
                "VAG Automatic pre 2012 (DQ250/DQ500/ZF 5HP) TCU control, (500kbit)",
                "VW Haldex GEN1 TCU control, (500kbit)",
                "BETA: Mercedes 722.6 / NAG1 (EGS52) (use only if instructed)");
            Bus("Powertrain Integration","cpPowertrainBus");
            Section("Peripheral Integration");
            Protocol("Peripheral Integration Protocol","cpPeripheral",420,
                "Disabled",
                "Volvo (P1 platform) Electric power steering (500kbit)",
                "BMW E85 EKP (500kbit)",
                "BMW E9x EKP (500kbit)",
                "Ecutek Port Injection (GT-R RaceRom V9) (500kbit)",
                "BMW E8x/E9x electric power steering (500kbit)",
                "Toyota Prius NHW20 (2004-2009) electric power steering (500kbit)");
            Bus("Peripheral","cpPeripheralBus");
            Section("Shifter Integration");
            Protocol("Shifter Integration Protocol","cpShifter",185,"Disabled","BMW Fxx DCT (500kbit)");
            Bus("Shifter","cpShifterBus");
            void UpdateTransmission(){
                switch(transmission.SelectedIndex){
                    case 1:protocolTree("DCT",["DCT Control","DCT Settings"]);break;
                    case 3:protocolTree("Dodge 8HP",["8HP Control","8HP Settings"]);break;
                    case 7:protocolTree("DSG",["DSG Settings","DSG Control"]);break;
                    default:protocolTree(null,[]);break;
                }
            }
            transmission.SelectedIndexChanged+=(_,_)=>UpdateTransmission();
            UpdateTransmission();
        }else if(moduleTree!=null){
            Section("Bus Settings");
            Pick(Row("Module CAN Bus"),"cmBus",0,"CAN 1","CAN 2").Width=130;
            Section("Tunuino modules");
            var pdm=Pick(Row("Tunuino PDM20"),"cmPdm",0,"Not installed","Installed (1 PDM)","Installed (2 PDMs)");
            var keypad=Pick(Row("Keypad"),"cmKeypad",0,"Not installed","Installed (1 keypad)","Installed (2 keypads)");
            void Module(string label,string id)=>Pick(Row(label),id,0,"Not installed","Installed").Width=130;
            Module("Tunuino WBO Modules","cmWbo");
            for(int i=1;i<=4;i++)Module(i==1?"PWM module":$"PWM module id={i}",$"cmPwm{i}");
            for(int i=1;i<=4;i++)Module($"Expansion module {i}",$"cmExpansion{i}");
            Section("Discontinued Module");
            Module("Input module","cmInput");
            Module("8 Output Module","cmOutput");
            Pick(Row("E-Throttle module"),"cmThrottle",0,"Not installed","Installed","Installed (alternative address)").Width=212;
            void UpdateModules()=>moduleTree(pdm.SelectedIndex,keypad.SelectedIndex);
            pdm.SelectedIndexChanged+=(_,_)=>UpdateModules();
            keypad.SelectedIndexChanged+=(_,_)=>UpdateModules();
            UpdateModules();
        }else if(canSettings){
            for(int bus=1;bus<=2;bus++){
                Section($"CAN Bus {bus} Settings");
                Pick(Row($"CAN {bus} Bitrate"),$"can{bus}Bitrate",4,"33.3Kbit","50Kbit","125Kbit","250Kbit","500Kbit (default)","1Mbit");
                Pick(Row($"CAN {bus} Termination"),$"can{bus}Termination",1,"Off","Internal 120 ohm resistor").Width=210;
            }
        }else if(targetSlip){
            Section("Traction control Target Slip");
            MotorsportMap("tsSlip","Target Wheel Slip","slip %",
                [0,29.9m,60,90,120.1m,150,179.9m,210],[0,16.7m,33.3m,50,66.7m,83.3m,100],
                Enumerable.Repeat(10m,56).ToArray(),1,0,100,"Throttle position (%)",
                horizontal:"Undriven wheels avg spd (km/h)",xDigits:1,yDigits:1);
        }else if(tractionSetup){
            Section("Traction control");
            var tcEnable=Pick(Row("Enable"),"tcEnable",0,"Disable","Enable");
            bool TcOn()=>tcEnable.SelectedIndex==1;
            Cell(Row("Min speed","km/h",TcOn),"tcSpeed",0,1,0,1000);
            var tcCut=Pick(Row("Cut limitation","",TcOn),"tcCut",0,"Disable","Enable, speed based ramp","Enable, user table");
            tcCut.Width=215;
            Curve("tcRamp","Cut % ramp in","Undriven wheels avg spd (km/h)","Max cut %",new decimal[6],new decimal[6],1,()=>TcOn()&&tcCut.SelectedIndex==1);
            Scalar("tcUser","Max Cut","Max cut %",0,()=>TcOn()&&tcCut.SelectedIndex==2,max:100);
            Section("PID Regulator",TcOn);
            Cell(Row("P Gain"),"tcP",50,1,0,10000);
            Cell(Row("I Gain"),"tcI",0,1,0,10000);
            Cell(Row("D Gain"),"tcD",0,1,0,10000);
            Cell(Row("Limiter Decay","%/sec"),"tcDecay",1000,1,0,100000);
            Cell(Row("PID Frequency","Hz"),"tcHz",50,0,50,1000);
            Section("Dual PID",TcOn);
            var tcDual=Pick(Row("Dual PID"),"tcDual",0,"Disable","Enable");
            bool HighSpeed()=>tcDual.SelectedIndex==1;
            foreach(string gain in new[]{"P","I","D"})
                Cell(Row(gain+" Gain at high speed","",HighSpeed),"tcHigh"+gain,0,1,0,10000);
            Cell(Row("Low PID setpoint speed","km/h",HighSpeed),"tcLowSpeed",0,1,0,1000);
            Cell(Row("High PID setpoint speed","km/h",HighSpeed),"tcHighSpeed",0,1,0,1000);
            Section("Power limiting",TcOn);
            var tcPower=Pick(Row("Power limit type"),"tcPower",0,"Ignition cut","Fuel cut","Ignition retard + Ignition cut","Ignition retard + Fuel cut","Ignition retard only");
            tcPower.Width=235;
            Cell(Row("Max ignition retard","degrees",()=>tcPower.SelectedIndex>=2),"tcRetard",0,1,0,180);
            Cell(Row("Retard range","%",()=>tcPower.SelectedIndex is 2 or 3),"tcRange",0,1,0,100);
            foreach(var selector in new[]{tcEnable,tcCut,tcDual,tcPower})selector.SelectedIndexChanged+=(_,_)=>Arrange();
        }else if(distanceCounters){
            Section("Reset trip/odometer");
            // Counter resets require ECU support. Never overwrite the offset on reset.
            foreach(string meter in new[]{"Tripmeter","Odometer"}){
                var line=new Panel{Left=10,Width=220,Height=29};
                groups[^1].box.Controls.Add(line);
                groups[^1].fields.Add((line,()=>true));
                OfflineButton(line,"Reset "+meter+" to zero","dcReset"+meter,8,180);
            }
            Section("Odometer");
            Cell(Row("Odometer Offset","km"),"dcOffset",0,0,0,300000);
            Section("Distance counter");
            Pick(Row("Distance source"),"dcSource",0,"Undriven wheels","Driven wheels","VSS (old system)");
            Pick(Row("Distance counter reset"),"dcReset",0,"Never (rollover at 50km)","Stationary over 2 sec","Launch control input","Clutch input").Width=200;
            Section("Trip meters");
            Pick(Row("Tripmeter reset input"),"dcTrip",0,"Reset current Tripmeter","Reset both Tripmeters").Width=200;
        }else if(speedLimit){
            Section("Speed limiter");
            Pick(Row("Enable speed limiter"),"slEnable",0,"Disable","Enable");
            Pick(Row("Speed sensor source"),"slSensor",0,"Driven wheelspeed","Undriven wheelspeed","VSS (old system)");
            Pick(Row("Power reduction method"),"slCut",1,"Ignition cut","Fuel cut");
            Cell(Row("PI P Term","%"),"slP",100,1,0,10000);
            Cell(Row("PI I Term","%"),"slI",100,1,0,10000);
            Cell(Row("Min engine RPM","rpm"),"slMin",1100,0,0,30000);
            Section("Speed limiter throttle control");
            var throttleMode=Pick(Row("Throttle Control"),"slThrottle",0,"Disabled","Enabled, Open loop","Enabled, Closed loop");
            // MTune 1.162.1 uses this caption for the closed-loop rate as well.
            Cell(Row("Min engine RPM","%/100% cut/sec",()=>throttleMode.SelectedIndex==2),"slRate",100,1,0,10000);
            Curve("slCurve","Throttle Limit","Speed Limiter Current (km/h)","%",[0,50,100,150,200,250],[20,20,25,30,35,40],1,()=>throttleMode.SelectedIndex!=0);
            Section("Switched speed limiters");
            Pick(Row("Speed limit value"),"slInput",0,"Active when input is active","Latched, reset with reset input").Width=235;
            Cell(Row("Speed limit 1","km/h"),"slLimit1",30,1,0,1000);
            Cell(Row("Speed limit 2","km/h"),"slLimit2",60,1,0,1000);
            Cell(Row("Speed limit 3","km/h"),"slLimit3",100,1,0,1000);
            Section("Top speed limiter");
            var topMode=Pick(Row("Speed limit value"),"slMode",0,"Fixed value","Table");
            Cell(Row("Top speed limit","km/h",()=>topMode.SelectedIndex==0),"slFixed",250,1,0,1000);
            MotorsportMap("slMap","Speed limit","",[0,1000],[0,1000],[300,300,300,300],1,0,1000,"RPM (rpm)",()=>topMode.SelectedIndex==1,yDigits:0);
            throttleMode.SelectedIndexChanged+=(_,_)=>Arrange();
            topMode.SelectedIndexChanged+=(_,_)=>Arrange();
        }else if(sensorSetup){
            Section("Drive layout");
            Pick(Row("Driven wheels"),"ssDrive",0,"Rear wheel drive (rear biased awd)","Front wheel drive (front biased awd)").Width=278;
            Section("Driven wheel sensor setup");
            var driven=Pick(Row("Driven wheels sensor layout"),"ssDriven",0,"Dual wheel sensors","Single wheel sensor","Driveshaft/transmission sensor");
            driven.Width=245;
            Cell(Row("Axle final gear ratio"),"ssFinal",3.226m,3,0,999);
            var circumference=Pick(Row("Wheel Circumference","",()=>driven.SelectedIndex==2),"ssSource",0,
                "Separate setting","Use wheel setup driven setting");
            circumference.Width=245;
            var sizeRow=Row("Driven wheel circumference","mm",()=>driven.SelectedIndex==2&&circumference.SelectedIndex==0);
            foreach(Control item in sizeRow.Controls)if(item.Left==350)item.Width=40;
            var perimeter=Cell(sizeRow,"ssSize",2000,0,0,99999);
            var calculator=new Button{Name="ssCalculate",Text="Calculate...",Left=394,Width=110,Height=24,
                FlatStyle=FlatStyle.Flat,ForeColor=Color.White,BackColor=Color.FromArgb(54,54,56)};
            calculator.Click+=(_,_)=>{
                using var dialog=new WheelCalculator();
                if(dialog.ShowDialog(page)==DialogResult.OK)perimeter.Value=dialog.Result;
            };
            sizeRow.Controls.Add(calculator);
            Section("Undriven wheel sensor setup");
            Pick(Row("Undriven wheels sensor layout"),"ssUndriven",1,"Single wheel sensor","Dual wheel sensors, average","Dual wheel sensors, fastest").Width=245;
            Section("Transmission input shaft setup");
            var shaft=Pick(Row("Input shaft RPM source"),"ssShaft",0,"Sensor","Calculated");
            var gears=Pick(Row("Gear count","(number of forward gears)",()=>shaft.SelectedIndex==1),"ssCount",0,"2","3","4","5","6","7","8");
            gears.Width=100;
            string[] ordinals=["1st","2nd","3rd","4th","5th","6th","7th","8th"];
            for(int i=1;i<=8;i++){
                int gearNumber=i;
                Cell(Row(ordinals[i-1]+" gear ratio","",()=>shaft.SelectedIndex==1&&gearNumber<=gears.SelectedIndex+2),"ssRatio"+i,0,3,0,999);
            }
            foreach(var selector in new[]{driven,circumference,shaft,gears})selector.SelectedIndexChanged+=(_,_)=>Arrange();
        }else if(wheelSetup){
            Section("Wheel setup");
            Pick(Row("Used wheel setup"),"wheelUsed",0,"Setup 1","Setup 2","Setup 3","Setup 4","Selected by digital input").Width=210;
            for(int i=1;i<=4;i++){
                string key="wheel"+i;
                Section("Setup "+i);
                var nameField=new TextBox{Name=key+"Name",Left=200,Width=100,Text=model.Labels.GetValueOrDefault(key,"")};
                nameField.TextChanged+=(_,_)=>{model.Labels[key]=nameField.Text;Save();};
                Row($"Setup {i} Name").Controls.Add(nameField);
                foreach(string axle in new[]{"Front","Rear"}){
                    var line=Row(axle+" Wheel Circumference","mm");
                    foreach(Control control in line.Controls)if(control.Left==306)control.Width=40;
                    var size=Cell(line,key+axle,i<=2?2100:0,0,0,99999);
                    var calculate=new Button{Name=key+axle+"Calculate",Text="Calculate...",Left=350,Width=110,Height=24,
                        FlatStyle=FlatStyle.Flat,ForeColor=Color.White,BackColor=Color.FromArgb(54,54,56)};
                    calculate.Click+=(_,_)=>{
                        using var dialog=new WheelCalculator();
                        if(dialog.ShowDialog(page)==DialogResult.OK)size.Value=dialog.Result;
                    };
                    line.Controls.Add(calculate);
                }
                var growth=Pick(Row("Tire growth correction"),key+"Growth",0,"Disable","Enable, rear only","Enable, front only","Enable, front+rear");
                growth.SelectedIndexChanged+=(_,_)=>Arrange();
                Cell(Row("Front Correction","%",()=>growth.SelectedIndex>=2),key+"FrontCorrection",0,1,-100,100);
                Cell(Row("Rear Correction","%",()=>growth.SelectedIndex is 1 or 3),key+"RearCorrection",i<=2?4:0,1,-100,100);
                Cell(Row("At speed","km/h",()=>growth.SelectedIndex!=0),key+"Speed",i<=2?250:0,1,0,9999);
            }
        }else if(speedGear){
            Section("Speed sensor");
            var speedSource=Pick(Row("Speed source"),"sgSource",2,"CAN-bus (OEM protocol)","CAN-bus (powertrain control)","Driven wheel speed","GPS Speed","MDash (use with caution)","Undriven wheel speed","VSS (single speed sensor, old system)");
            speedSource.Width=330;
            var calibration=Row("Sensor calibration","pulses/km",()=>speedSource.SelectedIndex==6);
            Cell(calibration,"sgPulses",1368,0,0,9999999);
            OfflineButton(calibration,"Calibrate sensor...");
            Section("Gear calculation");
            var method=Pick(Row("Gear calculation"),"sgMode",1,"Disable","Manual transmission (calculated)","Automatic transmission (ECU controlled)","Shiftcounter/manual (upshift sequential trans only)","Shiftcounter/automatic (sequential trans only)","RPM Drop (upshift sequential trans only)","Analog gear position sensor (sequential trans)","CAN protocol (OEM) / CAN powertrain");
            method.Width=390;
            bool Manual()=>method.SelectedIndex==1;
            Pick(Row("Transmission RPM source","",Manual),"sgRpm",0,"Engine RPM","Transmission input RPM sensor").Width=265;
            var count=Pick(Row("Gear count","(number of forward gears)",Manual),"sgCount",3,"3","4","5","6","7");
            count.Width=100;
            for(int i=1;i<=7;i++){
                int number=i;
                var ratio=Row($"Gear {i} ratio","km/h / 1000rpm",()=>Manual()&&number<=count.SelectedIndex+3);
                Cell(ratio,"sgRatio"+i,i==1?21.7m:0,1,0,9999);
                OfflineButton(ratio,"Calibrate (any rpm)");
            }
            Section("Gear counter",()=>method.SelectedIndex is 3 or 4 or 5);
            bool ResetInput()=>method.SelectedIndex is 3 or 5;
            Pick(Row("Counter reset source","",ResetInput),"sgReset",0,"Launch control input release","Clutch switch input release","Transbrake input release").Width=245;
            Pick(Row("Gear count","",()=>method.SelectedIndex!=5),"sgCounterCount",4,"2","3","4","5","6","7");
            Cell(Row("Clutch reset time","sec",ResetInput),"sgResetTime",2,1,0,999);
            Cell(Row("Clutch release to 1st delay","sec",ResetInput),"sgRelease",0.3m,1,0,999);
            Section("Min RPM Drops",()=>method.SelectedIndex==5);
            for(int i=1;i<=5;i++)Cell(Row($"RPM Drop gear {i}->{i+1}","rpm"),"sgDrop"+i,0,0,0,30000);
            Section("Min time to next shift",()=>method.SelectedIndex==5);
            for(int i=1;i<=4;i++)Cell(Row($"Time to next shift after {i}->{i+1}","sec"),"sgTime"+i,0,3,0,999);
            Section("Analog gear position sensor",()=>method.SelectedIndex==6);
            var positions=Pick(Row("Gears"),"sgPositions",6,Enumerable.Range(2,7).Select(n=>$"R+N+{n} gears").ToArray());
            Pick(Row("Between gears"),"sgBetween",0,"Indicate Neutral between gears","Keep last value until next gear is engaged").Width=335;
            string[] names=["Reverse gear","Neutral","1st gear","2nd gear","3rd gear","4th gear","5th gear","6th gear","7th gear","8th gear"];
            for(int i=0;i<names.Length;i++){
                int position=i;
                string prefix=names[i];
                Section(prefix+" setup",()=>method.SelectedIndex==6&&position<=positions.SelectedIndex+3);
                var sensor=Row(prefix+" sensor value","%");
                Cell(sensor,"sgSensor"+i,i*10,1,0,100);
                OfflineButton(sensor,"Get current value");
                Cell(Row(prefix+" min range","%"),"sgMin"+i,-5,1,-100,100);
                Cell(Row(prefix+" max range","%"),"sgMax"+i,5,1,-100,100);
            }
            Section("Delayed gear counter");
            var delayed=Pick(Row("Delayed Gear Counter Value"),"sgDelayed",0,"Disabled","Enabled");
            foreach(bool up in new[]{true,false}){
                string direction=up?"UP":"DOWN";
                Section($"Delayed gear counter {direction} shift delays",()=>delayed.SelectedIndex==1);
                for(int i=1;i<=5;i++){
                    string shift=up?$"{i}->{i+1}":$"{i+1}->{i}";
                    Cell(Row("Gear Counter Delay "+shift,"sec"),"sg"+direction+i,0,3,0,999);
                }
            }
            Section("Propeller Calculations");
            var prop=Pick(Row("Propeller Calculations"),"sgProp",0,"Disabled","Enabled");
            Cell(Row("Gear Ratio","",()=>prop.SelectedIndex==1),"sgGearRatio",0,3,0,999);
            Cell(Row("Propeller Pitch","inches",()=>prop.SelectedIndex==1),"sgPitch",0,2,0,999);
            foreach(var selector in new[]{speedSource,method,count,positions,delayed,prop})selector.SelectedIndexChanged+=(_,_)=>Arrange();
        }else if(power){
            Section("Time After Launch Timer");
            Pick(Row("Time After Launch Timer start mode"),"pmTimer",0,"Launch control input release","Launch control release","Clutch switch input release","Transbrake input release","Sensed speed after launch ctrl").Width=222;
            Cell(Row("Hold timer below TPS","%"),"pmHold",0,1,0,100);
            Section("Power management");
            var pmEnable=Pick(Row("Enable"),"pmEnable",0,"Disabled","Enabled, always on","Enabled, by digital input");
            bool PmOn()=>pmEnable.SelectedIndex>0;
            Section("Power management settings",PmOn);
            var pmTime=Pick(Row("Time after launch power limit"),"pmTime",0,"Disabled","Enabled");
            var pmSpeed=Pick(Row("Speed based active power management"),"pmSpeed",1,"Disabled","Enabled");
            Pick(Row("Cut method"),"pmMethod",0,"Ignition","Fuel");
            Cell(Row("Disable above gear"),"pmGear",6,0,0,20);
            Cell(Row("Disable above speed","km/h"),"pmStop",1000,1,0,1000);
            Pick(Row("Allow ignition advance"),"pmAdvance",0,"No (Only retard the ignition angle)","Enable (The system can add more advance than in the base ignition table)").Width=430;
            Pick(Row("Activation mode"),"pmActivation",0,"Time after launch timer start","Always active").Width=215;
            bool ActiveSpeed()=>PmOn()&&pmSpeed.SelectedIndex==1;
            const string after="Time after launch (sec)",deviation="Speed Deviation (km/h)";
            decimal[] time12=Enumerable.Range(0,12).Select(i=>i*.4m).ToArray();
            Section("Time after launch power limit",()=>PmOn()&&pmTime.SelectedIndex==1);
            Curve("pmTimeCut","Cut table",after,"(% cut)",time12,new decimal[12],1,()=>true);
            Curve("pmTimeRetard","Retard table",after,"(degrees of retard)",time12,[0,5,10,5,0,0,0,0,0,0,0,0],1,()=>true);
            Section("Speed based active power management (target speed)",ActiveSpeed);
            var sourcePm=Pick(Row("Target source"),"pmSource",0,"Driven wheel speed (recommended)","Driveshaft RPM");
            sourcePm.Width=255;
            bool Wheels()=>sourcePm.SelectedIndex==0;
            var curveRow=new Panel{Left=10,Width=300,Height=29};
            var generate=new Button{Name="pmGenerate",Text="Create base speed curve...",Width=205,Height=26,FlatStyle=FlatStyle.Flat,ForeColor=Color.White};
            generate.FlatAppearance.BorderColor=Color.Gray;
            curveRow.Controls.Add(generate);groups[^1].box.Controls.Add(curveRow);groups[^1].fields.Add((curveRow,()=>true));
            decimal[] timeline=[0,.25m,.5m,.75m,1,1.5m,2,2.5m,3,3.5m,4,4.5m,5,5.5m,6,7,8,9,10,11,12];
            decimal[] speeds=[6.9m,31,34.8m,44.7m,55.2m,77.9m,99.2m,111.5m,126.7m,142.6m,156.5m,169.4m,179.2m,189.5m,199.2m,216.7m,230,242.2m,247.2m,247.2m,247.2m];
            var targetsPm=Enumerable.Range(0,4).SelectMany(r=>speeds.Select((v,i)=>r==3&&i<3?35m:v)).ToArray();
            MotorsportMap("pmTarget","Target speed","(km/h)",timeline,[1,2,3,4],targetsPm,1,0,1000,"Tune Selector ()",Wheels,horizontal:after,xDigits:3,yDigits:0);
            decimal[] rpmTimes=Enumerable.Range(0,13).Select(i=>i*.75m).ToArray();
            decimal[] shaft=[7,1474,2240,2986,3427,3886,4428,4789,5200,5652,6014,6184,6184];
            Curve("pmRpm","Target RPM",after,"(RPM)",rpmTimes,shaft,0,()=>!Wheels());
            var correctionPm=Pick(Row("Target speed correction table"),"pmCorrection",0,"Not used","Enable");
            MotorsportMap("pmCorrect","Target speed correction","(+/-km/h)",[0,.2m,.4m,.6m,.8m],[2,3,4,5,6],
                Enumerable.Repeat(new decimal[]{8,8,5.3m,2.7m,0},5).SelectMany(row=>row).ToArray(),1,-1000,1000,"VSS Gear ()",()=>Wheels()&&correctionPm.SelectedIndex==1,horizontal:"Time after shift (sec)",xDigits:3,yDigits:0);
            Scalar("pmRpmCorrect","Target RPM correction","(+/-RPM)",0,()=>!Wheels()&&correctionPm.SelectedIndex==1,0,-30000,30000);
            Section("Speed based active power management (power cut)",ActiveSpeed);
            MotorsportMap("pmCut","Cut table","(% cut)",[1500,2000,4000,6000,8000],[0,2.5m,5,7.5m,10],
                [0,60,100,100,100, 0,40,60,60,60, 0,10,20,20,20, 0,0,0,0,0, 0,0,0,0,0],1,0,100,deviation);
            decimal[] t5=[0,2,4,6,8];
            MotorsportMap("pmRetard","Retard table","(degrees of retard)",t5,[-10,-5,0,5,10],
                [30,25,20,15,10, 15,12.5m,10,7.5m,5, 0,0,0,0,0, -2.5m,-1.2m,0,0,0, -5,-2.5m,0,0,0],1,-180,180,deviation,horizontal:after,xDigits:3);
            Section("Speed based active power management (power adder control)",ActiveSpeed);
            var adderPm=Pick(Row("Power Adder Control","(Nitrous/Boost)"),"pmAdder",0,"Not used","Enable");
            adderPm.Width=100;
            bool Adder()=>adderPm.SelectedIndex==1;
            Curve("pmMax","Max value",after,"",t5,[0,20,50,100,100],1,Adder);
            Curve("pmMin","Min value",after,"",t5,[0,0,-16.7m,-33.3m,-50],1,Adder);
            decimal[] diff=[-10,-8,0,8,10];
            MotorsportMap("pmUp","Ramp up speed","per second",t5,diff,[..new decimal[20],0,20,23.3m,26.7m,30],1,0,5000,deviation,Adder,horizontal:after,xDigits:3);
            MotorsportMap("pmDown","Ramp down speed","per second",t5,diff,[0,30,30,30,30,..new decimal[20]],1,0,5000,deviation,Adder,horizontal:after,xDigits:3);
            foreach(var selector in new[]{pmEnable,pmTime,pmSpeed,sourcePm,correctionPm,adderPm})selector.SelectedIndexChanged+=(_,_)=>Arrange();
            generate.Click+=(_,_)=>PowerCurveDialog(page,Wheels(),Wheels()?timeline:rpmTimes,Wheels()?speeds:shaft);
        }else if(blip){
            Section("Throttle Blip");
            var enableBlip=Pick(Row("Enable"),"tbEnable",0,"Disabled","Enabled","Enabled by digital input (Throttle Blip Enable)");
            enableBlip.Width=300;
            bool BlipOn()=>enableBlip.SelectedIndex>0;
            Pick(Row("Analog gear sensor feedback","",BlipOn),"tbFeedback",0,"Disabled","Enabled, abort when next gear is engaged").Width=285;
            Cell(Row("Enable below TPS","%",BlipOn),"tbTps",15,1,0,100);
            Cell(Row("Min time before reactivation","sec",BlipOn),"tbDelay",0,1,0,999);
            Section("Rev match",BlipOn);
            var match=Pick(Row("Rev match limiter"),"tbMatch",0,"Disabled","Enabled");
            bool Matching()=>BlipOn()&&match.SelectedIndex==1;
            Cell(Row("Rev match offset","rpm",Matching),"tbOffset",0,0,-30000,30000);
            Pick(Row("Limiter type","",Matching),"tbLimiter",0,"Ignition cut","Fuel cut");
            var gears=Pick(Row("Gear count","(number of forward gears)",Matching),"tbGears",3,"3","4","5","6","7","8");
            gears.Width=100;
            decimal[] ratios=[2.2m,2,1.6m,1.3m,1,.8m,0,0];
            for(int i=0;i<ratios.Length;i++){
                int gear=i+1;
                string ordinal=gear switch{1=>"1st",2=>"2nd",3=>"3rd",_=>gear+"th"};
                Cell(Row(ordinal+" gear ratio","",()=>Matching()&&gear<=gears.SelectedIndex+3),"tbRatio"+gear,ratios[i],3,0,99);
            }
            Section("Throttle activation",BlipOn);
            var addedAir=Pick(Row("Added air"),"tbAir",1,"Solenoid output","E-Throttle");
            Section("Blip Time",BlipOn);
            MotorsportMap("tbTime","Blip time table","(sec)",[0,0],[0,0],[0,0,0,0],3,0,999,"RPM (rpm)");
            Section("Throttle target",()=>BlipOn()&&addedAir.SelectedIndex==1);
            MotorsportMap("tbTarget","Throttle target table","Target position (%)",[0,0],[0,0],[0,0,0,0],1,0,100,"RPM (rpm)");
            foreach(var selector in new[]{enableBlip,match,gears,addedAir})selector.SelectedIndexChanged+=(_,_)=>Arrange();
        }else if(shiftcut){
            Section("Shiftcut");
            var enableShift=Pick(Row("Enable shiftcut"),"scEnable",0,"Disabled","Enabled","Enabled by digital input \"Shiftcut Enable\"");
            enableShift.Width=285;
            bool On()=>enableShift.SelectedIndex!=0;
            var shiftMode=Pick(Row("Shiftcut mode","",On),"scMode",1,
                "Timed pulse (Shiftcut input)","Timed pulse with table (Shiftcut input)",
                "Timed pulse from sequential transmission control","Timed pulse from automatic transmission control",
                "Input controlled (Shiftcut input)","Input controlled (Clutch switch input)",
                "Shift Force controlled (Strain gauge)","Gear position sensor controlled");
            shiftMode.Width=335;
            bool TimedTable()=>On()&&shiftMode.SelectedIndex is 1 or 2 or 3 or 6 or 7;
            Cell(Row("Cut time","sec",()=>On()&&shiftMode.SelectedIndex==0),"scFixed",.250m,3,0,999);
            var cutOutput=Pick(Row("Cut output","",On),"scOutput",0,"Cut Ignition","Cut Fuel","Cut Fuel+Ignition","Drop % with tables");
            var analog=Pick(Row("Analog gear sensor feedback","",TimedTable),"scAnalog",0,"Disabled","Enabled");
            var counter=Pick(Row("Gear Counter feedback","",TimedTable),"scCounter",0,"Disabled","Enabled");
            Cell(Row("Min cut time before abort","sec",()=>TimedTable()&&(analog.SelectedIndex==1||counter.SelectedIndex==1)),"scAbort",0,3,0,999);
            Section("Shiftcut conditions",On);
            Cell(Row("Enable cut above TPS","%"),"scTps",5,1,0,100);
            Cell(Row("Enable cut above RPM"),"scRpm",1500,0,0,30000);
            Cell(Row("Activation delay time","sec"),"scDelay",0,3,0,999);
            Cell(Row("Reactivation time","sec"),"scReact",0,3,0,999);
            Cell(Row("Max cut time","",()=>!TimedTable()),"scMax",3,1,0,999);
            Section("Shiftcut time",TimedTable);
            MotorsportMap("scTime","Shiftcut time table","Cut time (sec)",[0,2000,5000,8000],[0,26.7m,53.3m,80],
                [.500m,.400m,.250m,.100m,.667m,.558m,.396m,.233m,.833m,.716m,.541m,.366m,1,.875m,.688m,.500m],
                3,0,999,"Coolant temp (°C)");
            Section("Shiftcut ignition retard",()=>On()&&shiftMode.SelectedIndex!=0);
            MotorsportMap("scAngle","Retard angle","Ignition retard (degrees)",[2000,3500,5000,6500,8000],[100,200],
                [10,10,10,10,10,0,0,0,0,0],1,0,180,"MAP (kPa)");
            decimal[] rpmAxis=[2000,3200,4400,5600,6800,8000];
            MotorsportMap("scHold","Hold time","Hold time (sec)",rpmAxis,[100,200],
                [0,.6m,.6m,.6m,.6m,.6m,0,0,0,0,0,0],3,0,999,"MAP (kPa)",TimedTable);
            MotorsportMap("scRamp","Ramp back time","Ramp time (sec)",rpmAxis,[100,200],
                [0,.12m,.12m,.12m,.12m,.12m,0,0,0,0,0,0],3,0,999,"MAP (kPa)");
            Section("Shiftcut drop %",()=>On()&&cutOutput.SelectedIndex==3);
            Scalar("scFuel","Fuel drop","% cut",0,On,max:100,help:true);
            Scalar("scIgn","Ignition drop","% cut",0,On,max:100,help:true);
            foreach(var selector in new[]{enableShift,shiftMode,cutOutput,analog,counter})selector.SelectedIndexChanged+=(_,_)=>Arrange();
        }else if(rolling){
            Section("Rolling Launch Control");
            var lockMode=Pick(Row("Enable rolling launch ctrl"),"rollingMode",0,
                "Disabled","Enabled, RPM lock (recommended)","Enabled, Speed lock");
            lockMode.Width=265;
            bool LockEnabled()=>lockMode.SelectedIndex!=0;
            Section("Activation conditions",LockEnabled);
            Cell(Row("Min RPM","RPM"),"rollingRpm",2000,0,0,30000);
            Cell(Row("Min Speed","km/h"),"rollingSpeed",20,1,0,1000);
            Section("Cut/Power control",LockEnabled);
            Cell(Row("Max ignition retard","degrees"),"rollingRetard",40,1,0,180);
            Cell(Row("Max ignition cut","%"),"rollingCut",100,1,0,100);
            Cell(Row("Added fuel","%"),"rollingFuel",0,1,0,1000);
            Cell(Row("PID Control P Gain","%/100rpm / %/km/h"),"rollingP",50,1,0,1000);
            Cell(Row("PID Control I Gain","%/100rpm/sec / %/km/h/sec"),"rollingI",50,1,0,1000);
            lockMode.SelectedIndexChanged+=(_,_)=>Arrange();
        }else if(launch){
            Section("Launch control");
            var enabled=Pick(Row("Enable launch control"),"launchEnable",0,"Disabled","Enabled");
            bool On()=>enabled.SelectedIndex==1;
            var stages=Pick(Row("Multi stage launch","",On),"launchStages",0,"Single stage","Dual stage, TPS switch","Dual stage, digital input switch","Three stage, digital input switch");
            stages.Width=235;
            var activation=Pick(Row("Activation mode","",On),"launchActivation",3,"Switch input (Launch control switch, enable stage 1)","Clutch input (Clutch switch)","Transbrake input","Always active (disabled by speed)");
            activation.Width=360;
            bool HasSwitch()=>On()&&activation.SelectedIndex!=3;
            Cell(Row("Switch activation delay","sec",HasSwitch),"launchDelay",0,1,0,999);
            Cell(Row("Switch deactivation delay","sec",HasSwitch),"launchOffDelay",0,3,0,999);
            Cell(Row("Disable below TPS","%",On),"launchTps",0,1,0,100);
            Cell(Row("Disable above speed","km/h",On),"launchSpeed",10,1,0,1000);
            Pick(Row("Speed source","",On),"launchSource",0,"VSS","Driven wheelspeed","Undriven wheelspeed").Width=180;
            Cell(Row("Switch to stage 2 above TPS","%",()=>On()&&stages.SelectedIndex==1),"launchSwitch",0,1,0,100);
            int builtStages=0;
            void AddStage(int stage){
                bool first=stage==1;
                string key="launch"+stage;
                Section("Stage "+stage,()=>On()&&(first||stages.SelectedIndex>=(stage==2?1:3)));
                var rpmMode=Pick(Row("RPM Set Mode"),key+"Mode",0,first ?
                    ["Fixed RPM","Table","Lock RPM when \"Launch control switch\" is activated"] : ["Fixed RPM","Table"]);
                if(first)rpmMode.Width=360;
                Cell(Row("Launch start RPM","",()=>rpmMode.SelectedIndex==0),key+"Rpm",first?4000:5000,0,0,30000);
                Curve(key+"Start","Launch start RPM Table","Tune Selector ()","RPM",[1,2,3,4,5],[4000,4500,5000,5500,6000],0,()=>rpmMode.SelectedIndex==1);
                Cell(Row("Ignition retard RPM range"),key+"RetardRange",first?600:500,0,0,30000);
                Cell(Row("Power cut RPM range"),key+"CutRange",200,0,0,30000);
                Pick(Row("Power cut"),key+"Cut",0,"Ignition drop","Fuel drop");
                var drop=Pick(Row("Drop mode"),key+"Drop",0,first ?
                    ["Progressive drop","Stepped drop","Table","RPM Control"] : ["Progressive drop","Stepped drop","RPM Control"]);
                if(first)Scalar(key+"DropMap","Fuel/Ignition drop","Drop %",0,()=>drop.SelectedIndex==2,max:100,help:true);
                bool Regulate()=>drop.SelectedIndex==drop.Items.Count-1;
                Cell(Row("RPM PID Control P Gain","%/100rpm",Regulate),key+"P",10,1,0,1000);
                Cell(Row("RPM PID Control I Gain","%/100rpm/sec",Regulate),key+"I",40,1,0,1000);
                Cell(Row("Max drop","%"),key+"Max",100,0,0,100);
                Cell(Row("Extra fuel","%"),key+"Fuel",first?12:20,1,-100,1000);
                var angle=Pick(Row("Ignition retard mode"),key+"Ign",0,first ?
                    ["Direct","Linear","Ign angle vs. boost","Ign angle vs. TPS","Table for main ignition angle"] :
                    ["Direct","Linear","Ign angle vs. boost","Ign angle vs. TPS"]);
                angle.Width=first?219:155;
                Cell(Row("Ignition retard","degrees",()=>angle.SelectedIndex<2),key+"Retard",first?-36:stage==2?-40:-70,1,-180,180);
                Cell(Row("Launch boost duty",first?"% (only when launch is active AND\r\nboost control in open loop mode)":"% (only when launch is active)"),key+"Duty",0,1,0,100);
                Curve(key+"Map","Ignition angle vs. MAP","MAP (kPa)","Ignition retard",[99.9m,122.7m,145.5m,168.9m,191.6m,214.4m,237.2m,259.9m],[-10,-15,-20,-25,-30,-35,-35,-10],1,()=>angle.SelectedIndex==2);
                Curve(key+"Tps","Ignition angle vs. TPS","Throttle position (%)","Ignition retard",[0,14.3m,28.6m,42.9m,57.1m,71.4m,85.7m,100],[0,0,0,-10,-15,-20,-25,-30],1,()=>angle.SelectedIndex==3);
                if(first)Scalar(key+"Main","Main Ignition Angle on LaunchCtrl","Ignition angle",0,()=>angle.SelectedIndex==4,min:-180,max:180,help:true);
                foreach(var selector in new[]{rpmMode,drop,angle})selector.SelectedIndexChanged+=(_,_)=>Arrange();
            }
            void EnsureStages(){
                int needed=!On()?0:stages.SelectedIndex switch{0=>1,3=>3,_=>2};
                while(builtStages<needed)AddStage(++builtStages);
                Arrange();
            }
            EnsureStages();
            foreach(var selector in new[]{enabled,stages,activation})selector.SelectedIndexChanged+=(_,_)=>EnsureStages();
        }else if(antiLag){
            Section("Anti-lag");
            var active=Pick(Row("Enable"),"alEnable",0,"Disabled","Enabled");
            bool On()=>active.SelectedIndex==1;
            void Number(string name,string key,string unit,decimal initial,int digits,decimal max,Func<bool>? condition=null,decimal min=0){
                Cell(Row(name,unit,condition??On),"al"+key,initial,digits,min,max,244);
            }
            Pick(Row("Activation method","",On),"alActivation",1,"Always active","Switch input");
            Number("Anti-lag timeout","Timeout","sec",3,1,999);
            Number("Enable TPS","Tps","%",30,1,100);
            Number("Enable RPM","Rpm","rpm",2500,0,30000);
            Number("Enable Speed","Speed","km/h",0,1,1000);
            Number("Min CLT","Clt","°C",70,1,300,min:-100);
            Number("Max EGT","Egt","°C",1200,0,2000);
            var supply=Pick(Row("Air supply","",On),"alSupply",0,"None/Solenoid","Idle control","Electronic throttle");
            bool Air()=>On()&&supply.SelectedIndex>0;
            var added=Pick(Row("Added air","",Air),"alAdded",1,"Fixed %","Table");
            Number("Added air","Fixed","%",0,1,100,()=>Air()&&added.SelectedIndex==0);
            Section("Cooldown",On);
            Number("Timeout/Cooldown RPM limiter","Limit","rpm",4000,0,30000);
            Number("Cooldown below TPS","Below","%",10,1,100);
            var cooldown=Pick(Row("Cooldown mode"),"alCooldown",0,"Indefinite","Set time");
            Number("Cooldown timeout","Time","sec",60,1,9999,()=>cooldown.SelectedIndex==1);
            foreach(var (caption,id) in new[]{("Cooldown air adjustments","alCoolAir"),("Cooldown ignition/fuel adjustments","alCoolFuel")}){
                var row=Row(caption);
                Pick(row,id,0,"Disable","Enable");
                row.Controls.Add(Caption("(use 4d tables)",380,0,160,23));
            }
            Section("Added air",()=>Air()&&added.SelectedIndex==1);
            AntiMap("alAir","Added air","(%)",[20,17.5m,15,0,23.3m,20,16.7m,0,26.7m,22.5m,18.3m,0,30,25,20,0],0,100);
            Section("Ignition adjustment",On);
            var ignitionMode=Pick(Row("Ignition control mode"),"alIgnition",0,"Retard (from main table)","Direct control (of final ignition angle)");
            ignitionMode.Width=265;
            Number("Use below TPS","UseBelow","%",0,1,100,()=>ignitionMode.SelectedIndex==1);
            AntiMap("alAngle","Ign retard/angle","(degrees)",[0,0,0,0,0,0,0,0,0,-20,-30,-40,0,-30,-40,-50],-180,180);
            Section("Ignition drop",On);
            AntiMap("alDrop","Ignition drop","(%)",[0,0,0,0,0,0,0,0,0,0,20,30,0,0,20,50],0,100);
            Section("Fuel adjustment",On);
            AntiMap("alFuel","Fuel adjustment","(% added/removed from base)",[0,0,0,0,0,0,0,0,0,10,20,30,0,10,20,30],-100,1000);
            Section("Fuel drop",On);
            Scalar("alFuelDrop","Fuel drop","(%)",0,On,max:100,help:true);
            foreach(var selector in new[]{active,supply,added,cooldown,ignitionMode})selector.SelectedIndexChanged+=(_,_)=>Arrange();
        }else if(targetMode){
            Section("Boost control (closed loop)");
            var count=Pick(Row("Target tables"),"btCount",0,"Single","Dual (switch activated)","Triple (switch activated)","Triple (controlled from MDash)");
            count.Width=240;
            Pick(Row("Target boost reference"),"btRef",0,"Target MAP (above absolute vacuum)","Boost pressure (above air pressure at sea level)","Boost pressure (above air pressure at current baro)").Width=360;
            Section("Boost Ramp");
            var ramp=Pick(Row("Boost ramping"),"btRamp",0,"Disabled","Fixed","Gear based","Table");
            Pick(Row("Ramp direction","",()=>ramp.SelectedIndex>0),"btDirection",0,"Ramp both up and down","Ramp only up, instant down").Width=220;
            const string rateUnit="kPa/sec (0=instant)";
            Cell(Row("Target Boost ramp rate",rateUnit,()=>ramp.SelectedIndex==1),"btFixed",0,0,0,5000);
            Curve("btGear","Target Boost ramp","VSS Gear ()",rateUnit,[1,2,3,4,5,6],[0,0,0,0,0,0],0,()=>ramp.SelectedIndex==2);
            Scalar("btRate","Target Boost ramp rate",rateUnit,0,()=>ramp.SelectedIndex==3,0);
            ramp.SelectedIndexChanged+=(_,_)=>Arrange();
            int builtTargets=0;
            void AddTarget(int index){
                string key="bt"+index;
                Section("Boost target "+index,()=>count.SelectedIndex>=index-1);
                var label=new TextBox{Name=key+"Description",Text=model.Labels.GetValueOrDefault(key,"Mode "+index),Left=200,Width=120};
                label.TextChanged+=(_,_)=>{model.Labels[key]=label.Text;Save();};
                Row("Description").Controls.Add(label);
                Map(key,false,()=>true);
                string adjustment="Target Boost table "+index+" extra adjustment table";
                var enable=Pick(Row("Target "+index+" Extra table"),key+"Enable",0,"Disable","Enable");
                enable.SelectedIndexChanged+=(_,_)=>Arrange();
                if(index==1){
                    Curve(key+"Extra",adjustment,"Power Adder Adjustment ()","+/- (kPa)",[-100,-50,0,50,100],[-100,-50,0,50,100],1,()=>enable.SelectedIndex==1);
                    var second=Pick(Row("Target 1 Extra table 2"),key+"Second",0,"Disable","Enable");
                    second.SelectedIndexChanged+=(_,_)=>Arrange();
                    Scalar(key+"Extra2",adjustment+" 2","+/- (kPa)",0,()=>second.SelectedIndex==1,min:-5000);
                }else Scalar(key+"Extra",adjustment,"+/- (kPa)",0,()=>enable.SelectedIndex==1,min:-5000);
            }
            void EnsureTargets(){
                while(builtTargets<Math.Min(3,count.SelectedIndex+1))AddTarget(++builtTargets);
                Arrange();
            }
            EnsureTargets();
            count.SelectedIndexChanged+=(_,_)=>EnsureTargets();
        }else if(solenoids){
            Section("Solenoid settings");
            Pick(Row("Control enable"),"bsEnable",0,"Always active","Active when engine is running","Target boost above 0","With digital input").Width=240;
            var preset=Pick(Row("Solenoid"),"bsValve",1,"User defined","MAC Boost Solenoid (Three-Port)","MAC Dual Boost solenoid (2140)(BV214A-CA1-00BCKA-CBA)","Pierburg Boost Solenoid");
            preset.Width=420;
            bool Custom()=>preset.SelectedIndex==0;
            var limits=Pick(Row("Frequency/Limits","",Custom),"bsLimits",0,"Fixed","Tables");
            bool Tables()=>limits.SelectedIndex==1;
            Section("Solenoid frequency",Custom);
            Cell(Row("Solenoid PWM Frequency","Hz",()=>!Tables()),"bsHz",20,0,1,1000);
            Cell(Row("Solenoid Deadtime","ms"),"bsDead",0,2,0,1000);
            Scalar("bsFrequency","Solenoid PWM Frequency","Hz",25,Tables,0,1,1000);
            Section("Solenoid duty",Custom);
            Cell(Row("Off Below Duty","%"),"bsOff",0,1,0,100);
            Cell(Row("Max Duty","%"),"bsMax",100,1,0,100);
            Section("Duty limit tables",()=>Custom()&&Tables());
            Scalar("bsMinDuty","Min duty","% duty",0,Tables,max:100,help:true);
            Scalar("bsMaxDuty","Max duty","% duty",100,Tables,max:100);
            preset.SelectedIndexChanged+=(_,_)=>Arrange();
            limits.SelectedIndexChanged+=(_,_)=>Arrange();
        }else if(pid){
            Section("Closed Loop Boost, PID Settings");
            var loop=Pick(Row("Mode"),"bpMode",0,"Open loop (base table tuning)","Closed loop","Closed loop (wastegate back pressure control)");
            loop.Width=336;
            bool Closed()=>loop.SelectedIndex>0;
            bool Normal()=>loop.SelectedIndex==1;
            bool Spool()=>loop.SelectedIndex!=2;
            Section("Activation",Normal);
            Cell(Row("Active above MAP","kPa"),"bpMap",110,1,0,5000);
            Pick(Row("Active above MAP mode"),"bpRef",0,"Absolute MAP","Baro corrected");
            Section("PID",Closed);
            var tables=Pick(Row("PID As Tables"),"bpTables",0,"Disabled","Enabled");
            bool FixedGains()=>tables.SelectedIndex==0;
            bool CanSplit()=>loop.SelectedIndex==2&&FixedGains();
            var gains=new[]{("P",20),("I",30),("D",40)};
            foreach(var (letter,initial) in gains){
                Cell(Row(letter+" Gain","%",FixedGains),"bp"+letter,initial,1,0,5000);
                Scalar("bp"+letter+"Table",letter+" Gain","%",initial,()=>!FixedGains());
            }
            var splitRow=Row("Separate PID for decrease solenoid","",CanSplit);
            ((SettingRow)splitRow).CaptionWidth=240;splitRow.Controls.OfType<Label>().First(l=>l.Text=="?").Left=242;
            var split=Pick(splitRow,"bpSplit",0,"Disabled","Enabled");split.Left=266;
            foreach(var (letter,initial) in gains)
                Cell(Row(letter+" Gain Decrease","%",()=>CanSplit()&&split.SelectedIndex==1),"bp"+letter+"Dec",initial,1,0,5000);
            Section("I Limiter",Closed);
            var limiter=Pick(Row("ILimiter"),"bpLimit",1,"Disabled","Enabled, default values","Enabled, table");
            limiter.Width=210;
            Curve("bpLim","I Limiter","Boost Pressure Error (kPa)","% duty",[-30,-20,-10,0,10,20,30],[10,10,30,50,30,10,10],2,()=>limiter.SelectedIndex==2);
            Section("Control settings");
            Cell(Row("Deadband","kPa",Closed),"bpDead",10,1,0,5000);
            var threshold=Pick(Row("Spooled Threshold value","",Spool),"bpSpoolType",0,"Single value","Table");
            Cell(Row("Spooled Threshold","kPa",()=>Spool()&&threshold.SelectedIndex==0),"bpSpool",50,1,0,5000);
            Scalar("bpSpoolTable","Spooled Threshold","kPa",50,()=>Spool()&&threshold.SelectedIndex==1);
            Cell(Row("Control Threshold","kPa",Normal),"bpControl",15,1,0,5000);
            Cell(Row("Control Activation Delay","sec",Closed),"bpDelay",0,3,0,1000);
            Cell(Row("PID Control Frequency","Hz",Closed),"bpHz",25,0,1,1000);
            Section("Open loop duty");
            Map("bpDuty",false,()=>true);
            foreach(var c in new[]{loop,tables,split,limiter,threshold})c.SelectedIndexChanged+=(_,_)=>Arrange();
        }else{
        Section("Boost control (simple/open loop)");
        var mode=Pick(Row("Boost control mode"),"obMode",1,"Disabled","Enable","Enable with digital input");
        bool Active()=>mode.SelectedIndex>0;
        Cell(Row("Active above MAP","kPa",Active),"obMap",110,1,0,5000);
        var targets=Pick(Row("Target tables","",Active),"obTargets",0,"Single table","Dual (switch activated)","Triple (switch activated)","Triple (controlled from MDash)");
        targets.Width=235;
        var tps=Pick(Row("TPS adjustment","",Active),"obTps",0,"Disabled","Enabled");
        var gear=Pick(Row("Gear adjustment","",Active),"obGear",0,"Disabled","Enabled");
        var extra=Pick(Row("Extra adjustment table","",Active),"obExtra",0,"Disabled","Add % to main table","Multiply with main table");
        extra.Width=210;
        var valve=Pick(Row("Solenoid","",Active),"obValve",1,"User defined","MAC Boost Solenoid (Three-Port)","MAC Dual Boost solenoid (2140)(BV214A-CA1-00BCKA-CBA)","Pierburg Boost Solenoid");
        valve.Width=420;
        Cell(Row("Solenoid frequency","Hz",()=>Active()&&valve.SelectedIndex==0),"obHz",32,0,1,1000);
        for(int i=1;i<=3;i++){
            int index=i;
            string key="ob"+index;
            Section("Boost solenoid duty table "+index,()=>Active()&&targets.SelectedIndex>=index-1);
            var label=new TextBox{Name=key+"Description",Text=model.Labels.GetValueOrDefault(key,"Mode "+index),Left=200,Width=120};
            label.TextChanged+=(_,_)=>{model.Labels[key]=label.Text;Save();};
            Row("Description").Controls.Add(label);
            Map(key,false,()=>true);
            Curve(key+"Tps","TPS adjustment","Throttle position (%)","% of normal duty",[0,20,40,60,80,100],[0,0,40,80,100,100],1,()=>tps.SelectedIndex==1);
            Curve(key+"Gear","Gear adjustment","VSS Gear ()","% of normal duty",[1,2,3,4,5,6],[40,60,100,100,100,100],0,()=>gear.SelectedIndex==1);
            Map(key+"Extra",true,()=>extra.SelectedIndex!=0);
        }
        foreach(var c in new[]{mode,targets,tps,gear,extra,valve})c.SelectedIndexChanged+=(_,_)=>Arrange();
        }
        if(windowRows){
            foreach(var (box,fields) in groups){
                box.LocationChanged+=(_,_)=>RevealRows();
                foreach(var (field,_) in fields)field.Visible=false;
            }
        }
        void FitEditor(){
            if(arrangedSize!=scroll.ClientSize)Arrange();
            else if(windowRows)RevealRows();
        }
        page.VisibleChanged+=(_,_)=>{if(page.Visible)FitEditor();};
        scroll.Resize+=(_,_)=>FitEditor();
        // Size and style the detached editor before adding it to a visible host.
        if(workspace.IsHandleCreated && workspace.ClientSize.Width>0){
            page.Bounds=workspace.ClientRectangle;
            UsePlainNumbers(page);
        }
        ready=true;
        try{Arrange();}
        finally{
            foreach(var (box,_) in groups)box.ResumeLayout(true);
            scroll.ResumeLayout(true);
        }
        return page;
    }
}
