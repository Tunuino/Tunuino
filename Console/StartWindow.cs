using System.Xml.Linq;

namespace Tunuino;

internal sealed partial class StartWindow : Form
{
    // Buffer the workspace background without forcing a full descendant repaint.
    private sealed class PageViewport : Panel
    {
        public PageViewport(){DoubleBuffered=true;}
        internal bool MonitorSwitch;
        internal int EmptyPaints;
        protected override void OnPaintBackground(PaintEventArgs e){
            if(MonitorSwitch&&!Controls.Cast<Control>().Any(c=>c.Visible&&c.Bounds.IntersectsWith(ClientRectangle)))
                EmptyPaints++;
            base.OnPaintBackground(e);
        }
    }
    // Editors built before Controls.Add(workspace) must also inherit the dark canvas.
    private readonly PageViewport workspace=new(){Dock=DockStyle.Fill,Name="pageViewport",BackColor=Canvas};
    internal bool MonitorSwitch {set=>workspace.MonitorSwitch=value;}
    internal int EmptyPaints=>workspace.EmptyPaints;
    private Action<int>? warmTable;
    internal bool PrimeEnginePaint=true;
    [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="RedrawWindow")]
    private static extern bool PaintPending(IntPtr window,IntPtr rect,IntPtr region,uint flags);
    internal Action<string,long>? RecordPreparation;
    internal Action<long,long,int>? RecordStagedSwitch;
    internal static int StartupPage(int tick)=>tick switch{
        2=>0,4=>8,6=>1,10=>2,14=>3,18=>4,22=>5,23=>6,24=>7,_=>-1
    };
    internal void WarmTable(int index)=>warmTable?.Invoke(index);
    int tableHits;
    private static readonly Color Canvas = Color.FromArgb(12, 12, 14);
    private static readonly Color PanelColor = Color.FromArgb(30, 30, 32);
    private static readonly Color Accent = Color.FromArgb(232, 48, 23);
    private readonly XElement profile;
    private readonly XElement language;
    internal string? SelectedProfile { get; private set; }
    internal ComboBox Ecu { get; } = Selector();
    internal ComboBox Features { get; } = Selector();

    internal StartWindow(XElement start, string locale,Preferences? initial=null,string? storage=null,bool offlineCopy=false)
    {
        prefs=initial??new Preferences();
        preferenceFile=storage;
        ApplyPreferences();
        profile = start.Elements("ecu").Single();
        var languages = start.Elements("language");
        language = languages.SingleOrDefault(x => (string?)x.Attribute("id") == locale)
            ?? languages.Single(x => (string?)x.Attribute("id") == "en");
        Text = "Tunuino " + VersionText + "  DISCONNECTED";
        BackColor = Canvas;
        ForeColor = Color.WhiteSmoke;
        Font=new Font("Segoe UI",9f);
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(1080, 620);
        MinimumSize = new Size(700, 400);
        StartPosition = FormStartPosition.CenterScreen;
        WindowState = FormWindowState.Maximized;

        var header = new Panel { Dock = DockStyle.Top, Height = 38, BackColor = PanelColor };
        var offline = Caption("OFFLINE", 256, 6, 210, 26);
        offline.BackColor = Color.FromArgb(177, 177, 179);
        offline.ForeColor = Color.FromArgb(56, 56, 59);
        offline.TextAlign = ContentAlignment.MiddleCenter;
        header.Controls.Add(offline);
        var brand = Caption("Tunuino", 0, 0, 120, 36);
        brand.Dock = DockStyle.Right;
        brand.Font = new Font(Font.FontFamily, 15, FontStyle.Bold | FontStyle.Italic);
        brand.TextAlign = ContentAlignment.MiddleCenter;
        brand.ForeColor = Accent;
        header.Controls.Add(brand);

        var navigation = new Panel { Dock = DockStyle.Left, Width = 244, Padding = new Padding(6, 0, 4, 6) };
        var heading = Caption(L("tuning"), 0, 0, 0, 26);
        heading.Dock = DockStyle.Top;
        heading.Padding = new Padding(7, 0, 0, 0);
        var outline = new Panel { Dock = DockStyle.Fill, BackColor = Accent, Padding = new Padding(1) };
        var tree = new TreeView
        {
            Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, BackColor = PanelColor,
            ForeColor = ForeColor, HideSelection = false, ItemHeight = 21, Indent = 15,
            LineColor = Color.Silver, DrawMode = TreeViewDrawMode.OwnerDrawText,
            Name = "navigation", AccessibleName = L("tuning"), TabIndex = 1
        };
        tree.DrawNode += (_, e) =>
        {
            if (e.Node == null) return;
            using var brush = new SolidBrush(e.Node == tree.SelectedNode ? Accent : tree.BackColor);
            e.Graphics.FillRectangle(brush, e.Bounds);
            TextRenderer.DrawText(e.Graphics, e.Node.Text, tree.Font, e.Bounds, Color.White,
                TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        };
        var home = tree.Nodes.Add(L("title"));
        var config = tree.Nodes.Add(L("config"));
        var engine = config.Nodes.Add(L("engine"));
        var editor = EnginePage();
        editor.Visible = false;
        var logging = config.Nodes.Add(L("logging"));
        var logger = LoggingPage();
        logger.Visible = false;
        var wireless = config.Nodes.Add(L("wireless"));
        var radios = WirelessPage();
        radios.Visible = false;
        var manual = config.Nodes.Add(L("manualUpdate"));
        var firmwarePage = FirmwarePage();
        firmwarePage.Visible = false;
        var notes = config.Nodes.Add(L("notes"));
        var notesPage=NotesPage();
        var options=config.Nodes.Add(L("appSettings"));
        var optionsPage=SettingsPage();
        var update = config.Nodes.Add(L("update"));
        var lockNode=config.Nodes.Add(L("ecuLock"));
        var lockPage=LockPage(tree,lockNode,engine,logging,notes);
        var limits=tree.Nodes.Add(L("limits"));
        var rev=limits.Nodes.Add(L("revPage"));
        var revPage=RevPage();
        var boost=limits.Nodes.Add(L("bcPage"));
        var boostPage=BoostPage();
        var lean=limits.Nodes.Add(L("lcPage"));
        var leanPage=LeanPage();
        var egt=limits.Nodes.Add(L("egtPage"));
        var egtPage=EgtPage();
        var warnings=limits.Nodes.Add(L("warnPage"));
        var warningPage=WarningPage();
        var advanced=limits.Nodes.Add(L("aw0"));
        var oilCut=limits.Nodes.Add(L("oil0"));
        var fuelGroup=tree.Nodes.Add(L("revFuel"));
        var injectionNode=fuelGroup.Nodes.Add(L("fi0"));
        var advancedPage=AdvancedPage();
        var warmupNode=fuelGroup.Nodes.Add(L("wu0"));
        var warmupPage=WarmupPage();
        var primeNode=fuelGroup.Nodes.Add(L("wu12"));
        var primePage=WarmupPage(true);
        var iatPage=IatPage();
        var iatNode=fuelGroup.Nodes.Add(iatPage.Text);
        var accPage=AccelerationPage();
        var accNode=fuelGroup.Nodes.Add(accPage.Text);
        var baroPage=BaroPage();
        var baroNode=fuelGroup.Nodes.Add(baroPage.Text);
        var lambdaPage=LambdaPage();
        var lambdaNode=fuelGroup.Nodes.Add(lambdaPage.Text);
        var adaptation=AdaptationPage();
        var overrun=OverrunPage();
        var ecPage=EgtCorrectionPage();
        var usagePage=FuelUsagePage();
        var cyPage=CylinderAdjustmentsPage((ComboBox)editor.Controls.Find("count",true).Single());
        var adaptNode=fuelGroup.Nodes.Add(adaptation.Text);
        var overrunNode=fuelGroup.Nodes.Add(overrun.Text);
        var ecNode=fuelGroup.Nodes.Add(ecPage.Text);
        var cyNode=fuelGroup.Nodes.Add(cyPage.Text);
        var usageNode=fuelGroup.Nodes.Add(usagePage.Text);
        var stagedNode=new TreeNode(L("fi6"));
        var ignition=tree.Nodes.Add(language.Attribute("id")!.Value switch{"pt"=>"Ignição","de"=>"Zündung","fr"=>"Allumage",_=>"Ignition"});
        var igPage=IgnitionSettingsPage((ComboBox)editor.Controls.Find("count",true).Single());
        var igNode=ignition.Nodes.Add(igPage.Text);
        var correctionPage=IgnitionSettingsPage((ComboBox)editor.Controls.Find("count",true).Single(),true);
        var correctionNode=ignition.Nodes.Add(correctionPage.Text);
        var idleIgnPage=IgnitionSettingsPage((ComboBox)editor.Controls.Find("count",true).Single(),idle:true);
        var idleIgnNode=ignition.Nodes.Add(idleIgnPage.Text);
        var accIgnPage=IgnitionSettingsPage((ComboBox)editor.Controls.Find("count",true).Single(),acceleration:true);
        var accIgnNode=ignition.Nodes.Add(accIgnPage.Text);
        var trimPage=CylinderAdjustmentsPage((ComboBox)editor.Controls.Find("count",true).Single(),ignitionTrim:true);
        var trimNode=ignition.Nodes.Add(trimPage.Text);
        var knockPage=CylinderAdjustmentsPage((ComboBox)editor.Controls.Find("count",true).Single(),knock:true);
        var knockNode=ignition.Nodes.Add(knockPage.Text);
        var sensingPage=CylinderAdjustmentsPage((ComboBox)editor.Controls.Find("count",true).Single(),sensing:true);
        var sensingNode=ignition.Nodes.Add(sensingPage.Text);
        var kcPage=CylinderAdjustmentsPage((ComboBox)editor.Controls.Find("count",true).Single(),controlMode:true);
        var kcNode=ignition.Nodes.Add(kcPage.Text);
        var idleGroup=tree.Nodes.Add(language.Attribute("id")!.Value switch{"pt"=>"Controlo do ralenti","de"=>"Leerlaufregelung","fr"=>"Contrôle du ralenti",_=>"Idle control"});
        var targetPage=IgnitionSettingsPage((ComboBox)editor.Controls.Find("count",true).Single(),targetRpm:true);
        var targetNode=new TreeNode(targetPage.Text);
        var idleSettingsPage=IgnitionSettingsPage((ComboBox)editor.Controls.Find("count",true).Single(),idleSettings:true);
        var idleSettingsNode=new TreeNode(idleSettingsPage.Text);
        var angleMode=(ComboBox)idleIgnPage.Controls.Find("igIdleMode",true).Single();
        void UpdateIdleMenu(){
            if(angleMode.SelectedIndex!=2 && idleSettingsNode.Parent!=null){
                if(tree.SelectedNode==idleSettingsNode)tree.SelectedNode=idleIgnNode;
                idleSettingsNode.Remove();
            }
            if(angleMode.SelectedIndex>0){
                if(targetNode.Parent==null)idleGroup.Nodes.Add(targetNode);
                if(angleMode.SelectedIndex==2 && idleSettingsNode.Parent==null)idleGroup.Nodes.Add(idleSettingsNode);
            }else{
                if(tree.SelectedNode==targetNode)tree.SelectedNode=idleIgnNode;
                targetNode.Remove();
            }
        }
        angleMode.SelectedIndexChanged+=(_,_)=>UpdateIdleMenu();
        UpdateIdleMenu();
        var boostGroup=tree.Nodes.Add(language.Attribute("id")!.Value switch{"pt"=>"Controlo de pressão","de"=>"Ladedruckregelung","fr"=>"Contrôle de suralimentation",_=>"Boost control"});
        Disposed+=(_,_)=>recentEditors.Dispose();
        bool preparingHost=false;
        var openBoost=new Panel{Dock=DockStyle.Fill,Visible=false};
        var openNode=new TreeNode(OpenBoostTitle());
        openBoost.VisibleChanged+=(_,_)=>{
            if(openBoost.Visible){
                if(openBoost.Controls.Count==0 && !recentEditors.Restore(openBoost)){
                    var editorPage=OpenBoostPage();
                    openBoost.Controls.Add(editorPage);
                    editorPage.Visible=true;
                }
            }else if(!preparingHost && openBoost.Controls.Count>0)recentEditors.Park(openBoost);
        };
        var pidBoost=new Panel{Dock=DockStyle.Fill,Visible=false};
        var pidNode=new TreeNode(PidBoostTitle());
        pidBoost.VisibleChanged+=(_,_)=>{
            if(pidBoost.Visible){
                if(pidBoost.Controls.Count==0 && !recentEditors.Restore(pidBoost)){
                    var editorPage=OpenBoostPage(pid:true);
                    pidBoost.Controls.Add(editorPage);
                    editorPage.Visible=true;
                }
            }else if(pidBoost.Controls.Count>0)recentEditors.Park(pidBoost);
        };
        var targetsBoost=new Panel{Dock=DockStyle.Fill,Visible=false};
        var boostTargetsNode=new TreeNode(BoostTargetsTitle());
        targetsBoost.VisibleChanged+=(_,_)=>{
            if(targetsBoost.Visible){
                if(targetsBoost.Controls.Count==0 && !recentEditors.Restore(targetsBoost)){
                    var editorPage=OpenBoostPage(targetMode:true);
                    targetsBoost.Controls.Add(editorPage);
                    editorPage.Visible=true;
                }
            }else if(targetsBoost.Controls.Count>0)recentEditors.Park(targetsBoost);
        };
        // Keep a bounded set of recently used editors.
        Panel TransientEditor(Func<Panel> create){
            var host=new Panel{Dock=DockStyle.Fill,Visible=false};
            // Build once for startup help indexing.
            void Populate(){
                var child=create();
                host.Controls.Add(child);
                child.Visible=true;
            }
            Populate();
            bool visited=false;
            host.VisibleChanged+=(_,_)=>{
                if(host.Visible){
                    visited=true;
                    if(host.Controls.Count==0 && !recentEditors.Restore(host))Populate();
                }else if(visited && host.Controls.Count>0)recentEditors.Park(host);
            };
            return host;
        }
        var solenoidsPage=TransientEditor(()=>OpenBoostPage(solenoids:true));
        var solenoidsNode=new TreeNode(SolenoidTitle());
        var motorsport=tree.Nodes.Add("Motorsport");
        var antiLagHost=new Panel{Dock=DockStyle.Fill,Visible=false};
        var antiLagNode=motorsport.Nodes.Add("Anti-lag");
        antiLagHost.VisibleChanged+=(_,_)=>{
            if(antiLagHost.Visible){
                if(antiLagHost.Controls.Count==0 && !recentEditors.Restore(antiLagHost)){
                    var editorPage=OpenBoostPage(antiLag:true);
                    antiLagHost.Controls.Add(editorPage);
                    editorPage.Visible=true;
                }
            }else if(antiLagHost.Controls.Count>0)recentEditors.Park(antiLagHost);
        };

        var launchHost=new Panel{Dock=DockStyle.Fill,Visible=false};
        var launchNode=motorsport.Nodes.Add("Launch control");
        launchHost.VisibleChanged+=(_,_)=>{
            if(launchHost.Visible){
                if(launchHost.Controls.Count==0 && !recentEditors.Restore(launchHost)){
                    var editorPage=OpenBoostPage(launch:true);
                    launchHost.Controls.Add(editorPage);
                    editorPage.Visible=true;
                }
            }else if(launchHost.Controls.Count>0)recentEditors.Park(launchHost);
        };

        var rollingHost=new Panel{Dock=DockStyle.Fill,Visible=false};
        var rollingNode=motorsport.Nodes.Add("Rolling Launch Ctrl");
        rollingHost.VisibleChanged+=(_,_)=>{
            if(rollingHost.Visible){
                if(rollingHost.Controls.Count==0 && !recentEditors.Restore(rollingHost)){
                    var editorPage=OpenBoostPage(rolling:true);
                    rollingHost.Controls.Add(editorPage);
                    editorPage.Visible=true;
                }
            }else if(rollingHost.Controls.Count>0)recentEditors.Park(rollingHost);
        };

        var speedGearHost=new Panel{Dock=DockStyle.Fill,Visible=false};
        var wheelSetupHost=new Panel{Dock=DockStyle.Fill,Visible=false};
        var sensorSetupHost=new Panel{Dock=DockStyle.Fill,Visible=false};
        var speedLimitHost=new Panel{Dock=DockStyle.Fill,Visible=false};
        var distanceCountersHost=new Panel{Dock=DockStyle.Fill,Visible=false};
        var tractionSetupHost=new Panel{Dock=DockStyle.Fill,Visible=false};
        var targetSlipHost=new Panel{Dock=DockStyle.Fill,Visible=false};
        var canSettingsHost=new Panel{Dock=DockStyle.Fill,Visible=false};
        var obdInputHost=new Panel{Dock=DockStyle.Fill,Visible=false};
        var sensorCalibrationHost=new Panel{Dock=DockStyle.Fill,Visible=false};
        var engineCountersHost=new Panel{Dock=DockStyle.Fill,Visible=false};
        var filterCodesHost=new Panel{Dock=DockStyle.Fill,Visible=false};
        var powerHost=new Panel{Dock=DockStyle.Fill,Visible=false};
        var blipHost=new Panel{Dock=DockStyle.Fill,Visible=false};
        var shiftcutHost=new Panel{Dock=DockStyle.Fill,Visible=false};
        var blipNode=new TreeNode("Throttle Blip");
        var shiftcutNode=motorsport.Nodes.Add("Shiftcut");
        var powerNode=motorsport.Nodes.Add("Power management");
        powerHost.VisibleChanged+=(_,_)=>{
            if(powerHost.Visible){
                if(powerHost.Controls.Count==0 && !recentEditors.Restore(powerHost)){
                    var editorPage=OpenBoostPage(power:true);
                    powerHost.Controls.Add(editorPage);
                    editorPage.Visible=true;
                }
            }else if(!preparingHost && powerHost.Controls.Count>0)recentEditors.Park(powerHost);
        };
        speedGearHost.VisibleChanged+=(_,_)=>{
            if(speedGearHost.Visible){
                if(speedGearHost.Controls.Count==0 && !recentEditors.Restore(speedGearHost)){
                    var editorPage=OpenBoostPage(speedGear:true);
                    speedGearHost.Controls.Add(editorPage);
                    editorPage.Visible=true;
                }
            }else if(speedGearHost.Controls.Count>0)recentEditors.Park(speedGearHost);
        };
        wheelSetupHost.VisibleChanged+=(_,_)=>{
            if(wheelSetupHost.Visible){
                if(wheelSetupHost.Controls.Count==0 && !recentEditors.Restore(wheelSetupHost)){
                    var editorPage=OpenBoostPage(wheelSetup:true);
                    wheelSetupHost.Controls.Add(editorPage);
                    editorPage.Visible=true;
                }
            }else if(wheelSetupHost.Controls.Count>0)recentEditors.Park(wheelSetupHost);
        };
        sensorSetupHost.VisibleChanged+=(_,_)=>{
            if(sensorSetupHost.Visible){
                if(sensorSetupHost.Controls.Count==0 && !recentEditors.Restore(sensorSetupHost)){
                    var editorPage=OpenBoostPage(sensorSetup:true);
                    sensorSetupHost.Controls.Add(editorPage);
                    editorPage.Visible=true;
                }
            }else if(sensorSetupHost.Controls.Count>0)recentEditors.Park(sensorSetupHost);
        };
        speedLimitHost.VisibleChanged+=(_,_)=>{
            if(speedLimitHost.Visible){
                if(speedLimitHost.Controls.Count==0 && !recentEditors.Restore(speedLimitHost)){
                    var editorPage=OpenBoostPage(speedLimit:true);
                    speedLimitHost.Controls.Add(editorPage);
                    editorPage.Visible=true;
                }
            }else if(speedLimitHost.Controls.Count>0)recentEditors.Park(speedLimitHost);
        };
        distanceCountersHost.VisibleChanged+=(_,_)=>{
            if(distanceCountersHost.Visible){
                if(distanceCountersHost.Controls.Count==0 && !recentEditors.Restore(distanceCountersHost)){
                    var editorPage=OpenBoostPage(distanceCounters:true);
                    distanceCountersHost.Controls.Add(editorPage);
                    editorPage.Visible=true;
                }
            }else if(distanceCountersHost.Controls.Count>0)recentEditors.Park(distanceCountersHost);
        };
        tractionSetupHost.VisibleChanged+=(_,_)=>{
            if(tractionSetupHost.Visible){
                if(tractionSetupHost.Controls.Count==0 && !recentEditors.Restore(tractionSetupHost)){
                    var editorPage=OpenBoostPage(tractionSetup:true);
                    tractionSetupHost.Controls.Add(editorPage);
                    editorPage.Visible=true;
                }
            }else if(tractionSetupHost.Controls.Count>0)recentEditors.Park(tractionSetupHost);
        };
        targetSlipHost.VisibleChanged+=(_,_)=>{
            if(targetSlipHost.Visible){
                if(targetSlipHost.Controls.Count==0 && !recentEditors.Restore(targetSlipHost)){
                    var editorPage=OpenBoostPage(targetSlip:true);
                    targetSlipHost.Controls.Add(editorPage);
                    editorPage.Visible=true;
                }
            }else if(targetSlipHost.Controls.Count>0)recentEditors.Park(targetSlipHost);
        };
        canSettingsHost.VisibleChanged+=(_,_)=>{
            if(canSettingsHost.Visible){
                if(canSettingsHost.Controls.Count==0 && !recentEditors.Restore(canSettingsHost)){
                    var editorPage=OpenBoostPage(canSettings:true);
                    canSettingsHost.Controls.Add(editorPage);
                    editorPage.Visible=true;
                }
            }else if(canSettingsHost.Controls.Count>0)recentEditors.Park(canSettingsHost);
        };
        obdInputHost.VisibleChanged+=(_,_)=>{
            if(obdInputHost.Visible){
                if(obdInputHost.Controls.Count==0 && !recentEditors.Restore(obdInputHost)){
                    var editorPage=OpenBoostPage(obdInput:true);
                    obdInputHost.Controls.Add(editorPage);
                    editorPage.Visible=true;
                }
            }else if(obdInputHost.Controls.Count>0)recentEditors.Park(obdInputHost);
        };
        sensorCalibrationHost.VisibleChanged+=(_,_)=>{
            if(sensorCalibrationHost.Visible){
                if(sensorCalibrationHost.Controls.Count==0 && !recentEditors.Restore(sensorCalibrationHost)){
                    var editorPage=OpenBoostPage(sensorCalibration:true);
                    sensorCalibrationHost.Controls.Add(editorPage);
                    editorPage.Visible=true;
                }
            }else if(sensorCalibrationHost.Controls.Count>0)recentEditors.Park(sensorCalibrationHost);
        };
        engineCountersHost.VisibleChanged+=(_,_)=>{
            if(engineCountersHost.Visible){
                if(engineCountersHost.Controls.Count==0 && !recentEditors.Restore(engineCountersHost)){
                    var editorPage=OpenBoostPage(engineCounters:true);
                    engineCountersHost.Controls.Add(editorPage);
                    editorPage.Visible=true;
                }
            }else if(engineCountersHost.Controls.Count>0)recentEditors.Park(engineCountersHost);
        };
        filterCodesHost.VisibleChanged+=(_,_)=>{
            if(filterCodesHost.Visible){
                if(filterCodesHost.Controls.Count==0 && !recentEditors.Restore(filterCodesHost)){
                    var editorPage=OpenBoostPage(filterCodes:true);
                    filterCodesHost.Controls.Add(editorPage);
                    editorPage.Visible=true;
                }
            }else if(filterCodesHost.Controls.Count>0)recentEditors.Park(filterCodesHost);
        };
        blipHost.VisibleChanged+=(_,_)=>{
            if(blipHost.Visible){
                if(blipHost.Controls.Count==0 && !recentEditors.Restore(blipHost)){
                    var editorPage=OpenBoostPage(blip:true);
                    blipHost.Controls.Add(editorPage);
                    editorPage.Visible=true;
                }
            }else if(blipHost.Controls.Count>0)recentEditors.Park(blipHost);
        };
        shiftcutHost.VisibleChanged+=(_,_)=>{
            if(shiftcutHost.Visible){
                if(shiftcutHost.Controls.Count==0 && !recentEditors.Restore(shiftcutHost)){
                    var editorPage=OpenBoostPage(shiftcut:true);
                    shiftcutHost.Controls.Add(editorPage);
                    editorPage.Visible=true;
                }
            }else if(shiftcutHost.Controls.Count>0)recentEditors.Park(shiftcutHost);
        };
        var speedGroup=tree.Nodes.Add("Speed/Gear");
        var speedGearNode=speedGroup.Nodes.Add("Speed/Gear");
        var wheelSetupNode=speedGroup.Nodes.Add("Wheel setup");
        var sensorSetupNode=speedGroup.Nodes.Add("Sensor setup");
        var speedLimitNode=speedGroup.Nodes.Add("Speed limiter");
        var distanceCountersNode=speedGroup.Nodes.Add("Distance counters");
        var tractionSetupNode=speedGroup.Nodes.Add("Traction control setup");
        var targetSlipNode=speedGroup.Nodes.Add("Traction control Target Slip");
        var canGroup=tree.Nodes.Add("CAN Bus");
        var canSettingsNode=canGroup.Nodes.Add("CAN Bus Settings");
        var modulesNode=canGroup.Nodes.Add("CAN Modules");
        TreeNode PendingModule(string label)=>new TreeNode(label){ForeColor=Color.Silver};
        var pdms=new[]{PendingModule("PDM 1"),PendingModule("PDM 2")};
        var keypads=new[]{PendingModule("Keypad 1 settings"),PendingModule("Keypad 2 settings"),PendingModule("Keypad Setup")};
        void RefreshModules(int pdmCount,int keypadCount){
            foreach(var node in pdms.Concat(keypads))node.Remove();
            for(int i=0;i<pdmCount;i++)tree.Nodes.Insert(canGroup.Index+1+i,pdms[i]);
            for(int i=0;i<keypadCount;i++)canGroup.Nodes.Add(keypads[i]);
            if(keypadCount>0)canGroup.Nodes.Add(keypads[2]);
        }
        var protocolsNode=canGroup.Nodes.Add("CAN Protocols");
        var obdInputNode=canGroup.Nodes.Add("CAN OBD2 input");
        var toolsNode=canGroup.Nodes.Add("CAN Tools");
        toolsNode.Nodes.Add("CAN Analyzer");
        for(int i=1;i<=4;i++)toolsNode.Nodes.Add($"CAN Test Output {i}");
        var canInputsNode=canGroup.Nodes.Add("CAN Inputs");
        for(int i=1;i<=36;i++)canInputsNode.Nodes.Add($"CAN input value {i}");
        var canOutputsNode=canGroup.Nodes.Add("CAN Outputs");
        for(int i=1;i<=10;i++)canOutputsNode.Nodes.Add($"CAN Output {i}");
        int firstOutput=5+canInputsNode.Nodes.Count;
        var toolsHost=new Panel{Dock=DockStyle.Fill,Visible=false};
        int activeTool=-1;
        void SelectCanTool(){
            var selected=tree.SelectedNode;
            int tool=selected==toolsNode?0:selected?.Parent==toolsNode?selected.Index:-1;
            if(selected==toolsNode)toolsNode.Expand();
            if(selected==canInputsNode){canInputsNode.Expand();tool=5;}
            else if(selected?.Parent==canInputsNode)tool=5+selected.Index;
            else if(selected==canOutputsNode){canOutputsNode.Expand();tool=firstOutput;}
            else if(selected?.Parent==canOutputsNode)tool=firstOutput+selected.Index;
            if(tool==activeTool)return;
            // The first twelve CAN inputs have OBD and mask controls. Never
            // restore a page with the other input schema.
            int ToolKey(int id)=>id>=firstOutput?firstOutput:id>=17?17:id>=5?5:id>=1?1:id;
            int Channel(int id)=>id>=firstOutput?id-firstOutput+1:id>=5?id-4:id;
            if(tool>0&&ToolKey(activeTool)==ToolKey(tool)&&toolsHost.Controls[0].Tag is Action<int> bind){
                bind(Channel(tool));
                activeTool=tool;
                return;
            }
            recentEditors.Park(toolsHost,ToolKey(activeTool));
            activeTool=tool;
            ShowPage(toolsHost,tool>=0);
            if(tool<0)return;
            if(recentEditors.Restore(toolsHost,ToolKey(tool))){
                if(tool>0&&toolsHost.Controls[0].Tag is Action<int> restore)restore(Channel(tool));
                return;
            }
            var content=tool>=firstOutput?OpenBoostPage(canOutput:tool-firstOutput+1):tool>=5?OpenBoostPage(canInput:tool-4):OpenBoostPage(canTool:tool);
            toolsHost.Controls.Add(content);
            content.Visible=true;
        }
        TreeNode? transmissionGroup=null;
        void ShowTransmission(string? group,string[] children){
            transmissionGroup?.Remove();
            transmissionGroup=null;
            if(group==null)return;
            transmissionGroup=new TreeNode(group,children.Select(PendingModule).ToArray());
            tree.Nodes.Insert(motorsport.Index,transmissionGroup);
        }
        var protocolsPage=OpenBoostPage(protocolTree:ShowTransmission);
        var modulesPage=OpenBoostPage(moduleTree:RefreshModules);
        var advancedGroup=tree.Nodes.Add("Advanced");
        var sensorCalibrationNode=advancedGroup.Nodes.Add("Calibration");
        var engineCountersNode=advancedGroup.Nodes.Add("Engine counters");
        var filterCodesNode=advancedGroup.Nodes.Add("Filters/error codes");
        var inputsGroup=tree.Nodes.Add("Inputs");
        var summaryNode=inputsGroup.Nodes.Add("Input Summary");
        var summaryPage=InputSummaryPage();
        var supplyNode=inputsGroup.Nodes.Add("ECU Supply");
        var supplyPage=TransientEditor(()=>OpenBoostPage(ecuSupply:true));
        var triggerHomeNode=inputsGroup.Nodes.Add("Trigger/Home inputs (F11)");
        var triggerHomePage=OpenBoostPage(triggerHome:true);
        var lambdaSensorsNode=inputsGroup.Nodes.Add("Lambda Sensors");
        var lambdaSensorsPage=OpenBoostPage(lambdaCount:(ComboBox)editor.Controls.Find("count",true).Single());
        KeyPreview=true;
        KeyDown+=(_,key)=>{
            if(key.KeyData!=Keys.F11||!tree.Enabled||!tree.Visible)return;
            inputsGroup.Expand();tree.SelectedNode=triggerHomeNode;
            triggerHomeNode.EnsureVisible();key.SuppressKeyPress=true;
        };
        var outputs=tree.Nodes.Add(language.Attribute("id")!.Value switch{"pt"=>"Saídas","de"=>"Ausgänge","fr"=>"Sorties",_=>"Outputs"});
        var diagnostics=tree.Nodes.Add(L("tp0"));
        var celPage=ErrorCodesPage(out var celTitle);
        var celNode=diagnostics.Nodes.Add(celTitle);
        var outputTestNode=diagnostics.Nodes.Add("Injection and ignition output test");
        var outputTestHost=new Panel{Dock=DockStyle.Fill,Visible=false};
        var shutoffNode=diagnostics.Nodes.Add("Temporary cylinder shutoff");
        var shutoffHost=new Panel{Dock=DockStyle.Fill,Visible=false};
        var resistanceNode=diagnostics.Nodes.Add("Injector resistance");
        var resistanceHost=new Panel{Dock=DockStyle.Fill,Visible=false};
        var triggerLogNode=diagnostics.Nodes.Add("Trigger logger (F9)");
        var triggerLogPage=TriggerLoggerPage();
        var scopeNode=diagnostics.Nodes.Add("Trigger oscilloscope (F10)");
        var scopeHost=TriggerScopePage([3,0,0,0]);
        KeyDown+=(_,key)=>{
            if((key.KeyData!=Keys.F9&&key.KeyData!=Keys.F10)||!tree.Enabled||!tree.Visible)return;
            var targetDiagnostic=key.KeyData==Keys.F10?scopeNode:triggerLogNode;
            diagnostics.Expand();tree.SelectedNode=targetDiagnostic;
            targetDiagnostic.EnsureVisible();key.SuppressKeyPress=true;
        };
        var problemsNode=diagnostics.Nodes.Add(L("tp1"));
        var tuningGroup=tree.Nodes.Add("Tuning");
        var fuelTableNode=tuningGroup.Nodes.Add("Fuel table (F5)");
        var lambdaTableNode=tuningGroup.Nodes.Add("Lambda table (F6)");
        var ignitionTableNode=tuningGroup.Nodes.Add("Ignition angle table (F7)");
        var extraFuelGroup=tuningGroup.Nodes.Add("Extra fuel tables");
        for(int ef=1;ef<=9;ef++)extraFuelGroup.Nodes.Add("Extra Fuel table "+ef);
        var extraIgnitionGroup=tuningGroup.Nodes.Add("Extra ignition tables");
        for(int ei=1;ei<=6;ei++)extraIgnitionGroup.Nodes.Add("Extra Ignition table "+ei);
        var fuelTableHost=new Panel{Dock=DockStyle.Fill,Visible=false};
        KeyDown+=(_,key)=>{
            if((key.KeyData!=Keys.F5&&key.KeyData!=Keys.F6&&key.KeyData!=Keys.F7)||!tree.Enabled||!tree.Visible)return;
            var targetTable=key.KeyData==Keys.F6?lambdaTableNode:key.KeyData==Keys.F7?ignitionTableNode:fuelTableNode;
            tuningGroup.Expand();tree.SelectedNode=targetTable;targetTable.EnsureVisible();key.SuppressKeyPress=true;
        };
        var problemsPage=TuneProblemsPage(header,offline,brand,()=>{
            diagnostics.Expand();
            tree.SelectedNode=problemsNode;
            problemsNode.EnsureVisible();
        },out var showProblem);
        bool stagedEnabled=false;
        var airConNode=new TreeNode("AirCon Control");
        var airConPage=TransientEditor(()=>OpenBoostPage(airCon:true));
        var syncPulseNodes=new[]{new TreeNode("Sync Pulse Out 1"),new TreeNode("Sync Pulse Out 2")};
        int currentSyncPulse=0;
        var syncPulseHost=new Panel{Dock=DockStyle.Fill,Visible=false};
        var tdcPulseNode=new TreeNode("TDC Pulse");
        var waterMethNode=new TreeNode("Water/Methanol Injection");
        var tdcPulseHost=new Panel{Dock=DockStyle.Fill,Visible=false};
        var waterMethHost=new Panel{Dock=DockStyle.Fill,Visible=false};
        var speedometerNode=new TreeNode("Speedometer output");
        var speedometerHost=new Panel{Dock=DockStyle.Fill,Visible=false};
        var starterNode=new TreeNode("Starter motor control");
        var starterHost=new Panel{Dock=DockStyle.Fill,Visible=false};
        var alternatorNode=new TreeNode("Alternator control");
        var alternatorHost=new Panel{Dock=DockStyle.Fill,Visible=false};
        var holdNode=new TreeNode("Power hold");
        var holdHost=new Panel{Dock=DockStyle.Fill,Visible=false};
        var keyInputs=new HashSet<int>();
        var bsdNode=new TreeNode("BSD Protocol Input 1");
        var pumpNode=new TreeNode("Waterpump Control");
        var bsdHost=new Panel{Dock=DockStyle.Fill,Visible=false};
        var pumpHost=new Panel{Dock=DockStyle.Fill,Visible=false};
        decimal SavedSetting(string suffix,string key){
            if(preferenceFile==null)return 0;
            try{
                var path=Path.ChangeExtension(preferenceFile,suffix);
                if(File.Exists(path))return System.Text.Json.JsonSerializer.Deserialize<OpenBoostData>(File.ReadAllText(path))?.Values?.GetValueOrDefault(key)??0;
            }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException){}
            return 0;
        }
        var bsdInputs=new HashSet<int>();
        bool pumpEnabled=SavedSetting("bsd.json","bsdPump")==1;
        bool PumpPwmAssigned()=>outputAssignments.Values.Contains("Electric waterpump control (PWM)");
        bool PumpRelayAssigned()=>outputAssignments.Values.Contains("Electric waterpump control (on/off)");
        void RefreshBsd(){
            if(bsdInputs.Count>0){
                if(bsdNode.Parent==null)inputsGroup.Nodes.Add(bsdNode);
            }else if(bsdNode.Parent!=null)bsdNode.Remove();
            if(PumpPwmAssigned()||PumpRelayAssigned()||(bsdInputs.Count>0&&pumpEnabled)){
                if(pumpNode.Parent==null)outputs.Nodes.Add(pumpNode);
            }else if(pumpNode.Parent!=null){
                if(tree.SelectedNode==pumpNode)tree.SelectedNode=outputs.Nodes[0];
                pumpNode.Remove();
            }
        }
        void RefreshOutputMenus(){
            RefreshBsd();
            for(int syncIndex=0;syncIndex<syncPulseNodes.Length;syncIndex++){
                var syncMenuItem=syncPulseNodes[syncIndex];
                bool syncAssigned=outputAssignments.Values.Contains($"Sync Pulse Output {syncIndex+1} [GEN2 only]");
                if(syncAssigned&&syncMenuItem.Parent==null){
                    if(syncIndex==0&&syncPulseNodes[1].Parent!=null)outputs.Nodes.Insert(syncPulseNodes[1].Index,syncMenuItem);
                    else outputs.Nodes.Add(syncMenuItem);
                }
                if(!syncAssigned&&syncMenuItem.Parent!=null){
                    if(tree.SelectedNode==syncMenuItem)tree.SelectedNode=outputs.Nodes[0];
                    syncMenuItem.Remove();
                }
            }
            bool showTdcPulse=outputAssignments.Values.Contains("TDC Pulse");
            if(showTdcPulse&&tdcPulseNode.Parent==null)outputs.Nodes.Add(tdcPulseNode);
            if(!showTdcPulse&&tdcPulseNode.Parent!=null){
                if(tree.SelectedNode==tdcPulseNode)tree.SelectedNode=outputs.Nodes[0];
                tdcPulseNode.Remove();
            }
            bool showWaterMeth=outputAssignments.Values.Contains("Water/Methanol injection system");
            if(showWaterMeth&&waterMethNode.Parent==null)outputs.Nodes.Add(waterMethNode);
            if(!showWaterMeth&&waterMethNode.Parent!=null){
                if(tree.SelectedNode==waterMethNode)tree.SelectedNode=outputs.Nodes[0];
                waterMethNode.Remove();
            }
            bool showSpeedometer=outputAssignments.Values.Contains("Speedometer output");
            if(showSpeedometer&&speedometerNode.Parent==null)outputs.Nodes.Add(speedometerNode);
            if(!showSpeedometer&&speedometerNode.Parent!=null){
                if(tree.SelectedNode==speedometerNode)tree.SelectedNode=outputs.Nodes[0];
                speedometerNode.Remove();
            }
            bool showStarter=outputAssignments.Values.Contains("Engine starter motor");
            if(showStarter&&starterNode.Parent==null)outputs.Nodes.Add(starterNode);
            if(!showStarter&&starterNode.Parent!=null){
                if(tree.SelectedNode==starterNode)tree.SelectedNode=outputs.Nodes[0];
                starterNode.Remove();
            }
            bool showAlternator=outputAssignments.Values.Contains("Alternator voltage control");
            if(showAlternator&&alternatorNode.Parent==null)outputs.Nodes.Add(alternatorNode);
            if(!showAlternator&&alternatorNode.Parent!=null){
                if(tree.SelectedNode==alternatorNode)tree.SelectedNode=outputs.Nodes[0];
                alternatorNode.Remove();
            }
            bool showAirCon=outputAssignments.Values.Contains("AC magnetic clutch");
            if(showAirCon&&airConNode.Parent==null)outputs.Nodes.Insert(2,airConNode);
            if(!showAirCon&&airConNode.Parent!=null){
                if(tree.SelectedNode==airConNode)tree.SelectedNode=outputs.Nodes[0];
                airConNode.Remove();
            }
            bool showBlip=outputAssignments.Values.Contains("Throttle blip solenoid");
            if(showBlip&&blipNode.Parent==null)motorsport.Nodes.Insert(shiftcutNode.Index+1,blipNode);
            if(!showBlip&&blipNode.Parent!=null){
                if(tree.SelectedNode==blipNode)tree.SelectedNode=home;
                blipNode.Remove();
            }
            bool closed=outputAssignments.Values.Any(v=>v is "Boost solenoid (closed loop)" or "Boost solenoid (closed loop) inverted");
            if(closed&&pidNode.Parent==null)boostGroup.Nodes.Add(pidNode);
            if(!closed&&pidNode.Parent!=null){
                if(tree.SelectedNode==pidNode)tree.SelectedNode=home;
                pidNode.Remove();
            }
            if(closed&&solenoidsNode.Parent==null)boostGroup.Nodes.Add(solenoidsNode);
            if(!closed&&solenoidsNode.Parent!=null){
                if(tree.SelectedNode==solenoidsNode)tree.SelectedNode=home;
                solenoidsNode.Remove();
            }
            if(closed&&boostTargetsNode.Parent==null)boostGroup.Nodes.Add(boostTargetsNode);
            if(!closed&&boostTargetsNode.Parent!=null){
                if(tree.SelectedNode==boostTargetsNode)tree.SelectedNode=home;
                boostTargetsNode.Remove();
            }
            bool open=outputAssignments.Values.Any(v=>v is "Boost solenoid (simple/open loop)" or "Boost solenoid (simple/open loop) inverted");
            if(open&&openNode.Parent==null)boostGroup.Nodes.Insert(0,openNode);
            if(!open&&openNode.Parent!=null){
                if(tree.SelectedNode==openNode)tree.SelectedNode=home;
                openNode.Remove();
            }
        }
        var tuneCount=(ComboBox)editor.Controls.Find("count",true).Single();
        var tuneType=(ComboBox)igPage.Controls.Find("igType",true).Single();
        var tuneOrder=Enumerable.Range(0,12).Select(n=>(ComboBox)editor.Controls.Find("fire"+n,true).Single()).ToArray();
        var tuneAnalog=new string[AnalogPins.Length];
        var tunePulse=new string[PulsePins.Length];
        for(int i=0;i<tunePulse.Length;i++){
            int id=PulseIndex(PulsePins[i],SavedSetting($"pulse-input-{i+1}.json","pulseFunction"));
            tunePulse[i]=id>0?PulseFunctions[id]:"";
        }
        for(int i=0;i<tuneAnalog.Length;i++){
            string path=$"analog-input-{i+1}.json";
            decimal id=SavedSetting(path,"aiFunction");
            tuneAnalog[i]=SavedSetting(path,"aiMode")==0&&id>0&&id<AnalogFunctions.Length?AnalogFunctions[(int)id]:"";
        }
        void ValidateTune()=>showProblem(CheckTune(stagedEnabled,outputAssignments,tuneAnalog,tunePulse,
            tuneOrder.Take(tuneCount.SelectedIndex+1).Select(c=>c.SelectedIndex+1).ToArray(),
            tuneType.SelectedIndex==2,L("tp8"),L("tp9")));
        foreach(var field in tuneOrder.Append(tuneCount).Append(tuneType))
            field.SelectedIndexChanged+=(_,_)=>ValidateTune();
        void RefreshAssignments(){
            RefreshOutputMenus();
            ValidateTune();
        }
        var outputPage=BuildOutputConfig(RefreshAssignments,tuneCount);
        var outputNode=outputs.Nodes.Add(outputPage.Text);
        var modesPage=BuildOutputModes();
        var modesNode=outputs.Nodes.Add(modesPage.Text);
        RefreshAssignments();
        void ShowStaged(bool enabled){
            stagedEnabled=enabled;RefreshAssignments();
            if(enabled && stagedNode.Parent==null)fuelGroup.Nodes.Insert(1,stagedNode);
            if(!enabled && stagedNode.Parent!=null)stagedNode.Remove();
        }
        var injectionPage=InjectionPage(false,ShowStaged);
        var stagedPage=InjectionPage(true);
        // Hidden docked pages otherwise receive the new viewport only at selection.
        bool stagedResizePending=false;
        workspace.ClientSizeChanged+=(_,_)=>{
            if(stagedResizePending||!stagedPage.IsHandleCreated||stagedPage.Visible||!IsHandleCreated||Disposing)return;
            stagedResizePending=true;
            BeginInvoke((Action)(()=>{
                stagedResizePending=false;
                if(IsDisposed||Disposing||stagedPage.IsDisposed||stagedPage.Visible||workspace.ClientSize.IsEmpty)return;
                if(stagedPage.Bounds!=workspace.ClientRectangle)stagedPage.Bounds=workspace.ClientRectangle;
            }));
        };
        var oilCutPage=OilCutPage();
        tree.SelectedNode = home;
        outline.Controls.Add(tree);
        navigation.Controls.Add(outline);
        navigation.Controls.Add(heading);

        var page = new Panel { Dock = DockStyle.Fill, AutoScroll = true, TabIndex = 0 };
        int y = 16;
        var identityFields=new Dictionary<string,Label>();
        foreach (var key in new[] { "version", "firmware", "hardware", "serial" })
        {
            page.Controls.Add(Caption(L(key), 12, y, 150, 18));
            page.Controls.Add(identityFields[key]=Caption(key == "version" ? VersionText : "—", 164, y, 220, 18));
            y += 18;
        }
        y += 14;
        void Row(string key, ComboBox box, int top)
        {
            box.AccessibleName = L(key);
            box.Location = new Point(164, top);
            page.Controls.Add(Caption(L(key), 12, top, 150, box.Height));
            page.Controls.Add(box);
        }
        Row("type", Ecu, y);
        Row("features", Features, y + 30);
        Ecu.Items.Add((string)profile.Attribute("name")!);
        Ecu.DrawMode = DrawMode.OwnerDrawFixed;
        Ecu.DrawItem += (_, e) =>
        {
            e.DrawBackground();
            string value = e.Index < 0 ? L("prompt") : Ecu.Items[e.Index]!.ToString()!;
            TextRenderer.DrawText(e.Graphics, value, Ecu.Font, e.Bounds, e.ForeColor,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
            e.DrawFocusRectangle();
        };
        Features.Items.Add(L("standard"));
        Features.Enabled = false;
        Ecu.SelectedIndexChanged += (_, _) =>
        {
            SelectedProfile = Ecu.SelectedIndex == 0 ? (string?)profile.Attribute("id") : null;
            Features.Enabled = SelectedProfile != null;
            Features.SelectedIndex = Features.Enabled ? 0 : -1;
        };
        var updates = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Visible = false };
        var title = Caption(L("update"),12,8,380,24);
        title.Font = new Font(Font.FontFamily,11,FontStyle.Bold);
        updates.Controls.Add(title);
        var group = new Panel { BackColor = PanelColor, Bounds = new Rectangle(12,44,updates.ClientSize.Width-24,126),
            Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right };
        group.Paint += (_,e) => {
            using var pen = new Pen(Accent,1.5f);
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            e.Graphics.DrawRoundedRectangle(pen,new Rectangle(1,1,group.Width-3,group.Height-3),new Size(6,6));
        };
        group.Resize += (_,_) => group.Invalidate();
        group.Controls.Add(Caption(L("installed"),14,12,175,24));
        group.Controls.Add(Caption(VersionText,194,12,150,24));
        var check = new Button { Name = "check", Text = L("check"), Bounds = new Rectangle(14,45,208,29),
            FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(54,54,58) };
        check.FlatAppearance.BorderColor = Color.DimGray;
        var status = Caption("",14,80,group.Width-28,38);
        status.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right;
        group.Controls.Add(check);
        group.Controls.Add(status);
        updates.Controls.Add(group);
        check.Click += async (_,_) => await Updates.Check(this);
        Report = (key, value) => {
            if (IsDisposed) return;
            check.Enabled = key != "checking" && key != "downloading";
            status.Text = L(key) + value;
        };
        var internalGroup=advancedGroup.Nodes.Add("Internal outputs");
        for(int index=1;index<=24;index++)internalGroup.Nodes.Add($"Internal output {index}");
        internalGroup.Nodes.Add("Virtual digital inputs");
        var internalHost=new Panel{Dock=DockStyle.Fill,Visible=false};
        int currentInternal=0;
        void SelectInternal(){
            int next=tree.SelectedNode?.Parent==internalGroup?tree.SelectedNode.Index+1:0;
            if(next==currentInternal)return;
            if(currentInternal is >=1 and <=24 && next is >=1 and <=24 && internalHost.Controls[0].Tag is Action<int> bind){
                bind(next);
                currentInternal=next;
                return;
            }
            recentEditors.Park(internalHost,currentInternal==25?25:1);
            currentInternal=next;
            ShowPage(internalHost,next!=0);
            if(next==0)return;
            if(recentEditors.Restore(internalHost,next==25?25:1)){
                if(next!=25&&internalHost.Controls[0].Tag is Action<int> restore)restore(next);
                return;
            }
            var content=OpenBoostPage(internalIndex:next);
            internalHost.Controls.Add(content);
            content.Visible=true;
        }
        var mathGroup=advancedGroup.Nodes.Add("Math channels");
        foreach(var (prefix,count) in new[]{("Math channel",10),("Bit Builder",3),("Rate of change",8)})
            for(int n=1;n<=count;n++)mathGroup.Nodes.Add($"{prefix} {n}");
        var mathHost=new Panel{Dock=DockStyle.Fill,Visible=false};
        int selectedMath=0;
        void SelectMath(){
            int next=tree.SelectedNode?.Parent==mathGroup?tree.SelectedNode.Index+1:0;
            if(next==selectedMath)return;
            if(selectedMath is >=1 and <=10 && next is >=1 and <=10 && mathHost.Controls[0].Tag is Action<int> bind){
                bind(next);
                selectedMath=next;
                return;
            }
            recentEditors.Park(mathHost,selectedMath<=10?1:selectedMath);
            selectedMath=next;
            ShowPage(mathHost,next!=0);
            if(next==0)return;
            if(recentEditors.Restore(mathHost,next<=10?1:next)){
                if(next<=10&&mathHost.Controls[0].Tag is Action<int> restore)restore(next);
                return;
            }
            var content=OpenBoostPage(mathIndex:next);
            mathHost.Controls.Add(content);
            content.Visible=true;
        }
        var scriptsGroup=advancedGroup.Nodes.Add("User Scripts");
        foreach(string scriptTitle in ScriptPages)scriptsGroup.Nodes.Add(scriptTitle);
        var scriptsHost=new Panel{Dock=DockStyle.Fill,Visible=false};
        int selectedScriptPage=0;
        void SelectScriptPage(){
            int next=tree.SelectedNode?.Parent==scriptsGroup?tree.SelectedNode.Index+1:0;
            if(next==selectedScriptPage)return;
            var incoming=next!=0&&!recentEditors.Contains(scriptsHost,next)?OpenBoostPage(scriptPage:next):null;
            scriptsHost.SuspendLayout();
            try{
                recentEditors.Park(scriptsHost,selectedScriptPage);
                selectedScriptPage=next;
                if(next!=0){
                    if(incoming!=null||!recentEditors.Restore(scriptsHost,next)){
                        var content=incoming??OpenBoostPage(scriptPage:next);
                        scriptsHost.Controls.Add(content);
                        content.Visible=true;
                    }
                }
                ShowPage(scriptsHost,next!=0);
            }finally{scriptsHost.ResumeLayout(true);}
        }
        var userTablesGroup=advancedGroup.Nodes.Add("User tables");
        for(int n=1;n<=20;n++)userTablesGroup.Nodes.Add($"User table {n}");
        var userTablesHost=new Panel{Dock=DockStyle.Fill,Visible=false};
        int selectedUserTable=0;
        void SelectUserTable(){
            int next=tree.SelectedNode?.Parent==userTablesGroup?tree.SelectedNode.Index+1:0;
            if(next==selectedUserTable)return;
            recentEditors.Park(userTablesHost,selectedUserTable);
            selectedUserTable=next;
            ShowPage(userTablesHost,next!=0);
            if(next==0 || recentEditors.Restore(userTablesHost,next))return;
            var content=OpenBoostPage(userTable:next);
            userTablesHost.Controls.Add(content);
            content.Visible=true;
        }
        var pulseInputsGroup=inputsGroup.Nodes.Add("Pulse Inputs");
        for(int n=1;n<=PulsePins.Length;n++)pulseInputsGroup.Nodes.Add($"Pulse {n}");
        var pulseInputsHost=new Panel{Dock=DockStyle.Fill,Visible=false};
        void UpdatePulseMenus(int n,string value){
            tunePulse[n-1]=value==PulseFunctions[0]?"":value;ValidateTune();
            bool assigned=value=="BMW BSD bus 1 Input";
            if(assigned)bsdInputs.Add(n);else bsdInputs.Remove(n);
            bool keyAssigned=value=="Ignition key";
            if(keyAssigned)keyInputs.Add(n);else keyInputs.Remove(n);
            if(keyInputs.Count>0&&holdNode.Parent==null)outputs.Nodes.Add(holdNode);
            if(keyInputs.Count==0&&holdNode.Parent!=null)holdNode.Remove();
            pulseInputsGroup.Nodes[n-1].Text=$"Pulse {n}"+(assigned?" (BSD 1)":keyAssigned?" (Ign key)":"");
            RefreshBsd();
        }
        int selectedPulseInput=0;
        void SelectPulseInput(){
            int next=tree.SelectedNode?.Parent==pulseInputsGroup?tree.SelectedNode.Index+1:0;
            if(next==selectedPulseInput)return;
            if(next!=0&&selectedPulseInput!=0&&pulseInputsHost.Controls.Count==1&&pulseInputsHost.Controls[0].Tag is Action<int> bind){
                bind(next);
                selectedPulseInput=next;
                return;
            }
            recentEditors.Park(pulseInputsHost);
            selectedPulseInput=next;
            ShowPage(pulseInputsHost,next!=0);
            if(next==0 || recentEditors.Restore(pulseInputsHost)){
                if(next!=0&&pulseInputsHost.Controls[0].Tag is Action<int> restore)restore(next);
                return;
            }
            var content=OpenBoostPage(pulseInput:next,pulseChanged:UpdatePulseMenus);
            pulseInputsHost.Controls.Add(content);
            content.Visible=true;
        }
        var analogInputsGroup=inputsGroup.Nodes.Add("Analog Inputs");
        for(int n=1;n<=AnalogPins.Length;n++)analogInputsGroup.Nodes.Add($"AIN {n}");
        var analogInputsHost=new Panel{Dock=DockStyle.Fill,Visible=false};
        int selectedAnalogInput=0;
        void SelectAnalogInput(){
            int next=tree.SelectedNode?.Parent==analogInputsGroup?tree.SelectedNode.Index+1:0;
            if(next==selectedAnalogInput)return;
            var previous=selectedAnalogInput;
            selectedAnalogInput=next;
            if(previous!=0&&next!=0&&!recentEditors.Contains(analogInputsHost,next)&&
                analogInputsHost.Controls[0].Tag is Action<int> bind){
                bind(next);
                return;
            }
            if(previous!=0)recentEditors.Park(analogInputsHost,analogInputsHost.Controls[0].Tag is Action<int>?0:previous);
            ShowPage(analogInputsHost,next!=0);
            if(next==0||recentEditors.Restore(analogInputsHost,next))return;
            if(recentEditors.Restore(analogInputsHost,0)){
                ((Action<int>)analogInputsHost.Controls[0].Tag!)(next);
                return;
            }
            var content=OpenBoostPage(analogInput:next);
            var modeA=(ComboBox)content.Controls.Find("aiMode",true).Single();
            var funcA=(ComboBox)content.Controls.Find("aiFunction",true).Single();
            void ReadAnalog(object? sender,EventArgs args){
                if(selectedAnalogInput==0||content.Parent!=analogInputsHost)return;
                tuneAnalog[selectedAnalogInput-1]=modeA.SelectedIndex==0&&funcA.SelectedIndex>0?funcA.Text:"";
                ValidateTune();
            }
            modeA.SelectedIndexChanged+=ReadAnalog;funcA.SelectedIndexChanged+=ReadAnalog;
            analogInputsHost.Controls.Add(content);
            content.Visible=true;
        }
        var accelerometerNode=inputsGroup.Nodes.Add("Accelerometer");
        var accelerometerPage=TransientEditor(()=>OpenBoostPage(accelerometer:true));
        var egtSensorsNode=inputsGroup.Nodes.Add("EGT sensors");
        for(int n=1;n<=PulsePins.Length;n++){
            var raw=SavedSetting($"pulse-input-{n}.json","pulseFunction");
            if(raw==Array.IndexOf(PulseFunctions,"BMW BSD bus 1 Input")||raw==Array.IndexOf(PulseFunctions,"Ignition key"))
                UpdatePulseMenus(n,PulseFunctions[PulseIndex(PulsePins[n-1],raw)]);
        }
        var egtSensorsPage=TransientEditor(()=>OpenBoostPage(egtSensors:true));
        tree.BeforeSelect += (_,e) => {
            if(transmissionGroup!=null && e.Node?.Parent==transmissionGroup){e.Cancel=true;return;}
            if(pdms.Contains(e.Node)||keypads.Contains(e.Node)){e.Cancel=true;return;}
            if(e.Node!=pulseInputsGroup && e.Node!=analogInputsGroup && e.Node!=inputsGroup && e.Node!=userTablesGroup && e.Node!=scriptsGroup && e.Node!=mathGroup && e.Node!=internalGroup && e.Node!=transmissionGroup && e.Node!=canGroup && e.Node!=advancedGroup && e.Node!=config && e.Node!=limits && e.Node!=fuelGroup && e.Node!=ignition && e.Node!=idleGroup && e.Node!=boostGroup && e.Node!=motorsport && e.Node!=speedGroup && e.Node!=outputs && e.Node!=diagnostics && e.Node!=tuningGroup && e.Node!=extraFuelGroup && e.Node!=extraIgnitionGroup) return;
            e.Cancel=true;
            e.Node!.Toggle();
        };
        // Keep the three hot-key tables mounted so switching never reparents
        // their entire window hierarchy. The secondary bank changes the VE schema.
        Panel[] mainTables=Enumerable.Range(0,3).Select(_=>new Panel{Dock=DockStyle.Fill,Visible=false}).ToArray();
        var injectionMode=(ComboBox)injectionPage.Controls.Find("inj2",true).Single();
        bool dualBuilt=false;
        void EnsureTable(int index){
            var host=mainTables[index];
            bool dual=injectionMode.SelectedIndex==1;
            if(index==0 && dualBuilt!=dual && host.Controls.Count!=0)host.Controls[0].Dispose();
            if(host.Controls.Count>0){tableHits++;return;}
            if(index==0)dualBuilt=dual;
            var content=index switch{
                0=>OpenBoostPage(fuelTable:true,dualVe:dual),
                1=>OpenBoostPage(lambdaTable:true),
                _=>OpenBoostPage(ignitionTable:true)
            };
            host.Bounds=workspace.ClientRectangle;
            content.Bounds=host.ClientRectangle;
            host.Controls.Add(content);
            content.Visible=true;
        }
        warmTable=index=>{
            if(IsDisposed || !page.Visible || tree.SelectedNode!=home || RecentEditors.Objects(1)>7300 || RecentEditors.Objects(0)>7300)return;
            // The persistent editors are sized and mounted while the launch
            // panel covers the window. Do not select nodes or change availability.
            if(index<0||index>8)return;
            var timing=System.Diagnostics.Stopwatch.StartNew();
            if(index<3)EnsureTable(index);
            Control host=index switch{3=>openBoost,4=>powerHost,5=>stagedPage,6=>editor,7=>igPage,8=>ecPage,_=>mainTables[index]};
            host.Bounds=workspace.ClientRectangle;
            preparingHost=true;
            try{
                host.Visible=true;
                if(index==8||(index==6&&PrimeEnginePaint))PaintPending(host.Handle,IntPtr.Zero,IntPtr.Zero,0x100|0x80);
            }
            finally{
                try{host.Visible=false;}
                finally{preparingHost=false;}
            }
            RecordPreparation?.Invoke(index switch{3=>"Open loop Boost",4=>"Power management",5=>"Staged injection",6=>"Engine settings",7=>"Ignition settings",8=>"EGT Correction",_=>"Main "+index},timing.ElapsedMilliseconds);
        };
        int tableKey=0, pumpKey=0;
        void ShowPage(Control panel,bool show){
            // Hidden Dock=Fill controls retain their original bounds until layout runs.
            // Set the final rectangle before WinForms creates or shows any child HWND.
            if(show && panel.Dock==DockStyle.Fill && panel.Bounds!=workspace.ClientRectangle)
                panel.Bounds=workspace.ClientRectangle;
            if(!workspace.Visible||panel.Visible!=show)panel.Visible=show;
        }
        var routes=new Dictionary<TreeNode,Control>{
            [home]=page,
            [engine]=editor,
            [logging]=logger,
            [wireless]=radios,
            [manual]=firmwarePage,
            [notes]=notesPage,
            [options]=optionsPage,
            [update]=updates,
            [lockNode]=lockPage,
            [rev]=revPage,
            [boost]=boostPage,
            [lean]=leanPage,
            [egt]=egtPage,
            [warnings]=warningPage,
            [advanced]=advancedPage,
            [injectionNode]=injectionPage,
            [celNode]=celPage,
            [triggerLogNode]=triggerLogPage,
            [scopeNode]=scopeHost,
            [problemsNode]=problemsPage,
            [accNode]=accPage,
            [baroNode]=baroPage,
            [lambdaNode]=lambdaPage,
            [adaptNode]=adaptation,
            [overrunNode]=overrun,
            [ecNode]=ecPage,
            [cyNode]=cyPage,
            [usageNode]=usagePage,
            [igNode]=igPage,
            [correctionNode]=correctionPage,
            [idleIgnNode]=idleIgnPage,
            [accIgnNode]=accIgnPage,
            [trimNode]=trimPage,
            [knockNode]=knockPage,
            [sensingNode]=sensingPage,
            [kcNode]=kcPage,
            [targetNode]=targetPage,
            [idleSettingsNode]=idleSettingsPage,
            [outputNode]=outputPage,
            [openNode]=openBoost,
            [pidNode]=pidBoost,
            [antiLagNode]=antiLagHost,
            [launchNode]=launchHost,
            [rollingNode]=rollingHost,
            [powerNode]=powerHost,
            [speedGearNode]=speedGearHost,
            [wheelSetupNode]=wheelSetupHost,
            [sensorSetupNode]=sensorSetupHost,
            [speedLimitNode]=speedLimitHost,
            [distanceCountersNode]=distanceCountersHost,
            [tractionSetupNode]=tractionSetupHost,
            [targetSlipNode]=targetSlipHost,
            [protocolsNode]=protocolsPage,
            [modulesNode]=modulesPage,
            [canSettingsNode]=canSettingsHost,
            [accelerometerNode]=accelerometerPage,
            [egtSensorsNode]=egtSensorsPage,
            [summaryNode]=summaryPage,
            [supplyNode]=supplyPage,
            [triggerHomeNode]=triggerHomePage,
            [lambdaSensorsNode]=lambdaSensorsPage,
            [obdInputNode]=obdInputHost,
            [sensorCalibrationNode]=sensorCalibrationHost,
            [engineCountersNode]=engineCountersHost,
            [filterCodesNode]=filterCodesHost,
            [blipNode]=blipHost,
            [shiftcutNode]=shiftcutHost,
            [boostTargetsNode]=targetsBoost,
            [solenoidsNode]=solenoidsPage,
            [modesNode]=modesPage,
            [airConNode]=airConPage,
            [iatNode]=iatPage,
            [primeNode]=primePage,
            [warmupNode]=warmupPage,
            [stagedNode]=stagedPage,
            [oilCut]=oilCutPage,
        };
        Control? currentPage=page;
        foreach(var mounted in routes.Values)if(mounted!=page)mounted.Visible=false;
        var preparation=new PagePreparation(workspace,routes,inactiveInjectionControls,scopeNode,injectionNode,ecNode,lambdaSensorsNode,triggerHomeNode,logging,manual,protocolsNode,modulesNode,modesNode,wireless,rev,usageNode,adaptNode,warmupNode,boost,oilCut,lambdaNode,engine);
        preparePages=preparation.Run;
        ContinuePreparation=preparation.Continue;
        tree.AfterExpand+=(_,e)=>preparation.Prioritize(e.Node);
        tree.NodeMouseHover+=(_,e)=>preparation.Prioritize(e.Node);
        Disposed+=(_,_)=>preparation.Dispose();
        tree.AfterSelect += (_,_) => {
            workspace.SuspendLayout();
            try{
            Control? nextPage=null;
            if(tree.SelectedNode is {} node)routes.TryGetValue(node,out nextPage);
            bool direct=currentPage!=null && nextPage!=null;
            var previous=currentPage;
            currentPage=nextPage;
            var measure=nextPage==stagedPage&&RecordStagedSwitch!=null?System.Diagnostics.Stopwatch.StartNew():null;
            int layoutsBefore=StagedLayouts;
            if(direct){
                // Keep the previous surface in place while the new page creates its children.
                ShowPage(nextPage!,true);
                long show=measure?.ElapsedMilliseconds??0;
                if(previous!=nextPage)ShowPage(previous!,false);
                if(measure!=null)RecordStagedSwitch?.Invoke(measure.ElapsedMilliseconds-show,show,StagedLayouts-layoutsBefore);
                return;
            }
            // Keep the mounted editor behind the incoming dynamic host until it is populated.
            int extraIgnitionIndex=tree.SelectedNode?.Parent==extraIgnitionGroup?tree.SelectedNode.Index+1:0;
            int extraFuelIndex=tree.SelectedNode?.Parent==extraFuelGroup?tree.SelectedNode.Index+1:0;
            bool viewingLambda=tree.SelectedNode==lambdaTableNode;
            bool viewingIgnition=tree.SelectedNode==ignitionTableNode;
            int mainIndex=tree.SelectedNode==fuelTableNode?0:viewingLambda?1:viewingIgnition?2:-1;
            if(mainIndex>=0)EnsureTable(mainIndex);
            for(int index=0;index<mainTables.Length;index++)
                ShowPage(mainTables[index],index==mainIndex);
            int nextTable=extraIgnitionIndex>0?200+extraIgnitionIndex:extraFuelIndex>0?100+extraFuelIndex:0;
            if(tableKey!=nextTable){
                recentEditors.Park(fuelTableHost,tableKey);
                tableKey=nextTable;
                if(tableKey!=0 && !recentEditors.Restore(fuelTableHost,tableKey)){
                    var extra=extraIgnitionIndex>0?OpenBoostPage(extraIgnition:extraIgnitionIndex):OpenBoostPage(extraFuel:extraFuelIndex);
                    fuelTableHost.Controls.Add(extra);extra.Visible=true;
                }
            }
            ShowPage(fuelTableHost,tableKey!=0);

            bool viewResistance=tree.SelectedNode==resistanceNode;
            if(viewResistance&&resistanceHost.Controls.Count==0){
                var resistancePage=OpenBoostPage(injectorResistance:true);
                resistanceHost.Controls.Add(resistancePage);
                resistancePage.Visible=true;
            }
            ShowPage(resistanceHost,viewResistance);
            if(!viewResistance&&resistanceHost.Controls.Count>0)resistanceHost.Controls[0].Dispose();
            bool viewShutoff=tree.SelectedNode==shutoffNode;
            if(viewShutoff&&shutoffHost.Controls.Count==0){
                int cylinders=((ComboBox)editor.Controls.Find("count",true).Single()).SelectedIndex+1;
                var shutoffPage=OpenBoostPage(shutoffCylinders:Math.Max(1,cylinders));
                shutoffHost.Controls.Add(shutoffPage);
                shutoffPage.Visible=true;
            }
            ShowPage(shutoffHost,viewShutoff);
            if(!viewShutoff&&shutoffHost.Controls.Count>0)shutoffHost.Controls[0].Dispose();
            bool viewTest=tree.SelectedNode==outputTestNode;
            if(viewTest&&outputTestHost.Controls.Count==0){
                int testCount=((ComboBox)editor.Controls.Find("count",true).Single()).SelectedIndex+1;
                var testPage=OpenBoostPage(testCylinders:Math.Max(1,testCount));
                outputTestHost.Controls.Add(testPage);
                testPage.Visible=true;
            }
            ShowPage(outputTestHost,viewTest);
            if(!viewTest&&outputTestHost.Controls.Count>0)outputTestHost.Controls[0].Dispose();
            SelectCanTool();
            SelectInternal();
            SelectMath();
            SelectScriptPage();
            SelectUserTable();
            SelectPulseInput();
            SelectAnalogInput();
            void DisplayBsd(TreeNode node,Panel host,bool pump){
                bool selected=tree.SelectedNode==node;
                int key=!selected||!pump?0:PumpPwmAssigned()?2:PumpRelayAssigned()?1:0;
                if(selected&&pump)for(int mode=0;mode<3;mode++)if(mode!=key)recentEditors.Forget(host,mode);
                if(selected&&host.Controls.Count==0 && !recentEditors.Restore(host,key)){
                    var editor=OpenBoostPage(bsd:!pump,waterpump:pump,pumpRelay:pump&&PumpRelayAssigned()&&!PumpPwmAssigned(),pumpPwm:pump&&PumpPwmAssigned(),pumpChanged:on=>{pumpEnabled=on;RefreshBsd();});
                    host.Controls.Add(editor);
                    editor.Visible=true;
                }
                ShowPage(host,selected);
                if(!selected&&host.Controls.Count!=0)recentEditors.Park(host,pump?pumpKey:0);
                if(pump)pumpKey=key;
            }
            DisplayBsd(bsdNode,bsdHost,false);
            DisplayBsd(pumpNode,pumpHost,true);
            bool viewingHold=tree.SelectedNode==holdNode;
            if(viewingHold&&holdHost.Controls.Count==0 && !recentEditors.Restore(holdHost)){
                var editorPage=OpenBoostPage(powerHold:true);
                holdHost.Controls.Add(editorPage);
                editorPage.Visible=true;
            }
            ShowPage(holdHost,viewingHold);
            if(!viewingHold&&holdHost.Controls.Count!=0)recentEditors.Park(holdHost);
            int nextSyncPulse=Array.IndexOf(syncPulseNodes,tree.SelectedNode)+1;
            if(nextSyncPulse!=currentSyncPulse){
                if(syncPulseHost.Controls.Count!=0)recentEditors.Park(syncPulseHost,currentSyncPulse);
                currentSyncPulse=nextSyncPulse;
                if(currentSyncPulse>0 && !recentEditors.Restore(syncPulseHost,currentSyncPulse)){
                    var editorPage=OpenBoostPage(syncNumber:currentSyncPulse);
                    syncPulseHost.Controls.Add(editorPage);
                    editorPage.Visible=true;
                }
            }
            ShowPage(syncPulseHost,currentSyncPulse>0);
            bool viewingTdcPulse=tree.SelectedNode==tdcPulseNode;
            if(viewingTdcPulse&&tdcPulseHost.Controls.Count==0 && !recentEditors.Restore(tdcPulseHost)){
                var editorPage=OpenBoostPage(tdcPulse:true);
                tdcPulseHost.Controls.Add(editorPage);
                editorPage.Visible=true;
            }
            ShowPage(tdcPulseHost,viewingTdcPulse);
            if(!viewingTdcPulse&&tdcPulseHost.Controls.Count!=0)recentEditors.Park(tdcPulseHost);
            bool viewingWaterMeth=tree.SelectedNode==waterMethNode;
            if(viewingWaterMeth&&waterMethHost.Controls.Count==0 && !recentEditors.Restore(waterMethHost)){
                var editorPage=OpenBoostPage(waterMeth:true);
                waterMethHost.Controls.Add(editorPage);
                editorPage.Visible=true;
            }
            ShowPage(waterMethHost,viewingWaterMeth);
            if(!viewingWaterMeth&&waterMethHost.Controls.Count!=0)recentEditors.Park(waterMethHost);
            bool viewingSpeedometer=tree.SelectedNode==speedometerNode;
            if(viewingSpeedometer&&speedometerHost.Controls.Count==0 && !recentEditors.Restore(speedometerHost)){
                var editorPage=OpenBoostPage(speedometer:true);
                speedometerHost.Controls.Add(editorPage);
                editorPage.Visible=true;
            }
            ShowPage(speedometerHost,viewingSpeedometer);
            if(!viewingSpeedometer&&speedometerHost.Controls.Count!=0)recentEditors.Park(speedometerHost);
            bool viewingStarter=tree.SelectedNode==starterNode;
            if(viewingStarter&&starterHost.Controls.Count==0 && !recentEditors.Restore(starterHost)){
                var editorPage=OpenBoostPage(starterMotor:true);
                starterHost.Controls.Add(editorPage);
                editorPage.Visible=true;
            }
            ShowPage(starterHost,viewingStarter);
            if(!viewingStarter&&starterHost.Controls.Count!=0)recentEditors.Park(starterHost);
            bool viewingAlternator=tree.SelectedNode==alternatorNode;
            if(viewingAlternator&&alternatorHost.Controls.Count==0 && !recentEditors.Restore(alternatorHost)){
                var editorPage=OpenBoostPage(alternator:true);
                alternatorHost.Controls.Add(editorPage);
                editorPage.Visible=true;
            }
            ShowPage(alternatorHost,viewingAlternator);
            if(!viewingAlternator&&alternatorHost.Controls.Count!=0)recentEditors.Park(alternatorHost);
            if(nextPage!=null)ShowPage(nextPage,true);
            if(previous!=null)ShowPage(previous,false);
            }finally{
                workspace.ResumeLayout(true);
                if(tree.SelectedNode is {} activeNode)tree.Invalidate(activeNode.Bounds);
                recentEditors.Trim();
            }
        };
        tree.BeforeCollapse += (_,e) => { if(e.Node!=null && tree.SelectedNode?.Parent==e.Node) tree.SelectedNode = home; };
        workspace.SuspendLayout();
        workspace.Controls.Add(firmwarePage);
        workspace.Controls.Add(radios);
        workspace.Controls.Add(logger);
        workspace.Controls.Add(editor);
        workspace.Controls.Add(notesPage);
        workspace.Controls.Add(lockPage);
        workspace.Controls.Add(revPage);
        workspace.Controls.Add(boostPage);
        workspace.Controls.Add(leanPage);
        workspace.Controls.Add(egtPage);
        workspace.Controls.Add(warningPage);
        workspace.Controls.Add(advancedPage);
        workspace.Controls.Add(celPage);
        workspace.Controls.Add(outputTestHost);
        workspace.Controls.Add(shutoffHost);
        workspace.Controls.Add(fuelTableHost);workspace.Controls.Add(resistanceHost);
        workspace.Controls.Add(scopeHost);
        workspace.Controls.Add(triggerLogPage);
        workspace.Controls.Add(problemsPage);
        workspace.Controls.Add(accPage);
        workspace.Controls.Add(baroPage);
        workspace.Controls.Add(lambdaPage);
        workspace.Controls.Add(adaptation);
        workspace.Controls.Add(overrun);
        workspace.Controls.Add(ecPage);
        workspace.Controls.Add(cyPage);
        workspace.Controls.Add(usagePage);
        workspace.Controls.Add(igPage);
        workspace.Controls.Add(correctionPage);
        workspace.Controls.Add(idleIgnPage);
        workspace.Controls.Add(accIgnPage);
        workspace.Controls.Add(trimPage);
        workspace.Controls.Add(knockPage);
        workspace.Controls.Add(sensingPage);
        workspace.Controls.Add(kcPage);
        workspace.Controls.Add(targetPage);
        workspace.Controls.Add(idleSettingsPage);
        workspace.Controls.Add(outputPage);
        workspace.Controls.Add(openBoost);
        workspace.Controls.Add(pidBoost);
        workspace.Controls.Add(targetsBoost);
        workspace.Controls.Add(antiLagHost);
        workspace.Controls.Add(launchHost);
        workspace.Controls.Add(rollingHost);
        workspace.Controls.Add(powerHost);
        workspace.Controls.Add(speedGearHost);
        workspace.Controls.Add(wheelSetupHost);
        workspace.Controls.Add(sensorSetupHost);
        workspace.Controls.Add(speedLimitHost);
        workspace.Controls.Add(distanceCountersHost);
        workspace.Controls.Add(tractionSetupHost);
        workspace.Controls.Add(targetSlipHost);
        workspace.Controls.Add(canSettingsHost);
        workspace.Controls.Add(obdInputHost);
        workspace.Controls.Add(sensorCalibrationHost);
        workspace.Controls.Add(engineCountersHost);
        workspace.Controls.Add(filterCodesHost);
        workspace.Controls.Add(toolsHost);
        workspace.Controls.Add(internalHost);
        workspace.Controls.Add(mathHost);
        workspace.Controls.Add(scriptsHost);
        workspace.Controls.Add(userTablesHost);
        workspace.Controls.Add(pulseInputsHost);
        workspace.Controls.Add(analogInputsHost);
        workspace.Controls.Add(accelerometerPage);
        workspace.Controls.Add(egtSensorsPage);
        workspace.Controls.Add(summaryPage);
        workspace.Controls.Add(supplyPage);
        workspace.Controls.Add(triggerHomePage);
        workspace.Controls.Add(lambdaSensorsPage);
        workspace.Controls.Add(modulesPage);
        workspace.Controls.Add(protocolsPage);
        workspace.Controls.Add(blipHost);
        workspace.Controls.Add(shiftcutHost);
        workspace.Controls.Add(solenoidsPage);
        workspace.Controls.Add(modesPage);
        workspace.Controls.Add(airConPage);
        workspace.Controls.Add(holdHost);
        workspace.Controls.Add(bsdHost);workspace.Controls.Add(pumpHost);
        workspace.Controls.Add(syncPulseHost);
        workspace.Controls.Add(tdcPulseHost);
        workspace.Controls.Add(waterMethHost);
        workspace.Controls.Add(speedometerHost);
        workspace.Controls.Add(starterHost);
        workspace.Controls.Add(alternatorHost);
        workspace.Controls.Add(iatPage);
        workspace.Controls.Add(primePage);
        workspace.Controls.Add(warmupPage);
        workspace.Controls.Add(stagedPage);
        workspace.Controls.Add(injectionPage);
        workspace.Controls.Add(oilCutPage);
        workspace.Controls.Add(optionsPage);
        workspace.Controls.Add(updates);
        workspace.Controls.Add(page);
        workspace.Controls.AddRange(mainTables);
        Controls.Add(workspace);
        workspace.ResumeLayout(true);
        Controls.Add(navigation);
        Controls.Add(warningStrip);
        Controls.Add(header);
        InstallLivePanel(tree,heading,outline);
        UsePlainNumbers(this);
        BindTdc(triggerHomePage,tunePulse,editor,language.Attribute("id")!.Value);
        InstallBar(header,start,locale,()=>{
            diagnostics.Expand();
            tree.SelectedNode=triggerLogNode;
            triggerLogNode.EnsureVisible();
            ((Button)triggerLogPage.Controls.Find("triggerOpen",true).Single()).PerformClick();
        },offlineCopy);
        DisplayUsb = state => {
            LiveConnection(state);
            var board=state.Board;
            if(board==null || board!=target) ShowWarnings(null);
            target=board;
            MapConnection(ProteusUsb.RequiresUnlock(state.Access)?null:board);
            toolbarState(board!=null);
            lockState(state);
            notesState(state.Access is {Open:false} p && (p.Mask&4)!=0 ? state with { Info=null } : state);
            firmwarePage.Controls.Find("ecuManualAction",true).Single().Enabled=!Flashing && CanInstall(board);
            offline.Text=L(state.Status);
            offline.BackColor=board==null ? Color.FromArgb(177,177,179) : Color.DarkGreen;
            offline.ForeColor=board==null ? Color.FromArgb(56,56,59) : Color.White;
            Text="Tunuino "+VersionText+(board==null?"  DISCONNECTED":"  USB");
            identityFields["firmware"].Text=board?.Firmware??"—";
            identityFields["hardware"].Text=board==null?"—":"Proteus F427 v0.7";
            identityFields["serial"].Text=board?.Serial??"—";
            foreach(var key in new[]{"firmware","hardware","serial"})
                firmwarePage.Controls.Find(key+"Value",true).Single().Text=identityFields[key].Text;
            void Field(string key,string? value) =>
                firmwarePage.Controls.Find(key+"Value",true).Single().Text=value??"—";
            var info=state.Info;
            Field("fwChecksum",info==null ? null : $"CRC32  0x{info.Checksum:X8}");
            Field("bootVersion",info?.Loader>0 ? info.Loader.ToString() : null);
            Field("keysSet",info?.Keys==0 ? L("noKeysSupport") : null);
            Field("fwFeatures",info?.Features switch {
                1 => L("usbId"), 2 => L("usbFlash"), 3 => L("usbBoth"), 15 => "USB + "+L("notes")+" + "+L("ecuLock"), 7 => "USB + "+L("notes"), _ => null
            });
            if(board!=null && Ecu.SelectedIndex!=0) Ecu.SelectedIndex=0;
        };
        Shown += (_, _) => Ecu.Focus();
    }

    internal Action<ProteusUsb.State> DisplayUsb { get; }
    internal Action<string,string> Report { get; }
    private static string VersionText => typeof(StartWindow).Assembly.GetName().Version!.ToString(3);
    // Keep numeric validation and keyboard input, without WinForms spinner buttons.
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Control,object> styledControls=new();
    internal static void UsePlainNumbers(Control parent)
    {
        if(parent is MatrixNumber {Column:not null} || styledControls.TryGetValue(parent,out _))return;
        styledControls.Add(parent,new object());
        if(parent is NumericUpDown number){
            var edit=number.Controls.OfType<TextBoxBase>().Single();
            foreach(Control child in number.Controls)
                if(child!=edit)child.Visible=false;
            var bounds=new PlainNumberBounds(number,edit);
            bounds.Attach();
            return;
        }
        foreach(Control child in parent.Controls)UsePlainNumbers(child);
        parent.ControlAdded+=(_,e)=>{if(e.Control!=null)UsePlainNumbers(e.Control);};
    }

    // WinForms positions the inner edit again after layout, even with its buttons hidden.
    // Constrain the requested native bounds before they reach the edit control.
    private sealed class PlainNumberBounds(NumericUpDown number,TextBoxBase edit):NativeWindow
    {
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct WindowPos
        {
            public IntPtr Handle,After;
            public int X,Y,Width,Height;
            public uint Flags;
        }
        public void Attach()
        {
            edit.HandleCreated+=(_,_)=>Install();
            edit.HandleDestroyed+=(_,_)=>{if(Handle!=IntPtr.Zero)ReleaseHandle();};
            if(edit.IsHandleCreated)Install();
        }
        private void Install()
        {
            if(Handle==IntPtr.Zero)AssignHandle(edit.Handle);
            int pad=number.BorderStyle==BorderStyle.None?0:1;
            edit.SetBounds(pad,edit.Top,Math.Max(1,number.ClientSize.Width-2*pad),edit.Height);
        }
        protected override void WndProc(ref Message m)
        {
            const int WM_WINDOWPOSCHANGING=0x46;
            if(m.Msg==WM_WINDOWPOSCHANGING && m.LParam!=IntPtr.Zero && !number.IsDisposed){
                var pos=System.Runtime.InteropServices.Marshal.PtrToStructure<WindowPos>(m.LParam);
                int pad=number.BorderStyle==BorderStyle.None?0:1;
                if((pos.Flags&2)==0)pos.X=pad;
                if((pos.Flags&1)==0)pos.Width=Math.Max(1,number.ClientSize.Width-2*pad);
                System.Runtime.InteropServices.Marshal.StructureToPtr(pos,m.LParam,false);
            }
            base.WndProc(ref m);
        }
    }

    private string L(string key) => language.Attribute(key)!.Value;
    private static ComboBox Selector() => new()
    {
        Width = 210, DropDownStyle = ComboBoxStyle.DropDownList,
        BackColor = Color.WhiteSmoke, ForeColor = Color.FromArgb(25, 25, 28), FlatStyle = FlatStyle.Flat
    };
    private static Label Caption(string text, int x, int y, int width, int height) => new()
    {
        Text = text, Bounds = new Rectangle(x, y, width, height),
        TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true
    };
}
