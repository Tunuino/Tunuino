using System.Xml.Linq;

namespace Tunuino;

internal static class StartChecks
{
    internal static void Run(XElement start, string directory)
    {
        Directory.CreateDirectory(directory);
        if(Environment.GetEnvironmentVariable("TUNUINO_VERIFY_EGT")=="1"){
            CheckFreshEgt(start,directory);
            return;
        }
        var docs=FrameworkApi.Temp("Tunuino-Help-");
        try{
            var folder=Directory.CreateDirectory(Path.Combine(docs.FullName,"GitHub","Tunuino","Tunuino_Documentation","webhelp"));
            foreach(var topic in ((StartWindow.HelpTopic[])Enum.GetValues(typeof(StartWindow.HelpTopic)))){
                var filename=StartWindow.TopicFile(topic);
                var topicPath=Path.Combine(folder.FullName,filename);
                File.WriteAllText(topicPath,"""
                    <title>Example</title><script>location='https://example.invalid'</script>
                    <!--ZOOMRESTART--><p>Help &amp; text <a href="https://example.invalid">Test</a></p>
                    <img src="https://example.invalid/x.png"><!-- hmpagebody_scroller -->
                    """);
                if(StartWindow.LocalTopic(docs.FullName,filename)!=topicPath)throw new InvalidOperationException(filename);
                var rendered=StartWindow.ReadTopic(topicPath);
                if(!rendered.Contains("aria-current=\"page\"") || !rendered.Contains("<nav>") || !rendered.Contains("href=\""+filename+"\"") || !rendered.Contains("Help &amp; text") || rendered.Contains("example.invalid") || rendered.Contains("<script"))
                    throw new InvalidOperationException("Documentation isolation");
            }
        }finally{docs.Delete(true);}
        var body=new byte[32];
        "\0TUNUINO\x01\x01\x01\0\x07"u8.CopyTo(body);
        body[14]=2; body[15]=3; body[20]=42;
        var packet=ProteusUsb.Frame(body);
        var board=ProteusUsb.Decode(packet);
        if(board?.Firmware!="0.2.3" || FrameworkApi.ToHexString(ProteusUsb.Frame("TUNUINO?"u8))!="000854554E55494E4F3F5D9D0668"
            || ProteusUsb.Matches("VID_0483&PID_DF11") || !ProteusUsb.Matches("VID_CAFE&PID_4001&MI_00"))
            throw new InvalidOperationException("USB protocol mismatch");
        packet[10]^=1;
        if(ProteusUsb.Decode(packet)!=null || ProteusUsb.Decode(packet.AsSpan(0,30))!=null)
            throw new InvalidOperationException("Corrupt frame accepted");
        for(int i=0;i<13;i++){
            body[i]^=1;
            if(ProteusUsb.Decode(ProteusUsb.Frame(body))!=null) throw new InvalidOperationException("Wrong ECU");
            body[i]^=1;
        }
        CheckTransfer();
        var oilTest=new StartWindow.OilSettings {Kpa=[100,200,300,400,500]};
        var oilSim=new StartWindow.OilBench(oilTest);
        if(oilSim.Sample(10,1500,50)!=0 || oilTest.Minimum(1500)!=150 || oilTest.Minimum(9000)!=500)
            throw new InvalidOperationException("Oil pressure interpolation");
        oilTest.Enabled=true;
        if(oilSim.Sample(4,1500,100)!=0 || oilSim.Sample(5,1500,100)!=0 || oilSim.Sample(6,1500,100)!=46 ||
            oilSim.Sample(7,1500,150)!=0) throw new InvalidOperationException("Oil pressure recovery");
        oilTest.Latch=true;
        if(oilSim.Sample(8,1500,100)!=0 || oilSim.Sample(9,1500,null)!=0 || oilSim.Sample(10,1500,100)!=0 ||
            oilSim.Sample(11,1500,100)!=46 || oilSim.Sample(12,1500,200)!=46) throw new InvalidOperationException("Oil latch");
        oilSim.Restart();
        if(oilSim.Sample(13,1500,200)!=0) throw new InvalidOperationException("Oil restart");
        var advancedBench=new StartWindow.AdvancedModel();
        advancedBench.Main[0]=advancedBench.Main[1]=advancedBench.Main[3]=1;
        advancedBench.Main[7]=2;
        advancedBench.Main[8]=0.2m;
        var probe=advancedBench.Channels[0];
        probe[4]=0.1m;
        probe[5]=1;
        decimal?[] readings=[103,3000,70,180,null,null,null,null,null];
        var first=advancedBench.Step(readings,5,false,true,0.1m,true);
        if(first.Level!=1 || !first.Light1 || !first.Cel || first.Cut) throw new InvalidOperationException("First warning");
        readings[0]=105;
        if(advancedBench.Step(readings,5,false,true,0.2m,false).Cut ||
            !advancedBench.Step(readings,5,false,true,0.1m,false).Cut ||
            advancedBench.Step(readings,5,false,false,1,false).Cut) throw new InvalidOperationException("Cut gating");
        probe[0]=8; probe[1]=7;
        if(advancedBench.Step(readings,5,false,true,1,true).Level!=0) throw new InvalidOperationException("Missing EGT");
        readings[8]=110;
        advancedBench.Main[6]=181;
        if(advancedBench.Step(readings,5,false,true,1,true).Level!=0) throw new InvalidOperationException("Load");
        readings[3]=190;
        if(advancedBench.Step(readings,5,true,true,1,true).Level!=0 || advancedBench.Step(readings,5,false,true,1,true).Level!=2)
            throw new InvalidOperationException("Launch");
        if(ProteusUsb.Validate(File.ReadAllBytes("Firmware/Tunuino-Proteus-0.1.2.firmware")).Version!="0.1.2") throw new InvalidDataException();
        var image=ProteusUsb.Validate(File.ReadAllBytes("Firmware/Tunuino-Proteus-0.1.3.firmware"));
        // TNINFO01 reply from the 0.1.3 ARM parser with a synthetic UID.
        var fixture=FrameworkApi.FromHexString("0020544e494e464f3031bffdcbd90100030000000000000102030405060708090a0b541e4899");
        var testBoard=new ProteusUsb.Identity("0.1.3","000102030405060708090A0B");
        var details=ProteusUsb.DecodeDetails(fixture,testBoard);
        if(image.Version!=testBoard.Firmware || details.Checksum!=BitConverter.ToUInt32(image.Bytes,20)
            || details.Loader!=1 || details.Keys!=0 || details.Features!=3) throw new InvalidDataException();
        try { ProteusUsb.DecodeDetails(fixture,board); throw new InvalidOperationException(); } catch(IOException) {}
        fixture[11]^=1;
        try { ProteusUsb.DecodeDetails(fixture,testBoard); throw new InvalidOperationException(); } catch(IOException) {}
        if(ProteusUsb.Validate(File.ReadAllBytes("Firmware/Tunuino-Proteus-0.1.4.firmware")).Version!="0.1.4")
            throw new InvalidDataException();
        var note=new ProteusUsb.Note(7,"Motor ä / afinação\r\n123");
        var lockBody=ProteusUsb.NoteRequest(testBoard,null);
        "TNPOLI01"u8.CopyTo(lockBody);
        bool NeedsUnlock()=>ProteusUsb.RequiresUnlock(ProteusUsb.DecodePolicy(testBoard,ProteusUsb.Frame(lockBody)));
        if(NeedsUnlock())throw new InvalidDataException("Inactive ECU policy blocked TDC / live data");
        lockBody[24]=1; lockBody[25]=4;
        if(!NeedsUnlock())throw new InvalidDataException("Locked ECU");
        lockBody[234]=1;
        if(NeedsUnlock())throw new InvalidDataException("Authenticated ECU");
        lockBody[234]=0;
        if(ProteusUsb.DecodePolicy(testBoard,ProteusUsb.Frame(lockBody)) is not {Active:true,Open:false,Mask:4}) throw new InvalidOperationException();
        lockBody[25]=8;
        try { ProteusUsb.DecodePolicy(testBoard,ProteusUsb.Frame(lockBody)); throw new InvalidOperationException(); } catch(InvalidDataException) {}
        var request=ProteusUsb.NoteRequest(testBoard,note);
        if(!request.AsSpan(0,8).SequenceEqual("TNWRITE1"u8) || request.Length!=2056 ||
           !ProteusUsb.NoteRequest(testBoard,null).AsSpan(0,8).SequenceEqual("TNREAD01"u8)) throw new InvalidOperationException();
        "TNNOTE01"u8.CopyTo(request);
        var reply=ProteusUsb.Frame(request);
        if(ProteusUsb.DecodeNote(testBoard,reply)!=note) throw new InvalidOperationException();
        try { ProteusUsb.DecodeNote(board,reply); throw new InvalidOperationException(); } catch(InvalidDataException) {}
        reply[100]^=1;
        try { ProteusUsb.DecodeNote(testBoard,reply); throw new InvalidOperationException(); } catch(InvalidDataException) {}
        try { ProteusUsb.NoteRequest(testBoard,new(1,new string('ä',1016))); throw new InvalidOperationException(); } catch(ArgumentException) {}
        using(var unopened=ProteusUsb.CreatePort("COM1"))
            if(!unopened.DtrEnable) throw new InvalidOperationException("Notes require CDC DTR");
        _=ProteusUsb.Ports();
        foreach (var code in new[] { "en", "pt", "de", "fr" })
        {
            var path=Path.Combine(directory,code+"-settings.xml");
            if(code=="pt")File.WriteAllText(Path.ChangeExtension(path,"oil-cut.json"),
                """{"Rpm":[1000,2000,4000,6000,8000],"Kpa":[0,0,0,0,0]}""");
            if(code=="de")File.WriteAllText(Path.ChangeExtension(path,"injection.json"),
                """{"inj3":0,"inj4":0,"inj5":0,"inj18":2,"inj19":3}""");
            using var form = new StartWindow(start, code,new Preferences(),path);
            static IEnumerable<Control> HelpIcons(Control parent){
                foreach(Control child in parent.Controls){
                    if(child is Label && child.Text=="?")yield return child;
                    foreach(var nested in HelpIcons(child))yield return nested;
                }
            }
            var helpIcons=HelpIcons(form).ToArray();
            var expectedTopics=((StartWindow.HelpTopic[])Enum.GetValues(typeof(StartWindow.HelpTopic))).Where(t=>!t.ToString().StartsWith("Problem",StringComparison.Ordinal)&&t!=StartWindow.HelpTopic.OpenBoost&&t!=StartWindow.HelpTopic.BoostPid&&t!=StartWindow.HelpTopic.BoostTargets&&t!=StartWindow.HelpTopic.AntiLag&&t!=StartWindow.HelpTopic.Launch&&t!=StartWindow.HelpTopic.RollingLaunch&&t!=StartWindow.HelpTopic.Shiftcut&&t!=StartWindow.HelpTopic.ThrottleBlip&&t!=StartWindow.HelpTopic.PowerManagement&&t!=StartWindow.HelpTopic.SpeedGear&&t!=StartWindow.HelpTopic.WheelSetup&&t!=StartWindow.HelpTopic.SensorSetup&&t!=StartWindow.HelpTopic.SpeedLimit&&t!=StartWindow.HelpTopic.DistanceCounters&&t!=StartWindow.HelpTopic.TractionSetup&&t!=StartWindow.HelpTopic.TargetSlip&&t!=StartWindow.HelpTopic.CanSettings&&t!=StartWindow.HelpTopic.ObdInput&&t!=StartWindow.HelpTopic.CanAnalyzer&&t!=StartWindow.HelpTopic.CanTest&&t!=StartWindow.HelpTopic.CanInput&&t!=StartWindow.HelpTopic.CanOutput&&t!=StartWindow.HelpTopic.SensorCalibration&&t!=StartWindow.HelpTopic.FilterCodes&&t!=StartWindow.HelpTopic.InternalOutputs&&t!=StartWindow.HelpTopic.MathChannels&&t!=StartWindow.HelpTopic.BitBuilder&&t!=StartWindow.HelpTopic.RateChange&&t!=StartWindow.HelpTopic.ScriptCode&&t!=StartWindow.HelpTopic.ScriptInputs&&t!=StartWindow.HelpTopic.ScriptOutputs&&t!=StartWindow.HelpTopic.ScriptValues&&t!=StartWindow.HelpTopic.UserTables&&t!=StartWindow.HelpTopic.PulseInputs&&t!=StartWindow.HelpTopic.AnalogInputs&&t!=StartWindow.HelpTopic.Alternator&&t!=StartWindow.HelpTopic.AntiLagSolenoid&&t!=StartWindow.HelpTopic.Bsd&&t!=StartWindow.HelpTopic.PowerHold&&t!=StartWindow.HelpTopic.PumpRelay&&t!=StartWindow.HelpTopic.PumpPwm&&t!=StartWindow.HelpTopic.StarterMotor&&t!=StartWindow.HelpTopic.LambdaRelay&&t!=StartWindow.HelpTopic.LinOutput&&t!=StartWindow.HelpTopic.PwmTest&&t!=StartWindow.HelpTopic.Speedometer&&t!=StartWindow.HelpTopic.SyncPulse&&t!=StartWindow.HelpTopic.TdcPulse&&t!=StartWindow.HelpTopic.BlipSolenoid&&t!=StartWindow.HelpTopic.WaterMeth&&t!=StartWindow.HelpTopic.NitrousPurge&&t!=StartWindow.HelpTopic.EcuErrors&&t!=StartWindow.HelpTopic.InjectionTest&&t!=StartWindow.HelpTopic.CylinderShutoff&&t!=StartWindow.HelpTopic.ExtraFuel&&t!=StartWindow.HelpTopic.ExtraIgnition).Select(t=>"topicHelp"+t).ToHashSet();
            if(!expectedTopics.SetEquals(helpIcons.Select(c=>c.Name)))
                throw new InvalidOperationException("Unmapped help topics: "+string.Join(",",helpIcons.Select(c=>c.Name).Distinct()));
            form.WindowState = FormWindowState.Normal;
            form.ClientSize = new Size(920, 480);
            form.Show();
            StartWindow.VerifyLive();form.CheckLiveUi();
            var viewport=form.Controls.Find("pageViewport",false).Single();
            void VerifyViewport(){
                if(viewport.Left<=0 || viewport.Top<=0 || viewport.Width<=0 || viewport.Height<=0)
                    throw new InvalidOperationException("Submenu outside workspace "+viewport.Bounds);
            }
            VerifyViewport();
            foreach(Control p in viewport.Controls)
                p.VisibleChanged+=(_,_)=>{if(p.Visible && !form.Disposing){
                    VerifyViewport();
                    if(p.Dock==DockStyle.Fill && p.Bounds!=viewport.ClientRectangle)
                        throw new InvalidOperationException("Submenu first frame "+p.Name+" "+p.Bounds+" expected "+viewport.ClientRectangle);
                }};
            if(code=="en"){
                var prepared=new Dictionary<string,long>();
                form.RecordPreparation=(name,ms)=>prepared.Add(name,ms);
                var warmTime=System.Diagnostics.Stopwatch.StartNew();
                for(int tick=1;tick<=24;tick++){
                    int index=StartWindow.StartupPage(tick);
                    if(index>=0)form.WarmTable(index);
                    int slack=tick*30-(int)warmTime.ElapsedMilliseconds;
                    if(tick>=18&&slack>3)form.PreparePages(Math.Min(16,slack));
                }
                form.RecordPreparation=null;
                form.ContinuePreparation();
                if(prepared.Count!=9)throw new InvalidOperationException("Missing startup editor");
                foreach(var entry in prepared)File.AppendAllText(Path.Combine(directory,"navigation.txt"),$"Prepared editor {entry.Key} {entry.Value} ms\n");
                foreach(var name in new[]{"openBoostPage","powerPage","stagedPage"}){
                    var target=viewport.Controls.Find(name,true).Single();
                    if(target.Visible||!target.IsHandleCreated)throw new InvalidOperationException("Preparation "+name);
                }
                File.AppendAllText(Path.Combine(directory,"navigation.txt"),$"Prepared handles {form.PreparedHandles} USER {form.UserObjects}\n");
                File.AppendAllText(Path.Combine(directory,"navigation.txt"),$"Startup tables {warmTime.ElapsedMilliseconds} ms\n");
            }
            Application.DoEvents();
            var expected = code switch { "pt" => "Tipo de ECU", "de" => "ECU-Typ", _ => "ECU Type" };
            if (form.Ecu.AccessibleName != expected || form.Ecu.Items.Count != 1 ||
                form.Ecu.Items[0]?.ToString() != "Proteus F4" || form.Ecu.SelectedIndex != -1 ||
                form.SelectedProfile != null || form.Features.Enabled)
                throw new InvalidOperationException("Unexpected startup state for " + code);
            Capture(form, Path.Combine(directory, code + "-start.png"));
            form.DisplayUsb(new("connectedUsb",testBoard,details));
            string ValueOf(string k)=>form.Controls.Find(k+"Value",true).Single().Text;
            if(ValueOf("fwChecksum")!="CRC32  0xBFFDCBD9" || ValueOf("bootVersion")!="1" ||
               ValueOf("fwFeatures")=="—" || ValueOf("keysSet")=="—") throw new InvalidOperationException("Details");
            form.DisplayUsb(new("connectedUsb",board));
            if(new[]{"fwChecksum","bootVersion","fwFeatures","keysSet"}.Any(k=>ValueOf(k)!="—"))
                throw new InvalidOperationException("Stale details");
            if(form.Controls.Find("hardwareValue",true).Single().Text!="Proteus F427 v0.7" ||
                form.Controls.Find("serialValue",true).Single().Text!=board.Serial ||
                form.SelectedProfile!="proteus-f4" || form.Controls.Find("firmwareValue",true).Single().Text!="0.2.3")
                throw new InvalidOperationException("USB identification failed");
            form.DisplayUsb(new("offlineUsb"));
            if(new[]{"firmware","hardware","serial"}.Any(k=>form.Controls.Find(k+"Value",true).Single().Text!="—")) throw new InvalidOperationException("Stale USB state");
            form.Ecu.SelectedIndex = 0;
            Application.DoEvents();
            if (form.SelectedProfile != "proteus-f4" || !form.Features.Enabled || form.Features.SelectedIndex != 0)
                throw new InvalidOperationException("Profile selection failed");
            Capture(form, Path.Combine(directory, code + "-proteus.png"));
            var tree = form.Controls.Find("navigation",true).OfType<TreeView>().Single();
            void MeasureFirst(TreeNode node){
                var elapsed=System.Diagnostics.Stopwatch.StartNew();
                tree.SelectedNode=node;
                viewport.Update();
                Application.DoEvents();
                if(tree.SelectedNode!=node)throw new InvalidOperationException("Selection "+node.Text);
                if(code=="en")File.AppendAllText(Path.Combine(directory,"navigation.txt"),$"Painted submenu {node.Text} {elapsed.ElapsedMilliseconds} ms\n");
            }
            var firstVisits=new Dictionary<TreeNode,(string path,long ms)>();
            var unfinished=new List<string>();
            var displayed=new List<(string path,long ticks,int gen0,int gen2)>();
            var switching=System.Diagnostics.Stopwatch.StartNew();
            if(code=="en"){
                int start0=0,start2=0;
                tree.BeforeSelect+=(_,e)=>{
                    if(e.Cancel)return;
                    form.MonitorSwitch=true;
                    start0=GC.CollectionCount(0);start2=GC.CollectionCount(2);
                    switching.Restart();
                };
                tree.AfterSelect+=(_,e)=>{
                    long elapsed=switching.ElapsedMilliseconds;
                    if(e.Node!=null&&!firstVisits.ContainsKey(e.Node)){
                        var pathName=e.Node.FullPath;
                        firstVisits.Add(e.Node,(pathName,elapsed));
                        const uint updateNow=0x100,allChildren=0x80;
                        if(!RedrawWindow(viewport.Handle,IntPtr.Zero,IntPtr.Zero,updateNow|allChildren))
                            throw new InvalidOperationException("Viewport update "+pathName);
                        displayed.Add((pathName,switching.ElapsedTicks,GC.CollectionCount(0)-start0,GC.CollectionCount(2)-start2));
                        if(e.Node.Text is "EGT Correction" or "Fuel general" or "Lambda Sensors" or "Trigger/Home inputs (F11)" or "Extra Fuel table 2")
                            File.AppendAllText(Path.Combine(directory,"navigation.txt"),$"Phase {pathName} selection {elapsed} total {switching.ElapsedMilliseconds} ms prepared {form.PreparedHandles} USER {form.UserObjects}\n");
                        if(e.Node.Text=="Trigger oscilloscope (F10)")
                            File.AppendAllText(Path.Combine(directory,"navigation.txt"),$"Scope selection {elapsed} total {switching.ElapsedMilliseconds} ms\n");
                        if(e.Node==tree.Nodes[1].Nodes[0])
                            File.AppendAllText(Path.Combine(directory,"navigation.txt"),$"Engine normal selection {elapsed} total {switching.ElapsedMilliseconds} ms\n");
                        // Outside the timing interval. Inspect only visible native windows.
                        bool Pending(Control c){
                            if(!c.IsHandleCreated||!c.Visible)return false;
                            if(GetUpdateRect(c.Handle,IntPtr.Zero,false))return true;
                            if(c.HasChildren)foreach(Control child in c.Controls)if(Pending(child))return true;
                            return false;
                        }
                        if(Pending(viewport)||!viewport.Controls.Cast<Control>().Any(p=>p.Visible&&p.Bounds.Contains(viewport.ClientRectangle)))
                            unfinished.Add(pathName);
                    }
                    form.MonitorSwitch=false;
                };
            }
            tree.Nodes[1].Expand();
            tree.SelectedNode = tree.Nodes[1].Nodes[0];
            Application.DoEvents();
            bool ShownField(string id)=>form.Controls.Find(id,true).SingleOrDefault()?.Visible==true;
            void ExpandChannels(params string[] names){
                foreach(var name in names){
                    var box=(StartWindow.ChannelSelector)Find(name);
                    var current=box.Text;box.LoadChoices();
                    if(box.Text!=current)throw new InvalidOperationException("Channel changed on focus "+name);
                }
            }
            Control Find(string name)=>form.Controls.Find(name,true).SingleOrDefault()??throw new InvalidOperationException("Missing control "+name);
            if(!Find("count").Visible || Find("angle1").Visible || ((ComboBox)Find("fire1")).SelectedIndex!=2)
                throw new InvalidOperationException("Engine defaults");
            if(code=="en"){
                Capture(form,Path.Combine(directory,"engine.png"));
                var beforeOutputTest=tree.SelectedNode;
                tree.SelectedNode=tree.Nodes[13].Nodes[1];Application.DoEvents();
                var testMode=(ComboBox)Find("iotMode");
                if(Find("iotContinuous").Enabled||((CheckBox)Find("iotContinuous")).Checked||!Find("iotObserve").Visible||!Find("iotObserve").Enabled||testMode.Items.Count!=6||testMode.SelectedIndex!=0||((NumericUpDown)Find("iotPause")).Value!=2.2m||
                    ((NumericUpDown)Find("iotWidth")).Value!=.1m||((NumericUpDown)Find("iotDwell")).Value!=.1m||
                    HelpIcons(Find("injectionTestPage")).Count()!=4)throw new InvalidOperationException("Output test defaults");
                for(int modeIndex=0;modeIndex<6;modeIndex++){
                    testMode.SelectedIndex=modeIndex;Application.DoEvents();
                    if(Find("iotPause").Visible!=(modeIndex!=1)||Find("iotStart").Visible!=(modeIndex!=1)||Find("iotStart").Enabled||
                        !Find("iotWidth").Visible||!Find("iotDwell").Visible)throw new InvalidOperationException("Test sequence fields");
                    foreach(string testBank in new[]{"INJ","IGN"}){
                        if(Find("iotSelect"+testBank+"1").Visible!=(modeIndex==0)||Find("iotPulse"+testBank+"1").Visible!=(modeIndex==1)||
                            Find("iotPulse"+testBank+"1").Enabled)throw new InvalidOperationException("Test bank "+testBank);
                    }
                    if(modeIndex<2)Capture(form,Path.Combine(directory,$"output-test-{modeIndex}.png"));
                }
                tree.SelectedNode=tree.Nodes[13].Nodes[2];Application.DoEvents();
                var shutoffMode=(ComboBox)Find("shutoffMode");
                int shutoffCount=((ComboBox)Find("count")).SelectedIndex+1;
                if(shutoffCount<1||shutoffMode.SelectedIndex!=0||
                    !shutoffMode.Items.Cast<string>().SequenceEqual(new[]{"Fuel","Ignition","Fuel+Ignition"})||
                    HelpIcons(Find("cylinderShutoffPage")).Single().Name!="topicHelpCylinderShutoff"||
                    form.Controls.Find("shutoffCylinder"+(shutoffCount+1),true).Length!=0)
                    throw new InvalidOperationException("Cylinder shutoff settings");
                for(int choice=0;choice<3;choice++){
                    shutoffMode.SelectedIndex=choice;Application.DoEvents();
                    for(int cylinder=1;cylinder<=shutoffCount;cylinder++){
                        var hold=Find("shutoffCylinder"+cylinder);
                        if(!hold.Visible||hold.Enabled||hold.Text!="Hold to shut off")
                            throw new InvalidOperationException("Offline cylinder shutoff");
                    }
                    if(choice==0)Capture(form,Path.Combine(directory,"cylinder-shutoff.png"));
                }
                tree.SelectedNode=tree.Nodes[13].Nodes[3];Application.DoEvents();
                var resistances=(ReportGrid)Find("injectorResistanceResults");
                if(!resistances.Visible||!resistances.ReadOnly||resistances.Rows.Count!=17||resistances.Columns.Count!=2||
                    resistances.Headers[0]!="Output"||resistances.Headers[1]!="Resistance"||
                    Find("measureInjectors").Enabled||!Find("measureInjectors").Visible)
                    throw new InvalidOperationException("Offline injector resistance");
                for(int ir=0;ir<16;ir++)
                    if(resistances[ir+1,0].Value?.ToString()!=$"INJ {ir+1}"||resistances[ir+1,1].Value!=null)
                        throw new InvalidOperationException("Unexpected injector reading");
                Capture(form,Path.Combine(directory,"injector-resistance.png"));
                var f9Event=new KeyEventArgs(Keys.F9);
                typeof(Control).GetMethod("OnKeyDown",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!
                    .Invoke(form,[f9Event]);
                Application.DoEvents();
                var plot=(StartWindow.TriggerPlot)Find("triggerPlot");
                var logModes=(ComboBox)Find("triggerLogMode");
                if(!f9Event.Handled||tree.SelectedNode!=tree.Nodes[13].Nodes[4]||!plot.Visible||plot.Count!=0||
                    logModes.SelectedIndex!=0||logModes.Items.Count!=6||Find("triggerStart").Enabled||Find("triggerStop").Enabled||
                    Find("triggerSave").Enabled||!Find("triggerOpen").Enabled)throw new InvalidOperationException("Trigger logger F9");
                var logRows=Enumerable.Range(1,1024).Select(n=>n%10==0?"300\t1":"100\t0").ToArray();
                plot.LoadSamples(logRows);
                if(plot.Offset!=924||!plot.Lines().SequenceEqual(logRows))throw new InvalidOperationException("Trigger log round trip");
                var logPosition=(TrackBar)Find("triggerPosition");
                if(!Find("triggerSave").Enabled||logPosition.Value!=924)throw new InvalidOperationException("Trigger log navigation");
                logPosition.Value=8;
                if(plot.Offset!=8)throw new InvalidOperationException("Trigger slider");
                try{plot.LoadSamples(["bad"]);throw new InvalidOperationException("Invalid trigger log accepted");}catch(InvalidDataException){}
                if(plot.Count!=1024)throw new InvalidOperationException("Lost trigger samples");
                ((Button)Find("triggerClear")).PerformClick();
                if(plot.Count!=0||plot.Offset!=0)throw new InvalidOperationException("Clear trigger log");
                Capture(form,Path.Combine(directory,"trigger-logger.png"));
                var f10Event=new KeyEventArgs(Keys.F10);
                typeof(Control).GetMethod("OnKeyDown",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!
                    .Invoke(form,[f10Event]);
                Application.DoEvents();
                var scope=(StartWindow.ScopeDisplay)Find("scopePlot");
                var scopeSource=(ComboBox)Find("scopeSource");
                if(HelpIcons(Find("scopePage")).Count()!=4||!f10Event.Handled||tree.SelectedNode!=tree.Nodes[13].Nodes[5]||!scope.Visible||plot.Visible||
                    Find("scopeStart").Enabled||Find("scopeTime").Text!="100 ms"||Find("scopeMode").Text!="Single"||
                    scopeSource.Text!="Direct"||scopeSource.Items.Count!=4||((ComboBox)Find("scopeTime")).Items.Count!=9||
                    ((ComboBox)Find("scopeMode")).Items.Count!=2||scope.ContextMenuStrip?.Items[0].Text!="Save as image...")
                    throw new InvalidOperationException("Scope F10");
                Capture(form,Path.Combine(directory,"trigger-scope.png"));
                for(int src=0;src<4;src++){
                    scopeSource.SelectedIndex=src;Application.DoEvents();
                    if(Find("scopeCylinder").Visible!=(src==3)||((ComboBox)Find("scopeCylinder")).Items.Count!=12)
                        throw new InvalidOperationException("Scope cylinder");
                }
                if(code=="en"){
                    var signal=Enumerable.Range(0,1024).Select(i=>(float)Math.Sin(i*.1)).ToArray();
                    var scopeTimes=new List<double>();
                    for(int frame=0;frame<50;frame++){
                        signal[0]=frame%2;
                        var duration=System.Diagnostics.Stopwatch.StartNew();
                        scope.AddFrame(signal,signal);
                        scope.Update();
                        scopeTimes.Add(duration.Elapsed.TotalMilliseconds);
                    }
                    ReportReaction(directory,"Scope1024",scopeTimes);
                    scope.ClearFrames();
                }
                scope.AddFrame([0,1,0],[1,0,1]);scope.AddFrame([1,0,1],[0,1,0]);
                var hist=(TrackBar)Find("scopeHistory");
                if(hist.Value!=1)throw new InvalidOperationException("Scope history");
                hist.Value=0;
                foreach(string id in new[]{"scopeCH1","scopeMerge","scopeZoom"})((Button)Find(id)).PerformClick();
                if(scope.Channels[0]||!scope.Combined)throw new InvalidOperationException("Scope controls");
                using(var bitmap=scope.Snapshot())
                using(var png=new MemoryStream())bitmap.Save(png,System.Drawing.Imaging.ImageFormat.Png);
                ((Button)Find("scopeClear")).PerformClick();
                if(scope.Frames!=0||hist.Maximum!=0)throw new InvalidOperationException("Scope clear");
                var firstTableWatch=System.Diagnostics.Stopwatch.StartNew();
                var f5Event=new KeyEventArgs(Keys.F5);
                typeof(Control).GetMethod("OnKeyDown",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(form,[f5Event]);
                Application.DoEvents();
                firstTableWatch.Stop();
                if(scope.IsDisposed||scope.Visible||scope.Frames!=0||scope.Combined||scope.Channels.Any(on=>!on))
                    throw new InvalidOperationException("Scope reset after navigation");
                var veGrid=Find("fuelVEGrid");
                var veCells=veGrid.Controls.OfType<NumericUpDown>().Where(n=>n.Name.StartsWith("fuelVEValue")).ToArray();
                File.AppendAllText(Path.Combine(directory,"navigation.txt"),$"First F5 {firstTableWatch.ElapsedMilliseconds} ms, {veCells.Length} cells, {veCells.Count(n=>n.IsHandleCreated)} native data fields\n");
                if(veGrid.Controls.OfType<SourceGrid.GridVirtual>().Single().GetCell(0,0)==null)throw new InvalidOperationException("VE SourceGrid");
                if(veCells.Length<36||veCells.Any(n=>n.IsHandleCreated))throw new InvalidOperationException("VE virtualization");
                if(!f5Event.Handled||!Find("fuelVEGrid").Visible||((NumericUpDown)Find("fuelVEValue160")).Value!=28||((NumericUpDown)Find("fuelVEY10")).Value!=199.9m||form.Controls.Find("fuelBank2Value",true).Length!=0)throw new InvalidOperationException("F5 VE defaults");
                Capture(form,Path.Combine(directory,"fuel-ve.png"));
                var firstVe=(NumericUpDown)Find("fuelVEValue0");
                var originalVe=firstVe.Value;
                foreach(var name in new[]{"fuelVEY10","fuelVEY0"}){
                    var point=Find(name);
                    if(!StartWindow.MatrixCanvas.Displayed(point)||point.IsHandleCreated)throw new InvalidOperationException("Virtual VE axis "+name);
                    StartWindow.MatrixCanvas.FocusCell(point);
                    if(!veGrid.Controls.OfType<StartWindow.MatrixCanvas>().Any(b=>b.Controls.OfType<NumericUpDown>().Any(n=>n.Visible&&n.Tag==point)))
                        throw new InvalidOperationException("Axis selection "+name);
                    tree.Focus();Application.DoEvents();
                }
                ((StartWindow.MatrixCanvas)veGrid).ActivatePoint(firstVe.Location,MouseButtons.Left);
                Application.DoEvents();
                var liveEditor=veGrid.Controls.OfType<NumericUpDown>().Single(n=>n.Tag==firstVe);
                if(!liveEditor.Visible || liveEditor.Value!=originalVe)throw new InvalidOperationException("Shared editor");
                liveEditor.Value+=liveEditor.Increment;
                if(firstVe.Value!=liveEditor.Value)throw new InvalidOperationException("VE edit");
                liveEditor.Value=originalVe;
                if(code=="en")CheckLiveReaction(directory,form,veGrid,liveEditor,firstVe);
                tree.Focus();Application.DoEvents();
                ((Button)Find("fuelVEView1")).PerformClick();Application.DoEvents();
                if(Find("fuelVEGrid").Visible||!Find("fuelVEGraph").Visible)throw new InvalidOperationException("VE surface");
                ((Button)Find("fuelVEView2")).PerformClick();Application.DoEvents();
                if(!Find("fuelVEGrid").Visible||!Find("fuelVEGraph").Visible)throw new InvalidOperationException("VE combined");
                ((Button)Find("fuelVEView0")).PerformClick();
                tree.SelectedNode=tree.Nodes[3].Nodes[0];Application.DoEvents();SelectSetting("inj2",1);
                tree.SelectedNode=tree.Nodes[14].Nodes[0];Application.DoEvents();
                if(((NumericUpDown)Find("fuelBank2Value")).Value!=50)throw new InvalidOperationException("Dual VE");
                tree.SelectedNode=tree.Nodes[3].Nodes[0];SelectSetting("inj2",0);tree.Nodes[14].Collapse();
                void CheckTuningKey(Keys shortcut){
                    var press=new KeyEventArgs(shortcut);
                    typeof(Control).GetMethod("OnKeyDown",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(form,[press]);
                    Application.DoEvents();
                    if(!press.Handled)throw new InvalidOperationException(shortcut.ToString());
                }
                CheckTuningKey(Keys.F7);
                if(!Find("igMainGrid").Visible||((NumericUpDown)Find("igMainValue164")).Value!=38||
                   ((NumericUpDown)Find("igMainY10")).Value!=219.9m||((NumericUpDown)Find("igMainX0")).Value!=800||
                   ((NumericUpDown)Find("igMainValue68")).Value!=22.1m)throw new InvalidOperationException("Ignition defaults");
                Capture(form,Path.Combine(directory,"ignition-angle.png"));
                foreach(int view in new[]{1,2,0}){
                    ((Button)Find("igMainView"+view)).PerformClick();Application.DoEvents();
                    if(Find("igMainGrid").Visible!=(view!=1)||Find("igMainGraph").Visible!=(view!=0))throw new InvalidOperationException("Ignition view");
                }
                CheckTuningKey(Keys.F5);
                if(!Find("fuelVEGrid").Visible||Find("igMainGrid").Visible)throw new InvalidOperationException("F7 to F5");
                CheckTuningKey(Keys.F7);
                if(!Find("igMainGrid").Visible||Find("fuelVEGrid").Visible)throw new InvalidOperationException("F5 to F7");
                tree.Nodes[14].Collapse();
                CheckTuningKey(Keys.F6);
                if(tree.SelectedNode?.Index!=1||!Find("lambdaMainGrid").Visible||Find("lambdaMinValue").Visible||Find("lambdaMaxValue").Visible||
                   ((NumericUpDown)Find("lambdaMainY11")).Value!=239.9m||((NumericUpDown)Find("lambdaMainX14")).Value!=7500)
                    throw new InvalidOperationException("F6 axes and limits");
                decimal[] expectedLambda=[.840m,.840m,.840m,.840m,.850m,.880m,.900m,.960m,.980m,.980m,.980m,.980m];
                for(int li=0;li<180;li++){
                    var n=(NumericUpDown)Find("lambdaMainValue"+li);
                    if(n.Value!=expectedLambda[li/15]||n.DecimalPlaces!=3||n.ContextMenuStrip==null)throw new InvalidOperationException("Lambda target "+li);
                }
                foreach(int view in new[]{1,2,0}){
                    ((Button)Find("lambdaMainView"+view)).PerformClick();Application.DoEvents();
                    if(Find("lambdaMainGrid").Visible!=(view!=1)||Find("lambdaMainGraph").Visible!=(view!=0))throw new InvalidOperationException("Lambda view");
                }
                SelectSetting("lambdaTargetLimits",1);Application.DoEvents();
                if(!Find("lambdaMinValue").Visible||!Find("lambdaMaxValue").Visible||
                    ((NumericUpDown)Find("lambdaMinValue")).Value!=.8m||((NumericUpDown)Find("lambdaMaxValue")).Value!=1.2m)
                    throw new InvalidOperationException("Lambda limits");
                Capture(form,Path.Combine(directory,"lambda-target.png"));
                ((NumericUpDown)Find("lambdaMinValue")).Value=.812m;
                int previousHits=form.NavigationHits;
                var navWatch=System.Diagnostics.Stopwatch.StartNew();
                for(int pass=0;pass<4;pass++){
                    CheckTuningKey(Keys.F5);CheckTuningKey(Keys.F6);
                }
                navWatch.Stop();
                int reused=form.NavigationHits-previousHits;
                File.AppendAllText(Path.Combine(directory,"navigation.txt"),$"{code} F5/F6: {navWatch.ElapsedMilliseconds} ms, {reused}/8 reused\n");
                if(reused!=8)throw new InvalidOperationException("No table reuse");
                if(!Find("lambdaMinValue").Visible||((NumericUpDown)Find("lambdaMinValue")).Value!=.812m)throw new InvalidOperationException("Lambda persistence");
                ((NumericUpDown)Find("lambdaMinValue")).Value=.8m;
                SelectSetting("lambdaTargetLimits",0);
                foreach(var (group,index,label) in new[]{(2,0,"Rev limit"),(2,1,"Boost cut"),(2,6,"Oil pressure"),(3,1,"Start warmup"),(3,0,"Fuel general")}){
                    var targetPage=tree.Nodes[group].Nodes[index];
                    var timing=System.Diagnostics.Stopwatch.StartNew();
                    tree.SelectedNode=targetPage; Application.DoEvents();
                    long firstElapsed=timing.ElapsedMilliseconds;
                    CheckTuningKey(Keys.F6);
                    timing.Restart();
                    tree.SelectedNode=targetPage; Application.DoEvents();
                    if(tree.SelectedNode!=targetPage)throw new InvalidOperationException("Navigation "+label);
                    File.AppendAllText(Path.Combine(directory,"navigation.txt"),$"{label}: {firstElapsed} ms then {timing.ElapsedMilliseconds} ms\n");
                }
                CheckTuningKey(Keys.F6);
                tree.Nodes[14].Collapse();
                var efGroup=tree.Nodes[14].Nodes[3];
                if(efGroup.Nodes.Count!=9)throw new InvalidOperationException("Extra fuel group");
                efGroup.Expand();
                for(int ef=1;ef<=9;ef++){
                    tree.SelectedNode=efGroup.Nodes[ef-1];Application.DoEvents();
                    string efKey="extraFuel"+ef;
                    var efMode=(ComboBox)Find(efKey+"Mode");
                    if(!efMode.Visible||efMode.Items.Count!=(ef==1?12:ef<=3?10:5)||efMode.SelectedIndex!=0)throw new InvalidOperationException("Extra fuel modes "+ef);
                    if(ef<=3){
                        int efCount=ef==1?80:ef==2?121:16;
                        if(((NumericUpDown)Find(efKey+"Value"+(efCount-1))).Value!=0||Find(efKey+"Value0").ContextMenuStrip==null)throw new InvalidOperationException("Extra fuel cells");
                        if(ef==3&&((NumericUpDown)Find(efKey+"Y3")).Value!=8000)throw new InvalidOperationException("Extra RPM axis");
                        foreach(int view in new[]{1,2,0}){
                            ((Button)Find(efKey+"View"+view)).PerformClick();Application.DoEvents();
                            if(Find(efKey+"Grid").Visible!=(view!=1)||Find(efKey+"Graph").Visible!=(view!=0))throw new InvalidOperationException("Extra fuel view");
                        }
                        var efBlend=efKey+(ef==1?"BlendValue5":"BlendValue");
                        for(int modeIndex=0;modeIndex<efMode.Items.Count;modeIndex++){
                            efMode.SelectedIndex=modeIndex;Application.DoEvents();
                            if(modeIndex<3){
                                if(form.Controls.Find(efBlend,true).Length!=0)throw new InvalidOperationException("Premature blend table");
                            }else if(StartWindow.MatrixCanvas.Displayed(Find(efBlend))!=(modeIndex is 3 or 7 or 9))throw new InvalidOperationException("Extra blending "+ef);
                        }
                        efMode.SelectedIndex=3;
                        if(ef==1){
                            if(((NumericUpDown)Find(efKey+"BlendValue1")).Value!=25.7m)throw new InvalidOperationException("Ethanol curve");
                            Capture(form,Path.Combine(directory,"extra-fuel.png"));
                            ((NumericUpDown)Find(efKey+"Value0")).Value=-2.5m;
                            Find(efKey+"Description").Text="Test";
                        }else efMode.SelectedIndex=0;
                    }else if(!Find(efKey+"Value").Visible||Find(efKey+"Value").ContextMenuStrip==null)throw new InvalidOperationException("Extra scalar");
                }
                tree.SelectedNode=efGroup.Nodes[0];Application.DoEvents();
                if(((NumericUpDown)Find("extraFuel1Value0")).Value!=-2.5m||Find("extraFuel1Description").Text!="Test"||!StartWindow.MatrixCanvas.Displayed(Find("extraFuel1BlendValue0")))throw new InvalidOperationException("Extra fuel persistence");
                ((NumericUpDown)Find("extraFuel1Value0")).Value=0;
                Find("extraFuel1Description").Text="";
                SelectSetting("extraFuel1Mode",0);
                efGroup.Collapse();tree.Nodes[14].Collapse();
                var eiGroup=tree.Nodes[14].Nodes[4];
                if(eiGroup.Nodes.Count!=6)throw new InvalidOperationException("Extra ignition group");
                eiGroup.Expand();
                for(int ei=1;ei<=6;ei++){
                    tree.SelectedNode=eiGroup.Nodes[ei-1];Application.DoEvents();
                    string eiKey="extraIgnition"+ei;
                    var eiMode=(ComboBox)Find(eiKey+"Mode");
                    if(!eiMode.Visible||eiMode.Items.Count!=(ei<=3?5:2)||eiMode.SelectedIndex!=0)throw new InvalidOperationException("Extra ignition modes "+ei);
                    if(ei<=3){
                        int eiCount=ei==1?30:20;
                        if(((NumericUpDown)Find(eiKey+"Value"+(eiCount-1))).Value!=0||Find(eiKey+"Value0").ContextMenuStrip==null)throw new InvalidOperationException("Extra ignition cells");
                        if(ei==3&&((NumericUpDown)Find(eiKey+"Y3")).Value!=699.8m)throw new InvalidOperationException("Extra MAP axis");
                        foreach(int view in new[]{1,2,0}){
                            ((Button)Find(eiKey+"View"+view)).PerformClick();Application.DoEvents();
                            if(Find(eiKey+"Grid").Visible!=(view!=1)||Find(eiKey+"Graph").Visible!=(view!=0))throw new InvalidOperationException("Extra ignition view");
                        }
                        var eiBlend=eiKey+(ei<=2?"BlendValue5":"BlendValue");
                        for(int modeIndex=0;modeIndex<eiMode.Items.Count;modeIndex++){
                            eiMode.SelectedIndex=modeIndex;Application.DoEvents();
                            if(modeIndex<3){
                                if(form.Controls.Find(eiBlend,true).Length!=0)throw new InvalidOperationException("Premature blend table");
                            }else if(StartWindow.MatrixCanvas.Displayed(Find(eiBlend))!=(modeIndex is 3 or 4))throw new InvalidOperationException("Extra blending "+ei);
                        }
                        eiMode.SelectedIndex=3;
                        if(ei==1){
                            if(((NumericUpDown)Find(eiKey+"BlendValue1")).Value!=25.7m)throw new InvalidOperationException("Ethanol curve");
                            for(int rampIndex=0;rampIndex<4;rampIndex++){
                                SelectSetting(eiKey+"Ramp",rampIndex);Application.DoEvents();
                                if(Find(eiKey+"PositiveValue").Visible!=(rampIndex is 1 or 3)||Find(eiKey+"NegativeValue").Visible!=(rampIndex is 2 or 3))throw new InvalidOperationException("Ignition ramp visibility");
                            }
                            if(((NumericUpDown)Find(eiKey+"NegativeValue")).Value!=100||((NumericUpDown)Find(eiKey+"PositiveValue")).Value!=100)throw new InvalidOperationException("Ramp defaults");
                            Capture(form,Path.Combine(directory,"extra-ignition.png"));
                            ((NumericUpDown)Find(eiKey+"Value0")).Value=-2.5m;
                            Find(eiKey+"Description").Text="Test";
                        }else eiMode.SelectedIndex=0;
                    }else if(!Find(eiKey+"Value").Visible||Find(eiKey+"Value").ContextMenuStrip==null)throw new InvalidOperationException("Extra scalar");
                }
                tree.SelectedNode=eiGroup.Nodes[0];Application.DoEvents();
                if(((NumericUpDown)Find("extraIgnition1Value0")).Value!=-2.5m||Find("extraIgnition1Description").Text!="Test"||!StartWindow.MatrixCanvas.Displayed(Find("extraIgnition1BlendValue0")))throw new InvalidOperationException("Extra ignition persistence");
                ((NumericUpDown)Find("extraIgnition1Value0")).Value=0;
                Find("extraIgnition1Description").Text="";
                SelectSetting("extraIgnition1Mode",0);SelectSetting("extraIgnition1Ramp",0);
                eiGroup.Collapse();tree.Nodes[14].Collapse();
                tree.SelectedNode=beforeOutputTest;Application.DoEvents();
                tree.SelectedNode=tree.Nodes[13].Nodes[5];Application.DoEvents();
                if(Find("scopePlot")!=scope||!scope.Visible||scope.Frames!=0||hist.Maximum!=0||
                    scope.Combined||scope.Channels.Any(on=>!on))
                    throw new InvalidOperationException("Scope reentry");
                tree.SelectedNode=beforeOutputTest;Application.DoEvents();
                tree.Nodes[13].Collapse();
            }
            ((ComboBox)Find("count")).SelectedIndex=5;
            ((ComboBox)Find("angleMode")).SelectedIndex=1;
            ((ComboBox)Find("fire0")).SelectedIndex=4;
            if(((ComboBox)Find("fire4")).SelectedIndex!=0 || !Find("angle5").Visible || Find("angle6").Visible ||
                StartWindow.CubicCm(1)!=16 || StartWindow.ValidAngles([0,20,20],720) ||
                !StartWindow.ValidAngles([0,120,240],360)) throw new InvalidOperationException("Engine edit");
            tree.SelectedNode = tree.Nodes[1].Nodes[1];
            if(!Find("select").Visible || Find("download").Enabled || Find("conditions").Visible ||
                Find("channels").Text!="6") throw new InvalidOperationException("Logging defaults");
            ((ComboBox)Find("enableLog")).SelectedIndex=1;
            if(code=="en") {
                form.ClientSize=new Size(1000,760);
                Application.DoEvents();
                Capture(form,Path.Combine(directory,"logging.png"));
            }
            ((ComboBox)Find("startLog")).SelectedIndex=4;
            if(!Find("aboveRPM").Visible || !Find("aboveMap").Visible || !Find("delay").Visible)
                throw new InvalidOperationException("Logging conditions");
            ((ComboBox)Find("startLog")).SelectedIndex=0;
            if(Find("conditions").Visible) throw new InvalidOperationException("Conditions still visible");
            tree.SelectedNode = tree.Nodes[1].Nodes[2];
            var wireless = Find("wirelessPage");
            static IEnumerable<Control> Fields(Control parent) =>
                parent.Controls.Cast<Control>().SelectMany(c => c is ComboBox or TextBox ? new[]{c} : Fields(c));
            var radios = Fields(wireless).ToArray();
            if(!wireless.Visible || radios.Length != 30 || Find("generate").Enabled || !Find("btFunction12").Visible || radios.Any(c => c.Enabled)
                || radios.OfType<ComboBox>().Any(c=>c.SelectedIndex!=0)
                || new[]{"ssid","wifiPassword","pin"}.Any(key=>Find(key).Text.Length!=0)
                || !((TextBox)Find("pin")).UseSystemPasswordChar || !((TextBox)Find("wifiPassword")).UseSystemPasswordChar)
                throw new InvalidOperationException("Wireless controls must stay disabled on Proteus F4");
            if(code=="en") { form.ClientSize=new Size(1096,760); Application.DoEvents(); Capture(form,Path.Combine(directory,"wireless.png")); }
            tree.SelectedNode = tree.Nodes[1].Nodes[3];
            var dev=(ComboBox)Find("showDev");
            if(!Find("manualPage").Visible || !Find("test8").Visible ||
                new[]{"ecuManualAction","bootUpdateAction","slaveUpdateAction","slaveBootAction","showMemoryAction"}
                .Any(key=>Find(key).Enabled) || Enumerable.Range(1,8).Any(i=>Find("test"+i).Enabled))
                throw new InvalidOperationException("Firmware operations must be offline");
            foreach(var version in new[]{"0.1.2","BOOT","0.1.0","0.2.3"})
            {
                form.DisplayUsb(new("connectedUsb",new(version,board.Serial)));
                if(Find("ecuManualAction").Enabled!=(version is "0.1.2" or "BOOT") || Find("bootUpdateAction").Enabled)
                    throw new InvalidOperationException("Firmware eligibility");
            }
            form.DisplayUsb(new("offlineUsb"));
            if(code=="en") {
                form.ClientSize = new Size(960,900);
                Application.DoEvents();
                Capture(form,Path.Combine(directory,"manual.png"));
            }
            dev.SelectedIndex=0;
            if(Find("test1").Visible || !Find("fwInfo").Visible) throw new InvalidOperationException("Development settings");
            dev.SelectedIndex=1;
            if(!Find("test8").Visible) throw new InvalidOperationException("Development settings hidden");
            tree.SelectedNode = tree.Nodes[1].Nodes[4];
            if(!Find("notesPage").Visible || !((TextBox)Find("notesText")).ReadOnly) throw new InvalidOperationException("Notes offline");
            form.DisplayUsb(new("connectedUsb",testBoard,details));
            if(!((TextBox)Find("notesText")).ReadOnly) throw new InvalidOperationException("Old firmware");
            form.DisplayUsb(new("offlineUsb"));
            if(code=="en") Capture(form,Path.Combine(directory,"notes.png"));
            tree.SelectedNode = tree.Nodes[1].Nodes[5];
            if(!Find("settingsPage").Visible || Find("starterKey").Enabled || Find("wifiScan").Enabled)
                throw new InvalidOperationException("Settings availability");
            form.ClientSize=new Size(1100,700);
            Application.DoEvents();
            Capture(form,Path.Combine(directory,code+"-settings.png"));
            var pressure=(NumericUpDown)Find("aboveMap");
            pressure.Value=100;
            void SelectSetting(string name,int index)=>((ComboBox)Find(name)).SelectedIndex=index;
            SelectSetting("pressureUnit",1);
            SelectSetting("volumeUnit",1);
            SelectSetting("pollSpeed",1);
            SelectSetting("tableSize",1);
            SelectSetting("uiLanguage",2);
            if(pressure.Value!=1 || ((NumericUpDown)Find("cc")).Value!=122.047m ||
               form.Usb.PollInterval!=5000 || Preferences.Load(path).Locale("de")!="pt") throw new InvalidOperationException("Settings units");
            SelectSetting("volumeUnit",0);
            SelectSetting("pressureUnit",0);
            if(pressure.Value!=100 || ((NumericUpDown)Find("cc")).Value!=2000) throw new InvalidOperationException("Units changed actual values");
            var exported=Path.Combine(directory,"export.xml");
            Preferences.Load(path).Save(exported);
            if(Preferences.Load(exported).RowHeight!=34) throw new InvalidOperationException("Export");
            File.WriteAllText(exported,"<invalid/>");
            try { Preferences.Load(exported); throw new InvalidOperationException("Invalid import"); } catch(InvalidDataException) {}
            tree.SelectedNode=tree.Nodes[1].Nodes[7];
            if(!Find("ecuLockPage").Visible || Find("pwNew").Enabled) throw new InvalidOperationException("Lock offline");
            form.DisplayUsb(new("connectedUsb",testBoard,details));
            if(Find("pwNew").Enabled) throw new InvalidOperationException("Legacy lock");
            var policy=new ProteusUsb.Policy(1,true,5,"","Tuner","contact",false,"");
            form.DisplayUsb(new("connectedUsb",testBoard,details with {Features=15},policy));
            if(!Find("pwUnlock").Visible || Find("pwNew").Visible || !tree.Nodes[1].Nodes[4].Text.StartsWith("[L] ") ||
                tree.Nodes[1].Nodes[1].Text.StartsWith("[L] ")) throw new InvalidOperationException("Lock state");
            Capture(form,Path.Combine(directory,code+"-lock.png"));
            form.DisplayUsb(new("connectedUsb",testBoard,details with {Features=15},policy with {Open=true}));
            if(!Find("pwDelete").Visible) throw new InvalidOperationException("Session");
            form.DisplayUsb(new("offlineUsb"));
            if(tree.Nodes[1].Nodes[4].Text.StartsWith("[L] ")) throw new InvalidOperationException("Reset lock");
            tree.SelectedNode = tree.Nodes[1].Nodes[6];
            if (form.Ecu.Visible || !form.Controls.Find("check",true).Single().Visible)
                throw new InvalidOperationException("Update navigation failed");
            if(code == "en") Capture(form, Path.Combine(directory,"update.png"));
            tree.Nodes[2].Expand();
            tree.SelectedNode=tree.Nodes[2].Nodes[0];
            form.ClientSize=new Size(1140,790);
            Application.DoEvents();
            if(!Find("revPage").Visible || StartWindow.MatrixCanvas.Displayed(Find("revValue2")) || Find("revRegGroup").Visible)
                throw new InvalidOperationException("Rev defaults");
            SelectSetting("revSource0",1);
            SelectSetting("revDual5",1);
            if(!StartWindow.MatrixCanvas.Displayed(Find("revValue2")) || !StartWindow.MatrixCanvas.Displayed(Find("revValue12"))) throw new InvalidOperationException("Secondary");
            ((NumericUpDown)Find("revValue2")).Value=5100;
            Capture(form,Path.Combine(directory,code+"-rev.png"));
            SelectSetting("revSource0",2);
            SelectSetting("revMode4",1);
            SelectSetting("revGain15",1);
            SelectSetting("revThrottle19",1);
            SelectSetting("revPredict24",1);
            if(!StartWindow.MatrixCanvas.Displayed(Find("revValue17")) || !StartWindow.MatrixCanvas.Displayed(Find("revValue20")) || !StartWindow.MatrixCanvas.Displayed(Find("revValue25")) ||
                StartWindow.MatrixCanvas.Displayed(Find("revValue8")) || StartWindow.MatrixCanvas.Displayed(Find("revValue1")) || !Find("revTabGroup").Visible)
                throw new InvalidOperationException("Rev table and regulator");
            decimal ReadCell(string key)=>((NumericUpDown)Find(key)).Value;
            if(ReadCell("revValue46")!=5333 || ReadCell("revValue58")!=4000 || ReadCell("revValue68")!=100)
                throw new InvalidOperationException("Rev matrix");
            if(form.Controls.Find("revAxis27",true).Length!=0 || !Find("revSourceLabel").Visible)
                throw new InvalidOperationException("Unexpected axis selector");
            var sourceAction=Find("revValue28").ContextMenuStrip!.Items.OfType<ToolStripMenuItem>().Single(i=>i.Text=="Change axis source...");
            var originalLabel=Find("revSourceLabel").Text;
            sourceAction.DropDownItems[1].PerformClick();
            if(Find("revSourceLabel").Text==originalLabel)throw new InvalidOperationException("Axis menu");
            sourceAction.DropDownItems[0].PerformClick();
            Capture(form,Path.Combine(directory,code+"-rev-table.png"));
            void CheckSurface(string key,string cellKey){
                var surface=(SurfacePanel)Find(key+"Graph");
                var items=surface.ContextMenuStrip!.Items;
                if(items.Count!=13||!Find(key+"Selected").Visible||items[10].Enabled)throw new InvalidOperationException("Surface menu");
                var cell=(NumericUpDown)Find(cellKey);
                items[2].PerformClick();
                if(!cell.ReadOnly)throw new InvalidOperationException("3D lock "+key);
                items[3].PerformClick();
                if(cell.ReadOnly)throw new InvalidOperationException("3D unlock");
                if(key=="rev"){
                    var mid=(NumericUpDown)Find("revValue35");
                    var old=mid.Value;
                    surface.SelectVertex(24,false);surface.SelectVertex(26,true);
                    items[2].PerformClick();items[0].PerformClick();
                    if(mid.Value!=old||!mid.ReadOnly)throw new InvalidOperationException("Protected interpolation");
                    items[3].PerformClick();items[0].PerformClick();
                    if(mid.Value!=6278)throw new InvalidOperationException("Horizontal interpolation "+mid.Value);
                    mid.Value=old;
                    mid=(NumericUpDown)Find("revValue40");old=mid.Value;
                    surface.SelectVertex(24,false);surface.SelectVertex(12,true);
                    items[1].PerformClick();
                    if(mid.Value!=5666)throw new InvalidOperationException("Vertical interpolation "+mid.Value);
                    mid.Value=old;
                    surface.SelectVertex(20,false);
                }
                foreach(int index in new[]{6,8,9,11}){
                    var option=(ToolStripMenuItem)items[index];
                    bool original=option.Checked;option.PerformClick();
                    if(original==option.Checked)throw new InvalidOperationException("Surface toggle");
                    surface.Refresh();option.PerformClick();
                }
            }
            foreach(int viewIndex in new[]{1,2,0}){
                ((Button)Find("revView"+viewIndex)).PerformClick();Application.DoEvents();
                if(Find("revGraph").Visible!=(viewIndex!=0)||Find("revGrid").Visible!=(viewIndex!=1)||ReadCell("revValue46")!=5333)
                    throw new InvalidOperationException("Rev view switch");
                if(viewIndex==1)CheckSurface("rev","revValue34");
                if(code=="en"&&viewIndex!=0)Capture(form,Path.Combine(directory,"rev-view"+viewIndex+".png"));
            }
            var axis=(NumericUpDown)Find("revValue29");
            var bench=Path.ChangeExtension(path,"rev-table-v2.bin");
            var original=File.ReadAllBytes(bench);
            axis.Value=0;
            if(original.Length!=284 || !File.ReadAllBytes(bench).SequenceEqual(original)) throw new InvalidOperationException("Invalid axis persisted");
            axis.Value=21;
            if(code=="en") Capture(form,Path.Combine(directory,"regulator.png"));
            form.ClientSize=new Size(1000,710);
            tree.SelectedNode=tree.Nodes[2].Nodes[1];
            if(!Find("bcPage").Visible || Find("bcChoice1").Visible || Find("bcReactGroup").Visible)
                throw new InvalidOperationException("Boost disabled");
            SelectSetting("bcChoice0",1);
            if(!StartWindow.MatrixCanvas.Displayed(Find("bcValue2")) || StartWindow.MatrixCanvas.Displayed(Find("bcValue6"))) throw new InvalidOperationException("Boost fixed");
            ((NumericUpDown)Find("bcValue3")).Value=0.125m;
            SelectSetting("bcChoice4",1);
            if(!StartWindow.MatrixCanvas.Displayed(Find("bcValue6"))) throw new InvalidOperationException("TPS change");
            if(code=="en") Capture(form,Path.Combine(directory,"boost-fixed.png"));
            SelectSetting("bcChoice0",2);
            SelectSetting("bcChoice1",1);
            if(!Find("bcTableGroup").Visible || StartWindow.MatrixCanvas.Displayed(Find("bcValue2"))) throw new InvalidOperationException("Boost table");
            var cell=(NumericUpDown)Find("bcValue25");
            if(cell.Value!=250 || ReadCell("bcValue9")!=1000 || ReadCell("bcValue17")!=399.9m || ReadCell("bcValue37")!=450) throw new InvalidOperationException("Boost example");
            SelectSetting("pressureUnit",1);
            SelectSetting("tempUnit",1);
            if(cell.Value!=2.5m || ReadCell("bcValue14")!=0.999m) throw new InvalidOperationException("Boost units");
            Capture(form,Path.Combine(directory,code+"-boost.png"));
            var boostSnapshot=Enumerable.Range(9,29).Select(i=>ReadCell("bcValue"+i)).ToArray();
            foreach(int mode in new[]{1,2,0}){
                ((Button)Find("bcView"+mode)).PerformClick();Application.DoEvents();
                if(Find("bcGraph").Visible!=(mode!=0)||Find("bcGrid").Visible!=(mode!=1)||
                    !boostSnapshot.SequenceEqual(Enumerable.Range(9,29).Select(i=>ReadCell("bcValue"+i))))
                    throw new InvalidOperationException("Boost view switch");
                if(mode==1)CheckSurface("bc","bcValue18");
                if(code=="en"&&mode!=0)Capture(form,Path.Combine(directory,"boost-view"+mode+".png"));
            }
            cell.Value=2.76m;
            SelectSetting("pressureUnit",0);
            SelectSetting("tempUnit",0);
            if(cell.Value!=276) throw new InvalidOperationException("Boost conversion");
            var bcFile=Path.ChangeExtension(path,"boost-table-v2.bin");
            var snapshot=File.ReadAllBytes(bcFile);
            ((NumericUpDown)Find("bcValue10")).Value=0;
            if(snapshot.Length!=160 || !snapshot.SequenceEqual(File.ReadAllBytes(bcFile))) throw new InvalidOperationException("Boost axis validation");
            ((NumericUpDown)Find("bcValue10")).Value=2750;
            Application.DoEvents();
            SelectSetting("bcChoice7",4);
            if(((ComboBox)Find("bcChoice8")).SelectedIndex!=3) throw new InvalidOperationException("Axis swap");
            tree.SelectedNode=tree.Nodes[2].Nodes[2];
            if(!Find("lcPage").Visible || Find("lcField1").Visible) throw new InvalidOperationException("Lean disabled");
            SelectSetting("lcField0",1);
            NumericUpDown Lean(int i)=>(NumericUpDown)Find("lcField"+i);
            if(!Lean(5).Visible || Lean(6).Visible || !Lean(8).Visible || Lean(12).Visible)
                throw new InvalidOperationException("Lean fixed");
            SelectSetting("pressureUnit",1);
            if(Lean(1).Value!=1.8m) throw new InvalidOperationException("Lean MAP");
            SelectSetting("pressureUnit",0);
            if(code=="en") Capture(form,Path.Combine(directory,"lean-fixed.png"));
            var leanFile=Path.ChangeExtension(path,"proteus-lean.bin");
            var good=File.ReadAllBytes(leanFile);
            Lean(8).Value=1;
            if(good.Length!=60 || !good.SequenceEqual(File.ReadAllBytes(leanFile))) throw new InvalidOperationException("Lean delay");
            SelectSetting("lcField7",0);
            if(Lean(8).Visible) throw new InvalidOperationException("Soft cut hidden");
            SelectSetting("lcField7",1);
            Lean(8).Value=0.4m;
            Lean(9).Value=0.8m;
            Lean(2).Value=3000;
            SelectSetting("lcField4",1);
            SelectSetting("lcField10",1);
            if(Lean(5).Visible || !Lean(6).Visible || !Lean(12).Visible || Lean(1).Value!=180)
                throw new InvalidOperationException("Lean target");
            Application.DoEvents();
            Capture(form,Path.Combine(directory,code+"-lean.png"));
            tree.SelectedNode=tree.Nodes[2].Nodes[3];
            var egtView=Find("egtPage");
            void CheckEgt()
            {
                var controls=Fields(egtView).ToArray();
                if((bool?)start.Elements("ecu").Single().Attribute("onboardEgt")!=false ||
                   !egtView.Visible || controls.Length!=8 || controls.Any(c=>c.Enabled || c.TabStop) ||
                   ((ComboBox)Find("egt_egtEnable")).Items.Count!=1 || ((ComboBox)Find("egt_egtEnable")).SelectedIndex!=0)
                    throw new InvalidOperationException("Proteus EGT must be locked");
            }
            CheckEgt();
            form.DisplayUsb(new("connectedUsb",testBoard,details with {Features=15},policy with {Open=true}));
            SelectSetting("pressureUnit",1);
            SelectSetting("tempUnit",1);
            CheckEgt();
            if(decimal.Parse(Find("egt_lcMap").Text)!=1.8m || Find("egt_egtTemp").Text!="1832" ||
               Find("egt_egtTempUnit").Text!="°F") throw new InvalidOperationException("EGT example units");
            SelectSetting("pressureUnit",0);
            SelectSetting("tempUnit",0);
            form.DisplayUsb(new("offlineUsb"));
            CheckEgt();
            if(decimal.Parse(Find("egt_lcMap").Text)!=180m || Find("egt_egtTemp").Text!="1000")
                throw new InvalidOperationException("EGT reference");
            Application.DoEvents();
            Capture(form,Path.Combine(directory,code+"-egt.png"));
            tree.SelectedNode=tree.Nodes[2].Nodes[4];
            NumericUpDown Warn(int i)=>(NumericUpDown)Find("warnValue"+i);
            if(!Find("warnPage").Visible || Find("warningStrip").Visible ||
               !Enumerable.Range(0,7).Select(i=>Warn(i).Value).SequenceEqual(new decimal[]{6500,180,100,0.100m,90,950,18}))
                throw new InvalidOperationException("Warning levels");
            Application.DoEvents();
            Capture(form,Path.Combine(directory,code+"-warnings.png"));
            var reading=new StartWindow.WarningSample(6501,1801,1001,941,840,901,9501,1801,true);
            form.ShowWarnings(reading);
            if(form.ActiveWarnings!=127 || !Find("warningStrip").Visible ||
                Find("warnLive0").BackColor==Find("warningStrip").BackColor) throw new InvalidOperationException("Warning indicators");
            if(code=="en") Capture(form,Path.Combine(directory,"warnings-simulated.png"));
            form.ShowWarnings(reading with {Rpm=1200,Map=900,Running=false});
            if(form.ActiveWarnings!=84) throw new InvalidOperationException("Warning conditions");
            form.ShowWarnings(reading with {Lambda=940,Target=null,ExternalEgt=null});
            if(form.ActiveWarnings!=87) throw new InvalidOperationException("Missing warning data");
            form.DisplayUsb(new("offlineUsb"));
            if(form.ActiveWarnings!=0 || Find("warningStrip").Visible) throw new InvalidOperationException("Stale warning");
            SelectSetting("pressureUnit",1);
            SelectSetting("tempUnit",1);
            if(Warn(1).Value!=1.8m || Warn(2).Value!=212 || Warn(5).Value!=1742) throw new InvalidOperationException("Warning units");
            Warn(1).Value=1.85m;
            SelectSetting("pressureUnit",0);
            SelectSetting("tempUnit",0);
            if(Warn(1).Value!=185 || Warn(2).Value!=100 || Warn(5).Value!=950) throw new InvalidOperationException("Warning conversion");
            if(File.ReadAllBytes(Path.ChangeExtension(path,"proteus-warnings.bin")).Length!=36) throw new InvalidOperationException("Warning file");
            tree.SelectedNode=tree.Nodes[2].Nodes[5];
            Application.DoEvents();
            if(!Find("awPage").Visible || Find("awMain1").Visible) throw new InvalidOperationException("Advanced disabled");
            SelectSetting("awMain0",1);
            SelectSetting("awMain2",1);
            SelectSetting("awMain7",2);
            if(!Find("awCh1_0").Visible || !Find("awCh0_5").Visible) throw new InvalidOperationException("Advanced options");
            SelectSetting("awCh1_0",8);
            Application.DoEvents();
            Capture(form,Path.Combine(directory,code+"-advanced.png"));
            tree.SelectedNode=tree.Nodes[2].Nodes[6];
            Application.DoEvents();
            if(!Find("oilEnable").Visible || Find("oilMode").Visible) throw new InvalidOperationException("Oil disabled");
            SelectSetting("oilEnable",1);

            var oilCell=(NumericUpDown)Find("oilPressure1");
            if(oilCell.Value!=200 || oilCell.BackColor==Find("oilPressure2").BackColor)throw new InvalidOperationException("Oil colors");
            if(!Enumerable.Range(0,5).Select(i=>ReadCell("oilPressure"+i)).SequenceEqual(new decimal[]{100,200,500,500,500}) ||
               !Enumerable.Range(0,5).Select(i=>ReadCell("oilRpm"+i)).SequenceEqual(new decimal[]{1000,2000,4000,6000,8000}))
                throw new InvalidOperationException("Oil pressure reference");
            Capture(form,Path.Combine(directory,code+"-oil.png"));
            if(code=="en"){
                bool accept=false,verified=false;
                form.InspectAxisDialog=dialog=>{
                    if(dialog.Text=="Select data channel"){
                        dialog.Controls.OfType<TextBox>().Single().Text="Engine Oil Pressure";
                        var picker=dialog.Controls.OfType<TreeView>().Single();
                        picker.SelectedNode=picker.Nodes.Cast<TreeNode>().SelectMany(n=>n.Nodes.Cast<TreeNode>()).Single(n=>n.Text=="Engine Oil Pressure (kPa)");
                        dialog.AcceptButton!.PerformClick();
                        if(dialog.DialogResult!=DialogResult.OK)dialog.DialogResult=DialogResult.Cancel;
                    }else{
                        var group=dialog.Controls.OfType<GroupBox>().Single();
                        var fields=group.Controls.OfType<TextBox>().OrderBy(t=>t.Top).ToArray();
                        verified=fields.Select(t=>t.Text).SequenceEqual(new[]{"0","3000","6","600"});
                        fields[2].Text="4";verified&=fields[3].Text=="1000";
                        fields[2].Text="1";verified&=!((Button)dialog.AcceptButton!).Enabled;
                        fields[2].Text="6";
                        if(accept)Capture(dialog,Path.Combine(directory,"axis-rescale.png"));
                        dialog.DialogResult=accept?DialogResult.OK:DialogResult.Cancel;
                    }
                };
                var cmd=Find("oilExtraYSlot").ContextMenuStrip!.Items[0];
                cmd.PerformClick();
                if(!verified||!StartWindow.MatrixCanvas.Displayed(oilCell))throw new InvalidOperationException("Scale cancel");
                accept=true;verified=false;cmd.PerformClick();form.InspectAxisDialog=null;
                if(!verified||ReadCell("oilExtraY3")!=1800||ReadCell("oilExtraY5")!=3000||
                    ReadCell("oilExtraValue29")!=500)throw new InvalidOperationException("Scale apply");
                Find("oilExtraY3").Focus();Application.DoEvents();
                if(!Find("oilExtraSection").Visible)throw new InvalidOperationException("Section graph");
                Capture(form,Path.Combine(directory,"oil-section.png"));
            }
            SelectSetting("oilMode",1);
            oilCell.Value=185;
            SelectSetting("pressureUnit",1);
            if(oilCell.Value!=1.85m) throw new InvalidOperationException("Oil units");
            SelectSetting("pressureUnit",0);
            if((code!="en"&&!StartWindow.MatrixCanvas.Displayed(oilCell)) || oilCell.Value!=185) throw new InvalidOperationException("Oil table");
            Application.DoEvents();
            tree.Nodes[3].Expand();
            tree.SelectedNode=tree.Nodes[3].Nodes[0];
            Application.DoEvents();
            if(!Find("inj16").Visible || Find("inj16").Enabled || Find("afr0_0").Visible)
                throw new InvalidOperationException("External driver lock");
            NumericUpDown Inj(string key)=>(NumericUpDown)Find(key);
            if(Inj("deadMs0").Value!=2.68m || Inj("deadMs5").Value!=0.83m || Inj("deadV5").Value!=18 ||
                Inj("angleR7").Value!=8000 || Inj("angleR2").Value!=3000 || Inj("inj25").Value!=819 ||
                Inj("inj30").Value!=300 || Inj("deadMs0").BackColor==Inj("deadMs5").BackColor)
                throw new InvalidOperationException("Injection table defaults");
            var hot=Inj("deadMs0").BackColor;
            Inj("deadMs0").Value=0.1m;
            if(Inj("deadMs0").BackColor==hot)throw new InvalidOperationException("Table colors");
            Inj("deadMs0").Value=2.68m;
            SelectSetting("inj37",1);
            if(Inj("minMs0").Value!=0)throw new InvalidOperationException("Minimum pulse");
            SelectSetting("inj37",0);
            SelectSetting("inj21",2);
            if(Inj("flowP5").Value!=800 || Inj("flowT5").Value!=1500 || Inj("deadP6_0").Value!=4.288m)
                throw new InvalidOperationException("Injection reference");
            SelectSetting("inj21",0);
            SelectSetting("inj36",1);
            if(!Inj("pulseX28").Visible || Inj("pulseY1").Value!=0.291m)throw new InvalidOperationException("Pulse table");
            void CheckPulse(string prefix){
                var box=Find(prefix+"pulseBox");
                if(!box.Visible||box.Right>box.Parent!.ClientSize.Width)throw new InvalidOperationException("Pulse frame");
                for(int i=0;i<29;i++){
                    var a=Find(prefix+"pulseY"+i);var b=Find(prefix+"pulseX"+i);
                    if(a.Visible||!StartWindow.MatrixCanvas.Displayed(a))throw new InvalidOperationException("Pulse grid "+i);
                    if(a.Left!=b.Left||a.Bottom>b.Top||b.Right>box.Width-6||b.Bottom>box.Height||
                        i>0&&a.Bounds.IntersectsWith(Find(prefix+"pulseY"+(i-1)).Bounds))
                        throw new InvalidOperationException("Pulse column "+i);
                }
            }
            foreach(var field in new[]{"angleR7","flowP5","deadP6_0","deadMs0","minMs0","pulseX0"})
                if(Find(field).Parent is not TableFrame)throw new InvalidOperationException("Missing table frame "+field);
            CheckPulse("");
            if(code=="en"){
                var fuelPage=(Panel)Find("injectionPage");
                var previousDock=fuelPage.Dock;
                fuelPage.Dock=DockStyle.None;
                foreach(int width in new[]{1000,1920}){
                    fuelPage.Size=new Size(width-260,950);Application.DoEvents();
                    var section=Find("pulseBox").Parent!;
                    ((Panel)section.Parent!).ScrollControlIntoView(section);Application.DoEvents();
                    CheckPulse("");
                    if(width==1920&&Find("pulseX0").Top!=Find("pulseX28").Top)throw new InvalidOperationException($"Pulse wrap {fuelPage.Width} / {Find("pulseBox").Width} / {Find("pulseX0").Width}");
                    using var pulsePreview=new Bitmap(fuelPage.Width,fuelPage.Height);
                    fuelPage.DrawToBitmap(pulsePreview,new Rectangle(Point.Empty,fuelPage.Size));
                    pulsePreview.Save(Path.Combine(directory,"pulse-"+width+".png"),System.Drawing.Imaging.ImageFormat.Png);
                }
                fuelPage.Dock=previousDock;Application.DoEvents();
            }
            SelectSetting("inj36",0);
            ((Panel)Find("angleR7").Parent!.Parent!.Parent!).ScrollControlIntoView(Find("angleR7").Parent!.Parent!);
            Application.DoEvents();
            Capture(form,Path.Combine(directory,code+"-tables.png"));
            ((Panel)Find("angleR7").Parent!.Parent!.Parent!).AutoScrollPosition=Point.Empty;
            var mapUse=(ComboBox)Find("inj5");
            int ChoiceIndex(string name)=>((ComboBox)Find(name)).SelectedIndex;
            if(mapUse.Items.Count!=2 || mapUse.SelectedIndex!=(code=="de"?1:0) ||
               ChoiceIndex("inj3")!=(code=="de"?0:4) || ChoiceIndex("inj4")!=(code=="de"?0:1) ||
               ChoiceIndex("inj18")!=(code=="de"?1:0) || ChoiceIndex("inj19")!=(code=="de"?2:0))
                throw new InvalidOperationException("MAP and injector defaults or stored choices");
            if(code=="en" && (mapUse.Text!="Yes" || mapUse.Items[1]?.ToString()!="Disable MAP sensor (only for TPS-based fuel)"))
                throw new InvalidOperationException("MAP choices");
            Application.DoEvents();
            Capture(form,Path.Combine(directory,code+"-fuel-general.png"));
            mapUse.SelectedIndex=code=="de"?0:1;
            SelectSetting("inj18",2);
            SelectSetting("inj3",6);
            SelectSetting("inj8",6);
            SelectSetting("inj32",1);
            SelectSetting("inj26",2);
            if(!StartWindow.MatrixCanvas.Displayed(Find("afr0_0")) || Find("inj16").Enabled || Find("inj30").Visible ||
                !StartWindow.MatrixCanvas.Displayed(Find("deadP5_0")) || StartWindow.MatrixCanvas.Displayed(Find("deadMs0"))) throw new InvalidOperationException("Injection dependencies");
            var afrPoint=Find("afr0_0");
            StartWindow.MatrixCanvas.FocusCell(afrPoint);
            var afrEditor=Find("afr0_0Band").Controls.OfType<NumericUpDown>().Single();
            if(!afrEditor.Visible||afrEditor.Tag!=afrPoint)throw new InvalidOperationException("AFR grid editor");
            afrEditor.Value=9.7m;
            if(((NumericUpDown)afrPoint).Value!=9.7m)throw new InvalidOperationException("AFR grid write");
            SelectSetting("inj26",0);
            ((NumericUpDown)Find("inj30")).Value=300;
            SelectSetting("pressureUnit",1);
            if(((NumericUpDown)Find("inj30")).Value!=3)throw new InvalidOperationException("Injection units");
            SelectSetting("pressureUnit",0);
            Application.DoEvents();
            Capture(form,Path.Combine(directory,code+"-injection.png"));
            var injectorBox=(ComboBox)Find("inj14");
            if(!injectorBox.Enabled || injectorBox.Items.Count!=99)throw new InvalidOperationException("Injector list");
            ((NumericUpDown)Find("inj25")).Value=481;
            foreach(var preset in InjectorProfile.All){
                injectorBox.SelectedItem=preset.Name;
                if(Find("inj16").Enabled || Find("inj25").Visible || !Find("preset35").Visible)
                    throw new InvalidOperationException(preset.Name);
            }
            injectorBox.SelectedIndex=0;
            if(!Find("inj25").Visible || ((NumericUpDown)Find("inj25")).Value!=481)
                throw new InvalidOperationException("Manual flow restoration");
            injectorBox.SelectedItem="ID1050XDS Injector Dynamics";
            if(((SourceGrid.Grid)Find("preset35")).Rows.Count!=7 || ((SourceGrid.Grid)Find("preset36")).Columns.Count!=30)
                throw new InvalidOperationException("Dynamic profile");
            injectorBox.SelectedItem="Bosch 1000cc@3bar (0280 158 279)";
            Application.DoEvents();
            if((decimal)((SourceGrid.Grid)Find("preset25"))[1,0].Value! !=821 ||
                ((SourceGrid.Grid)Find("preset35")).Columns.Count!=7)throw new InvalidOperationException("Injector profile");
            Capture(form,Path.Combine(directory,code+"-injector.png"));
            var duplicateOutputs=Enumerable.Range(1,5).ToDictionary(n=>"GP"+n,n=>"Fuel pump");
            var detected=StartWindow.CheckTune(true,duplicateOutputs,["MAP","MAP"],["VSS","VSS"],[1,1],false,"Staged","Missing");
            if(detected.Count!=5||detected.Select(x=>x.Topic).Distinct().Count()!=5||
                StartWindow.CheckTune(false,new Dictionary<string,string>(),[],[],[1],true,"","").Single().Topic!=StartWindow.HelpTopic.ProblemSpark)
                throw new InvalidOperationException("Multiple tune problems");
            var alert=(Button)Find("configurationAlert");
            var problems=(ReportGrid)Find("tuneProblemList");
            if(alert.Visible || problems.Rows.Count!=1)throw new InvalidOperationException("Unexpected warning");
            tree.SelectedNode=tree.Nodes[4].Nodes[0];Application.DoEvents();
            if(!Find("igTime").Visible||Find("igDuty").Visible||Find("igBank1").Visible||Find("igEvent1").Visible||
               ReadCell("igVoltageValue0")!=150||ReadCell("igMapX5")!=199.9m||ReadCell("igFixed")!=10)
                throw new InvalidOperationException("Ignition defaults");
            if(code=="en"){
                Capture(form,Path.Combine(directory,"ignition.png"));
                SelectSetting("igCrankMode",1);SelectSetting("igMode",1);Application.DoEvents();
                if(Find("igFixed").Visible||ReadCell("igCrankValue5")!=10||!StartWindow.MatrixCanvas.Displayed(Find("igCrankValue0"))||
                   Find("igTime").Visible||ReadCell("igDwellY4")!=150||ReadCell("igDwellX0")!=8||
                   Find("igCrankX0").ContextMenuStrip==null||Find("igDwellValue0").ContextMenuStrip==null)
                    throw new InvalidOperationException("Ignition tables");
                Find("igDwellValue0").Focus();Application.DoEvents();
                Capture(form,Path.Combine(directory,"ignition-tables.png"));
                foreach(int view in new[]{1,2,0}){
                    ((Button)Find("igDwellView"+view)).PerformClick();Application.DoEvents();
                    if(Find("igDwellGraph").Visible!=(view!=0)||Find("igDwellGrid").Visible!=(view!=1)||
                       ReadCell("igDwellValue0")!=3.730m||ReadCell("igDwellValue24")!=2.310m)
                        throw new InvalidOperationException("Ignition surface");
                    if(view==2){Find("igRange").Focus();Application.DoEvents();Capture(form,Path.Combine(directory,"ignition-3d.png"));}
                }
                SelectSetting("igCrankMode",0);SelectSetting("igMode",2);SelectSetting("igRange",1);
                SelectSetting("igType",6);SelectSetting("igBank",2);SelectSetting("igEntry",1);Application.DoEvents();
                if(!Find("igEvent1").Visible||!Find("igBank1").Visible||!Find("igDuty").Visible||Find("igMin").Visible||
                   !Find("igAfter").Visible||ReadCell("igBefore")!=80||ReadCell("igDuty")!=50)
                    throw new InvalidOperationException("Ignition conditional fields");
                SelectSetting("igEntry",0);SelectSetting("igBank",0);SelectSetting("igType",3);SelectSetting("igRange",0);SelectSetting("igMode",0);
            }
            tree.SelectedNode=tree.Nodes[4].Nodes[1];Application.DoEvents();
            foreach(var key in new[]{"igIat","igClt"}){
                if(!StartWindow.MatrixCanvas.Displayed(Find(key+"Value11"))||Find(key+"X0").ContextMenuStrip==null||
                    Find(key+"Value0").ContextMenuStrip==null||ReadCell(key+"X11")!=120||!Find(key+"ExtraYSlot").Visible)
                    throw new InvalidOperationException("Ignition correction menus");
            }
            if(ReadCell("igIatValue1")!=9.3m||ReadCell("igCltValue11")!=-4||ReadCell("igIatX0")!=-40||ReadCell("igCltX0")!=-20)
                throw new InvalidOperationException("Ignition correction defaults");
            if(code=="en")Capture(form,Path.Combine(directory,"ignition-correction.png"));
            tree.SelectedNode=tree.Nodes[4].Nodes[2];Application.DoEvents();
            if(!Find("igIdleMode").Visible||Find("igIdleTps").Visible)throw new InvalidOperationException("Idle disabled");
            var idleMenu=tree.Nodes[5];
            if(idleMenu.Nodes.Count!=0)throw new InvalidOperationException("Idle target disabled");
            SelectSetting("igIdleMode",1);
            if(idleMenu.Nodes.Count!=1)throw new InvalidOperationException("Idle target separate");Application.DoEvents();
            if(!StartWindow.MatrixCanvas.Displayed(Find("igIdleValue8"))||ReadCell("igIdleX0")!=-400||ReadCell("igIdleValue8")!=24||
               Find("igIdleX0").ContextMenuStrip==null||Find("igIdleValue0").ContextMenuStrip==null||!Find("igIdleExtraYSlot").Visible)
                throw new InvalidOperationException("Idle curve");
            if(code=="en")Capture(form,Path.Combine(directory,"idle-angle.png"));
            SelectSetting("igIdleFrom",0);
            if(!Find("igIdleFixed").Visible||StartWindow.MatrixCanvas.Displayed(Find("igIdleValue0"))||ReadCell("igIdleFixed")!=10)throw new InvalidOperationException("Idle fixed");
            SelectSetting("igIdleFrom",1);SelectSetting("igIdleMode",2);Application.DoEvents();
            if(Find("igIdleMap").Visible||Find("igIdleFrom").Visible||!Find("igIdleAdvance").Visible||ReadCell("igIdleRetard")!=-10||ReadCell("igIdleAdvance")!=35)
                throw new InvalidOperationException("Idle control");
            if(code=="en")Capture(form,Path.Combine(directory,"idle-control.png"));
            if(idleMenu.Nodes.Count!=2)throw new InvalidOperationException("Idle target controlled");
            idleMenu.Expand();tree.SelectedNode=idleMenu.Nodes[1];Application.DoEvents();
            if(!Find("iscCrank").Visible||ReadCell("iscCrank")!=90||ReadCell("iscHold")!=.5m||Find("iscBand").Visible||
               ReadCell("iscOpenValue1")!=36.7m||ReadCell("iscOpenX7")!=90||Find("iscAdjustValue").Visible||
               Find("iscOpenValue0").ContextMenuStrip==null||Find("iscOpenX0").ContextMenuStrip==null)
                throw new InvalidOperationException("Idle duty defaults");
            if(code=="en"){
                void SwitchIdle(string id,int value){SelectSetting("isc"+id,value);Application.DoEvents();}
                Capture(form,Path.Combine(directory,"isc-open.png"));
                SwitchIdle("Mode",1);
                if(!Find("iscBand").Visible||Find("iscSecondary").Visible||ReadCell("iscP")!=25||ReadCell("iscI")!=5||ReadCell("iscD")!=20)
                    throw new InvalidOperationException("Single loop");
                SwitchIdle("Mode",2);SwitchIdle("Start",1);SwitchIdle("AdjustMode",1);
                if(Find("iscCrank").Visible||!Find("iscAirP").Visible||!Find("iscAdjustValue").Visible||ReadCell("iscAfterValue13")!=47.5m||
                    ReadCell("iscAfterX5")!=20||ReadCell("iscAfterY4")!=80||ReadCell("iscAfterValue29")!=0||
                    new[]{"AfterX0","AfterY0","AfterValue0","AfterGraph","AdjustValue"}.Any(k=>Find("isc"+k).ContextMenuStrip==null))
                    throw new InvalidOperationException("Dual loop");
                foreach(int view in new[]{1,2,0}){
                    ((Button)Find("iscAfterView"+view)).PerformClick();Application.DoEvents();
                    if(Find("iscAfterGrid").Visible!=(view!=1)||Find("iscAfterGraph").Visible!=(view!=0))throw new InvalidOperationException("Idle view");
                    Capture(form,Path.Combine(directory,"isc-after-"+view+".png"));
                }
                SwitchIdle("Secondary",0);
                if(Find("iscAirI").Visible)throw new InvalidOperationException("Air PID");
                SwitchIdle("Secondary",1);SwitchIdle("Mode",3);
                if(!Find("iscTest").Visible||StartWindow.MatrixCanvas.Displayed(Find("iscOpenValue0"))||Find("iscBand").Visible||Find("iscAdjustValue").Visible)
                    throw new InvalidOperationException("Idle test mode");
                SwitchIdle("Mode",0);SwitchIdle("AdjustMode",0);SwitchIdle("Start",0);
            }
            SelectSetting("igIdleMode",1);Application.DoEvents();
            if(idleMenu.Nodes.Count!=1||Find("iscMode").Visible)throw new InvalidOperationException("Idle settings hidden");
            SelectSetting("igIdleMode",2);
            idleMenu.Expand();tree.SelectedNode=idleMenu.Nodes[0];Application.DoEvents();
            if(!StartWindow.MatrixCanvas.Displayed(Find("idleTargetValue0"))||Find("idleAdjustValue").Visible||
               ReadCell("idleAcUp")!=100||ReadCell("idleClutchUp")!=0||
               Find("idleTargetValue0").ContextMenuStrip==null||Find("idleTargetX0").ContextMenuStrip==null||
               !Find("idleTargetExtraYSlot").Visible)throw new InvalidOperationException("Idle target controls");
            decimal[] targetTemps=[-30,-10,0,15,30,50,70,90],targetValues=[1400,1300,1250,1175,1100,1000,1000,1000];
            for(int i=0;i<8;i++){
                if(ReadCell("idleTargetX"+i)!=targetTemps[i]||ReadCell("idleTargetValue"+i)!=targetValues[i])
                    throw new InvalidOperationException("Idle target defaults");
            }
            if(code=="en")Capture(form,Path.Combine(directory,"idle-target.png"));
            SelectSetting("idleAdjustMode",1);Application.DoEvents();
            if(!Find("idleAdjustValue").Visible||ReadCell("idleAdjustValue")!=0||Find("idleAdjustValue").ContextMenuStrip==null)
                throw new InvalidOperationException("Idle target adjust");
            var adjustAxis=Find("idleAdjustExtraXSlot");
            var adjustCell=Find("idleAdjustValue");
            if(adjustAxis.Left!=adjustCell.Left||adjustAxis.Width!=adjustCell.Width||adjustAxis.Top!=adjustCell.Bottom)
                throw new InvalidOperationException("Adjustment axis alignment");
            if(code=="en")Capture(form,Path.Combine(directory,"idle-target-adjust.png"));
            SelectSetting("idleAdjustMode",0);
            SelectSetting("igIdleMode",0);Application.DoEvents();
            if(idleMenu.Nodes.Count!=0||StartWindow.MatrixCanvas.Displayed(Find("idleTargetValue0")))throw new InvalidOperationException("Idle menu hidden");
            tree.SelectedNode=tree.Nodes[4].Nodes[3];Application.DoEvents();
            if(!Find("igAccMode").Visible||Find("igAccMin").Visible||Find("igAccGrid").Visible)throw new InvalidOperationException("Ignition acc disabled");
            SelectSetting("igAccMode",1);Application.DoEvents();
            if(ReadCell("igAccMin")!=25||ReadCell("igAccHold")!=4||ReadCell("igAccDecay")!=1||
                ReadCell("igAccX3")!=7000||ReadCell("igAccY0")!=-1000||ReadCell("igAccY6")!=1000||
                Find("igAccX0").ContextMenuStrip==null||Find("igAccY0").ContextMenuStrip==null||
                Find("igAccValue0").ContextMenuStrip==null||Find("igAccGraph").ContextMenuStrip==null)
                throw new InvalidOperationException("Ignition acc defaults and menus");
            if(code=="en"){
                foreach(int view in new[]{1,2,0}){
                    ((Button)Find("igAccView"+view)).PerformClick();Application.DoEvents();
                    if(Find("igAccGraph").Visible!=(view!=0)||Find("igAccGrid").Visible!=(view!=1)||
                        Enumerable.Range(0,28).Any(i=>ReadCell("igAccValue"+i)!=(i<8?-5:i<12?-2:0)))
                        throw new InvalidOperationException("Ignition acc views");
                    Capture(form,Path.Combine(directory,"ignition-acc-"+view+".png"));
                }
            }
            SelectSetting("igAccMode",0);
            tree.SelectedNode=tree.Nodes[4].Nodes[4];Application.DoEvents();
            if(!Find("cyTrim").Visible||Find("cyTrimOffset1").Visible||Find("cyTrim1_Grid").Visible)throw new InvalidOperationException("Trim disabled");
            SelectSetting("cyTrim",1);Application.DoEvents();
            if(!Find("cyTrimOffset1").Visible||ReadCell("cyTrimOffset1")!=0||Find("cyTrim1_Grid").Visible)throw new InvalidOperationException("Trim fixed");
            if(code=="en")Capture(form,Path.Combine(directory,"trim-fixed.png"));
            SelectSetting("cyTrim",2);Application.DoEvents();
            if(Find("cyTrimOffset1").Visible||!Find("cyTrim1_Grid").Visible||ReadCell("cyTrim1_Map1")!=700||ReadCell("cyTrim1_Map0")!=20||
               Enumerable.Range(0,5).Any(i=>ReadCell("cyTrim1_Rpm"+i)!=1000+1750*i)||
               Enumerable.Range(0,10).Any(i=>ReadCell("cyTrim1_Value"+i)!=0)||
               new[]{"Rpm0","Map0","Value0","Graph"}.Any(k=>Find("cyTrim1_"+k).ContextMenuStrip==null))
                throw new InvalidOperationException("Trim table and menus");
            if(code=="en"){
                ((NumericUpDown)Find("cyTrim1_Value0")).Value=-1.5m;
                if(ReadCell("cyTrim2_Value0")!=0||ReadCell("cyFuel1_Value0")!=0||ReadCell("cyTrimOffset1")!=0)throw new InvalidOperationException("Trim isolation");
                ((NumericUpDown)Find("cyTrim1_Value0")).Value=0;
                foreach(int view in new[]{1,2,0}){
                    ((Button)Find("cyTrim1_View"+view)).PerformClick();Application.DoEvents();
                    if(Find("cyTrim1_Graph").Visible!=(view!=0)||Find("cyTrim1_Grid").Visible!=(view!=1)||Find("cyTrim2_Graph").Visible)
                        throw new InvalidOperationException("Trim views");
                    Capture(form,Path.Combine(directory,"trim-"+view+".png"));
                }
            }
            SelectSetting("cyTrim",0);
            tree.SelectedNode=tree.Nodes[4].Nodes[5];Application.DoEvents();
            if(!Find("ksMode").Visible||!Find("ksIndividual").Visible||Find("ksSensor1").Visible||Find("ksBore").Visible)
                throw new InvalidOperationException("Knock disabled");
            if(code=="en"){
                Capture(form,Path.Combine(directory,"knock-off.png"));
                int previous=((ComboBox)Find("count")).SelectedIndex;
                SelectSetting("count",3);
                SelectSetting("ksMode",1);Application.DoEvents();
                if(ReadCell("ksBore")!=86||Find("ksAdjust1").Visible||Find("ksSensor5").Visible||
                    Enumerable.Range(1,4).Any(i=>!Find("ksSensor"+i).Visible||((ComboBox)Find("ksSensor"+i)).SelectedIndex!=(i-1)/2))
                    throw new InvalidOperationException("Knock assignments");
                SelectSetting("ksIndividual",1);Application.DoEvents();
                if(!Find("ksAdjust4").Visible||Find("ksAdjust5").Visible||ReadCell("ksAdjust4")!=100)throw new InvalidOperationException("Knock sensitivity");
                Capture(form,Path.Combine(directory,"knock-on.png"));
                SelectSetting("ksSensor1",2);SelectSetting("ksSensitivity",1);
                ((NumericUpDown)Find("ksAdjust1")).Value=110;
                SelectSetting("ksMode",0);
                if(Find("ksAdjust1").Visible||!Find("ksIndividual").Visible)throw new InvalidOperationException("Knock visibility");
                SelectSetting("ksMode",1);
                if(ReadCell("ksAdjust1")!=110||ReadCell("ksAdjust2")!=100||((ComboBox)Find("ksSensor1")).SelectedIndex!=2)
                    throw new InvalidOperationException("Knock isolation");
                ((NumericUpDown)Find("ksAdjust1")).Value=100;
                SelectSetting("ksSensor1",0);SelectSetting("ksSensitivity",0);SelectSetting("ksIndividual",0);SelectSetting("ksMode",0);
                SelectSetting("count",previous);
            }
            tree.SelectedNode=tree.Nodes[4].Nodes[6];Application.DoEvents();
            if(!Find("cyKnockGrid").Visible||Find("knDuration").Visible||Find("cyKnsWindowValue").Visible||Find("knInduce").Enabled||
                ReadCell("cyKnockMap5")!=220||ReadCell("cyKnockRpm7")!=8000||ReadCell("cyKnockValue7")!=140||ReadCell("cyKnockValue47")!=60||
                new[]{"Rpm0","Map0","Value0","Graph"}.Any(k=>Find("cyKnock"+k).ContextMenuStrip==null))
                throw new InvalidOperationException("Knock sensing defaults");
            if(code=="en"){
                foreach(int view in new[]{1,2,0}){
                    ((Button)Find("cyKnockView"+view)).PerformClick();Application.DoEvents();
                    if(Find("cyKnockGraph").Visible!=(view!=0)||Find("cyKnockGrid").Visible!=(view!=1))throw new InvalidOperationException("Knock views");
                    Capture(form,Path.Combine(directory,"sensing-"+view+".png"));
                }
                SelectSetting("knHold",1);SelectSetting("knWindow",1);Application.DoEvents();
                if(!Find("knDuration").Visible||ReadCell("knTps")!=500||ReadCell("knRpm")!=5000||!Find("cyKnsWindowValue").Visible||ReadCell("cyKnsWindowValue")!=60)
                    throw new InvalidOperationException("Knock window");
                Capture(form,Path.Combine(directory,"sensing-window.png"));
                SelectSetting("knMode",1);Application.DoEvents();
                if(Find("cyKnockGrid").Visible||!Find("cyKns1_Value").Visible||ReadCell("cyKns1_Value")!=140)throw new InvalidOperationException("Knock cylinders");
                ((NumericUpDown)Find("cyKns1_Value")).Value=135;
                if(ReadCell("cyKns2_Value")!=140||ReadCell("cyKnockValue0")!=90)throw new InvalidOperationException("Knock isolation");
                ((NumericUpDown)Find("cyKns1_Value")).Value=140;
                Capture(form,Path.Combine(directory,"sensing-cylinders.png"));
                SelectSetting("knMode",0);SelectSetting("knHold",0);SelectSetting("knWindow",0);
            }
            tree.SelectedNode=tree.Nodes[4].Nodes[7];Application.DoEvents();
            if(!Find("kcMode").Visible||Find("kcStep").Visible||Find("cyKcRangeGrid").Visible)throw new InvalidOperationException("Control disabled");
            if(code=="en"){
                SelectSetting("kcMode",1);Application.DoEvents();
                if(!Find("kcMax").Visible||Find("kcReset").Visible||ReadCell("kcMax")!=10||ReadCell("kcStep")!=.5m||
                    ReadCell("cyKcRangeMap7")!=300||ReadCell("cyKcRangeValue39")!=20||ReadCell("cyKcRangeValue63")!=5||
                    ReadCell("cyKcRateValue7")!=.05m||ReadCell("cyKcRateValue47")!=.01m)throw new InvalidOperationException("Control settings");
                foreach(var prefix in new[]{"cyKcRate","cyKcRange"}){
                    foreach(var suffix in new[]{"Map0","Rpm0","Value0","Graph"})
                        if(Find(prefix+suffix).ContextMenuStrip==null)throw new InvalidOperationException(prefix+suffix);
                    foreach(int view in new[]{1,2,0}){
                        ((Button)Find(prefix+"View"+view)).PerformClick();Application.DoEvents();
                        if(Find(prefix+"Graph").Visible!=(view!=0)||Find(prefix+"Grid").Visible!=(view!=1))throw new InvalidOperationException(prefix+" views");
                    }
                }
                SelectSetting("kcMode",2);Application.DoEvents();
                if(Find("kcMax").Visible||!Find("kcReset").Visible||ReadCell("cyKcTrimMap5")!=160||Find("cyKcTrimValue0").ContextMenuStrip==null)throw new InvalidOperationException("Control trim");
                ((NumericUpDown)Find("cyKcTrimValue0")).Value=1;
                ((Button)Find("kcReset")).PerformClick();
                if(ReadCell("cyKcTrimValue0")!=0||ReadCell("cyKcRangeValue0")!=25)throw new InvalidOperationException("Control reset");
                foreach(var name in new[]{"cyKcRange","cyKcRate","cyKcTrim"}){
                    var grid=Find(name+"Grid");
                    foreach(var point in new[]{grid.Controls.OfType<NumericUpDown>().First(n=>!n.Visible && n.Name.Length>0), (NumericUpDown)Find(name+"Value0")}){
                    var editors=new[]{grid}.Concat(grid.Controls.OfType<StartWindow.MatrixCanvas>()).SelectMany(c=>c.Controls.OfType<NumericUpDown>());
                    StartWindow.MatrixCanvas.FocusCell(point);
                    if(!editors.Any(n=>n.Visible && n.Tag==point))
                        throw new InvalidOperationException("Shared cell editor "+name);
                    foreach(var number in editors.Where(n=>n.Visible)){
                        var editor=number.Controls.OfType<TextBoxBase>().Single();
                        int spare=number.ClientSize.Width-editor.Right;
                        if(Math.Abs(editor.Left-spare)>1||editor.ClientSize.Width<TextRenderer.MeasureText(editor.Text,editor.Font).Width)
                            throw new InvalidOperationException("Clipped or off-center: "+number.Name+" "+editor.Text+" width "+editor.ClientSize.Width);
                    }
                    }
                }
                Capture(form,Path.Combine(directory,"knock-control.png"));
                ((Panel)Find("knockControlPage")).Controls.OfType<Panel>().First(p=>p.AutoScroll).ScrollControlIntoView(Find("kcReset"));
                Application.DoEvents();
                Capture(form,Path.Combine(directory,"knock-control-trim.png"));
                SelectSetting("kcMode",0);
            }
            tree.Nodes[12].Expand();tree.SelectedNode=tree.Nodes[12].Nodes[0];Application.DoEvents();
            if(StartWindow.OutputChoices("GP").Count()!=221||StartWindow.OutputChoices("GP","Always on").First().Value!="Always on"||StartWindow.OutputChoices("Virtual").Count()!=220||
               StartWindow.OutputChoices("INJ").Count()!=221||StartWindow.OutputChoices("IGN").Count()!=221||
               Find("outValueINJ16").Text!="Disabled"||Find("outPinINJ1").Text!="LS1  PD7  J102/3"||
               Find("outPinIGN12").Text!="IGN12  PG2  J102/25"||
               Find("outValueIGN12").Text!=StartWindow.ProteusDefault("IGN",12,((ComboBox)Find("count")).SelectedIndex+1)||
               Find("outValueVirtual12").Text!="Disabled"||Find("outTestGP1").Enabled)throw new InvalidOperationException("Output banks");
            if(code=="en"){
                Capture(form,Path.Combine(directory,"outputs.png"));
                StartWindow.VerifyOutputStorage();ProteusUsb.VerifyModes();
                var outputCount=(ComboBox)Find("count");
                int originalOutputCount=outputCount.SelectedIndex;
                foreach(int n in new[]{4,6,12}){
                    outputCount.SelectedIndex=n-1;
                    for(int i=1;i<=12;i++){
                        if(Find("outValueINJ"+i).Text!=(i<=n?"Injector output":"Disabled")||
                           Find("outValueIGN"+i).Text!=(i<=n?"Ignition output":"Disabled"))
                            throw new InvalidOperationException("Proteus cylinder routing "+n+"/"+i);
                    }
                }
                outputCount.SelectedIndex=originalOutputCount;
                var outputScroll=(Panel)Find("outValueGP1").Parent!.Parent!.Parent!;
                outputScroll.AutoScrollPosition=new Point(0,outputScroll.DisplayRectangle.Height);
                if(!Find("outValueVirtual12").Visible)throw new InvalidOperationException("Output scroll to last row");
                outputScroll.AutoScrollPosition=Point.Empty;
                if(!Find("outValueGP1").Visible)throw new InvalidOperationException("Output scroll to first row");
                var outputTree=tree.Nodes[12];
                if(outputTree.Nodes.Count!=2)throw new InvalidOperationException("Unexpected default output pages");
                form.AssignOutput("GP1","Electric waterpump control (on/off)");
                if(outputTree.Nodes.Count!=3||outputTree.Nodes[2].Text!="Waterpump Control"||form.OutputHelpTopic("GP1")!=StartWindow.HelpTopic.PumpRelay)
                    throw new InvalidOperationException("Relay pump navigation");
                tree.SelectedNode=outputTree.Nodes[2];Application.DoEvents();
                var relayMode=(ComboBox)Find("pumpTargetMode");
                var relayWarmup=(ComboBox)Find("pumpWarmup");
                var relayFixed=(NumericUpDown)Find("pumpTargetFixed");
                if(relayMode.Text!="Fixed value"||relayWarmup.Text!="Pulse on/off"||relayFixed.Value!=80||
                    ((NumericUpDown)Find("pumpBand")).Value!=3||((NumericUpDown)Find("pumpOff")).Value!=0||
                    ((NumericUpDown)Find("pumpStopped")).Value!=0||Find("pumpStart").Enabled||Find("pumpStop").Enabled)
                    throw new InvalidOperationException("Relay pump defaults");
                Capture(form,Path.Combine(directory,"pump-relay.png"));
                relayWarmup.SelectedIndex=1;relayMode.SelectedIndex=1;Application.DoEvents();
                var relayCell=(NumericUpDown)Find("pumpTargetExtraValue0");
                relayMode.SelectedIndex=0;
                relayMode.SelectedIndex=1;
                if(form.Controls.Find("pumpTargetExtraValue0",true).Single()!=relayCell)
                    throw new InvalidOperationException("Recreated waterpump table");
                if(relayWarmup.Text!="Constant duty"||relayFixed.Visible||!relayCell.Visible||relayCell.Value!=0||
                    relayCell.DecimalPlaces!=1||relayCell.ContextMenuStrip==null||
                    new[]{"pumpType","pumpHz","pumpMin","pumpMax","pumpDuty"}.Any(k=>form.Controls.Find(k,true).Length!=0))
                    throw new InvalidOperationException("Relay pump table");
                Capture(form,Path.Combine(directory,"pump-relay-table.png"));
                ((StartWindow.AxisButton)Find("pumpTargetExtraExpandedXSlot")).AddSource("RPM");
                ((StartWindow.AxisButton)Find("pumpTargetExtraExpandedYSlot")).AddSource("Throttle position (%)");
                foreach(int view in new[]{1,2,0}){
                    ((Button)Find("pumpTargetExtraView"+view)).PerformClick();Application.DoEvents();
                    if(Find("pumpTargetExtraGraph").Visible!=(view!=0))throw new InvalidOperationException("Relay pump view");
                }
                relayMode.SelectedIndex=0;
                tree.SelectedNode=outputTree.Nodes[0];Application.DoEvents();
                tree.SelectedNode=outputTree.Nodes[2];Application.DoEvents();
                if(Find("pumpWarmup").Text!="Constant duty"||((NumericUpDown)Find("pumpTargetFixed")).Value!=80)
                    throw new InvalidOperationException("Relay pump persistence");
                ((ComboBox)Find("pumpWarmup")).SelectedIndex=0;
                form.AssignOutput("GP1","Disabled");Application.DoEvents();
                if(outputTree.Nodes.Count!=2||tree.SelectedNode!=outputTree.Nodes[0])throw new InvalidOperationException("Relay pump removal");
                form.AssignOutput("GP1","Electric waterpump control (PWM)");
                if(outputTree.Nodes.Count!=3||outputTree.Nodes[2].Text!="Waterpump Control"||form.OutputHelpTopic("GP1")!=StartWindow.HelpTopic.PumpPwm)
                    throw new InvalidOperationException("PWM waterpump navigation");
                tree.SelectedNode=outputTree.Nodes[2];Application.DoEvents();
                var pwmPumpType=(ComboBox)Find("pumpType");
                var pwmWarmup=(ComboBox)Find("pumpWarmup");
                var pwmTarget=(ComboBox)Find("pumpTargetMode");
                if(pwmPumpType.SelectedIndex!=0||pwmWarmup.Text!="Pulse on/off"||pwmTarget.Text!="Fixed value"||
                    !pwmPumpType.Items.Cast<string>().SequenceEqual(new[]{"Regular PWM","Pierburg CWA400","Pierburg CWA400 Inverted","BSD-bus control"})||
                    Find("pumpStart").Enabled||Find("pumpStop").Enabled)
                    throw new InvalidOperationException("PWM waterpump settings");
                foreach(var (id,pumpExpected) in new[]{("pumpTargetFixed",80),("pumpBand",3),("pumpHz",150),("pumpMin",40),("pumpMax",100),("pumpDuty",60),("pumpOff",0),("pumpStopped",0)}){
                    if(!Find(id).Visible||((NumericUpDown)Find(id)).Value!=pumpExpected)throw new InvalidOperationException("PWM pump default "+id);
                }
                Capture(form,Path.Combine(directory,"pump-pwm.png"));
                pwmWarmup.SelectedIndex=1;
                foreach(int mode in new[]{1,2,3,0}){
                    pwmPumpType.SelectedIndex=mode;Application.DoEvents();
                    if(Find("pumpHz").Visible!=(mode==0)||!Find("pumpMin").Visible||!Find("pumpMax").Visible||!Find("pumpDuty").Visible)
                        throw new InvalidOperationException("PWM pump conditional fields "+mode);
                }
                pwmTarget.SelectedIndex=1;Application.DoEvents();
                if(Find("pumpTargetFixed").Visible||!StartWindow.MatrixCanvas.Displayed(Find("pumpTargetExtraValue0"))||Find("pumpTargetExtraValue0").ContextMenuStrip==null)
                    throw new InvalidOperationException("PWM pump table");
                Capture(form,Path.Combine(directory,"pump-pwm-table.png"));
                pwmTarget.SelectedIndex=0;pwmWarmup.SelectedIndex=0;
                form.AssignOutput("GP1","Disabled");Application.DoEvents();
                if(outputTree.Nodes.Count!=2||tree.SelectedNode!=outputTree.Nodes[0])throw new InvalidOperationException("PWM pump removal");
                form.AssignOutput("GP1","Engine starter motor");
                if(outputTree.Nodes.Count!=3||outputTree.Nodes[2].Text!="Starter motor control"||form.OutputHelpTopic("GP1")!=StartWindow.HelpTopic.StarterMotor)
                    throw new InvalidOperationException("Starter navigation");
                tree.SelectedNode=outputTree.Nodes[2];Application.DoEvents();
                var startChoice=(ComboBox)Find("starterMode");
                var startSafety=(ComboBox)Find("starterSafety");
                var startDuration=(NumericUpDown)Find("starterDuration");
                if(startChoice.Text!="Auto engine start button"||startSafety.Text!="None"||
                    !startSafety.Items.Cast<string>().SequenceEqual(new[]{"None","Brake input","Clutch input","Neutral switch input"})||
                    ((NumericUpDown)Find("starterRpm")).Value!=300||!startDuration.Visible||startDuration.Value!=4||
                    Find("starterStop").Text!="Enabled"||!Find("starterTest").Visible||Find("starterTest").Enabled)
                    throw new InvalidOperationException("Starter defaults");
                Capture(form,Path.Combine(directory,"starter-auto.png"));
                startChoice.SelectedIndex=0;
                foreach(int safetyIndex in new[]{0,1,2,3}){
                    startSafety.SelectedIndex=safetyIndex;Application.DoEvents();
                    if(startChoice.Text!="Manual starter control"||startDuration.Visible||!Find("starterStop").Visible||Find("starterTest").Enabled)
                        throw new InvalidOperationException("Manual starter");
                }
                ((ComboBox)Find("starterStop")).SelectedIndex=0;
                Capture(form,Path.Combine(directory,"starter-manual.png"));
                tree.SelectedNode=outputTree.Nodes[0];Application.DoEvents();
                tree.SelectedNode=outputTree.Nodes[2];Application.DoEvents();
                if(Find("starterDuration").Visible||Find("starterSafety").Text!="Neutral switch input"||Find("starterStop").Text!="Disabled")
                    throw new InvalidOperationException("Starter persistence");
                ((ComboBox)Find("starterMode")).SelectedIndex=1;Application.DoEvents();
                if(!Find("starterDuration").Visible||((NumericUpDown)Find("starterDuration")).Value!=4)throw new InvalidOperationException("Starter duration");
                form.AssignOutput("GP1","Disabled");Application.DoEvents();
                if(outputTree.Nodes.Count!=2||tree.SelectedNode!=outputTree.Nodes[0])throw new InvalidOperationException("Starter removal");
                form.AssignOutput("GP1","Speedometer output");
                if(outputTree.Nodes.Count!=3||outputTree.Nodes[2].Text!="Speedometer output"||form.OutputHelpTopic("GP1")!=StartWindow.HelpTopic.Speedometer)
                    throw new InvalidOperationException("Speedometer assignment");
                tree.SelectedNode=outputTree.Nodes[2];Application.DoEvents();
                var speedoEnable=(ComboBox)Find("speedoMode");
                if(speedoEnable.Text!="Disabled"||Find("speedoPulses").Visible||Find("speedoSweep").Visible)throw new InvalidOperationException("Speedometer disabled");
                speedoEnable.SelectedIndex=1;Application.DoEvents();
                if(((NumericUpDown)Find("speedoPulses")).Value!=1000||Find("speedoMultiplier").Text!="1x"||
                    !Find("speedoFixed").Visible||Find("speedoTest").Visible||Find("speedoMax").Visible||Find("speedoShow1Hold").Visible)
                    throw new InvalidOperationException("Speedometer defaults");
                Capture(form,Path.Combine(directory,"speedometer.png"));
                speedoEnable.SelectedIndex=2;
                ((ComboBox)Find("speedoMultiplier")).SelectedIndex=1;
                ((ComboBox)Find("speedoCalibration")).SelectedIndex=1;
                for(int delayIndex=1;delayIndex<=4;delayIndex++){
                    ((ComboBox)Find("speedoSweep")).SelectedIndex=delayIndex;Application.DoEvents();
                    if(!Find("speedoMax").Visible)throw new InvalidOperationException("Speedometer sweep");
                }
                for(int displayIndex=1;displayIndex<=3;displayIndex++){
                    var displayKey="speedoShow"+displayIndex;
                    ((ComboBox)Find(displayKey)).SelectedIndex=displayIndex==2?2:1;Application.DoEvents();
                    if(!Find(displayKey+"Hold").Visible||Find(displayKey+"Source").Text!="Tune Selector"||((NumericUpDown)Find(displayKey+"High")).Value!=100)
                        throw new InvalidOperationException("Speedometer presentation");
                }
                var speedoCell=(NumericUpDown)Find("speedoAdjustExtraValue0");
                if(!speedoCell.Visible||speedoCell.Value!=0||speedoCell.DecimalPlaces!=1||speedoCell.ContextMenuStrip==null||
                    Find("speedoFixed").Visible||!Find("speedoTest").Visible)throw new InvalidOperationException("Speedometer table");
                Capture(form,Path.Combine(directory,"speedometer-test.png"));
                ((StartWindow.AxisButton)Find("speedoAdjustExtraExpandedXSlot")).AddSource("RPM");
                ((StartWindow.AxisButton)Find("speedoAdjustExtraExpandedYSlot")).AddSource("Throttle position (%)");
                foreach(int view in new[]{1,2,0}){
                    ((Button)Find("speedoAdjustExtraView"+view)).PerformClick();Application.DoEvents();
                    if(Find("speedoAdjustExtraGraph").Visible!=(view!=0))throw new InvalidOperationException("Speedometer view");
                }
                tree.SelectedNode=outputTree.Nodes[0];Application.DoEvents();
                tree.SelectedNode=outputTree.Nodes[2];Application.DoEvents();
                if(Find("speedoMultiplier").Text!="10x"||Find("speedoMode").Text!="Test mode"||!Find("speedoShow3Hold").Visible)
                    throw new InvalidOperationException("Speedometer persistence");
                form.AssignOutput("GP1","Disabled");Application.DoEvents();
                if(outputTree.Nodes.Count!=2||tree.SelectedNode!=outputTree.Nodes[0])throw new InvalidOperationException("Speedometer removal");
                foreach(int syncNumber in new[]{1,2}){
                    string syncSuffix=syncNumber==1?"":"2";
                    string syncLabel=syncNumber==1?"one":"two";
                    form.AssignOutput("GP1",$"Sync Pulse Output {syncNumber} [GEN2 only]");
                    if(outputTree.Nodes.Count!=3||outputTree.Nodes[2].Text!=$"Sync Pulse Out {syncNumber}"||form.OutputHelpTopic("GP1")!=StartWindow.HelpTopic.SyncPulse)
                        throw new InvalidOperationException("Sync pulse assignment");
                    tree.SelectedNode=outputTree.Nodes[2];Application.DoEvents();
                    var syncCountBox=(ComboBox)Find("syncCount");
                    var syncUnitsBox=(ComboBox)Find("syncUnits");
                    if(syncCountBox.Items.Count!=13||syncCountBox.SelectedIndex!=0||Find("syncEnabled").Text!="Disabled"||
                        Find("syncPolarity").Text!="Idle off"||Find("syncDirection").Text!="After base angle"||
                        syncUnitsBox.Text!="Time"||Find("syncBase1").Visible||form.Controls.Find("syncAngle"+syncSuffix+"ExtraValue0",true).Any(c=>c.Visible))
                        throw new InvalidOperationException("Sync pulse defaults");
                    Capture(form,Path.Combine(directory,"sync-"+syncLabel+".png"));
                    for(int syncN=1;syncN<=12;syncN++){
                        syncCountBox.SelectedIndex=syncN;Application.DoEvents();
                        for(int syncK=1;syncK<=12;syncK++)
                            if(Find("syncBase"+syncK).Visible!=(syncK<=syncN))throw new InvalidOperationException("Sync pulse count");
                    }
                    ((NumericUpDown)Find("syncBase12")).Value=42.5m;
                    ((ComboBox)Find("syncPolarity")).SelectedIndex=1;
                    ((ComboBox)Find("syncDirection")).SelectedIndex=1;
                    syncUnitsBox.SelectedIndex=1;Application.DoEvents();
                    if(form.Controls.Find("syncTime"+syncSuffix+"ExtraValue0",true).Any(c=>c.Visible))throw new InvalidOperationException("Sync pulse units");
                    Capture(form,Path.Combine(directory,"sync-"+syncLabel+"-angle.png"));
                    syncCountBox.SelectedIndex=0;
                    foreach(string syncId in new[]{"syncOffset","syncTime","syncAngle"}){
                        syncUnitsBox.SelectedIndex=syncId=="syncAngle"?1:0;Application.DoEvents();
                        var syncCell=(NumericUpDown)Find(syncId+syncSuffix+"ExtraValue0");
                        if(!syncCell.Visible||syncCell.Value!=0||syncCell.DecimalPlaces!=(syncId=="syncTime"?3:1)||syncCell.ContextMenuStrip==null)
                            throw new InvalidOperationException("Sync table "+syncId);
                        ((StartWindow.AxisButton)Find(syncId+syncSuffix+"ExtraExpandedXSlot")).AddSource("RPM");
                        ((StartWindow.AxisButton)Find(syncId+syncSuffix+"ExtraExpandedYSlot")).AddSource("Throttle position (%)");
                        foreach(int view in new[]{1,2,0}){
                            ((Button)Find(syncId+syncSuffix+"ExtraView"+view)).PerformClick();Application.DoEvents();
                            if(Find(syncId+syncSuffix+"ExtraGraph").Visible!=(view!=0))throw new InvalidOperationException("Sync view "+syncId);
                        }
                    }
                    syncCountBox.SelectedIndex=12;
                    Find("syncDescription").Text="Pulse "+syncNumber;
                    tree.SelectedNode=outputTree.Nodes[0];Application.DoEvents();
                    tree.SelectedNode=outputTree.Nodes[2];Application.DoEvents();
                    if(Find("syncDescription").Text!="Pulse "+syncNumber||Find("syncUnits").Text!="Angle"||((NumericUpDown)Find("syncBase12")).Value!=42.5m)
                        throw new InvalidOperationException("Sync pulse persistence");
                    if(syncNumber==2){
                        form.AssignOutput("GP2","Sync Pulse Output 1 [GEN2 only]");Application.DoEvents();
                        if(outputTree.Nodes.Count!=4||outputTree.Nodes[2].Text!="Sync Pulse Out 1"||outputTree.Nodes[3].Text!="Sync Pulse Out 2")
                            throw new InvalidOperationException("Sync pair order");
                        tree.SelectedNode=outputTree.Nodes[2];Application.DoEvents();
                        if(Find("syncDescription").Text!="Pulse 1"||!StartWindow.MatrixCanvas.Displayed(Find("syncOffsetExtraValue0")))
                            throw new InvalidOperationException("First sync configuration");
                        tree.SelectedNode=outputTree.Nodes[3];Application.DoEvents();
                        if(Find("syncDescription").Text!="Pulse 2"||!StartWindow.MatrixCanvas.Displayed(Find("syncOffset2ExtraValue0")))
                            throw new InvalidOperationException("Second sync configuration");
                        form.AssignOutput("GP2","Disabled");Application.DoEvents();
                    }
                    form.AssignOutput("GP1","Disabled");Application.DoEvents();
                    if(outputTree.Nodes.Count!=2||tree.SelectedNode!=outputTree.Nodes[0])throw new InvalidOperationException("Sync pulse removal");
                }
                form.AssignOutput("GP1","TDC Pulse");
                if(outputTree.Nodes.Count!=3||outputTree.Nodes[2].Text!="TDC Pulse"||form.OutputHelpTopic("GP1")!=StartWindow.HelpTopic.TdcPulse||
                    StartWindow.TopicFile(form.OutputHelpTopic("GP1"))!="output_functions-tdc_pulse.html")
                    throw new InvalidOperationException("TDC pulse assignment");
                tree.SelectedNode=outputTree.Nodes[2];Application.DoEvents();
                var tdcSelector=(ComboBox)Find("tdcCylinder");
                if(!tdcSelector.Visible||tdcSelector.SelectedIndex!=0||tdcSelector.Items.Count!=12)
                    throw new InvalidOperationException("TDC pulse defaults");
                Capture(form,Path.Combine(directory,"tdc-pulse.png"));
                for(int tdcIndex=0;tdcIndex<12;tdcIndex++){
                    tdcSelector.SelectedIndex=tdcIndex;Application.DoEvents();
                    if(tdcSelector.Text!=$"Cylinder {tdcIndex+1}"||outputTree.Nodes.Count!=3)
                        throw new InvalidOperationException("TDC cylinder selection");
                }
                tree.SelectedNode=outputTree.Nodes[0];Application.DoEvents();
                tree.SelectedNode=outputTree.Nodes[2];Application.DoEvents();
                if(Find("tdcCylinder").Text!="Cylinder 12")throw new InvalidOperationException("TDC pulse persistence");
                form.AssignOutput("GP1","Disabled");Application.DoEvents();
                if(outputTree.Nodes.Count!=2||tree.SelectedNode!=outputTree.Nodes[0])throw new InvalidOperationException("TDC pulse removal");
                form.AssignOutput("GP1","Water/Methanol injection system");
                if(outputTree.Nodes.Count!=3||outputTree.Nodes[2].Text!="Water/Methanol Injection"||form.OutputHelpTopic("GP1")!=StartWindow.HelpTopic.WaterMeth)
                    throw new InvalidOperationException("Water/methanol assignment");
                tree.SelectedNode=outputTree.Nodes[2];Application.DoEvents();
                if(Find("wmEnable").Text!="Disable"||((NumericUpDown)Find("wmMap")).Value!=150||Find("wmLevel").Text!="Error code, Base boost and Stop pump"||
                    Find("wmDelay").Visible||Find("wmFlowValue").Visible)throw new InvalidOperationException("Water/methanol defaults");
                SelectSetting("wmEnable",2);SelectSetting("wmLevel",1);SelectSetting("wmCorrection",1);
                if(!Find("wmDelay").Visible||!Find("wmFlowValue").Visible||((NumericUpDown)Find("wmDelay")).Value!=.20m||((NumericUpDown)Find("wmFlowValue")).Value!=30||
                    Find("wmFlowValue").ContextMenuStrip==null)throw new InvalidOperationException("Water/methanol correction");
                Capture(form,Path.Combine(directory,"water-methanol.png"));
                tree.SelectedNode=outputTree.Nodes[0];Application.DoEvents();
                tree.SelectedNode=outputTree.Nodes[2];Application.DoEvents();
                if(!Find("wmFlowValue").Visible||Find("wmEnable").Text!="Enabled by digital input"||Find("wmLevel").Text!="Error code")
                    throw new InvalidOperationException("Water/methanol persistence");
                SelectSetting("wmCorrection",0);
                if(Find("wmFlowValue").Visible||Find("wmDelay").Visible)throw new InvalidOperationException("Water/methanol hide");
                form.AssignOutput("GP1","Disabled");Application.DoEvents();
                if(outputTree.Nodes.Count!=2||tree.SelectedNode!=outputTree.Nodes[0])throw new InvalidOperationException("Water/methanol removal");
                form.AssignOutput("GP1","AC magnetic clutch");
                if(outputTree.Nodes.Count!=3||outputTree.Nodes[2].Text!="AirCon Control")throw new InvalidOperationException("AirCon assignment");
                tree.SelectedNode=outputTree.Nodes[2];Application.DoEvents();
                var acPanel=Find("airConPage");
                string[] acKeys=["acCutTps","acMinRpm","acMaxRpm","acDelay","acRestart","acMinPressure","acMaxPressure"];
                if(!acPanel.Visible||HelpIcons(acPanel).Count()!=7||HelpIcons(acPanel).Any(c=>c.Name!="topicHelpAirCon")||
                    !acKeys.Select(k=>((NumericUpDown)Find(k)).Value).SequenceEqual(new decimal[]{85,0,8000,0,2,0,0}))
                    throw new InvalidOperationException("AirCon settings");
                Capture(form,Path.Combine(directory,"aircon.png"));
                form.AssignOutput("GP2","AC magnetic clutch");
                form.AssignOutput("GP1","Disabled");
                if(outputTree.Nodes.Count!=3||!acPanel.Visible)throw new InvalidOperationException("AirCon shared assignment");
                form.AssignOutput("GP2","Disabled");Application.DoEvents();
                if(outputTree.Nodes.Count!=2||tree.SelectedNode!=outputTree.Nodes[0]||acPanel.Visible)
                    throw new InvalidOperationException("Last AirCon assignment removed");
                form.AssignOutput("GP1","Alternator voltage control");
                if(outputTree.Nodes.Count!=3||outputTree.Nodes[2].Text!="Alternator control")throw new InvalidOperationException("Alternator assignment");
                tree.SelectedNode=outputTree.Nodes[2];Application.DoEvents();
                if(!Find("alternatorPage").Visible||!HelpIcons(Find("alternatorPage")).Any(c=>c.Name=="topicHelpAlternator")||((ComboBox)Find("altEnabled")).SelectedIndex!=0||
                    ((ComboBox)Find("altPolarity")).Items.Count!=2||
                    !new[]{"altVoltageFixed","altFrequency","altP","altI","altMin","altDutyFixed"}
                        .Select(k=>((NumericUpDown)Find(k)).Value).SequenceEqual(new decimal[]{14.20m,1000,20,20,0,90}))
                    throw new InvalidOperationException("Alternator defaults");
                StartWindow.VerifyAlternatorStorage();StartWindow.VerifyMainStorage();StartWindow.VerifyAutoTune();
        StartWindow.VerifySensorProfile();
        StartWindow.VerifyEngineProfile();
        StartWindow.VerifyActuators();
        StartWindow.VerifyPhysicalOutputs();
        ProteusUsb.VerifyPadRead();
                Capture(form,Path.Combine(directory,"alternator.png"));
                ((ComboBox)Find("altEnabled")).SelectedIndex=1;
                foreach(string id in new[]{"altVoltage","altDuty"}){
                    ((ComboBox)Find(id+"Mode")).SelectedIndex=1;Application.DoEvents();
                    var altTableCell=(NumericUpDown)Find(id+"ExtraValue0");
                    if(!altTableCell.Visible||altTableCell.Value!=0||altTableCell.DecimalPlaces!=(id=="altVoltage"?2:1)||altTableCell.ContextMenuStrip==null||Find(id+"Fixed").Visible)
                        throw new InvalidOperationException("Alternator table "+id);
                }
                Capture(form,Path.Combine(directory,"alternator-tables.png"));
                foreach(string id in new[]{"altVoltage","altDuty"}){
                    ((StartWindow.AxisButton)Find(id+"ExtraExpandedXSlot")).AddSource("RPM");
                    ((StartWindow.AxisButton)Find(id+"ExtraExpandedYSlot")).AddSource("Throttle position (%)");
                    foreach(int view in new[]{1,2,0}){
                        ((Button)Find(id+"ExtraView"+view)).PerformClick();Application.DoEvents();
                        if(Find(id+"ExtraGraph").Visible!=(view!=0))throw new InvalidOperationException("Alternator view "+id);
                    }
                    ((ComboBox)Find(id+"Mode")).SelectedIndex=0;
                    if(((NumericUpDown)Find(id+"Fixed")).Value!=(id=="altVoltage"?14.20m:90m))throw new InvalidOperationException("Lost fixed value");
                }
                form.AssignOutput("GP2","Alternator voltage control");
                form.AssignOutput("GP1","Disabled");
                if(!Find("alternatorPage").Visible||outputTree.Nodes.Count!=3)throw new InvalidOperationException("Shared alternator");
                form.AssignOutput("GP2","Disabled");Application.DoEvents();
                if(outputTree.Nodes.Count!=2||tree.SelectedNode!=outputTree.Nodes[0])throw new InvalidOperationException("Alternator removal");
                using var picker=new StartWindow.OutputPicker("GP","Disabled");
                picker.Search.Text="boost solenoid";
                var matches=picker.Choices.Nodes;
                if(matches.Count!=1||matches[0].Nodes.Count!=5)throw new InvalidOperationException("Output search");
                matches[0].Nodes[3].Checked=true;
                if(picker.Choice!="Boost solenoid (simple/open loop)")throw new InvalidOperationException("Output choice");
                form.AssignOutput("GP1",picker.Choice);
                if(Find("outValueGP1").Text!=picker.Choice)throw new InvalidOperationException("Output assignment");
                ((Button)Find("outClearGP1")).PerformClick();
                if(Find("outValueGP1").Text!="Disabled")throw new InvalidOperationException("Output clear");
            }
            tree.SelectedNode=tree.Nodes[12].Nodes[1];Application.DoEvents();
            foreach(string id in Enumerable.Range(1,12).Select(i=>"modeIGN"+i).Concat(new[]{"modeVoltage","modeBridge1","modeBridge2"})){
                var mode=(ComboBox)Find(id);
                if(!mode.Visible||mode.Enabled||mode.Items.Count!=1||mode.Text!=(id.StartsWith("modeBridge")?"TLE9201SG":id=="modeVoltage"?"5 V":"5 V push-pull")||mode.SelectedIndex!=0)throw new InvalidOperationException(id);
            }
            if(Find("modeINJ1").Visible)throw new InvalidOperationException("Injection flyback");
            if(code=="en"){
                Capture(form,Path.Combine(directory,"output-modes.png"));
                tree.SelectedNode=tree.Nodes[12].Nodes[0];
                form.AssignOutput("INJ1","Boost solenoid (simple/open loop)");
                tree.SelectedNode=tree.Nodes[12].Nodes[1];Application.DoEvents();
                if(!Find("modeINJ1").Visible||Find("modeINJ1").Enabled||Find("modeINJ2").Visible)throw new InvalidOperationException("Flyback assignment");
                ((Panel)Find("modeScroll")).ScrollControlIntoView(Find("modeINJ1"));Application.DoEvents();
                Capture(form,Path.Combine(directory,"output-flyback.png"));
                form.AssignOutput("INJ1","Injector output");
            }
            tree.Nodes[12].Collapse();
            if(code=="en"){
                var boostRoot=tree.Nodes[6];
                if(boostRoot.Nodes.Count!=0)throw new InvalidOperationException("Unexpected boost menu");
                form.AssignOutput("Virtual1","Boost solenoid (simple/open loop)");
                boostRoot.Expand();MeasureFirst(boostRoot.Nodes[0]);
                if(!Find("ob1Grid").Visible||Find("ob2Grid").Visible||((NumericUpDown)Find("ob1Value87")).Value!=90)throw new InvalidOperationException("Boost defaults");
                var boostHelp=HelpIcons(Find("openBoostPage")).ToArray();
                if(boostHelp.Length==0||boostHelp.Any(c=>c.Name!="topicHelpOpenBoost"))throw new InvalidOperationException("Boost help");
                if(Find("ob1Grid").Top<Find("ob1View0").Bottom)throw new InvalidOperationException("Boost header overlap");
                Capture(form,Path.Combine(directory,"boost-open.png"));
                foreach(int view in new[]{1,2,0}){
                    ((Button)Find("ob1View"+view)).PerformClick();Application.DoEvents();
                    if(Find("ob1Grid").Visible!=(view!=1)||Find("ob1Graph").Visible!=(view!=0))throw new InvalidOperationException("Boost view");
                    if(view==2){
                        ((Panel)Find("openBoostPage")).Controls.OfType<Panel>().First(p=>p.AutoScroll).ScrollControlIntoView(Find("ob1Graph"));
                        Application.DoEvents();Capture(form,Path.Combine(directory,"boost-open-surface.png"));
                    }
                }
                foreach(string id in new[]{"obTps","obGear","obExtra"})((ComboBox)Find(id)).SelectedIndex=1;
                ((ComboBox)Find("obTargets")).SelectedIndex=2;
                ((ComboBox)Find("obValve")).SelectedIndex=0;
                Application.DoEvents();
                if(!Find("obHz").Visible||!Find("ob3ExtraGrid").Visible||!StartWindow.MatrixCanvas.Displayed(Find("ob2TpsValue5"))||!StartWindow.MatrixCanvas.Displayed(Find("ob1GearValue5")))throw new InvalidOperationException("Boost adjustments");
                ((Panel)Find("openBoostPage")).Controls.OfType<Panel>().First(p=>p.AutoScroll).ScrollControlIntoView(Find("ob1ExtraGrid"));Application.DoEvents();
                Capture(form,Path.Combine(directory,"boost-adjustments.png"));
                form.AssignOutput("GP2","Boost solenoid (simple/open loop) inverted");
                form.AssignOutput("Virtual1","Disabled");
                if(boostRoot.Nodes.Count!=1)throw new InvalidOperationException("Inverted boost");
                form.AssignOutput("GP2","Disabled");
                if(boostRoot.Nodes.Count!=0)throw new InvalidOperationException("Boost still visible");
                form.AssignOutput("Virtual1","Boost solenoid (closed loop)");
                boostRoot.Expand();tree.SelectedNode=boostRoot.Nodes[0];Application.DoEvents();
                var pidHelp=HelpIcons(Find("pidBoostPage")).ToArray();
                if(pidHelp.Length==0||pidHelp.Any(c=>c.Name!="topicHelpBoostPid"))throw new InvalidOperationException("PID help");
                if(form.Controls.Find("bpLimX0",true).Length!=0||form.Controls.Find("bpPTableValue",true).Length!=0||!Find("bpDutyGrid").Visible||Find("bpMap").Visible||Find("bpP").Visible||!Find("bpSpool").Visible||
                    ((NumericUpDown)Find("bpDutyValue63")).Value!=0||((NumericUpDown)Find("bpDutyValue40")).Value!=53.3m)
                    throw new InvalidOperationException("Base duty");
                Capture(form,Path.Combine(directory,"pid-base.png"));
                foreach(int view in new[]{1,2,0}){
                    ((Button)Find("bpDutyView"+view)).PerformClick();Application.DoEvents();
                    if(Find("bpDutyGrid").Visible!=(view!=1)||Find("bpDutyGraph").Visible!=(view!=0))throw new InvalidOperationException("PID views");
                    if(view==2)Capture(form,Path.Combine(directory,"pid-surface.png"));
                }
                SelectSetting("bpSpoolType",1);SelectSetting("bpMode",1);Application.DoEvents();
                if(!Find("bpMap").Visible||!Find("bpP").Visible||!Find("bpSpoolTableValue").Visible||Find("bpSplit").Visible)throw new InvalidOperationException("PID normal");
                SelectSetting("bpTables",1);SelectSetting("bpLimit",2);Application.DoEvents();
                if(!Find("bpPTableValue").Visible||Find("bpP").Visible||!Find("bpLimX0").Visible||((NumericUpDown)Find("bpLimX0")).Value!=-30)throw new InvalidOperationException("PID tables");
                Capture(form,Path.Combine(directory,"pid-tables.png"));
                SelectSetting("bpMode",2);SelectSetting("bpTables",0);SelectSetting("bpSplit",1);SelectSetting("bpLimit",1);Application.DoEvents();
                if(!Find("bpDDec").Visible||Find("bpMap").Visible||Find("bpControl").Visible||Find("bpSpoolTableValue").Visible)throw new InvalidOperationException("PID wastegate");
                Capture(form,Path.Combine(directory,"pid-wastegate.png"));
                form.AssignOutput("Virtual1","Boost solenoid (closed loop) inverted");
                tree.SelectedNode=tree.Nodes[0];tree.SelectedNode=boostRoot.Nodes[0];Application.DoEvents();
                if(!Find("bpDDec").Visible)throw new InvalidOperationException("PID restore");
                tree.SelectedNode=boostRoot.Nodes[1];Application.DoEvents();
                if(!Find("boostSolenoidsPage").Visible||((ComboBox)Find("bsEnable")).Items.Count!=4||
                    ((ComboBox)Find("bsValve")).Items.Count!=4||Find("bsLimits").Visible)throw new InvalidOperationException("Solenoid defaults");
                foreach(int preset in new[]{2,3,1}){
                    SelectSetting("bsValve",preset);
                    if(Find("bsDead").Visible||Find("bsOff").Visible)throw new InvalidOperationException("Solenoid preset");
                }
                SelectSetting("bsValve",0);Application.DoEvents();
                if(!Find("bsHz").Visible||((NumericUpDown)Find("bsHz")).Value!=20||Find("bsFrequencyValue").Visible)throw new InvalidOperationException("Fixed PWM");
                Capture(form,Path.Combine(directory,"solenoid-fixed.png"));
                SelectSetting("bsLimits",1);Application.DoEvents();
                foreach(var (id,initial) in new[]{("bsFrequency",25),("bsMinDuty",0),("bsMaxDuty",100)}){
                    var n=(NumericUpDown)Find(id+"Value");
                    if(!n.Visible||n.Value!=initial||!Find(id+"ExtraXSlot").Visible||!Find(id+"ExtraYSlot").Visible)throw new InvalidOperationException(id);
                }
                if(Find("bsHz").Visible||!Find("bsDead").Visible||!Find("bsMax").Visible)throw new InvalidOperationException("PWM limits");
                Capture(form,Path.Combine(directory,"solenoid-tables.png"));
                ((NumericUpDown)Find("bsFrequencyValue")).Value=31;
                SelectSetting("bsLimits",0);
                if(((NumericUpDown)Find("bsHz")).Value!=20||Find("bsMinDutyValue").Visible)throw new InvalidOperationException("Fixed PWM restore");
                SelectSetting("bsLimits",1);
                if(((NumericUpDown)Find("bsFrequencyValue")).Value!=31)throw new InvalidOperationException("PWM table restore");
                tree.SelectedNode=boostRoot.Nodes[2];Application.DoEvents();
                var btPage=Find("boostTargetsPage");
                var btHelp=HelpIcons(btPage).ToArray();
                if(btHelp.Length==0||btHelp.Any(c=>c.Name!="topicHelpBoostTargets"))throw new InvalidOperationException("Targets help");
                decimal TargetValue(string name)=>((NumericUpDown)Find(name)).Value;
                if(form.Controls.Find("bt2Grid",true).Length!=0||TargetValue("bt1Value19")!=100||TargetValue("bt1Value12")!=137.5m||TargetValue("bt1X2")!=6333)throw new InvalidOperationException("Target defaults");
                Capture(form,Path.Combine(directory,"targets.png"));
                foreach(int view in new[]{1,2,0}){
                    ((Button)Find("bt1View"+view)).PerformClick();Application.DoEvents();
                    if(Find("bt1Grid").Visible!=(view!=1)||Find("bt1Graph").Visible!=(view!=0))throw new InvalidOperationException("Targets views");
                    if(view==1){
                        btPage.Controls.OfType<Panel>().First(p=>p.AutoScroll).ScrollControlIntoView(Find("bt1Graph"));Application.DoEvents();
                        Capture(form,Path.Combine(directory,"targets-surface.png"));
                    }
                }
                for(int m=0;m<4;m++){
                    SelectSetting("btCount",m);SelectSetting("btRamp",m);Application.DoEvents();
                    if(ShownField("bt2Grid")!=(m>0)||ShownField("bt3Grid")!=(m>1)||Find("btDirection").Visible!=(m>0)||
                       Find("btFixed").Visible!=(m==1)||StartWindow.MatrixCanvas.Displayed(Find("btGearValue5"))!=(m==2)||Find("btRateValue").Visible!=(m==3))
                        throw new InvalidOperationException("Target mode "+m);
                }
                SelectSetting("bt1Enable",1);SelectSetting("bt1Second",1);SelectSetting("bt2Enable",1);SelectSetting("bt3Enable",1);
                if(!StartWindow.MatrixCanvas.Displayed(Find("bt1ExtraValue0"))||TargetValue("bt1ExtraValue0")!=-100||!Find("bt1Extra2Value").Visible||
                   !Find("bt2ExtraValue").Visible||!Find("bt3ExtraValue").Visible||TargetValue("bt2Value3")!=0)throw new InvalidOperationException("Target adjustments");
                tree.SelectedNode=tree.Nodes[0];tree.SelectedNode=boostRoot.Nodes[2];Application.DoEvents();
                if(!Find("bt3ExtraValue").Visible)throw new InvalidOperationException("Target restore");
                form.AssignOutput("Virtual1","Disabled");
                if(boostRoot.Nodes.Count!=0)throw new InvalidOperationException("PID still visible");
                var sport=tree.Nodes[7];
                sport.Expand();tree.SelectedNode=sport.Nodes[0];Application.DoEvents();
                var alPage=Find("antiLagPage");
                var alScroll=alPage.Controls.OfType<Panel>().First(p=>p.AutoScroll);
                var alHelp=HelpIcons(alPage).ToArray();
                if(!Find("alEnable").Visible||Find("alTimeout").Visible||alHelp.Length==0||alHelp.Any(c=>c.Name!="topicHelpAntiLag"))throw new InvalidOperationException("Anti-lag disabled");
                const string lambdaRelayFunction="Lambda module relay";
                var relayTreeCount=tree.GetNodeCount(true);
                if(StartWindow.OutputChoices("GP",lambdaRelayFunction).Single().Value!=lambdaRelayFunction)
                    throw new InvalidOperationException("Lambda relay search");
                form.AssignOutput("GP1",lambdaRelayFunction);Application.DoEvents();
                if(Find("outValueGP1").Text!=lambdaRelayFunction||form.OutputHelpTopic("GP1")!=StartWindow.HelpTopic.LambdaRelay||
                    StartWindow.TopicFile(form.OutputHelpTopic("GP1"))!="output_functions-lambda_module_relay.html"||
                    tree.GetNodeCount(true)!=relayTreeCount)
                    throw new InvalidOperationException("Lambda relay assignment");
                form.AssignOutput("GP1","Disabled");Application.DoEvents();
                if(form.OutputHelpTopic("GP1")!=StartWindow.HelpTopic.OutputConfig||tree.GetNodeCount(true)!=relayTreeCount)
                    throw new InvalidOperationException("Lambda relay removal");
                const string linOutputFunction="LIN Bus 1 Output (GEN2 ONLY)";
                if(StartWindow.OutputChoices("GP","LIN Bus").Single().Value!=linOutputFunction)
                    throw new InvalidOperationException("LIN output search");
                form.AssignOutput("GP1",linOutputFunction);Application.DoEvents();
                if(Find("outValueGP1").Text!=linOutputFunction||form.OutputHelpTopic("GP1")!=StartWindow.HelpTopic.LinOutput||
                    StartWindow.TopicFile(form.OutputHelpTopic("GP1"))!="output_functions-lin_bus_1_output.html"||
                    Find("outTestGP1").Enabled||tree.GetNodeCount(true)!=relayTreeCount)
                    throw new InvalidOperationException("Offline LIN output assignment");
                form.AssignOutput("GP1","Disabled");Application.DoEvents();
                if(form.OutputHelpTopic("GP1")!=StartWindow.HelpTopic.OutputConfig||tree.GetNodeCount(true)!=relayTreeCount)
                    throw new InvalidOperationException("LIN output removal");
                const string purgeFunction="Nitrous purge solenoid";
                if(StartWindow.OutputChoices("GP","Nitrous purge").Single().Value!=purgeFunction)
                    throw new InvalidOperationException("Nitrous purge search");
                form.AssignOutput("GP1",purgeFunction);Application.DoEvents();
                if(Find("outValueGP1").Text!=purgeFunction||form.OutputHelpTopic("GP1")!=StartWindow.HelpTopic.NitrousPurge||
                    StartWindow.TopicFile(form.OutputHelpTopic("GP1"))!="output_functions-nitrous_purge.html"||
                    Find("outTestGP1").Enabled||tree.GetNodeCount(true)!=relayTreeCount)
                    throw new InvalidOperationException("Offline nitrous purge assignment");
                form.AssignOutput("GP1","Disabled");Application.DoEvents();
                if(form.OutputHelpTopic("GP1")!=StartWindow.HelpTopic.OutputConfig||tree.GetNodeCount(true)!=relayTreeCount)
                    throw new InvalidOperationException("Nitrous purge removal");
                const string pwmTestFunction="PWM test (20Hz 50%)";
                if(StartWindow.OutputChoices("GP","PWM test").Single().Value!=pwmTestFunction)
                    throw new InvalidOperationException("PWM test search");
                form.AssignOutput("GP1",pwmTestFunction);Application.DoEvents();
                if(Find("outValueGP1").Text!=pwmTestFunction||form.OutputHelpTopic("GP1")!=StartWindow.HelpTopic.PwmTest||
                    StartWindow.TopicFile(form.OutputHelpTopic("GP1"))!="output_functions-pwm_test_20hz_50_percent_duty.html"||
                    Find("outTestGP1").Enabled||tree.GetNodeCount(true)!=relayTreeCount)
                    throw new InvalidOperationException("Offline PWM test assignment");
                form.AssignOutput("GP1","Disabled");Application.DoEvents();
                if(form.OutputHelpTopic("GP1")!=StartWindow.HelpTopic.OutputConfig||tree.GetNodeCount(true)!=relayTreeCount)
                    throw new InvalidOperationException("PWM test removal");
                const string solenoidFunction="Anti-lag air solenoid";
                var outputCount=tree.Nodes[12].Nodes.Count;
                var sportCount=sport.Nodes.Count;
                if(StartWindow.OutputChoices("GP",solenoidFunction).Single().Value!=solenoidFunction)
                    throw new InvalidOperationException("Anti-lag output search");
                form.AssignOutput("GP1",solenoidFunction);
                if(Find("outValueGP1").Text!=solenoidFunction||form.OutputHelpTopic("GP1")!=StartWindow.HelpTopic.AntiLagSolenoid||
                    StartWindow.TopicFile(form.OutputHelpTopic("GP1"))!="output_functions-anti-lag_air_solenoid.html"||
                    tree.Nodes[12].Nodes.Count!=outputCount||sport.Nodes.Count!=sportCount||Find("alTimeout").Visible)
                    throw new InvalidOperationException("Anti-lag output assignment");
                SelectSetting("alEnable",1);Application.DoEvents();
                if(Find("alAdded").Visible||Find("alTime").Visible||Find("alUseBelow").Visible||TargetValue("alAngleValue15")!=-50||TargetValue("alDropValue15")!=50||TargetValue("alFuelValue14")!=20||TargetValue("alFuelDropValue")!=0)throw new InvalidOperationException("Anti-lag defaults");
                if(((ComboBox)Find("alSupply")).Text!="None/Solenoid"||Find("alAirGrid").Visible||Find("alFixed").Visible)
                    throw new InvalidOperationException("Unexpected solenoid table");
                form.AssignOutput("GP1","Disabled");
                if(form.OutputHelpTopic("GP1")!=StartWindow.HelpTopic.OutputConfig||!alPage.Visible||!Find("alTimeout").Visible)
                    throw new InvalidOperationException("Anti-lag settings lost on output removal");
                Capture(form,Path.Combine(directory,"antilag.png"));
                SelectSetting("alSupply",1);SelectSetting("alAdded",0);
                if(!Find("alFixed").Visible||Find("alAirGrid").Visible)throw new InvalidOperationException("Fixed air");
                SelectSetting("alAdded",1);SelectSetting("alSupply",2);SelectSetting("alCooldown",1);SelectSetting("alIgnition",1);Application.DoEvents();
                if(!Find("alTime").Visible||TargetValue("alTime")!=60||!Find("alUseBelow").Visible||TargetValue("alAirValue5")!=20||Find("alFixed").Visible)throw new InvalidOperationException("Anti-lag options");
                foreach(var mapId in new[]{"alAir","alAngle","alDrop","alFuel"}){
                    foreach(int view in new[]{1,2,0}){
                        ((Button)Find(mapId+"View"+view)).PerformClick();Application.DoEvents();
                        if(Find(mapId+"Grid").Visible!=(view!=1)||Find(mapId+"Graph").Visible!=(view!=0))throw new InvalidOperationException(mapId+" view");
                        if(view==1&&mapId=="alAngle"){
                            alScroll.ScrollControlIntoView(Find(mapId+"Graph"));Application.DoEvents();
                            Capture(form,Path.Combine(directory,"antilag-3d.png"));
                        }
                    }
                }
                alScroll.ScrollControlIntoView(Find("alFuelDropValue"));Application.DoEvents();
                Capture(form,Path.Combine(directory,"antilag-fuel.png"));
                ((NumericUpDown)Find("alFuelValue14")).Value=21;
                tree.SelectedNode=tree.Nodes[0];tree.SelectedNode=sport.Nodes[0];Application.DoEvents();
                if(TargetValue("alFuelValue14")!=21||!Find("alAirGrid").Visible)throw new InvalidOperationException("Anti-lag restore");
                SelectSetting("alEnable",0);
                if(Find("alFuelGrid").Visible||Find("alTime").Visible)throw new InvalidOperationException("Anti-lag hide");
                tree.SelectedNode=sport.Nodes[1];Application.DoEvents();
                var launchPage=Find("launchPage");
                var launchHelp=HelpIcons(launchPage).ToArray();
                var launchScroll=launchPage.Controls.OfType<Panel>().First(p=>p.AutoScroll);
                if(launchHelp.Length==0||launchHelp.Any(c=>c.Name!="topicHelpLaunch")||Find("launchStages").Visible)throw new InvalidOperationException("Launch disabled");
                SelectSetting("launchEnable",1);Application.DoEvents();
                if(form.Controls.Find("launch2Mode",true).Length!=0||Find("launchDelay").Visible||TargetValue("launch1Rpm")!=4000)throw new InvalidOperationException("Launch defaults");
                Capture(form,Path.Combine(directory,"launch.png"));
                for(int option=0;option<4;option++){
                    SelectSetting("launchStages",option);SelectSetting("launchActivation",option);
                    if(Find("launchSwitch").Visible!=(option==1)||Find("launchDelay").Visible!=(option!=3)||ShownField("launch2Mode")!=(option>0)||ShownField("launch3Mode")!=(option==3))throw new InvalidOperationException("Launch stages");
                }
                for(int stageIndex=1;stageIndex<=3;stageIndex++){
                    string prefix="launch"+stageIndex;
                    bool primary=stageIndex==1;
                    if(TargetValue(prefix+"Retard")!=(primary?-36:stageIndex==2?-40:-70))throw new InvalidOperationException(prefix);
                    SelectSetting(prefix+"Mode",1);
                    SelectSetting(prefix+"Drop",primary?3:2);
                    SelectSetting(prefix+"Ign",2);
                    if(Find(prefix+"Rpm").Visible||!Find(prefix+"P").Visible||!StartWindow.MatrixCanvas.Displayed(Find(prefix+"StartValue4"))||TargetValue(prefix+"StartValue4")!=6000||TargetValue(prefix+"MapValue6")!=-35)throw new InvalidOperationException(prefix+" maps");
                    if(primary){
                        launchScroll.ScrollControlIntoView(Find(prefix+"MapValue6").Parent!);Application.DoEvents();
                        Capture(form,Path.Combine(directory,"launch-map.png"));
                    }
                    SelectSetting(prefix+"Ign",3);
                    if(StartWindow.MatrixCanvas.Displayed(Find(prefix+"MapValue0"))||!StartWindow.MatrixCanvas.Displayed(Find(prefix+"TpsValue7"))||TargetValue(prefix+"TpsValue7")!=-30)throw new InvalidOperationException(prefix+" TPS");
                }
                SelectSetting("launch1Mode",2);SelectSetting("launch1Drop",2);SelectSetting("launch1Ign",4);
                if(StartWindow.MatrixCanvas.Displayed(Find("launch1StartValue0"))||Find("launch1P").Visible||!Find("launch1MainValue").Visible||!Find("launch1DropMapValue").Visible)throw new InvalidOperationException("Launch scalars");
                ((NumericUpDown)Find("launch3TpsValue7")).Value=-29;
                tree.SelectedNode=tree.Nodes[0];tree.SelectedNode=sport.Nodes[1];Application.DoEvents();
                if(!StartWindow.MatrixCanvas.Displayed(Find("launch3TpsValue7"))||TargetValue("launch3TpsValue7")!=-29||TargetValue("launch2TpsValue7")!=-30)throw new InvalidOperationException("Launch restore");
                SelectSetting("launchEnable",0);
                if(Find("launch1Mode").Visible||Find("launch3Mode").Visible)throw new InvalidOperationException("Launch hide");
                tree.SelectedNode=sport.Nodes[2];Application.DoEvents();
                var rollingHelp=HelpIcons(Find("rollingPage")).ToArray();
                var rollingMode=(ComboBox)Find("rollingMode");
                if(rollingMode.SelectedIndex!=0||rollingMode.Items.Count!=3||rollingHelp.Length!=8||rollingHelp.Any(c=>c.Name!="topicHelpRollingLaunch"))
                    throw new InvalidOperationException("Rolling launch options/help");
                var rollingValues=new (string id,decimal value)[]{("rollingRpm",2000),("rollingSpeed",20),("rollingRetard",40),("rollingCut",100),("rollingFuel",0),("rollingP",50),("rollingI",50)};
                foreach(int selection in new[]{0,1,2}){
                    SelectSetting("rollingMode",selection);Application.DoEvents();
                    foreach(var (id,initial) in rollingValues){
                        var field=(NumericUpDown)Find(id);
                        if(field.Visible!=(selection!=0)||field.Value!=initial||field.DecimalPlaces!=(id=="rollingRpm"?0:1))throw new InvalidOperationException(id);
                    }
                    if(selection==1)Capture(form,Path.Combine(directory,"rolling-launch.png"));
                }
                ((NumericUpDown)Find("rollingSpeed")).Value=23.5m;
                tree.SelectedNode=tree.Nodes[0];tree.SelectedNode=sport.Nodes[2];Application.DoEvents();
                if(((ComboBox)Find("rollingMode")).SelectedIndex!=2||TargetValue("rollingSpeed")!=23.5m)throw new InvalidOperationException("Rolling launch restore");
                SelectSetting("rollingMode",0);
                if(rollingValues.Any(pair=>Find(pair.id).Visible))throw new InvalidOperationException("Rolling launch disabled");
                tree.SelectedNode=sport.Nodes[3];Application.DoEvents();
                var scPage=Find("shiftcutPage");var scScroll=scPage.Controls.OfType<Panel>().First(p=>p.AutoScroll);
                var scHelp=HelpIcons(scPage).ToArray();
                if(scHelp.Length==0||scHelp.Any(c=>c.Name!="topicHelpShiftcut")||Find("scMode").Visible)throw new InvalidOperationException("Shiftcut help/default");
                SelectSetting("scEnable",1);Application.DoEvents();
                if(((ComboBox)Find("scMode")).SelectedIndex!=1||TargetValue("scTimeValue11")!=.366m||TargetValue("scRampValue1")!=.12m)throw new InvalidOperationException("Shiftcut defaults");
                Capture(form,Path.Combine(directory,"shiftcut.png"));
                for(int scIndex=0;scIndex<8;scIndex++){
                    SelectSetting("scMode",scIndex);
                    bool hasTime=scIndex is 1 or 2 or 3 or 6 or 7;
                    if(Find("scFixed").Visible!=(scIndex==0)||Find("scMax").Visible==hasTime||Find("scTimeGrid").Visible!=hasTime||Find("scHoldGrid").Visible!=hasTime||Find("scAngleGrid").Visible!=(scIndex!=0)||Find("scRampGrid").Visible!=(scIndex!=0))throw new InvalidOperationException("Shiftcut mode "+scIndex);
                    for(int scOutput=0;scOutput<4;scOutput++){
                        SelectSetting("scOutput",scOutput);
                        if(Find("scFuelValue").Visible!=(scOutput==3)||Find("scIgnValue").Visible!=(scOutput==3))throw new InvalidOperationException("Shiftcut output "+scOutput);
                    }
                }
                SelectSetting("scMode",1);SelectSetting("scEnable",2);
                foreach(var scFeedback in new[]{"scAnalog","scCounter"}){
                    SelectSetting(scFeedback,1);
                    if(!Find("scAbort").Visible)throw new InvalidOperationException(scFeedback);
                    SelectSetting(scFeedback,0);
                }
                foreach(var scId in new[]{"scTime","scAngle","scHold","scRamp"}){
                    foreach(int scView in new[]{1,2,0}){
                        ((Button)Find(scId+"View"+scView)).PerformClick();Application.DoEvents();
                        if(Find(scId+"Grid").Visible!=(scView!=1)||Find(scId+"Graph").Visible!=(scView!=0))throw new InvalidOperationException(scId+" view "+scView);
                        if(scView==1&&scId=="scTime"){scScroll.ScrollControlIntoView(Find(scId+"Graph"));Application.DoEvents();Capture(form,Path.Combine(directory,"shiftcut-3d.png"));}
                    }
                }
                scScroll.ScrollControlIntoView(Find("scRampGrid").Parent!);Application.DoEvents();Capture(form,Path.Combine(directory,"shiftcut-ramp.png"));
                ((NumericUpDown)Find("scTimeValue11")).Value=.345m;
                tree.SelectedNode=tree.Nodes[0];tree.SelectedNode=sport.Nodes[3];Application.DoEvents();
                if(TargetValue("scTimeValue11")!=.345m||!Find("scIgnValue").Visible)throw new InvalidOperationException("Shiftcut restore");
                SelectSetting("scEnable",0);
                if(Find("scIgnValue").Visible||Find("scRpm").Visible)throw new InvalidOperationException("Shiftcut disabled");
                tree.SelectedNode=tree.Nodes[0];
                if(sport.Nodes.Count!=5)throw new InvalidOperationException("Blip visible without output");
                var blipOutputCount=tree.Nodes[12].Nodes.Count;
                form.AssignOutput("GP1","Throttle blip solenoid");
                if(tree.Nodes[12].Nodes.Count!=blipOutputCount||form.OutputHelpTopic("GP1")!=StartWindow.HelpTopic.BlipSolenoid||
                    StartWindow.TopicFile(form.OutputHelpTopic("GP1"))!="output_functions-blip_valve.html"||Find("outTestGP1").Enabled)
                    throw new InvalidOperationException("Blip solenoid output/help");
                if(sport.Nodes.Count!=6||sport.Nodes[4].Text!="Throttle Blip")throw new InvalidOperationException("Blip output");
                tree.SelectedNode=sport.Nodes[4];Application.DoEvents();
                var tbPage=Find("blipPage");
                var tbScroll=tbPage.Controls.OfType<Panel>().First(p=>p.AutoScroll);
                if(Find("tbAir").Visible||!HelpIcons(tbPage).Any()||HelpIcons(tbPage).Any(c=>c.Name!="topicHelpThrottleBlip"))throw new InvalidOperationException("Blip default/help");
                SelectSetting("tbEnable",1);
                if(Find("tbAir").Text!="E-Throttle"||TargetValue("tbDelay")!=0||TargetValue("tbTps")!=15||Find("tbGears").Visible||!Find("tbTargetGrid").Visible)throw new InvalidOperationException("Blip defaults");
                Capture(form,Path.Combine(directory,"blip.png"));
                SelectSetting("tbEnable",2);SelectSetting("tbFeedback",1);SelectSetting("tbMatch",1);
                if(TargetValue("tbRatio6")!=.8m||Find("tbRatio7").Visible)throw new InvalidOperationException("Blip gear defaults");
                SelectSetting("tbLimiter",1);
                for(int countTb=3;countTb<=8;countTb++){
                    SelectSetting("tbGears",countTb-3);
                    for(int gearTb=1;gearTb<=8;gearTb++)if(Find("tbRatio"+gearTb).Visible!=(gearTb<=countTb))throw new InvalidOperationException("Blip ratios");
                }
                SelectSetting("tbAir",0);
                if(Find("tbAir").Text!="Solenoid output"||Find("tbTargetGrid").Visible||!Find("tbTimeGrid").Visible)throw new InvalidOperationException("Blip solenoid");
                Capture(form,Path.Combine(directory,"blip-match.png"));
                SelectSetting("tbAir",1);
                foreach(var tbId in new[]{"tbTime","tbTarget"}){
                    foreach(int tbView in new[]{1,2,0}){
                        ((Button)Find(tbId+"View"+tbView)).PerformClick();Application.DoEvents();
                        if(Find(tbId+"Grid").Visible!=(tbView!=1)||Find(tbId+"Graph").Visible!=(tbView!=0))throw new InvalidOperationException(tbId+" views");
                        if(tbView==1&&tbId=="tbTarget"){
                            tbScroll.ScrollControlIntoView(Find(tbId+"Graph"));Application.DoEvents();
                            Capture(form,Path.Combine(directory,"blip-surface.png"));
                        }
                    }
                }
                ((NumericUpDown)Find("tbTimeValue0")).Value=.125m;
                tree.SelectedNode=tree.Nodes[0];tree.SelectedNode=sport.Nodes[4];Application.DoEvents();
                if(TargetValue("tbTimeValue0")!=.125m||!Find("tbRatio8").Visible)throw new InvalidOperationException("Blip persistence");
                SelectSetting("tbEnable",0);
                if(Find("tbTimeGrid").Visible||Find("tbRatio8").Visible)throw new InvalidOperationException("Blip disabled");
                form.AssignOutput("GP1","Disabled");
                if(sport.Nodes.Count!=5)throw new InvalidOperationException("Blip output removal");
                MeasureFirst(sport.Nodes[4]);
                var pmPage=Find("powerPage");
                var pmScroll=pmPage.Controls.OfType<Panel>().First(p=>p.AutoScroll);
                if(!Find("pmTimer").Visible||Find("pmSpeed").Visible||HelpIcons(pmPage).Any(c=>c.Name!="topicHelpPowerManagement"))throw new InvalidOperationException("Power default");
                SelectSetting("pmEnable",1);
                if(!Find("pmTargetGrid").Visible||StartWindow.MatrixCanvas.Displayed(Find("pmRpmValue0"))||TargetValue("pmTargetValue63")!=35||TargetValue("pmTargetValue20")!=247.2m)throw new InvalidOperationException("Power speed");
                var pmGrid=(Panel)Find("pmTargetGrid");
                pmScroll.ScrollControlIntoView(pmGrid);Application.DoEvents();
                var lastPower=(NumericUpDown)Find("pmTargetValue83");
                pmGrid.ScrollControlIntoView(Find("pmTargetX20"));Application.DoEvents();
                var powerCanvas=(StartWindow.MatrixCanvas)pmGrid;
                var lastRect=powerCanvas.DisplayBounds(lastPower);
                if(lastRect.Left<0 || lastRect.Left!=Find("pmTargetX20").Left || lastRect.Right>pmGrid.ClientSize.Width)throw new InvalidOperationException("Power target last column");
                pmGrid.AutoScrollPosition=Point.Empty;Application.DoEvents();
                Capture(form,Path.Combine(directory,"power.png"));
                SelectSetting("pmTime",1);SelectSetting("pmCorrection",1);SelectSetting("pmAdder",1);
                if(TargetValue("pmTimeRetardValue2")!=10||TargetValue("pmMinValue4")!=-50||!Find("pmCorrectGrid").Visible)throw new InvalidOperationException("Power maps");
                foreach(var pmId in new[]{"pmTarget","pmCorrect","pmCut","pmRetard","pmUp","pmDown"}){
                    foreach(int pmView in new[]{1,2,0}){
                        ((Button)Find(pmId+"View"+pmView)).PerformClick();Application.DoEvents();
                        if(Find(pmId+"Grid").Visible!=(pmView!=1)||Find(pmId+"Graph").Visible!=(pmView!=0))throw new InvalidOperationException(pmId);
                        if(pmView==1&&pmId=="pmTarget"){
                            pmScroll.ScrollControlIntoView(Find(pmId+"Graph"));Application.DoEvents();
                            Capture(form,Path.Combine(directory,"power-3d.png"));
                        }
                    }
                }
                pmScroll.ScrollControlIntoView(Find("pmDownGrid"));Application.DoEvents();
                Capture(form,Path.Combine(directory,"power-adder.png"));
                SelectSetting("pmSource",1);
                if(Find("pmCorrectGrid").Visible||!Find("pmRpmCorrectValue").Visible||TargetValue("pmRpmValue12")!=6184)throw new InvalidOperationException("Power RPM");
                pmScroll.ScrollControlIntoView(Find("pmRpmValue0"));Application.DoEvents();
                Capture(form,Path.Combine(directory,"power-rpm.png"));
                SelectSetting("pmSpeed",0);
                if(Find("pmCutGrid").Visible||!StartWindow.MatrixCanvas.Displayed(Find("pmTimeCutValue0")))throw new InvalidOperationException("Power time only");
                SelectSetting("pmEnable",2);
                ((NumericUpDown)Find("pmHold")).Value=11.5m;
                tree.SelectedNode=tree.Nodes[0];tree.SelectedNode=sport.Nodes[4];Application.DoEvents();
                if(TargetValue("pmHold")!=11.5m||StartWindow.PowerSample(1,0,2,100,[0,2],[0,100])!=50)throw new InvalidOperationException("Power persistence/curve");
                SelectSetting("pmEnable",0);
                tree.SelectedNode=tree.Nodes[0];sport.Collapse();
                var sgGroup=tree.Nodes[8];
                sgGroup.Expand();tree.SelectedNode=sgGroup.Nodes[0];Application.DoEvents();
                if(!Find("sgRatio6").Visible||Find("sgRatio7").Visible||TargetValue("sgRatio1")!=21.7m||Find("sgPulses").Visible)throw new InvalidOperationException("Speed default");
                Capture(form,Path.Combine(directory,"speed-gear.png"));
                SelectSetting("sgSource",6);SelectSetting("sgCount",4);
                if(!Find("sgRatio7").Visible||!Find("sgPulses").Visible)throw new InvalidOperationException("VSS");
                SelectSetting("sgSource",2);SelectSetting("sgCount",3);
                foreach(int sgMode in new[]{0,2,7,3,4,5}){
                    SelectSetting("sgMode",sgMode);
                    if(Find("sgRatio1").Visible||Find("sgReset").Visible!=(sgMode is 3 or 5)||Find("sgCounterCount").Visible!=(sgMode is 3 or 4)||Find("sgDrop5").Visible!=(sgMode==5))throw new InvalidOperationException("Gear mode "+sgMode);
                }
                Capture(form,Path.Combine(directory,"speed-counter.png"));
                SelectSetting("sgMode",6);
                if(!Find("sgSensor9").Visible||TargetValue("sgSensor9")!=90)throw new InvalidOperationException("Analog gears");
                SelectSetting("sgPositions",0);
                if(Find("sgSensor4").Visible||!Find("sgSensor3").Visible)throw new InvalidOperationException("Analog count");
                Capture(form,Path.Combine(directory,"speed-analog.png"));
                SelectSetting("sgPositions",6);SelectSetting("sgMode",1);SelectSetting("sgDelayed",1);SelectSetting("sgProp",1);
                tree.SelectedNode=tree.Nodes[0];tree.SelectedNode=sgGroup.Nodes[0];Application.DoEvents();
                if(!Find("sgUP5").Visible||!Find("sgDOWN5").Visible||!Find("sgPitch").Visible)throw new InvalidOperationException("Gear persistence");
                SelectSetting("sgDelayed",0);SelectSetting("sgProp",0);
                tree.SelectedNode=sgGroup.Nodes[1];Application.DoEvents();
                Capture(form,Path.Combine(directory,"wheel.png"));
                SelectSetting("wheelUsed",4);
                for(int wi=1;wi<=4;wi++){
                    string wk="wheel"+wi;
                    if(TargetValue(wk+"Front")!=(wi<=2?2100:0)||TargetValue(wk+"Rear")!=TargetValue(wk+"Front")||Find(wk+"Speed").Visible)throw new InvalidOperationException("Wheel defaults");
                    for(int wm=1;wm<=3;wm++){
                        SelectSetting(wk+"Growth",wm);
                        if(Find(wk+"FrontCorrection").Visible!=(wm>=2)||Find(wk+"RearCorrection").Visible!=(wm!=2)||!Find(wk+"Speed").Visible)throw new InvalidOperationException("Wheel correction");
                    }
                    if(wi!=1)SelectSetting(wk+"Growth",0);
                }
                Find("wheel1Name").Text="Street";
                tree.SelectedNode=tree.Nodes[0];tree.SelectedNode=sgGroup.Nodes[1];Application.DoEvents();
                if(Find("wheel1Name").Text!="Street"||TargetValue("wheel1Speed")!=250||!Find("wheel1RearCorrection").Visible)throw new InvalidOperationException("Wheel persistence");
                Capture(form,Path.Combine(directory,"wheel-growth.png"));
                using(var calc=new WheelCalculator()){
                    calc.Show(form);Application.DoEvents();
                    if(calc.Result!=2310)throw new InvalidOperationException("Tire dimensions");
                    Capture(calc,Path.Combine(directory,"wheel-calc.png"));
                    var heightField=calc.Controls.Find("height",true).Single();
                    heightField.Text="30";
                    if(calc.Result!=2393)throw new InvalidOperationException("Tire height");
                    heightField.Text="bad";
                    if(calc.Result!=0)throw new InvalidOperationException("Invalid tire height");
                    calc.Close();
                }
                tree.SelectedNode=sgGroup.Nodes[2];Application.DoEvents();
                if(TargetValue("ssFinal")!=3.226m||Find("ssSize").Visible||Find("ssSource").Visible||Find("ssCount").Visible||
                    HelpIcons(Find("sensorSetupPage")).Any(c=>c.Name!="topicHelpSensorSetup"))throw new InvalidOperationException("Sensor default");
                Capture(form,Path.Combine(directory,"sensors.png"));
                SelectSetting("ssDriven",1);
                if(Find("ssSource").Visible)throw new InvalidOperationException("Single wheel");
                SelectSetting("ssDriven",2);
                if(!Find("ssCalculate").Visible||TargetValue("ssSize")!=2000)throw new InvalidOperationException("Shaft circumference");
                Capture(form,Path.Combine(directory,"sensors-shaft.png"));
                SelectSetting("ssSource",1);SelectSetting("ssDrive",1);SelectSetting("ssUndriven",2);
                if(Find("ssSize").Visible||Find("ssCalculate").Visible)throw new InvalidOperationException("Shared circumference");
                SelectSetting("ssShaft",1);
                for(int countIndex=0;countIndex<7;countIndex++){
                    SelectSetting("ssCount",countIndex);
                    for(int gi=1;gi<=8;gi++)
                        if(Find("ssRatio"+gi).Visible!=(gi<=countIndex+2)||TargetValue("ssRatio"+gi)!=0)throw new InvalidOperationException("Gear ratio visibility");
                }
                ((NumericUpDown)Find("ssRatio8")).Value=0.735m;
                tree.SelectedNode=tree.Nodes[0];tree.SelectedNode=sgGroup.Nodes[2];Application.DoEvents();
                if(!Find("ssRatio8").Visible||TargetValue("ssRatio8")!=0.735m||Find("ssSize").Visible)throw new InvalidOperationException("Sensor persistence");
                Capture(form,Path.Combine(directory,"sensors-gears.png"));
                SelectSetting("ssShaft",0);
                if(Find("ssRatio1").Visible||Find("ssRatio8").Visible)throw new InvalidOperationException("Physical sensor");
                tree.SelectedNode=sgGroup.Nodes[3];Application.DoEvents();
                var slScroll=Find("speedLimitPage").Controls.OfType<Panel>().First(p=>p.AutoScroll);
                if(TargetValue("slFixed")!=250||TargetValue("slMin")!=1100||form.Controls.Find("slCurveValue0",true).Length!=0||form.Controls.Find("slMapGrid",true).Length!=0)throw new InvalidOperationException("Speed limiter defaults");
                Capture(form,Path.Combine(directory,"speed-limit.png"));
                SelectSetting("slEnable",1);SelectSetting("slThrottle",1);
                if(Find("slRate").Visible||!StartWindow.MatrixCanvas.Displayed(Find("slCurveValue5"))||TargetValue("slCurveValue5")!=40||TargetValue("slCurveX5")!=250||Find("slCurveValue0").ContextMenuStrip==null)throw new InvalidOperationException("Open loop throttle");
                Capture(form,Path.Combine(directory,"speed-open.png"));
                SelectSetting("slThrottle",2);SelectSetting("slMode",1);SelectSetting("slInput",1);
                if(!Find("slRate").Visible||Find("slFixed").Visible||TargetValue("slMapY1")!=1000||TargetValue("slMapValue3")!=300||Find("slMapX0").ContextMenuStrip==null)throw new InvalidOperationException("Speed table");
                slScroll.ScrollControlIntoView(Find("slMapGrid"));Application.DoEvents();
                Capture(form,Path.Combine(directory,"speed-table.png"));
                foreach(int viewSl in new[]{1,2,0}){
                    ((Button)Find("slMapView"+viewSl)).PerformClick();Application.DoEvents();
                    if(Find("slMapGrid").Visible!=(viewSl!=1)||Find("slMapGraph").Visible!=(viewSl!=0)||Find("slMapGraph").ContextMenuStrip==null)throw new InvalidOperationException("Speed views");
                    if(viewSl==2){
                        slScroll.ScrollControlIntoView(Find("slMapGraph"));Application.DoEvents();
                        Capture(form,Path.Combine(directory,"speed-surface.png"));
                    }
                }
                ((NumericUpDown)Find("slMapValue2")).Value=245.5m;
                tree.SelectedNode=tree.Nodes[0];tree.SelectedNode=sgGroup.Nodes[3];Application.DoEvents();
                if(TargetValue("slMapValue2")!=245.5m||!Find("slRate").Visible)throw new InvalidOperationException("Speed limiter persistence");
                tree.SelectedNode=sgGroup.Nodes[4];Application.DoEvents();
                var dcOffset=(NumericUpDown)Find("dcOffset");
                if(dcOffset.Value!=0||dcOffset.Minimum!=0||dcOffset.Maximum!=300000||
                    Find("dcResetTripmeter").Enabled||Find("dcResetOdometer").Enabled||
                    HelpIcons(Find("distanceCountersPage")).Any(c=>c.Name!="topicHelpDistanceCounters"))
                    throw new InvalidOperationException("Distance counter defaults");
                Capture(form,Path.Combine(directory,"distance.png"));
                foreach(var (dcKey,dcCount) in new[]{("dcSource",3),("dcReset",4),("dcTrip",2)}){
                    var dcChoice=(ComboBox)Find(dcKey);
                    if(dcChoice.Items.Count!=dcCount||dcChoice.SelectedIndex!=0)throw new InvalidOperationException(dcKey);
                    for(int i=1;i<dcCount;i++)SelectSetting(dcKey,i);
                }
                dcOffset.Value=300000;
                tree.SelectedNode=tree.Nodes[0];tree.SelectedNode=sgGroup.Nodes[4];Application.DoEvents();
                if(TargetValue("dcOffset")!=300000||Find("dcSource").Text!="VSS (old system)"||
                   Find("dcReset").Text!="Clutch input"||Find("dcTrip").Text!="Reset both Tripmeters")
                    throw new InvalidOperationException("Distance counter persistence");
                Capture(form,Path.Combine(directory,"distance-options.png"));
                tree.SelectedNode=sgGroup.Nodes[5];Application.DoEvents();
                if(!Find("tcEnable").Visible||Find("tcSpeed").Visible||Find("tcP").Visible||Find("tcPower").Visible)
                    throw new InvalidOperationException("Traction disabled");
                SelectSetting("tcEnable",1);
                if(TargetValue("tcP")!=50||TargetValue("tcHz")!=50||TargetValue("tcDecay")!=1000||
                    Find("tcHighP").Visible||StartWindow.MatrixCanvas.Displayed(Find("tcRampValue0"))||Find("tcUserValue").Visible)
                    throw new InvalidOperationException("Traction defaults");
                Capture(form,Path.Combine(directory,"traction.png"));
                SelectSetting("tcCut",1);SelectSetting("tcDual",1);
                for(int point=0;point<6;point++){
                    if(TargetValue("tcRampX"+point)!=0||TargetValue("tcRampValue"+point)!=0||
                        Find("tcRampValue"+point).ContextMenuStrip==null)throw new InvalidOperationException("Traction ramp");
                }
                foreach(int tcType in new[]{0,1,4,3,2}){
                    SelectSetting("tcPower",tcType);
                    if(Find("tcRetard").Visible!=(tcType>=2)||Find("tcRange").Visible!=(tcType is 2 or 3))
                        throw new InvalidOperationException("Traction retard visibility");
                }
                tree.SelectedNode=tree.Nodes[0];tree.SelectedNode=sgGroup.Nodes[5];Application.DoEvents();
                if(!Find("tcHighSpeed").Visible||!StartWindow.MatrixCanvas.Displayed(Find("tcRampValue5"))||!Find("tcRange").Visible)
                    throw new InvalidOperationException("Traction persistence");
                Capture(form,Path.Combine(directory,"traction-ramp.png"));
                SelectSetting("tcCut",2);SelectSetting("tcDual",0);SelectSetting("tcPower",4);
                if(!Find("tcUserValue").Visible||StartWindow.MatrixCanvas.Displayed(Find("tcRampValue0"))||TargetValue("tcUserValue")!=0||Find("tcHighD").Visible)
                    throw new InvalidOperationException("Traction user table");
                Capture(form,Path.Combine(directory,"traction-user.png"));
                ((StartWindow.AxisButton)Find("tcUserExtraXSlot")).AddSource("RPM");
                ((StartWindow.AxisButton)Find("tcUserExtraExpandedYSlot")).AddSource("Throttle position (%)");
                foreach(int tcView in new[]{1,2,0}){
                    ((Button)Find("tcUserExtraView"+tcView)).PerformClick();Application.DoEvents();
                    if(Find("tcUserExtraGraph").Visible!=(tcView!=0))throw new InvalidOperationException("Traction surface");
                    if(tcView==2)Capture(form,Path.Combine(directory,"traction-surface.png"));
                }
                SelectSetting("tcEnable",0);
                if(Find("tcPower").Visible||Find("tcUserExtraView0").Visible)throw new InvalidOperationException("Traction hidden");
                tree.SelectedNode=sgGroup.Nodes[6];Application.DoEvents();
                if(TargetValue("tsSlipX1")!=29.9m||TargetValue("tsSlipY6")!=100||Find("tsSlipX0").ContextMenuStrip==null||Find("tsSlipY0").ContextMenuStrip==null||Enumerable.Range(0,56).Any(i=>TargetValue("tsSlipValue"+i)!=10))throw new InvalidOperationException("Slip defaults");
                Capture(form,Path.Combine(directory,"slip.png"));
                foreach(int tsView in new[]{1,2,0}){
                    ((Button)Find("tsSlipView"+tsView)).PerformClick();Application.DoEvents();
                    if(Find("tsSlipGrid").Visible!=(tsView!=1)||Find("tsSlipGraph").Visible!=(tsView!=0)||Find("tsSlipGraph").ContextMenuStrip==null)throw new InvalidOperationException("Slip views");
                    if(tsView!=0)Capture(form,Path.Combine(directory,tsView==1?"slip-3d.png":"slip-combined.png"));
                }
                ((NumericUpDown)Find("tsSlipValue0")).Value=11.2m;
                tree.SelectedNode=tree.Nodes[0];tree.SelectedNode=sgGroup.Nodes[6];Application.DoEvents();
                if(TargetValue("tsSlipValue0")!=11.2m)throw new InvalidOperationException("Slip persistence");
                tree.SelectedNode=tree.Nodes[0];sgGroup.Collapse();
                var canBusGroup=tree.Nodes[9];
                canBusGroup.Expand();tree.SelectedNode=canBusGroup.Nodes[0];Application.DoEvents();
                foreach(int bus in new[]{1,2}){
                    var rate=(ComboBox)Find($"can{bus}Bitrate");
                    var termination=(ComboBox)Find($"can{bus}Termination");
                    if(!rate.Visible||rate.Items.Count!=6||rate.Text!="500Kbit (default)"||!termination.Visible||termination.Items.Count!=2||termination.Text!="Internal 120 ohm resistor")throw new InvalidOperationException("CAN defaults");
                }
                Capture(form,Path.Combine(directory,"can-settings.png"));
                SelectSetting("can1Bitrate",5);SelectSetting("can2Termination",0);
                tree.SelectedNode=tree.Nodes[0];tree.SelectedNode=canBusGroup.Nodes[0];Application.DoEvents();
                if(Find("can1Bitrate").Text!="1Mbit"||Find("can2Bitrate").Text!="500Kbit (default)"||Find("can1Termination").Text!="Internal 120 ohm resistor"||Find("can2Termination").Text!="Off")throw new InvalidOperationException("Independent CAN settings");
                tree.SelectedNode=canBusGroup.Nodes[1];Application.DoEvents();
                {
                    var canPage=Find("canModulesPage");
                    var canScroll=canPage.Controls.OfType<Panel>().Single(p=>p.AutoScroll);
                    if(!canPage.Visible||!canScroll.Visible||canPage.BackColor!=form.BackColor||canScroll.BackColor!=form.BackColor||form.BackColor.GetBrightness()>.2f)
                        throw new InvalidOperationException("Dark background: canModulesPage");
                }
                if(Find("cmBus").Text!="CAN 1"||Find("cmPdm").Text!="Not installed"||Find("cmKeypad").Text!="Not installed"||((ComboBox)Find("cmThrottle")).Items.Count!=3)throw new InvalidOperationException("CAN modules defaults");
                Capture(form,Path.Combine(directory,"modules.png"));
                foreach(int count in new[]{1,2,0}){
                    SelectSetting("cmPdm",count);SelectSetting("cmKeypad",count);
                    if(canBusGroup.Nodes.Count!=(count==0?7:8+count)||tree.Nodes.Count!=15+count||count>0&&(tree.Nodes[9+count].Text!="PDM "+count||canBusGroup.Nodes[7+count].Text!="Keypad Setup"))throw new InvalidOperationException("CAN module menus");
                    if(count==2)Capture(form,Path.Combine(directory,"modules-active.png"));
                }
                tree.SelectedNode=canBusGroup.Nodes[2];Application.DoEvents();
                {
                    var canPage=Find("canProtocolsPage");
                    var canScroll=canPage.Controls.OfType<Panel>().Single(p=>p.AutoScroll);
                    if(!canPage.Visible||!canScroll.Visible||canPage.BackColor!=form.BackColor||canScroll.BackColor!=form.BackColor||form.BackColor.GetBrightness()>.2f)
                        throw new InvalidOperationException("Dark background: canProtocolsPage");
                }
                foreach(var (id,size,index) in new[]{("Output",4,0),("Obd",2,0),("Vehicle",59,0),("Powertrain",10,0),("Peripheral",7,0),("Shifter",2,0),("Brake",2,1),("Clutch",2,1),("Speed",2,1),("Esp",2,1),("Ac",2,1),("Cruise",2,1),("OutputBus",2,0),("ObdBus",2,0),("VehicleBus",2,0),("PowertrainBus",2,0),("PeripheralBus",2,0),("ShifterBus",2,0)}){
                    var cp=(ComboBox)Find("cp"+id);
                    if(cp.Items.Count!=size||cp.SelectedIndex!=index)throw new InvalidOperationException("CAN protocol "+id);
                }
                Capture(form,Path.Combine(directory,"protocols.png"));
                foreach(int selection in new[]{1,2,3,4,5,6,7,8,0}){
                    SelectSetting("cpPowertrain",selection);
                    string cpGroup=selection switch{1=>"DCT",3=>"Dodge 8HP",7=>"DSG",_=>"Motorsport"};
                    if(tree.Nodes[7].Text!=cpGroup||tree.Nodes.Count!=(cpGroup=="Motorsport"?15:16))throw new InvalidOperationException("Transmission tree "+selection);
                    if(selection==7){
                        tree.Nodes[7].Expand();Application.DoEvents();
                        if(tree.Nodes[7].Nodes[0].Text!="DSG Settings"||tree.Nodes[7].Nodes[1].Text!="DSG Control")throw new InvalidOperationException("DSG order");
                        Capture(form,Path.Combine(directory,"protocols-dsg.png"));
                    }
                }
                tree.SelectedNode=canBusGroup.Nodes[3];Application.DoEvents();
                string[] obdFields=["Request","Response","CLT","IAT","TPS","MAP","Speed","Lambda","Torque","RPM"];
                int[] obdCounts=[9,8,2,2,9,2,2,4,2,2];
                ComboBox ObdField(int i)=>(ComboBox)Find("obd"+obdFields[i]);
                for(int i=0;i<obdFields.Length;i++){
                    if(!ObdField(i).Visible||ObdField(i).Items.Count!=obdCounts[i]||ObdField(i).SelectedIndex!=0)throw new InvalidOperationException("OBD defaults "+obdFields[i]);
                }
                if(ObdField(0).Text!="Broadcast (0x7DF)"||ObdField(1).Text!="Functional 0 (0x7E8)")throw new InvalidOperationException("OBD IDs");
                Capture(form,Path.Combine(directory,"obd-input.png"));
                for(int i=0;i<obdFields.Length;i++)SelectSetting("obd"+obdFields[i],obdCounts[i]-1);
                tree.SelectedNode=tree.Nodes[0];tree.SelectedNode=canBusGroup.Nodes[3];Application.DoEvents();
                for(int i=0;i<obdFields.Length;i++)if(ObdField(i).SelectedIndex!=obdCounts[i]-1)throw new InvalidOperationException("OBD persistence "+obdFields[i]);
                if(ObdField(0).Text!="Functional 7 (0x7E7)"||ObdField(1).Text!="Functional 7 (0x7EF)")throw new InvalidOperationException("OBD address range");
                Capture(form,Path.Combine(directory,"obd-active.png"));
                var canTools=canBusGroup.Nodes[4];
                tree.SelectedNode=canTools;Application.DoEvents();
                var monitor=(CanMonitor)Find("caMonitor");
                var canTable=(ReportGrid)Find("caGrid");
                if(canTools.Nodes.Count!=5||canTable.Columns.Count!=15||((ComboBox)Find("caMode")).Items.Count!=5)throw new InvalidOperationException("CAN Analyzer");
                Capture(form,Path.Combine(directory,"can-analyzer.png"));
                monitor.Record(new(1,"RX",123,1000,[255]));
                monitor.Record(new(1,"RX",123,3000,[10]));
                SelectSetting("caId",1);SelectSetting("caMessage",2);
                if(canTable.Rows.Count!=2||monitor.Export().Count()!=3||!monitor.Export().Last().StartsWith("1;RX;123;2;3000;1;00001010;"))throw new InvalidOperationException("Analyzer format");
                for(int pkg=1;pkg<=4;pkg++){
                    tree.SelectedNode=canTools.Nodes[pkg];Application.DoEvents();
                    if(Find("ctId").Text!="0x"+pkg||TargetValue("ctLength")!=(pkg==1?8:1)||Find("ctD7").Visible!=(pkg==1)||!Find("ctSend").Visible||Find("ctSend").Enabled)throw new InvalidOperationException("Test package "+pkg);
                    if(Find("ctD0").Text!="0x0")throw new InvalidOperationException("CAN test byte isolation");
                    Find("ctD0").Text="0xA"+pkg;
                    Find("ctD0").Focus();
                    Find("ctId").Focus();
                    if(pkg==1||pkg==4)Capture(form,Path.Combine(directory,"can-test"+pkg+".png"));
                    SelectSetting("ctRate",1);
                    ((NumericUpDown)Find("ctLength")).Value=3;Application.DoEvents();
                    if(Find("ctSend").Visible||!Find("ctD2").Visible||Find("ctD3").Visible)throw new InvalidOperationException("CAN length");
                }
                tree.SelectedNode=canTools.Nodes[1];Application.DoEvents();
                if(Find("ctD0").Text!="0xA1"||TargetValue("ctLength")!=3||Find("ctSend").Visible)throw new InvalidOperationException("CAN persistence");
                var ciGroup=canBusGroup.Nodes[5];
                if(ciGroup.Nodes.Count!=36)throw new InvalidOperationException("CAN input count");
                tree.SelectedNode=ciGroup;Application.DoEvents();
                if(Find("ciId").Visible||Find("ciType").Visible)throw new InvalidOperationException("Disabled CAN input");
                SelectSetting("ciEnable",1);Application.DoEvents();
                ExpandChannels("ciDestination","ciFunction2");
                if(Find("ciId").Text!="0x7B"||!Find("ciMask").Visible||Find("ciTime").Visible||Find("ciByte1").Visible||((ComboBox)Find("ciDestination")).Items.Count!=86||((ComboBox)Find("ciFunction2")).Items.Count!=167)throw new InvalidOperationException("CAN input defaults");
                Capture(form,Path.Combine(directory,"can-input.png"));
                SelectSetting("ciEnable",2);Application.DoEvents();
                if(!Find("ciPid").Visible||Find("ciExt").Visible||Find("ciId").Visible)throw new InvalidOperationException("Mode 01");
                SelectSetting("ciEnable",3);SelectSetting("ciTimeout",1);SelectSetting("ciMatch1",2);SelectSetting("ciMatch2",4);
                Find("ciName").Text="Test";Application.DoEvents();
                if(!Find("ciTime").Visible||!Find("ciByte1").Visible||!StartWindow.MatrixCanvas.Displayed(Find("ciValue2"))||!Find("ciExt").Visible||Find("ciPid").Visible)throw new InvalidOperationException("Mode 22");
                Capture(form,Path.Combine(directory,"can-input-obd.png"));
                foreach(int ciIndex in new[]{12,13,36}){
                    tree.SelectedNode=ciGroup.Nodes[ciIndex-1];Application.DoEvents();
                    var ciChoice=(ComboBox)Find("ciEnable");
                    if(ciChoice.Items.Count!=(ciIndex<=12?4:2)||ciChoice.SelectedIndex!=0)throw new InvalidOperationException("CAN input modes");
                    SelectSetting("ciEnable",1);Application.DoEvents();
                    if((form.Controls.Find("ciMask",true).Length!=0)!=(ciIndex<=12)||Find("ciName").Text!="")throw new InvalidOperationException("CAN mask");
                    if(Find("ciId").Text!=(ciIndex<=12?"0x7B":"0x0"))throw new InvalidOperationException("CAN input ID isolation");
                    Find("ciName").Text="Channel "+ciIndex;
                    if(ciIndex==13)Capture(form,Path.Combine(directory,"can-input13.png"));
                }
                foreach(int ciIndex in new[]{13,36,12}){
                    tree.SelectedNode=ciGroup.Nodes[ciIndex-1];Application.DoEvents();
                    if(Find("ciName").Text!="Channel "+ciIndex||!Find("ciId").Visible)
                        throw new InvalidOperationException("CAN input restore "+ciIndex);
                }
                tree.SelectedNode=ciGroup.Nodes[0];Application.DoEvents();
                if(Find("ciName").Text!="Test"||!Find("ciExt").Visible)throw new InvalidOperationException("CAN input persistence");
                ciGroup.Collapse();canTools.Collapse();
                var coGroup=canBusGroup.Nodes[6];
                if(coGroup.Nodes.Count!=10)throw new InvalidOperationException("CAN output count");
                tree.SelectedNode=coGroup;Application.DoEvents();
                if(Find("coEnable").Text!="Disabled"||Find("coId").Text!="0x7B"||Find("coRate").Text!="10Hz"||Find("co1Source").Text!="RPM"||form.Controls.Find("co2Type",true).Length!=0||Find("coTrigger").Visible)throw new InvalidOperationException("CAN output defaults");
                Capture(form,Path.Combine(directory,"can-output.png"));
                for(int output=1;output<=10;output++){
                    tree.SelectedNode=coGroup.Nodes[output-1];Application.DoEvents();
                    var coRates=(ComboBox)Find("coRate");
                    if(coRates.Items.Count!=24||coRates.Items.Contains("Compound message, after CAN Output "+output)||Find("coDescription").Text!="")throw new InvalidOperationException("CAN output isolation");
                    if(output!=1){
                        if(Find("coRate").Text!="10Hz"||Find("co1Type").Text!="Variable - unsigned 16 bit"||
                            Find("co8Type").Visible||Find("coTrigger").Visible||Find("coId").Text!="0x7B")
                            throw new InvalidOperationException("CAN output package leaked into "+output);
                        continue;
                    }
                    Find("coDescription").Text="Test";
                    SelectSetting("coCount",7);
                    for(int i=0;i<24;i++){
                        SelectSetting("coRate",i);Application.DoEvents();
                        if(Find("coTrigger").Visible!=(i>=7&&i<=14))throw new InvalidOperationException("Trigger RT-value");
                    }
                    SelectSetting("coRate",14);Application.DoEvents();
                    if(Find("coTrigger").Text!="TPS input voltage"||!Find("co8Type").Visible)throw new InvalidOperationException("CAN package");
                    Capture(form,Path.Combine(directory,"can-output-trigger.png"));
                    for(int i=0;i<12;i++){
                        SelectSetting("co1Type",i);Application.DoEvents();
                        if(Find("co1Source").Visible!=(i<6)||Find("co1Divider").Visible!=(i<6)||i>=6&&!Find("co1Fixed"+(i-6)).Visible)throw new InvalidOperationException("CAN type "+i);
                    }
                    Capture(form,Path.Combine(directory,"can-output-fixed.png"));
                }
                tree.SelectedNode=coGroup.Nodes[0];Application.DoEvents();
                if(Find("coDescription").Text!="Test"||!Find("co1Fixed5").Visible||!Find("coTrigger").Visible)throw new InvalidOperationException("CAN output persistence");
                tree.SelectedNode=tree.Nodes[0];canBusGroup.Collapse();
                var advanced=tree.Nodes[10];
                advanced.Expand();tree.SelectedNode=advanced.Nodes[0];Application.DoEvents();
                if(advanced.Text!="Advanced"||advanced.Nodes[0].Text!="Calibration")throw new InvalidOperationException("Calibration navigation");
                string CalText(string id)=>Find(id).Text.Replace(',','.');
                if(CalText("calMap")!="0.0"||CalText("calBaro")!="0.0"||CalText("calVbat")!="0.00")throw new InvalidOperationException("Calibration defaults");
                Capture(form,Path.Combine(directory,"calibration.png"));
                void EditCal(string id,string raw){
                    var field=(TextBox)Find(id);
                    field.Focus();field.Text=raw;tree.Focus();Application.DoEvents();
                }
                EditCal("calMap","-1,2");EditCal("calBaro","+2.3");EditCal("calVbat","-0,45");EditCal("calMap","invalid");
                tree.SelectedNode=tree.Nodes[0];tree.SelectedNode=advanced.Nodes[0];Application.DoEvents();
                if(CalText("calMap")!="-1.2"||CalText("calBaro")!="2.3"||CalText("calVbat")!="-0.45")throw new InvalidOperationException("Calibration persistence");
                tree.SelectedNode=advanced.Nodes[1];Application.DoEvents();
                if(advanced.Nodes[1].Text!="Engine counters"||!Find("engineCountersPage").Visible)
                    throw new InvalidOperationException("Engine counters navigation");
                foreach(var (id,caption) in new[]{("ecResetMax","Reset Engine max values"),("ecResetRuntime","Reset Engine run time counter")}){
                    if(Find(id) is not Button b||!b.Visible||b.Enabled||b.Text!=caption)
                        throw new InvalidOperationException("Engine counter action "+id);
                }
                Capture(form,Path.Combine(directory,"engine-counters.png"));
                tree.SelectedNode=advanced.Nodes[2];Application.DoEvents();
                ComboBox FilterPick(string id)=>(ComboBox)Find(id);
                if(advanced.Nodes[2].Text!="Filters/error codes"||StartWindow.MatrixCanvas.Displayed(Find("fcAvgValue0"))||FilterPick("fcMap").Items.Count!=9||
                    FilterPick("fcDebounce").SelectedIndex!=1||FilterPick("fcVoltage").SelectedIndex!=1||Find("fcTriggerMin").Visible)
                    throw new InvalidOperationException("Filter defaults");
                FilterPick("fcMap").SelectedIndex=8;
                FilterPick("fcTrigger").SelectedIndex=1;
                FilterPick("fcCam").SelectedIndex=2;
                Application.DoEvents();
                if(!StartWindow.MatrixCanvas.Displayed(Find("fcAvgValue0"))||!Find("fcTriggerMin").Visible||Find("fcTriggerAbove").Visible||!Find("fcCamAbove").Visible)
                    throw new InvalidOperationException("Conditional filters");
                for(int p=0;p<5;p++){
                    var sample=(NumericUpDown)Find("fcAvgValue"+p);
                    if(sample.Value!=4+7*p||sample.DecimalPlaces!=0||((NumericUpDown)Find("fcAvgX"+p)).Value!=2000*p)
                        throw new InvalidOperationException("Filter curve");
                }
                Capture(form,Path.Combine(directory,"filters.png"));
                ((NumericUpDown)Find("fcAvgValue3")).Value=23;
                tree.SelectedNode=advanced.Nodes[0];tree.SelectedNode=advanced.Nodes[2];Application.DoEvents();
                if(!StartWindow.MatrixCanvas.Displayed(Find("fcAvgValue3"))||((NumericUpDown)Find("fcAvgValue3")).Value!=23||!Find("fcCamRpm").Visible)
                    throw new InvalidOperationException("Filter persistence");
                var ioGroup=advanced.Nodes[3];
                if(ioGroup.Text!="Internal outputs"||ioGroup.Nodes.Count!=25)throw new InvalidOperationException("Internal output navigation");
                ioGroup.Expand();
                void VisitOutput(int index){
                    tree.SelectedNode=ioGroup.Nodes[index-1];Application.DoEvents();
                }
                VisitOutput(1);
                ExpandChannels("ioInput","ioAdditional");
                if(FilterPick("ioLogic").Items.Count!=21||FilterPick("ioAOperator").Items.Count!=19||
                    Find("ioASource").Text!="RPM"||((NumericUpDown)Find("ioAValue")).Value!=2000||form.Controls.Find("ioBSource",true).Length!=0||
                    FilterPick("ioInput").Items.Count!=167||FilterPick("ioAdditional").Text!="No direct function")
                    throw new InvalidOperationException("Internal output defaults");
                FilterPick("ioLogic").SelectedIndex=20;
                FilterPick("ioAOperator").SelectedIndex=15;
                Find("ioExpression").Text="A & (B | C) & !D & E";
                Application.DoEvents();
                if(!Find("ioESource").Visible||!Find("ioExpression").Visible||!Find("ioAHyst").Visible||
                    !Find("ioAOther").Visible||Find("ioAValue").Visible)throw new InvalidOperationException("Output conditions");
                Capture(form,Path.Combine(directory,"internal-output.png"));
                FilterPick("ioAdditional").SelectedIndex=3;
                VisitOutput(5);
                if(FilterPick("ioAdditional").SelectedIndex!=0||((NumericUpDown)Find("ioAValue")).Value!=0)
                    throw new InvalidOperationException("Internal channel data leaked");
                if(FilterPick("ioLogic").Items.Count!=21||Find("ioExpression").Visible)throw new InvalidOperationException("Output 5");
                VisitOutput(6);
                if(FilterPick("ioLogic").Items.Count!=17)throw new InvalidOperationException("Output 6");
                VisitOutput(24);
                if(Find("ioASource").Text!="TPS input voltage"||FilterPick("ioLogic").SelectedIndex!=0)throw new InvalidOperationException("Output isolation");
                VisitOutput(1);
                if(FilterPick("ioAdditional").SelectedIndex!=3||((NumericUpDown)Find("ioAValue")).Value!=2000)
                    throw new InvalidOperationException("Internal channel restoration");
                VisitOutput(25);
                if(Find("viAction6").Visible||FilterPick("viSource6").Items.Count!=11)throw new InvalidOperationException("Virtual defaults");
                FilterPick("viSource6").SelectedIndex=10;Application.DoEvents();
                if(!Find("viAction6").Visible||Find("viAction1").Visible)throw new InvalidOperationException("Virtual inputs");
                Capture(form,Path.Combine(directory,"virtual-inputs.png"));
                VisitOutput(1);
                if(FilterPick("ioLogic").SelectedIndex!=20||Find("ioExpression").Text!="A & (B | C) & !D & E"||!Find("ioAHyst").Visible)
                    throw new InvalidOperationException("Internal output persistence");
                ioGroup.Collapse();
                var mathNodes=advanced.Nodes[4];
                if(mathNodes.Text!="Math channels"||mathNodes.Nodes.Count!=21)throw new InvalidOperationException("Math navigation");
                mathNodes.Expand();
                void VisitMath(int index){
                    tree.SelectedNode=mathNodes.Nodes[index-1];Application.DoEvents();
                }
                VisitMath(1);
                if(form.Controls.Find("mcScript",true).Length!=0||FilterPick("mcResolution").SelectedIndex!=1||FilterPick("mcFunction").Items.Count!=20||Find("mcCType").Visible||!Find("mcBType").Visible)
                    throw new InvalidOperationException("Math defaults");
                Find("mcName").Text="Example";
                for(int choice=2;choice<20;choice++){
                    var functionBox=FilterPick("mcFunction");
                    functionBox.SelectedIndex=choice;
                    StartWindow.MathScript.Check(functionBox.Text);
                    foreach(char term in "ABCDE")
                        if(Find("mc"+term+"Type").Visible!=functionBox.Text.Contains(term))throw new InvalidOperationException("Math terms "+choice);
                }
                FilterPick("mcAType").SelectedIndex=1;
                if(!Find("mcASource").Visible||Find("mcAConstant").Visible)throw new InvalidOperationException("Math variable");
                Capture(form,Path.Combine(directory,"math-channel.png"));
                FilterPick("mcFunction").SelectedIndex=1;
                ((Button)Find("mcLogic")).PerformClick();
                ((Button)Find("mcCompile")).PerformClick();
                if(!Find("mcResult").Text.StartsWith("Syntax checked"))throw new InvalidOperationException("Mini script example");
                Find("mcScript").Text="A +";
                ((Button)Find("mcCompile")).PerformClick();
                if(!Find("mcResult").Text.StartsWith("Line"))throw new InvalidOperationException("Malformed script");
                Find("mcScript").Text="local x = GET(0)\nif RTDATA.RPM > 10 then SET(0, A) end\nreturn CLAMP(x,0,10)";
                ((Button)Find("mcCompile")).PerformClick();
                if(!Find("mcResult").Text.StartsWith("Syntax checked"))throw new InvalidOperationException("Mini script syntax");
                Capture(form,Path.Combine(directory,"mini-script.png"));
                VisitMath(10);
                if(Find("mcName").Text!=""||form.Controls.Find("mcScript",true).Length!=0)throw new InvalidOperationException("Math isolation");
                FilterPick("mcFunction").SelectedIndex=1;
                if(Find("mcScript").Text.Contains("RTDATA.RPM > 10"))throw new InvalidOperationException("Script draft isolation");
                Find("mcScript").Text="return 42";
                VisitMath(1);
                if(!Find("mcScript").Text.Contains("RTDATA.RPM > 10"))throw new InvalidOperationException("Channel 1 draft restoration");
                VisitMath(10);
                if(Find("mcScript").Text!="return 42")throw new InvalidOperationException("Channel 10 draft restoration");
                VisitMath(11);
                if(Find("bb0State").Visible)throw new InvalidOperationException("Disabled bits");
                FilterPick("bbEnable").SelectedIndex=1;
                FilterPick("bb7State").SelectedIndex=2;
                if(!Find("bb7Source").Visible||Find("bb0Source").Visible||FilterPick("bb7Operator").Items.Count!=9)
                    throw new InvalidOperationException("Bit conditions");
                Capture(form,Path.Combine(directory,"bit-builder.png"));
                VisitMath(21);
                if(Find("rcVariable").Visible)throw new InvalidOperationException("Disabled rate");
                FilterPick("rcEnable").SelectedIndex=1;
                if(!Find("rcVariable").Visible||Find("rcVariable").Text!="Battery voltage"||FilterPick("rcScale").Items.Count!=3||((NumericUpDown)Find("rcAlpha")).Value!=88)
                    throw new InvalidOperationException("Rate settings");
                Capture(form,Path.Combine(directory,"rate-change.png"));
                VisitMath(1);
                if(Find("mcName").Text!="Example"||!Find("mcScript").Text.Contains("RTDATA.RPM")||!Find("mcASource").Visible)
                    throw new InvalidOperationException("Math persistence");
                mathNodes.Collapse();
                var scriptNodes=advanced.Nodes[5];
                if(scriptNodes.Text!="User Scripts"||scriptNodes.Nodes.Count!=4)throw new InvalidOperationException("Script navigation");
                scriptNodes.Expand();
                void VisitScript(int i){
                    tree.SelectedNode=scriptNodes.Nodes[i];Application.DoEvents();
                }
                VisitScript(0);
                if(FilterPick("usRun4").SelectedIndex!=0||!Find("usEdit1").Visible)throw new InvalidOperationException("Script slots");
                Find("usDesc4").Text="Test";
                Capture(form,Path.Combine(directory,"script-code.png"));
                string luaSaved="";
                using(var luaWindow=form.LuaEditor(4,"",s=>{luaSaved=s;return true;})){
                    luaWindow.Show(form);Application.DoEvents();
                    Control LuaControl(string key)=>luaWindow.Controls.Find(key,true).Single();
                    if(LuaControl("luaDeploy").Enabled||LuaControl("luaRestart").Enabled||StartWindow.LuaDiagnostic("local =").Length==0)
                        throw new InvalidOperationException("Lua offline checks");
                    LuaControl("luaSource").Text="local rpm = ecu.getf(RTDATA.RPM)\nprint(rpm)";
                    ((Button)LuaControl("luaSave")).PerformClick();
                    if(luaSaved.Length==0||LuaControl("luaErrors").Text!="Saved locally.")throw new InvalidOperationException("Local Lua editor");
                    Capture(luaWindow,Path.Combine(directory,"lua-editor.png"));
                    luaWindow.Close();
                }
                VisitScript(1);
                ExpandChannels("usAIN12","usDIN12");
                if(FilterPick("usDIN12").Items.Count!=167||FilterPick("usAIN12").Items.Count!=85||FilterPick("usDIN12").Text!="No direct function")throw new InvalidOperationException("Script inputs");
                FilterPick("usAIN12").SelectedIndex=3;
                Capture(form,Path.Combine(directory,"script-inputs.png"));
                VisitScript(2);
                Find("usOut10").Text="Test output";
                Capture(form,Path.Combine(directory,"script-outputs.png"));
                VisitScript(3);
                Panel ScrollScriptEnd(){
                    var area=(Panel)Find("usName1").Parent!.Parent!.Parent!;
                    area.AutoScrollPosition=new Point(0,area.VerticalScroll.Maximum);
                    Application.DoEvents();
                    return area;
                }
                if(form.Controls.Find("usName96",true).Length!=0)throw new InvalidOperationException("Script rows created outside viewport");
                var middleRow=Find("scriptValueRow5");
                if(!middleRow.Visible||!middleRow.Focus()&&!middleRow.ContainsFocus||!Find("usName5").Visible)
                    throw new InvalidOperationException("Script row keyboard activation");
                Find("usUnit5").Text="kPa";
                tree.Focus();
                var scriptScroll=ScrollScriptEnd();
                var lastScriptRow=Find("usName96");
                if(FilterPick("usScale96").SelectedIndex!=1||FilterPick("usScale1").Items.Count!=4)throw new InvalidOperationException("RT defaults");
                if(!lastScriptRow.Visible||!lastScriptRow.IsHandleCreated)throw new InvalidOperationException("Script row 96 not displayed");
                scriptScroll.AutoScrollPosition=Point.Empty;Application.DoEvents();
                if(!Find("usName1").Visible||Find("usUnit5").Text!="kPa")throw new InvalidOperationException("Script row 1 not restored");
                Find("usName96").Text="Speed";Find("usUnit96").Text="rpm";FilterPick("usScale96").SelectedIndex=0;
                Capture(form,Path.Combine(directory,"script-values.png"));
                VisitScript(0);
                if(Find("usDesc4").Text!="Test"||Find("usDesc1").Text!="")throw new InvalidOperationException("Script persistence");
                VisitScript(1);
                ExpandChannels("usAIN12");
                if(FilterPick("usAIN12").SelectedIndex!=3)throw new InvalidOperationException("Script inputs persistence");
                VisitScript(2);
                if(Find("usOut10").Text!="Test output")throw new InvalidOperationException("Script output persistence");
                VisitScript(3);ScrollScriptEnd();
                if(Find("usName96").Text!="Speed"||Find("usUnit96").Text!="rpm"||FilterPick("usScale96").SelectedIndex!=0)
                    throw new InvalidOperationException("RT persistence");
                scriptNodes.Collapse();
                var tableNodes=advanced.Nodes[6];
                if(tableNodes.Text!="User tables"||tableNodes.Nodes.Count!=20)throw new InvalidOperationException("User tables");
                tableNodes.Expand();
                for(int ut=1;ut<=20;ut++){
                    tree.SelectedNode=tableNodes.Nodes[ut-1];Application.DoEvents();
                    if(FilterPick("utEnable").SelectedIndex!=0||Find("utName").Visible)throw new InvalidOperationException("User table disabled");
                    FilterPick("utEnable").SelectedIndex=1;Application.DoEvents();
                    string utPrefix="ut"+ut+"Extra";
                    var utGrid=Find(utPrefix+"Grid");
                    int size=ut<=6?25:ut==18?4:1;
                    if(!utGrid.Visible||utGrid.Controls.Cast<Control>().Count(c=>c.Name.StartsWith(utPrefix+"Value"))!=size||
                        FilterPick("utAnalog").Items.Count!=85||FilterPick("utResolution").SelectedIndex!=1)
                        throw new InvalidOperationException("User table defaults "+ut);
                    if(ut==1){
                        FilterPick("utSmooth").SelectedIndex=1;
                        if(!Find("utAlpha").Visible)throw new InvalidOperationException("User smoothing");
                        foreach(int utView in new[]{1,2,0}){
                            ((Button)Find(utPrefix+"View"+utView)).PerformClick();Application.DoEvents();
                            if(Find(utPrefix+"Graph").Visible!=(utView!=0)||utGrid.Visible!=(utView!=1))throw new InvalidOperationException("User table view");
                        }
                        Capture(form,Path.Combine(directory,"user-table.png"));
                    }
                    if(ut==18){
                        Find("utName").Text="Example";
                        FilterPick("utResolution").SelectedIndex=2;
                        if(((NumericUpDown)Find(utPrefix+"Value1")).Value!=10m)throw new InvalidOperationException("User table resolution");
                    }
                }
                tree.SelectedNode=tableNodes.Nodes[17];Application.DoEvents();
                if(Find("utName").Text!="Example"||FilterPick("utResolution").SelectedIndex!=2||
                    ((NumericUpDown)Find("ut18ExtraValue1")).Value!=10m)throw new InvalidOperationException("User table persistence");
                tree.SelectedNode=tree.Nodes[0];advanced.Collapse();
                var inputNodes=tree.Nodes[11];
                if(inputNodes.Text!="Inputs"||inputNodes.Nodes.Count!=8||inputNodes.Nodes[0].Text!="Input Summary")throw new InvalidOperationException("Input navigation");
                inputNodes.Expand();tree.SelectedNode=inputNodes.Nodes[0];Application.DoEvents();
                var summaryGrid=(ReportGrid)Find("usedInputs");
                if(!summaryGrid.Visible||summaryGrid.Columns.Count!=4||!summaryGrid.ReadOnly||
                    summaryGrid[1,0].Value?.ToString()!="Coolant temperature sensor (CLT)"||
                    summaryGrid[2,0].Value?.ToString()!="Intake air temperature sensor (IAT)")throw new InvalidOperationException("Summary defaults");
                Capture(form,Path.Combine(directory,"input-summary.png"));
                var scriptRow=summaryGrid.Items.Single(r=>r.Values[0]=="Script controlled AIN Function 12");
                var actionPosition=new SourceGrid.Position(summaryGrid.Items.IndexOf(scriptRow)+1,3);
                var actionRect=summaryGrid.PositionToRectangle(actionPosition);
                typeof(ReportGrid).GetMethod("OnMouseClick",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic,null,[typeof(MouseEventArgs)],null)!
                    .Invoke(summaryGrid,[new MouseEventArgs(MouseButtons.Left,1,actionRect.Left+5,actionRect.Top+5,0)]);
                VisitScript(1);
                if(FilterPick("usAIN12").SelectedIndex!=0)throw new InvalidOperationException("Summary disable");
                tree.SelectedNode=inputNodes.Nodes[0];Application.DoEvents();
                if(summaryGrid.Items.Any(r=>r.Values[0]=="Script controlled AIN Function 12"))
                    throw new InvalidOperationException("Summary refresh");
                tree.SelectedNode=inputNodes.Nodes[1];Application.DoEvents();
                var supplyTwo=FilterPick("supply2");
                var supplyThree=FilterPick("supply3");
                if(inputNodes.Nodes[1].Text!="ECU Supply"||!supplyTwo.Visible||!supplyThree.Visible||
                    supplyTwo.Text!="Not used/Optional ECU Supply"||supplyThree.Text!="Not used"||
                    supplyTwo.Items.Count!=4||supplyThree.Items.Count!=3||supplyTwo.Items[1]?.ToString()!="ECU Supply"||
                    supplyThree.Items.Contains("ECU Supply"))throw new InvalidOperationException("ECU supply defaults");
                Capture(form,Path.Combine(directory,"ecu-supply.png"));
                for(int s2=0;s2<4;s2++)for(int s3=0;s3<3;s3++){
                    supplyTwo.SelectedIndex=s2;supplyThree.SelectedIndex=s3;
                    if(supplyTwo.SelectedIndex!=s2||supplyThree.SelectedIndex!=s3)throw new InvalidOperationException("Supply independence");
                }
                var f11Event=new KeyEventArgs(Keys.F11);
                typeof(Control).GetMethod("OnKeyDown",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!
                    .Invoke(form,[f11Event]);
                Application.DoEvents();
                var trSystem=FilterPick("trDecoder");
                var trSignal=FilterPick("trHome");
                if(!f11Event.SuppressKeyPress||tree.SelectedNode!=inputNodes.Nodes[2]||!trSystem.Visible||
                    trSystem.Items.Count!=54||trSignal.Items.Count!=87||trSignal.Text!="No"||
                    ((NumericUpDown)Find("trCount")).Value!=60||((NumericUpDown)Find("trMissing")).Value!=2||
                    ((NumericUpDown)Find("trFirst")).Value!=90||Find("trGate").Visible)
                    throw new InvalidOperationException("Trigger defaults");
                Capture(form,Path.Combine(directory,"trigger-home.png"));
                trSignal.SelectedIndex=1;
                if(!Find("trUnsync").Visible)throw new InvalidOperationException("Cam start");
                trSignal.SelectedIndex=20;
                if(!Find("trOffset1").Visible||Find("trUnsync").Visible)throw new InvalidOperationException("Deceleration");
                trSignal.SelectedIndex=41;
                if(!Find("trDip").Visible||Find("trOffset1").Visible)throw new InvalidOperationException("MAP sync");
                trSignal.SelectedIndex=0;
                FilterPick("trAdvanced").SelectedIndex=1;
                FilterPick("trTolerance").SelectedIndex=6;
                FilterPick("trGate").SelectedIndex=1;
                if(!Find("trMin").Visible||!Find("trRun").Visible||Find("trPercent").Visible)throw new InvalidOperationException("Trigger thresholds");
                Capture(form,Path.Combine(directory,"trigger-advanced.png"));
                trSystem.SelectedIndex=3;
                var multiList=(ComboBox)Find("trMulti");
                if(multiList.Items.Count!=6 || multiList.SelectedIndex!=1 ||
                    !multiList.Items[4].ToString()!.Contains("CBR1000RR") ||
                    !multiList.Items[5].ToString()!.Contains("BMW S14"))throw new InvalidOperationException("Multitooth list");
                if(!Find("trMulti").Visible||Find("trMissing").Visible||Find("trGate").Visible)throw new InvalidOperationException("Multitooth");
                for(int i=0;i<110;i++){
                    int index=StartWindow.DecoderIndex(i);
                    if(i is 7 or 8 or 9 or 12 or 13 or 15 or 16 or 17 or 18 or 22 or 23 or 24 or 25 or 26 or 31 or 34 or 36 or 37 or 38 or 40 or 44 or 46 or 47 or 49 or 57 or 58 or 59 or 60 or 61 or 63 or 67 or 72 or 73 or 75 or 78 or 79 or 80 or 85 or 87 or 89 or 90 or 95 or 96 or 97 or 98 or 99 or 100 or 101 or 102 or 103 or 104 or 105 or 106 or 107 or 108 or 109){
                        if(index!=-1)throw new InvalidOperationException("Retired decoder");
                    }else if(StartWindow.DecoderId(index)!=i)throw new InvalidOperationException("Decoder ID");
                }
                if(Find("trWindow").Visible||Find("trCas").Visible)throw new InvalidOperationException("CAS");
                trSystem.SelectedIndex=0;
                tree.SelectedNode=inputNodes.Nodes[3];Application.DoEvents();
                var lsBanks=FilterPick("lsGroups");
                if(!lsBanks.Visible||lsBanks.SelectedIndex!=0||Find("lsSource1").Visible||!Find("lsCylinder1").Visible||
                    Find("lsVolt1").Visible||Find("lsGain1").Visible||Find("lsThreshold").Visible||Find("lsCorrect0").Visible)
                    throw new InvalidOperationException("Lambda sensor defaults");
                Capture(form,Path.Combine(directory,"lambda-sensors.png"));
                int[] lsSizes=[35,34,26,26,24,24,24,24];
                for(int ls=0;ls<8;ls++){
                    lsBanks.SelectedIndex=ls;
                    if(!Find("lsSource"+ls).Visible||FilterPick("lsSource"+ls).Items.Count!=lsSizes[ls])throw new InvalidOperationException("Sensor source "+ls);
                }
                lsBanks.SelectedIndex=0;
                FilterPick("lsSource0").SelectedIndex=13;
                FilterPick("lsWarm").SelectedIndex=2;
                FilterPick("lsCal").SelectedIndex=1;
                FilterPick("lsLean").SelectedIndex=1;Application.DoEvents();
                if(!Find("lsVolt1").Visible||!Find("lsGain2").Visible||Find("lsCalibrate1").Enabled||!Find("lsThreshold").Visible||
                    ((NumericUpDown)Find("lsDelayExtraValue0")).Value!=10)throw new InvalidOperationException("Sensor conditional fields");
                Capture(form,Path.Combine(directory,"lambda-delay.png"));
                FilterPick("lsSource0").SelectedIndex=1;
                FilterPick("lsWarm").SelectedIndex=1;
                FilterPick("lsCal").SelectedIndex=0;
                FilterPick("lsLean").SelectedIndex=0;
                FilterPick("lsCorrection").SelectedIndex=1;Application.DoEvents();
                if(((NumericUpDown)Find("lsPressureExtraValue11")).Value!=-26.3m||((NumericUpDown)Find("lsPressureExtraX10")).Value!=250||
                    ((NumericUpDown)Find("lsPressureExtraY1")).Value!=1.1m)throw new InvalidOperationException("Lambda pressure map");
                foreach(int lView in new[]{1,2,0}){
                    ((Button)Find("lsPressureExtraView"+lView)).PerformClick();Application.DoEvents();
                    if(Find("lsPressureExtraGraph").Visible!=(lView!=0)||Find("lsPressureExtraGrid").Visible!=(lView!=1))
                        throw new InvalidOperationException("Lambda pressure views");
                }
                Capture(form,Path.Combine(directory,"lambda-pressure.png"));
                FilterPick("lsCorrection").SelectedIndex=0;
                if(Find("lsPressureExtraGrid").Visible)throw new InvalidOperationException("Hidden pressure correction");
                var pulses=inputNodes.Nodes[4];
                if(pulses.Text!="Pulse Inputs"||pulses.Nodes.Count!=8)throw new InvalidOperationException("Pulse navigation");
                pulses.Expand();
                for(int pn=1;pn<=8;pn++){
                    tree.SelectedNode=pulses.Nodes[pn-1];Application.DoEvents();
                    var pt=FilterPick("pulseType");
                    var pf=FilterPick("pulseFunction");
                    bool vr=pn>6;
                    if(!pt.Visible||pt.Enabled||pt.Text!=(vr?"VR input":"Digital input")||
                        pf.Items.Contains("AC clutch disable")==vr||!pf.Items.Contains("Trigger, TRIGGER sensor")||
                        form.Controls.Find("pulseSupply",true).Length!=0||form.Controls.Find("pulseRise",true).Length!=0)
                        throw new InvalidOperationException("Proteus pulse "+pn);
                    if(pn==1||pn==6||pn==7)Capture(form,Path.Combine(directory,pn==1?"pulse-digital.png":pn==6?"pulse-hall6.png":"pulse-vr.png"));
                    if(pn==8){
                        Find("pulseDescription").Text="Test";
                        pf.SelectedItem="Vehicle speed sensor VSS (simple)";
                    }
                }
                tree.SelectedNode=inputNodes.Nodes[0];Application.DoEvents();
                if(!summaryGrid.Items.Any(r=>r.Values[0]=="Pulse 8"&&r.Values[1]=="Vehicle speed sensor VSS (simple)"))
                    throw new InvalidOperationException("Pulse summary");
                tree.SelectedNode=pulses.Nodes[0];Application.DoEvents();
                if(Find("pulseDescription").Text=="Test"||FilterPick("pulseFunction").Text=="Vehicle speed sensor VSS (simple)")
                    throw new InvalidOperationException("Pulse 8 leaked into Pulse 1");
                tree.SelectedNode=pulses.Nodes[7];Application.DoEvents();
                if(Find("pulseDescription").Text!="Test"||FilterPick("pulseFunction").Text!="Vehicle speed sensor VSS (simple)")throw new InvalidOperationException("Pulse persistence");
                var pinMap=StartWindow.PulsePins.Concat(StartWindow.AnalogPins).ToArray();
                if(pinMap.Select(pin=>pin.Gpio).Distinct().Count()!=23||pinMap.Select(pin=>pin.Connector).Distinct().Count()!=23)
                    throw new InvalidOperationException("Duplicate Proteus input");
                form.AssignOutput("GP1","BMW BSD Bus 1 Output");
                if(inputNodes.Nodes.Count!=8||form.OutputHelpTopic("GP1")!=StartWindow.HelpTopic.Bsd)throw new InvalidOperationException("BSD output");
                form.AssignOutput("GP1","Disabled");
                tree.SelectedNode=pulses.Nodes[2];Application.DoEvents();
                FilterPick("pulseFunction").SelectedItem="BMW BSD bus 1 Input";Application.DoEvents();
                tree.SelectedNode=inputNodes.Nodes.Cast<TreeNode>().Single(n=>n.Text=="BSD Protocol Input 1");Application.DoEvents();
                if(FilterPick("bsdOil").SelectedIndex!=0||FilterPick("bsdAlternator").SelectedIndex!=0||!Find("bsdVoltageFixed").Visible)throw new InvalidOperationException("BSD defaults");
                if(form.Controls.Find("bsdVoltageExtraValue0",true).Length!=0)throw new InvalidOperationException("Premature BSD grid");
                FilterPick("bsdVoltageMode").SelectedIndex=1;Application.DoEvents();
                if(Find("bsdVoltageFixed").Visible||!StartWindow.MatrixCanvas.Displayed(Find("bsdVoltageExtraValue0"))||Find("bsdVoltageExtraValue0").ContextMenuStrip==null)throw new InvalidOperationException("BSD table");
                FilterPick("bsdPump").SelectedIndex=1;Application.DoEvents();
                Capture(form,Path.Combine(directory,"bsd.png"));
                tree.SelectedNode=tree.Nodes.Cast<TreeNode>().SelectMany(t=>t.Nodes.Cast<TreeNode>()).Single(t=>t.Text=="Waterpump Control");Application.DoEvents();
                if(!Find("pumpHz").Visible||Find("pumpStart").Enabled||Find("pumpStop").Enabled)throw new InvalidOperationException("Pump defaults");
                FilterPick("pumpType").SelectedIndex=3;FilterPick("pumpTargetMode").SelectedIndex=1;Application.DoEvents();
                if(Find("pumpHz").Visible||!StartWindow.MatrixCanvas.Displayed(Find("pumpTargetExtraValue0"))||Find("pumpTargetExtraValue0").ContextMenuStrip==null)throw new InvalidOperationException("Pump table");
                Capture(form,Path.Combine(directory,"bsd-pump.png"));
                tree.SelectedNode=inputNodes.Nodes[8];Application.DoEvents();
                if(FilterPick("bsdVoltageMode").SelectedIndex!=1)throw new InvalidOperationException("BSD persistence");
                FilterPick("bsdPump").SelectedIndex=0;
                tree.SelectedNode=pulses.Nodes[2];Application.DoEvents();
                FilterPick("pulseFunction").SelectedIndex=0;Application.DoEvents();
                if(inputNodes.Nodes.Count!=8)throw new InvalidOperationException("BSD cleanup");
                form.AssignOutput("GP1","ECU power hold relay");
                if(tree.Nodes[12].Nodes.Cast<TreeNode>().Any(n=>n.Text=="Power hold")||form.OutputHelpTopic("GP1")!=StartWindow.HelpTopic.PowerHold)
                    throw new InvalidOperationException("Power hold without key");
                FilterPick("pulseFunction").SelectedItem="Ignition key";Application.DoEvents();
                form.AssignOutput("GP1","Disabled");
                tree.SelectedNode=tree.Nodes[12].Nodes.Cast<TreeNode>().Single(n=>n.Text=="Power hold");Application.DoEvents();
                var holdFixed=(NumericUpDown)Find("holdDurationFixed");
                if(!holdFixed.Visible||holdFixed.Value!=10||FilterPick("holdAbort").Text!="Enable"||FilterPick("holdDurationMode").Text!="Fixed value")
                    throw new InvalidOperationException("Power hold defaults");
                Capture(form,Path.Combine(directory,"power-hold.png"));
                FilterPick("holdAbort").SelectedIndex=0;
                FilterPick("holdDurationMode").SelectedIndex=1;Application.DoEvents();
                var holdCell=(NumericUpDown)Find("holdDurationExtraValue0");
                if(holdFixed.Visible||!holdCell.Visible||holdCell.Value!=0||holdCell.DecimalPlaces!=1||holdCell.ContextMenuStrip==null)
                    throw new InvalidOperationException("Power hold duration table");
                Capture(form,Path.Combine(directory,"power-hold-table.png"));
                ((StartWindow.AxisButton)Find("holdDurationExtraExpandedXSlot")).AddSource("RPM");
                ((StartWindow.AxisButton)Find("holdDurationExtraExpandedYSlot")).AddSource("Throttle position (%)");
                foreach(int view in new[]{1,2,0}){
                    ((Button)Find("holdDurationExtraView"+view)).PerformClick();Application.DoEvents();
                    if(Find("holdDurationExtraGraph").Visible!=(view!=0))throw new InvalidOperationException("Power hold view");
                }
                FilterPick("holdDurationMode").SelectedIndex=0;
                tree.SelectedNode=pulses.Nodes[2];Application.DoEvents();
                tree.SelectedNode=tree.Nodes[12].Nodes.Cast<TreeNode>().Single(n=>n.Text=="Power hold");Application.DoEvents();
                if(((NumericUpDown)Find("holdDurationFixed")).Value!=10||FilterPick("holdAbort").SelectedIndex!=0)
                    throw new InvalidOperationException("Power hold persistence");
                tree.SelectedNode=pulses.Nodes[2];Application.DoEvents();
                FilterPick("pulseFunction").SelectedIndex=0;Application.DoEvents();
                if(tree.Nodes[12].Nodes.Cast<TreeNode>().Any(n=>n.Text=="Power hold"))throw new InvalidOperationException("Power hold cleanup");
                pulses.Collapse();
                var analogNodes=inputNodes.Nodes[5];
                if(analogNodes.Text!="Analog Inputs"||analogNodes.Nodes.Count!=15)throw new InvalidOperationException("AIN navigation");
                analogNodes.Expand();
                for(int channel=1;channel<=15;channel++){
                    tree.SelectedNode=analogNodes.Nodes[channel-1];Application.DoEvents();
                    if(channel==1)Find("aiDescription").Text="AIN 1 only";
                    if(channel>1&&Find("aiDescription").Text=="AIN 1 only")throw new InvalidOperationException("AIN description isolation");
                    if(FilterPick("aiPull").Enabled||FilterPick("aiPull").Text!=(channel>11?"Fixed 2.7k pullup":"No pullup resistor")||FilterPick("aiFunction").Items.Count!=76||FilterPick("aiSensor").Items.Count!=77||
                        FilterPick("aiDigital").Items.Count!=167||Find("aiSensor").Visible||!Find("aiFunction").Visible)
                        throw new InvalidOperationException("AIN "+channel);
                }
                FilterPick("aiFunction").SelectedIndex=1;
                FilterPick("aiError").SelectedIndex=3;
                if(!Find("aiFail").Visible||!StartWindow.MatrixCanvas.Displayed(Find("aiNtcY0"))||((NumericUpDown)Find("aiNtcY0")).Value!=100771)
                    throw new InvalidOperationException("AIN NTC");
                Capture(form,Path.Combine(directory,"ain-ntc.png"));
                FilterPick("aiUnit").SelectedIndex=0;
                if(!Find("aiLinearX17").Visible||StartWindow.MatrixCanvas.Displayed(Find("aiNtcY0")))throw new InvalidOperationException("AIN linear");
                var linearMenu=(StartWindow.RowMenu)Find("aiLinearY0").ContextMenuStrip!;
                linearMenu.SelectCells(0,false);linearMenu.SelectCells(2,true);
                linearMenu.Items.Cast<ToolStripItem>().Single(item=>item.Text=="Interpolate horizontal ('H')").PerformClick();
                if(((NumericUpDown)Find("aiLinearY1")).Value!=-32.5m)throw new InvalidOperationException("AIN descending interpolation");
                FilterPick("aiMode").SelectedIndex=1;
                FilterPick("aiLatch").SelectedIndex=3;
                if(!Find("aiDigital2").Visible||Find("aiFunction").Visible)throw new InvalidOperationException("AIN latch");
                tree.SelectedNode=analogNodes.Nodes[0];Application.DoEvents();
                if(FilterPick("aiMode").SelectedIndex!=0||Find("aiDescription").Text!="AIN 1 only")throw new InvalidOperationException("AIN isolation");
                tree.SelectedNode=analogNodes.Nodes[14];Application.DoEvents();
                if(!Find("aiDigital2").Visible)throw new InvalidOperationException("AIN persistence");
                analogNodes.Collapse();
                tree.SelectedNode=inputNodes.Nodes[6];Application.DoEvents();
                if(inputNodes.Nodes[6].Text!="Accelerometer"||!Find("accRotation").Visible||
                    ((NumericUpDown)Find("accAlpha")).Value!=.88m||((NumericUpDown)Find("accQX")).Value!=-.707m||
                    ((NumericUpDown)Find("accQY")).Value!=.707m||((NumericUpDown)Find("accUp")).Value!=0)
                    throw new InvalidOperationException("Accelerometer defaults");
                Capture(form,Path.Combine(directory,"accelerometer.png"));
                var baseRotation=RotationSetup.Compose(270,0,180);
                if(!RotationSetup.Decompose(baseRotation).SequenceEqual(new decimal[]{270,0,180}))
                    throw new InvalidOperationException("Rotation angles");
                var setupButton=(Button)Find("accRotation");
                var setupRow=setupButton.Parent!;
                foreach(int x in new[]{3,setupButton.Width/2,setupButton.Width-4})
                    if(setupRow.GetChildAtPoint(new Point(setupButton.Left+x,setupButton.Top+setupButton.Height/2))!=setupButton)
                        throw new InvalidOperationException("Rotation setup is covered");
                void CheckRotationDialog(bool save){
                    bool opened=false;
                    Exception? failure=null;
                    using var timer=new System.Windows.Forms.Timer{Interval=150};
                    timer.Tick+=(_,_)=>{
                        var rotation=Application.OpenForms.OfType<RotationSetup>().FirstOrDefault();
                        if(rotation==null||!rotation.Visible)return;
                        timer.Stop();
                        opened=true;
                        try{
                            Control Rot(string id)=>rotation.Controls.Find(id,true).Single();
                            if(!save)Capture(rotation,Path.Combine(directory,"rotation.png"));
                            foreach(int viewIndex in new[]{1,2,0})((Button)Rot("camera"+viewIndex)).PerformClick();
                            if(Rot("alignGravity").Enabled||Math.Abs(System.Numerics.Quaternion.Dot(rotation.Orientation,baseRotation))<.99999f)
                                throw new InvalidOperationException("Rotation view");
                            ((TrackBar)Rot("sliderYaw")).Value=45;
                            if(((NumericUpDown)Rot("rotationYaw")).Value!=45)throw new InvalidOperationException("Yaw slider");
                            ((Button)Rot(save?"rotationSave":"rotationCancel")).PerformClick();
                        }catch(Exception error){failure=error;rotation.Close();}
                    };
                    timer.Start();
                    setupButton.PerformClick();
                    timer.Stop();
                    if(failure!=null)throw failure;
                    if(!opened)throw new InvalidOperationException("Rotation button did not open dialog");
                }
                CheckRotationDialog(false);
                if(((NumericUpDown)Find("accQX")).Value!=-.707m)throw new InvalidOperationException("Rotation cancel");
                CheckRotationDialog(true);
                if(((NumericUpDown)Find("accQX")).Value!=.924m)throw new InvalidOperationException("Rotation save");
                tree.SelectedNode=inputNodes.Nodes[7];Application.DoEvents();
                if(inputNodes.Nodes[7].Text!="EGT sensors"||FilterPick("egtSensorFilter").Items.Count!=4||
                    FilterPick("egtSensorCheck").Text!="Disable"||FilterPick("egtSensorCalibration").Text!="Default")
                    throw new InvalidOperationException("EGT sensor defaults");
                Capture(form,Path.Combine(directory,"egt-sensors.png"));
                for(int n=1;n<=8;n++){
                    string key="egtInput"+n;
                    var roleBox=FilterPick(key);
                    if(roleBox.Text!="Not used"||Find(key+"Type").Visible||Find(key+"Gain").Visible)
                        throw new InvalidOperationException("Unused EGT "+n);
                    roleBox.SelectedIndex=1;
                    if(!Find(key+"Type").Visible||FilterPick(key+"Type").Items.Count!=2||Find(key+"Name").Visible)
                        throw new InvalidOperationException("EGT thermocouple "+n);
                    roleBox.SelectedIndex=2;
                    if(!Find(key+"Name").Visible||!Find(key+"Class").Visible||FilterPick(key+"Class").Items.Count!=9)
                        throw new InvalidOperationException("EGT user input "+n);
                    roleBox.SelectedIndex=n==1?1:n==2?2:0;
                }
                FilterPick("egtInput2Type").SelectedIndex=1;
                Find("egtInput2Name").Text="Test";
                FilterPick("egtSensorCheck").SelectedIndex=1;
                FilterPick("egtSensorFilter").SelectedIndex=3;
                FilterPick("egtSensorCalibration").SelectedIndex=1;
                if(!Find("egtCommonOffset").Visible||Find("egtInput1Offset").Visible)
                    throw new InvalidOperationException("Common EGT offset");
                FilterPick("egtSensorCalibration").SelectedIndex=2;
                if(Find("egtCommonOffset").Visible||!Find("egtInput1Offset").Visible||!Find("egtInput2Gain").Visible||
                    Find("egtInput3Gain").Visible||((NumericUpDown)Find("egtInput2Gain")).Value!=100)
                    throw new InvalidOperationException("Individual EGT calibration");
                ((NumericUpDown)Find("egtInput2Gain")).Value=101.5m;
                Capture(form,Path.Combine(directory,"egt-individual.png"));
                tree.SelectedNode=inputNodes.Nodes[0];Application.DoEvents();
                if(!summaryGrid.Items.Any(r=>r.Values[0]=="EGT input 2"&&r.Values[2]=="Type N"))
                    throw new InvalidOperationException("EGT summary");
                tree.SelectedNode=tree.Nodes[0];inputNodes.Collapse();advanced.Collapse();
            }
            var fuelNodes=tree.Nodes[3].Nodes;
            tree.SelectedNode=fuelNodes[11];Application.DoEvents();
            var usageSource=(ComboBox)Find("fuSource");
            if(!usageSource.Visible||usageSource.SelectedIndex!=0||usageSource.Items.Count!=3||
                ReadCell("fuFlow")!=0||ReadCell("fuLow")!=0||ReadCell("fuStep")!=0||ReadCell("fuVolume")!=60||
                Find("fuResetUsed").Enabled||Find("fuResetAverage").Enabled)
                throw new InvalidOperationException("Fuel usage defaults");
            Capture(form,Path.Combine(directory,code+"-fuel-usage.png"));
            foreach(int index in new[]{1,0,2}){
                usageSource.SelectedIndex=index;
                if(!Find("fuVolume").Visible||!Find("fuLow").Visible||ReadCell("fuVolume")!=60)
                    throw new InvalidOperationException("Fuel source");
            }
            ((NumericUpDown)Find("fuFlow")).Value=-1.2m;
            ((NumericUpDown)Find("fuLow")).Value=2.3m;
            ((NumericUpDown)Find("fuVolume")).Value=45.25m;
            ((NumericUpDown)Find("fuStep")).Value=1.75m;
            tree.SelectedNode=fuelNodes[10];Application.DoEvents();
            if(Find("cyGain1").Visible||Find("cyFuel1_Grid").Visible||Find("cyAngle1_Value").Visible)throw new InvalidOperationException("Cylinder disabled");
            if(code=="en"){
                var cylinderPicker=(ComboBox)Find("count");
                int originalCount=cylinderPicker.SelectedIndex;
                cylinderPicker.SelectedIndex=3;
                SelectSetting("cyFuel",1);SelectSetting("cyAngle",1);Application.DoEvents();
                if(!Find("cyGain4").Visible||Find("cyOffset5").Visible||!Find("cyAngle4_Value").Visible||Find("cyAngle5_Value").Visible)
                    throw new InvalidOperationException("Cylinder count");
                Capture(form,Path.Combine(directory,"cylinder-fixed.png"));
                ((NumericUpDown)Find("cyOffset2")).Value=-.15m;
                SelectSetting("cyFuel",2);Application.DoEvents();
                if(ReadCell("cyFuel1_Rpm4")!=7000||ReadCell("cyFuel1_Map1")!=700||ReadCell("cyFuel1_Map0")!=20||Find("cyGain4").Visible)
                    throw new InvalidOperationException("Cylinder axes");
                Capture(form,Path.Combine(directory,"cylinder-table.png"));
                ((NumericUpDown)Find("cyFuel1_Value0")).Value=1.5m;
                if(ReadCell("cyFuel2_Value0")!=0||ReadCell("cyAngle1_Value")!=0)throw new InvalidOperationException("Cylinder isolation");
                foreach(int view in new[]{1,2,0}){
                    ((Button)Find("cyFuel1_View"+view)).PerformClick();Application.DoEvents();
                    if(Find("cyFuel1_Graph").Visible!=(view!=0)||Find("cyFuel1_Grid").Visible!=(view!=1))throw new InvalidOperationException("Cylinder surface");
                    if(view==2)Capture(form,Path.Combine(directory,"cylinder-surface.png"));
                }
                ((NumericUpDown)Find("cyFuel1_Value0")).Value=0;
                StartWindow.MatrixCanvas.FocusCell(Find("cyFuel1_Map1"));Application.DoEvents();
                if(!Find("cyFuel1_Section").Visible)throw new InvalidOperationException("Cylinder section");
                SelectSetting("cyFuel",1);
                if(ReadCell("cyOffset2")!=-.15m)throw new InvalidOperationException("Cylinder fixed isolation");
                ((NumericUpDown)Find("cyOffset2")).Value=0;
                SelectSetting("cyFuel",0);
                ((StartWindow.AxisButton)Find("cyAngle1_ExtraXSlot")).AddSource("RPM");
                ((StartWindow.AxisButton)Find("cyAngle1_ExtraExpandedYSlot")).AddSource("MAP (kPa)");
                ((Button)Find("cyAngle1_ExtraView2")).PerformClick();Application.DoEvents();
                if(!Find("cyAngle1_ExtraGraph").Visible)throw new InvalidOperationException("Cylinder angle surface");
                ((StartWindow.AxisButton)Find("cyAngle1_ExtraXSlot")).AddLayer();Application.DoEvents();
                var cyLayers=(ComboBox)Find("cyAngle1_ExtraLayer");
                if(cyLayers.Items.Count<2)throw new InvalidOperationException("Cylinder layers");
                cyLayers.SelectedIndex=1;Application.DoEvents();
                if(ReadCell("cyAngle1_ExtraValue0")!=0||ReadCell("cyAngle2_Value")!=0)throw new InvalidOperationException("Cylinder angle layer");
                SelectSetting("cyAngle",0);cylinderPicker.SelectedIndex=originalCount;
            }
            tree.SelectedNode=fuelNodes[9];Application.DoEvents();
            if(ReadCell("ecRpm")!=3000||ReadCell("ecMap")!=200||ReadCell("ecListValue3")!=12||ReadCell("ecListX7")!=1200||StartWindow.MatrixCanvas.Displayed(Find("ecTableValue0")))
                throw new InvalidOperationException("EGT initial values");
            SelectSetting("ecMode",0);
            if(Find("ecMap").Visible||Find("ecType").Visible)throw new InvalidOperationException("EGT disabled");
            SelectSetting("ecMode",1);
            ((Button)Find("ecListSlice")).PerformClick();Application.DoEvents();
            if(!Find("ecListSection").Visible)throw new InvalidOperationException("EGT list section");
            if(code=="en")Capture(form,Path.Combine(directory,"egt-list.png"));
            StartWindow.MatrixCanvas.FocusCell(Find("ecListValue1"));
            SelectSetting("ecType",1);Application.DoEvents();
            if(ReadCell("ecTableValue1")!=10||ReadCell("ecTableX0")!=900||StartWindow.MatrixCanvas.Displayed(Find("ecListValue0")))throw new InvalidOperationException("EGT table");
            if(code=="en"){
                Capture(form,Path.Combine(directory,"egt-table.png"));
                ((StartWindow.AxisButton)Find("ecTableExtraYSlot")).AddSource("MAP (kPa)");
                Application.DoEvents();
                if(ReadCell("ecTableExtraY5")!=2000||ReadCell("ecTableExtraValue41")!=20)throw new InvalidOperationException("EGT MAP");
                foreach(int view in new[]{1,2,0}){
                    ((Button)Find("ecTableExtraView"+view)).PerformClick();Application.DoEvents();
                    if(Find("ecTableExtraGraph").Visible!=(view!=0)||Find("ecTableExtraGrid").Visible!=(view!=1))throw new InvalidOperationException("EGT view");
                    if(view==2)Capture(form,Path.Combine(directory,"egt-surface.png"));
                }
                if(Find("ecTableExtraRestore").Visible)throw new InvalidOperationException("EGT extra button");
                ((StartWindow.AxisButton)Find("ecTableExtraYSlot")).AddLayer();
                Application.DoEvents();
                var ecLayers=(ComboBox)Find("ecTableExtraLayer");
                if(ecLayers.Items.Count<2)throw new InvalidOperationException("EGT layers");
                ecLayers.SelectedIndex=1;Application.DoEvents();
                if(ReadCell("ecTableExtraValue41")!=20)throw new InvalidOperationException("EGT layer copy");
            }
            SelectSetting("ecType",0);
            tree.SelectedNode=fuelNodes[8];Application.DoEvents();
            if(!StartWindow.MatrixCanvas.Displayed(Find("ocRpm0"))||ReadCell("ocRpm1")!=2571||ReadCell("ocX0")!=-30||Find("ocDynamic").Visible)
                throw new InvalidOperationException("Overrun CLT");
            if(code=="en")Capture(form,Path.Combine(directory,"overrun.png"));
            ((Button)Find("ocSlice")).PerformClick();Application.DoEvents();
            if(!Find("ocSection").Visible)throw new InvalidOperationException("Overrun section missing");
            if(code=="en")Capture(form,Path.Combine(directory,"overrun-section.png"));
            StartWindow.MatrixCanvas.FocusCell(Find("ocRpm0"));Application.DoEvents();
            if(Find("ocSection").Visible)throw new InvalidOperationException("Overrun section still visible");
            SelectSetting("ocMap",1);SelectSetting("ocType",1);
            if(Find("ocPressure").Visible||!Find("ocDynamic").Visible||StartWindow.MatrixCanvas.Displayed(Find("ocRpm0"))||ReadCell("ocDynamic")!=0)
                throw new InvalidOperationException("Overrun dynamic");
            if(code=="en")Capture(form,Path.Combine(directory,"overrun-dynamic.png"));
            SelectSetting("ocMode",0);
            if(Find("ocTps").Visible||Find("ocFuel").Visible||!Find("ocAngle").Visible)throw new InvalidOperationException("Overrun disabled");
            SelectSetting("ocMode",1);SelectSetting("ocMap",0);SelectSetting("ocType",0);
            SelectSetting("ocRetard",0);SelectSetting("ocEnrich",0);
            if(Find("ocFuel").Visible||Find("ocAngle").Visible||ReadCell("ocRpm1")!=2571)throw new InvalidOperationException("Overrun options");
            SelectSetting("ocRetard",1);SelectSetting("ocEnrich",1);
            tree.SelectedNode=fuelNodes[7];Application.DoEvents();
            var trimGrid=(CalibrationGrid)Find("faTrim");
            if(!trimGrid.Visible||trimGrid.ColumnCount!=7||trimGrid.RowCount!=7||
                trimGrid.At(1,0).ContextMenuStrip!.Items.Count!=8||trimGrid.At(0,0).ContextMenuStrip!.Items.Count!=6||
                ReadCell("faRateValue0")!=.60m||ReadCell("faRateValue35")!=.70m||Find("faApply").Enabled||
                Find("faNeg").Visible)throw new InvalidOperationException("Adaptation initial");
            if(code=="en"){
                Capture(form,Path.Combine(directory,"adaptation.png"));
                var trimAxis=trimGrid.At(0,0).ContextMenuStrip!.Items;
                trimAxis[3].PerformClick();
                if(trimGrid.RowCount!=7)throw new InvalidOperationException("Trim maximum");
                trimAxis[2].PerformClick();
                if(trimGrid.RowCount!=6)throw new InvalidOperationException("Trim remove");
                trimAxis[4].PerformClick();
                if(trimGrid.RowCount!=7)throw new InvalidOperationException("Trim insert");
                trimGrid.CurrentCell=trimGrid.At(1,0);
                trimGrid.BeginEdit(true);
                ((TextBox)trimGrid.EditingControl!).Text="3";
                if(!trimGrid.EndEdit()||Convert.ToDecimal(trimGrid.At(1,0).Value)!=3)throw new InvalidOperationException("Trim edit");
                trimGrid.ClearSelection();
                trimGrid.At(1,0).Selected=true;
                for(int col=2;col<=4;col++)trimGrid.At(col,1).Selected=true;
                trimGrid.At(1,0).ContextMenuStrip!.Items[3].PerformClick();
                if(Convert.ToDecimal(trimGrid.At(2,1).Value)!=0||Convert.ToDecimal(trimGrid.At(1,0).Value)!=3)throw new InvalidOperationException("Trim selection");
                form.ResetLocalTrim();
                trimGrid.ClearSelection();
                if(Convert.ToDecimal(trimGrid.At(1,0).Value)!=0||Convert.ToDecimal(trimGrid.At(0,0).Value)!=120)throw new InvalidOperationException("Trim reset");
            }
            SelectSetting("faMode",0);
            if(trimGrid.Visible||Find("faEdge").Visible)throw new InvalidOperationException("Adaptation off");
            SelectSetting("faMode",2);SelectSetting("faRange",1);
            if(!Find("faNeg").Visible||ReadCell("faNeg")!=-20||ReadCell("faPos")!=20)throw new InvalidOperationException("Adaptation range");
            if(code=="en")Capture(form,Path.Combine(directory,"adaptation-range.png"));
            SelectSetting("faMode",1);SelectSetting("faRange",0);
            foreach(int view in new[]{1,2,0}){
                ((Button)Find("faRateView"+view)).PerformClick();Application.DoEvents();
                if(Find("faRateGraph").Visible!=(view!=0)||Find("faRateGrid").Visible!=(view!=1))throw new InvalidOperationException("Adaptation view");
                if(view==1)CheckSurface("faRate","faRateValue30");
            }
            if(code=="en"){
                ((Panel)Find("adaptationPage").Controls.OfType<Panel>().First()).ScrollControlIntoView(Find("faApply"));
                Application.DoEvents();Capture(form,Path.Combine(directory,"adaptation-trim.png"));
            }
            ((NumericUpDown)Find("faRateValue0")).Value=.55m;
            tree.SelectedNode=fuelNodes[6];Application.DoEvents();
            var hz=(CalibrationGrid)Find("lcFreqGrid");
            if(!hz.Visible||hz.ColumnCount!=6||!Enumerable.Range(0,6).Select(i=>(decimal)hz.At(i,0).Value!).SequenceEqual(new decimal[]{3,4,5,6,6,6})
                ||Find("lcFreqCorner").ContextMenuStrip!=null||hz.At(1,1).ContextMenuStrip!.Items.Count!=2||
                ReadCell("lcNegValue30")!=-35||ReadCell("lcPosValue35")!=30||ReadCell("lcTime1")!=.4m)
                throw new InvalidOperationException("Lambda defaults");
            if(code=="en")Capture(form,Path.Combine(directory,"lambda.png"));
            SelectSetting("lcType",0);
            if(hz.Visible||Find("lcClt").Visible)throw new InvalidOperationException("Lambda disabled");
            SelectSetting("lcType",1);SelectSetting("lcRate",0);SelectSetting("lcDelay",1);SelectSetting("lcMode",1);
            if(!Find("lcStep").Visible||Find("lcGain").Visible||hz.Visible||ReadCell("lcTable1")!=.5m||
                !Find("lcMapDelta").Visible||ReadCell("lcUser")!=5)throw new InvalidOperationException("Lambda options");
            if(code=="en"){
                Capture(form,Path.Combine(directory,"lambda-options.png"));
                ((StartWindow.AxisButton)Find("lcUserExtraXSlot")).AddSource("RPM");
                ((StartWindow.AxisButton)Find("lcUserExtraExpandedYSlot")).AddSource("Throttle position (%)");
                ((Button)Find("lcUserExtraView2")).PerformClick();Application.DoEvents();
                if(!Find("lcUserExtraGraph").Visible)throw new InvalidOperationException("Lambda user frequency");
            }
            SelectSetting("lcType",2);SelectSetting("lcRate",1);SelectSetting("lcDelay",0);SelectSetting("lcMode",0);
            foreach(string mapKey in new[]{"lcNeg","lcPos"}){
                foreach(int view in new[]{1,2,0}){
                    ((Button)Find(mapKey+"View"+view)).PerformClick();Application.DoEvents();
                    if(Find(mapKey+"Graph").Visible!=(view!=0)||Find(mapKey+"Grid").Visible!=(view!=1))throw new InvalidOperationException("Lambda view");
                    if(view==1)CheckSurface(mapKey,mapKey+"Value30");
                    if(code=="en"&&view==1){
                        Find("lambdaPage").Controls.OfType<Panel>().First().ScrollControlIntoView(Find(mapKey+"Graph"));
                        Application.DoEvents();Capture(form,Path.Combine(directory,mapKey+"-surface.png"));
                    }
                    if(code=="en"&&mapKey=="lcNeg"&&view==2){
                        ((Panel)Find("lambdaPage").Controls.OfType<Panel>().First()).ScrollControlIntoView(Find("lcNegGrid"));
                        Application.DoEvents();Capture(form,Path.Combine(directory,"lambda-map.png"));
                    }
                }
            }
            if(code=="en"){
                var mapActions=Find("lcNegMap2").ContextMenuStrip!.Items.OfType<ToolStripMenuItem>();
                mapActions.Single(t=>t.Text=="Unfreeze axis position").PerformClick();Application.DoEvents();
                if(!Find("lcNegExtraY2").ContextMenuStrip!.Items.OfType<ToolStripMenuItem>().Any(t=>t.Text=="Freeze axis position"))
                    throw new InvalidOperationException("Lambda axis freeze");
            }
            ((NumericUpDown)Find("lcPosValue0")).Value=29;
            tree.SelectedNode=fuelNodes[5];Application.DoEvents();
            var baroTable=(CalibrationGrid)Find("baroGrid");
            if(baroTable.Visible||!Find("baroEnable").Visible)throw new InvalidOperationException("Baro off");
            if(code=="en")Capture(form,Path.Combine(directory,"baro-off.png"));
            SelectSetting("baroEnable",1);
            if(!baroTable.Visible||baroTable.ColumnCount!=8||
                !Enumerable.Range(0,8).Select(i=>(decimal)baroTable.At(i,0).Value!).SequenceEqual(new decimal[]{-40.8m,-32.7m,-24.5m,-16.3m,-8.2m,0,6.7m,13.4m})||
                !Enumerable.Range(0,8).Select(i=>(decimal)baroTable.At(i,1).Value!).SequenceEqual(new decimal[]{60,68.2m,76.5m,84.8m,93.1m,101.4m,108.2m,115.1m}))
                throw new InvalidOperationException("Baro reference");
            if(code=="en"){
                Capture(form,Path.Combine(directory,"baro.png"));
                if(Find("baroCorner").ContextMenuStrip!=null||form.Controls.Find("baroExtraYSlot",true).Length>0||
                    form.Controls.Find("baroExtraView1",true).Length>0)throw new InvalidOperationException("Baro fixed dimension");
                var baroCells=baroTable.At(0,0).ContextMenuStrip!;
                var baroAxis=baroTable.At(0,1).ContextMenuStrip!;
                if(!baroCells.Items.Cast<ToolStripItem>().Select(t=>t.Text).SequenceEqual(new[]{"Interpolate horizontal ('H')","Load from file..."})||
                    !baroAxis.Items.Cast<ToolStripItem>().Select(t=>t.Text).SequenceEqual(new[]{"Edit...","Rescale axis..."}))
                    throw new InvalidOperationException("Baro menus");
                bool boundsChecked=false;
                form.InspectAxisDialog=dialog=>{
                    var group=dialog.Controls.OfType<GroupBox>().Single();
                    boundsChecked=!group.Controls.OfType<CheckBox>().Any()&&group.Controls.OfType<TextBox>().OrderBy(t=>t.Top).Select(t=>t.Text).SequenceEqual(new[]{"20","120"});
                    Capture(dialog,Path.Combine(directory,"baro-scale.png"));
                    dialog.DialogResult=DialogResult.OK;
                };
                baroAxis.Items[1].PerformClick();form.InspectAxisDialog=null;
                if(!boundsChecked||baroTable.ColumnCount!=8||(decimal)baroTable.At(0,1).Value! !=20||(decimal)baroTable.At(7,1).Value! !=120)
                    throw new InvalidOperationException("Baro rescale");
                SelectSetting("baroEnable",0);
                if(baroTable.Visible)throw new InvalidOperationException("Baro toggle");
                SelectSetting("baroEnable",1);
            }
            tree.SelectedNode=fuelNodes[4];Application.DoEvents();
            var coolantGrid=(CalibrationGrid)Find("accCltGrid");
            if(!Find("accEvents").Visible||Find("accHold").Visible||ReadCell("accEvents")!=2||
               ReadCell("accValue30")!=32||ReadCell("accValue0")!=80||ReadCell("accValue35")!=2||
               coolantGrid.ColumnCount!=8||(decimal)coolantGrid.At(0,0).Value! !=120||ReadCell("accCorrection2")!=0)
                throw new InvalidOperationException("Acceleration defaults");
            Capture(form,Path.Combine(directory,code+"-acceleration.png"));
            SelectSetting("accMode",0);
            if(Find("accSource").Visible||Find("accGrid").Visible||coolantGrid.Visible)throw new InvalidOperationException("Acceleration disabled");
            SelectSetting("accMode",1);SelectSetting("accSource",3);
            if(!Find("accHold").Visible||Find("accEvents").Visible||ReadCell("accHold")!=.1m||ReadCell("accDecay")!=.1m)
                throw new InvalidOperationException("Acceleration time");
            SelectSetting("accMode",2);SelectSetting("accSource",0);
            var accBefore=Enumerable.Range(0,36).Select(i=>ReadCell("accValue"+i)).ToArray();
            foreach(int view in new[]{1,2,0}){
                ((Button)Find("accView"+view)).PerformClick();Application.DoEvents();
                if(Find("accGraph").Visible!=(view!=0)||Find("accGrid").Visible!=(view!=1)||
                    !accBefore.SequenceEqual(Enumerable.Range(0,36).Select(i=>ReadCell("accValue"+i))))
                    throw new InvalidOperationException("Acceleration view");
                if(view==1)CheckSurface("acc","accValue30");
                if(code=="en"&&view!=0)Capture(form,Path.Combine(directory,"acc-view"+view+".png"));
            }
            if(code=="en"){
                void AxisCommand(string key,int index,string command){
                    var menu=(StartWindow.RowMenu)Find(key).ContextMenuStrip!;
                    menu.SelectCells(index,false);
                    menu.Items.OfType<ToolStripMenuItem>().Single(t=>t.Text==command).PerformClick();
                    Application.DoEvents();
                }
                AxisCommand("accTps4",4,"Insert column/row before");
                if(ReadCell("accExtraY5")!=1700||ReadCell("accExtraValue0")!=80||ReadCell("accExtraValue12")!=61.8m)
                    throw new InvalidOperationException("TPS insert");
                AxisCommand("accExtraY5",5,"Remove column/row");
                AxisCommand("accExtraX1",1,"Insert column/row after");
                if(ReadCell("accExtraX2")!=2500)throw new InvalidOperationException("RPM insert");
                AxisCommand("accExtraX2",2,"Remove column/row");
                if(!accBefore.SequenceEqual(Enumerable.Range(0,36).Select(i=>ReadCell("accExtraValue"+i))))
                    throw new InvalidOperationException("Acceleration axis roundtrip");
                bool checkedScale=false;
                form.InspectAxisDialog=dialog=>{
                    checkedScale=dialog.Text=="Rescale axis"&&dialog.Controls.OfType<GroupBox>().Single().Controls.OfType<TextBox>().OrderBy(t=>t.Top).Take(3).Select(t=>decimal.Parse(t.Text)).SequenceEqual(new decimal[]{20,2000,6});
                    dialog.DialogResult=DialogResult.Cancel;
                };
                AxisCommand("accExtraY5",5,"Rescale axis...");
                form.InspectAxisDialog=null;
                if(!checkedScale)throw new InvalidOperationException("Acceleration scale");
                Find("accExtraY5").Focus();Application.DoEvents();
                if(!Find("accExtraSection").Visible)throw new InvalidOperationException("Acceleration slice");
                ((Button)Find("accExtraView2")).PerformClick();Application.DoEvents();
                if(!Find("accExtraGraph").Visible)throw new InvalidOperationException("Acceleration surface");
                ((Button)Find("accExtraView0")).PerformClick();
                form.InspectAxisDialog=dialog=>dialog.DialogResult=DialogResult.Cancel;
                AxisCommand("accExtraY5",5,"Remove axis");
                if(!Find("accExtraExpandedYSlot").Visible||!Enumerable.Range(0,6).Select(i=>ReadCell("accExtraValue"+i)).SequenceEqual(accBefore.Skip(30)))
                    throw new InvalidOperationException("TPS removal");
                Capture(form,Path.Combine(directory,"acc-rpm.png"));
                string targetChannel="Engine Oil Pressure (kPa)";
                form.InspectAxisDialog=dialog=>{
                    if(dialog.Text=="Select data channel"){
                        dialog.Controls.OfType<TextBox>().Single().Text=targetChannel;
                        var picker=dialog.Controls.OfType<TreeView>().Single();
                        picker.SelectedNode=picker.Nodes.Cast<TreeNode>().SelectMany(n=>n.Nodes.Cast<TreeNode>()).Single(n=>n.Text==targetChannel);
                    }
                    dialog.DialogResult=DialogResult.OK;
                };
                Find("accExtraExpandedYSlot").ContextMenuStrip!.Items[0].PerformClick();
                Application.DoEvents();
                if(ReadCell("accExtraY5")!=3000)throw new InvalidOperationException("Replace TPS");
                targetChannel="Coolant temp (°C)";
                AxisCommand("accExtraY5",5,"Change axis source...");
                form.InspectAxisDialog=null;
            }
            var addClt=(StartWindow.AxisButton)Find("accCltExtraYSlot");
            if(addClt.ContextMenuStrip!.Items.Count!=4)throw new InvalidOperationException("Empty axis menu");
            addClt.AddSource("RPM");Application.DoEvents();
            if(ReadCell("accCltExtraValue0")!=120||ReadCell("accCltExtraValue47")!=0||ReadCell("accCltExtraY5")!=6000)
                throw new InvalidOperationException("Correction expansion");
            ((Button)Find("accCltExtraView2")).PerformClick();Application.DoEvents();
            if(!Find("accCltExtraGraph").Visible)throw new InvalidOperationException("Expanded correction 3D");
            ((StartWindow.AxisButton)Find("accCorrection2ExtraXSlot")).AddSource("RPM");
            ((StartWindow.AxisButton)Find("accCorrection2ExtraExpandedYSlot")).AddSource("Throttle position (%)");
            if(!Find("accCorrection2ExtraView2").Visible)throw new InvalidOperationException("Scalar expansion");
            tree.SelectedNode=fuelNodes[3];Application.DoEvents();
            var iat=(CalibrationGrid)Find("iatGrid");
            if(!iat.Visible||iat.ColumnCount!=12||iat.RowCount!=2||(decimal)iat.At(0,0).Value! !=12||
                (decimal)iat.At(6,0).Value! !=-2.2m||(decimal)iat.At(11,0).Value! !=-8||
                (decimal)iat.At(11,1).Value! !=110||iat.Parent is not TableFrame)
                throw new InvalidOperationException("IAT curve");
            Capture(form,Path.Combine(directory,code+"-iat.png"));
            SelectSetting("tempUnit",1);
            if((decimal)iat.At(2,1).Value! !=32)throw new InvalidOperationException("IAT Fahrenheit");
            SelectSetting("tempUnit",0);
            if((decimal)iat.At(2,1).Value! !=0)throw new InvalidOperationException("IAT Celsius");
            var slot=(StartWindow.AxisButton)Find("iatExtraYSlot");
            StartWindow.CheckChannels();slot.AddSource("RPM");slot.AddLayer();
            SelectSetting("iatExtraLayer",1);
            Inj("iatExtraValue0").Value=14;
            SelectSetting("iatExtraLayer",0);
            if(ReadCell("iatExtraValue0")!=12 || ReadCell("iatExtraValue71")!=-8)throw new InvalidOperationException("Layer isolation");
            ((Button)Find("iatExtraView2")).PerformClick();Application.DoEvents();
            if(iat.Visible||!Find("iatExtraGraph").Visible)throw new InvalidOperationException("Expanded table overlap");
            if(code=="en")Capture(form,Path.Combine(directory,"iat-expanded.png"));
            tree.SelectedNode=fuelNodes[2];Application.DoEvents();
            foreach(var name in new[]{"revValue34","bcValue18","oilPressure0","deadMs0","sec_deadMs0","angleY0","wu4v0","wu8v0","wu10v0","sec_pulseY1"}){
                var menu=Find(name).ContextMenuStrip;
                if(menu?.Name!="cellMenu")throw new InvalidOperationException("Cell menu: "+name);
                ((StartWindow.RowMenu)menu).SelectCells(name=="sec_pulseY1"?1:0,false);
                var toggle=menu.Items.OfType<ToolStripMenuItem>().Single(t=>t.Text=="Lock cells");
                toggle.PerformClick();
                if(!Inj(name).ReadOnly || name=="sec_pulseY1" && Inj("sec_pulseY0").ReadOnly)throw new InvalidOperationException("Lock "+name);
                toggle.PerformClick();
                if(Inj(name).ReadOnly)throw new InvalidOperationException("Unlock "+name);
            }
            foreach(var name in new[]{"revValue28","revValue64","bcValue9","bcValue14","oilRpm0","deadV0","sec_stageVolts4","angleR0","wu4x0","wu10y0"})
                if(Find(name).ContextMenuStrip?.Name!="axisMenu")throw new InvalidOperationException("Axis menu: "+name);
            var primeGrid=(CalibrationGrid)Find("primeGrid");
            if(!Find("primePage").Visible || !primeGrid.Visible || (decimal)primeGrid.At(7,0).Value! !=10 || Inj("manualPump").Visible)
                throw new InvalidOperationException("Prime defaults");
            Capture(form,Path.Combine(directory,code+"-priming.png"));
            SelectSetting("primeMode14",0);SelectSetting("primeMode20",1);
            if(primeGrid.Visible || !Inj("manualPump").Visible || Inj("manualPulse").Value!=50)
                throw new InvalidOperationException("Prime controls");
            Inj("manualPump").Value=1.2m;
            tree.SelectedNode=fuelNodes[1];Application.DoEvents();
            if(!Find("warmupPage").Visible || Inj("wuTime2").Value!=3 || Inj("wu4v1").Value!=283.3m ||
                Inj("wu8v2").Value!=34.8m || Inj("wu10v7").Value!=35.2m || Inj("wu10v35").Maximum!=0 ||
                Inj("wu4v0").BackColor==Inj("wu4v7").BackColor)throw new InvalidOperationException("Warmup defaults");
            foreach(var key in new[]{"wu4","wu8","wu10"}){
                int cols=key=="wu10"?6:8,rows=key=="wu10"?6:1;
                var values=(SourceGrid.Grid)Find((rows==1?key+"Frame":"aseGrid")+"SourceGrid");
                var axisX=(SourceGrid.Grid)Find(key+"x0BandSourceGrid");
                var axisY=rows==1?null:(SourceGrid.Grid)Find(key+"y0BandSourceGrid");
                var startPoint=values.PointToScreen(Point.Empty);
                var corner=Find(key+"Corner");
                if(corner.Height!=axisX.Height || corner.PointToScreen(new Point(corner.Width,0))!=axisX.PointToScreen(Point.Empty) ||
                   axisX.PointToScreen(Point.Empty)!=new Point(startPoint.X,startPoint.Y+values.Height) ||
                   (axisY!=null && axisY.PointToScreen(new Point(axisY.Width,0))!=startPoint))
                    throw new InvalidOperationException("Warmup axis position "+key);
                for(int r=0;r<rows;r++)for(int c=0;c<cols;c++){
                    var source=Inj(key+"v"+((rows-1-r)*cols+c));
                    var item=values[r,c];
                    var extent=TextRenderer.MeasureText(item.Value.ToString(),values.Font);
                    if(!Equals(item.Value,source.Value.ToString("F"+source.DecimalPlaces)) ||
                        ((SourceGrid.Cells.Views.Cell)item.View).BackColor!=source.BackColor ||
                        values.Columns[c].Width!=axisX.Columns[c].Width ||
                        (axisY!=null && values.Rows[r].Height!=axisY.Rows[r].Height) ||
                        extent.Width>values.Columns[c].Width || extent.Height>values.Rows[r].Height)
                        throw new InvalidOperationException("Warmup cell "+source.Name);
                }
            }
            Capture(form,Path.Combine(directory,code+"-warmup.png"));
            var aseBefore=Enumerable.Range(0,36).Select(i=>ReadCell("wu10v"+i)).ToArray();
            foreach(int mode in new[]{1,2,0}){
                ((Button)Find("aseView"+mode)).PerformClick();Application.DoEvents();
                var graph=(SurfacePanel)Find("aseGraph");
                if(graph.Visible!=(mode!=0)||Find("aseGrid").Visible!=(mode!=1)||
                    !aseBefore.SequenceEqual(Enumerable.Range(0,36).Select(i=>ReadCell("wu10v"+i))))
                    throw new InvalidOperationException("ASE view switch");
                if(mode==1){
                    CheckSurface("ase","wu10v0");
                    graph.SelectVertex(0,false);
                    graph.ContextMenuStrip!.Items[2].PerformClick();
                    if(!Inj("wu10v30").ReadOnly||Inj("wu10v0").ReadOnly)throw new InvalidOperationException("ASE CLT orientation");
                    graph.ContextMenuStrip.Items[3].PerformClick();
                    graph.SelectVertex(35,false);
                    graph.ContextMenuStrip.Items[3].PerformClick();
                    if(!Inj("wu10v5").ReadOnly)throw new InvalidOperationException("ASE fixed column");
                    graph.SelectVertex(30,false);
                }
                if(code=="en"&&mode!=0)Capture(form,Path.Combine(directory,"ase-view"+mode+".png"));
            }
            Inj("wuTime5").Value=0.125m;
            Inj("wu4x1").Value=-30;Inj("wuTime5").Value=0.5m;
            tree.SelectedNode=fuelNodes[0];Application.DoEvents();
            if(fuelNodes.Count!=12)throw new InvalidOperationException("Staging disabled");
            SelectSetting("inj6",1);
            if(fuelNodes.Count!=13)throw new InvalidOperationException("Staging enabled");
            string? stagedTrace=null;
            form.RecordStagedSwitch=(hide,show,count)=>stagedTrace=$"Staged switch hide {hide} ms show {show} ms layouts {count}";
            MeasureFirst(fuelNodes[1]);
            form.RecordStagedSwitch=null;
            if(code=="en")File.AppendAllText(Path.Combine(directory,"navigation.txt"),stagedTrace+"\n");
            if(!Find("stagedPage").Visible || Find("sec_inj16").Enabled ||
                Inj("sec_inj25").Value!=1690 || Inj("sec_deadMs0").Value!=1.63m ||
                Inj("sec_deadMs5").Value!=0.71m || Inj("sec_pulseY1").Value!=0.291m ||
                ((ComboBox)Find("sec_inj14")).Items.Count!=99)
                throw new InvalidOperationException("Secondary defaults");
            SelectSetting("sec_inj36",1);Application.DoEvents();CheckPulse("sec_");
            if(code=="en"){
                var originalClient=form.ClientSize;
                foreach(var size in new[]{new Size(960,650),new Size(1600,900),originalClient}){
                    tree.SelectedNode=fuelNodes[0];Application.DoEvents();
                    form.ClientSize=size;Application.DoEvents();
                    int passes=-1;
                    form.RecordStagedSwitch=(hide,show,count)=>passes=count;
                    var elapsed=System.Diagnostics.Stopwatch.StartNew();
                    tree.SelectedNode=fuelNodes[1];viewport.Update();Application.DoEvents();
                    elapsed.Stop();
                    form.RecordStagedSwitch=null;
                    File.AppendAllText(Path.Combine(directory,"navigation.txt"),$"Staged switch {size.Width}x{size.Height} layouts {passes}, painted {elapsed.ElapsedMilliseconds} ms\n");
                    if(passes!=0||Find("stagedPage").Bounds!=viewport.ClientRectangle||
                        Inj("sec_deadMs0").Value!=1.63m||Inj("sec_pulseY1").Value!=0.291m)
                        throw new InvalidOperationException($"Staged viewport {size} layouts {passes}");
                    CheckPulse("sec_");
                }
            }
            SelectSetting("sec_inj36",0);
            Capture(form,Path.Combine(directory,code+"-staged.png"));
            if(!alert.Visible || problems.Rows.Count!=2)throw new InvalidOperationException("Missing warning");
            var initialColor=alert.ForeColor;
            var waitBlink=System.Diagnostics.Stopwatch.StartNew();
            while(alert.ForeColor==initialColor && waitBlink.ElapsedMilliseconds<2500){
                Application.DoEvents();System.Threading.Thread.Sleep(15);
            }
            if(initialColor==alert.ForeColor)throw new InvalidOperationException("Alert timer");
            alert.PerformClick();
            Application.DoEvents();
            if(problems.Items[0].Tag is not StartWindow.HelpTopic.ProblemSecondary||!problems.Visible || tree.SelectedNode!=tree.Nodes[13].Nodes[6] || problems.Columns.Count!=4)
                throw new InvalidOperationException("Tune problems navigation");
            Capture(form,Path.Combine(directory,code+"-problems.png"));
            tree.SelectedNode=tree.Nodes[13].Nodes[0];Application.DoEvents();
            var celList=(ReportGrid)Find("ecuErrorList");
            if(!celList.Visible||!celList.ReadOnly||celList.Rows.Count!=1||celList.Columns.Count!=4||
                celList.ActionColumn!=3||Find("resetEcuErrors").Enabled||problems.Visible||
                StartWindow.TopicFile(StartWindow.HelpTopic.EcuErrors)!="information-error_codes.html")
                throw new InvalidOperationException("Offline CEL diagnostics");
            if(code=="en"){
                if(!celList.Headers.SequenceEqual(new[]{"#","State","Description","Help"}))
                    throw new InvalidOperationException("CEL headers");
                Capture(form,Path.Combine(directory,"error-codes.png"));

            }
            tree.SelectedNode=fuelNodes[1];
            SelectSetting("sec_inj54",2);
            SelectSetting("sec_inj32",1);
            if(!Inj("sec_stageVolts4").Visible || Inj("sec_deadP6_4").Value!=1.1m)
                throw new InvalidOperationException("Secondary dead time");
            Inj("sec_stageMin").Value=0.25m;
            Inj("sec_inj25").Value=1688;
            tree.SelectedNode=fuelNodes[0];
            SelectSetting("inj6",0);
            if(alert.Visible || problems.Rows.Count!=1 || fuelNodes.Count!=12 || Inj("inj25").Value!=481)throw new InvalidOperationException("Isolation");
            SelectSetting("inj6",1);
            tree.SelectedNode = tree.Nodes[0];
            if (!form.Ecu.Visible || form.SelectedProfile != "proteus-f4") throw new InvalidOperationException();
            if(firstVisits.Count>0){
                var ordered=firstVisits.Values.OrderBy(t=>t.ms).ToArray();
                var results=$"First selections {ordered.Length}, median {ordered[ordered.Length/2].ms} ms, p95 {ordered[(ordered.Length-1)*95/100].ms} ms, USER {form.UserObjects}\n";
                var paints=displayed.OrderBy(p=>p.ticks).ToArray();
                double Milliseconds(long ticks)=>ticks*1000d/System.Diagnostics.Stopwatch.Frequency;
                results+=$"Pending or uncovered viewport after paint {unfinished.Count}/{displayed.Count} {string.Join(" | ",unfinished.Take(6))}\n";
                results+=$"Empty viewport paints during navigation {form.EmptyPaints}\n";
                results+=$"Under 30 ms selection {ordered.Count(p=>p.ms<30)}/{ordered.Length} paint {paints.Count(p=>Milliseconds(p.ticks)<30)}/{paints.Length}, median {Milliseconds(paints[paints.Length/2].ticks):F1} ms, p95 {Milliseconds(paints[(paints.Length-1)*95/100].ticks):F1} ms\n";
                foreach(var item in paints.AsEnumerable().Reverse())results+=$"Paint completed {Milliseconds(item.ticks):F1} ms {item.path} GC0={item.gen0} GC2={item.gen2}\n";
                foreach(var visit in ordered.Where(v=>v.path.EndsWith("Open loop Boost")||v.path.EndsWith("Power management")||v.path.EndsWith("Staged injection")))
                    results+=$"Target submenu {visit.ms} ms {visit.path}\n";
                foreach(var visit in ordered.Where(v=>new[]{"Math channel 1","Internal output 1","Script RT-values","CAN Output 2","Launch control","Closed Loop Boost, Targets","Output Modes","Fuel general"}.Any(k=>v.path.EndsWith(k))))
                    results+=$"First page {visit.ms} ms {visit.path}\n";
                foreach(var visit in ordered.AsEnumerable().Reverse().Take(12))results+=$"Slowest submenu {visit.ms} ms {visit.path}\n";
                File.AppendAllText(Path.Combine(directory,"navigation.txt"),results);
            }
            form.Close();
            if(code=="en"){
                using var restored=new StartWindow(start,code,Preferences.Load(path),path);
                restored.Show();restored.Ecu.SelectedIndex=0;
                var nav=restored.Controls.Find("navigation",true).OfType<TreeView>().Single();
                nav.SelectedNode=nav.Nodes[3].Nodes.Cast<TreeNode>().Single(n=>n.Text=="IAT Trim");
                Application.DoEvents();
                var layers=(ComboBox)restored.Controls.Find("iatExtraLayer",true).Single();
                layers.SelectedIndex=1;Application.DoEvents();
                if(((NumericUpDown)restored.Controls.Find("iatExtraValue0",true).Single()).Value!=14 ||
                    restored.Controls.Find("iatGrid",true).Single().Visible)
                    throw new InvalidOperationException("Reopened layer");
                nav.SelectedNode=nav.Nodes[3].Nodes.Cast<TreeNode>().Single(n=>n.Text=="Acceleration Enrichment");Application.DoEvents();
                if(((NumericUpDown)restored.Controls.Find("accExtraY5",true).Single()).Value!=100)
                    throw new InvalidOperationException("Acceleration channel persistence");
                nav.SelectedNode=nav.Nodes[3].Nodes.Cast<TreeNode>().Single(n=>n.Text=="Baro Trim");Application.DoEvents();
                if((decimal)((CalibrationGrid)restored.Controls.Find("baroGrid",true).Single()).At(7,1).Value! !=120)throw new InvalidOperationException("Baro persistence");
                restored.Close();
            }
            using var reopened = new StartWindow(start, code,Preferences.Load(path),path);
            if(((ComboBox)reopened.Controls.Find("fuSource",true).Single()).SelectedIndex!=2||
                ((NumericUpDown)reopened.Controls.Find("fuFlow",true).Single()).Value!=-1.2m||
                ((NumericUpDown)reopened.Controls.Find("fuLow",true).Single()).Value!=2.3m||
                ((NumericUpDown)reopened.Controls.Find("fuVolume",true).Single()).Value!=45.25m||
                ((NumericUpDown)reopened.Controls.Find("fuStep",true).Single()).Value!=1.75m)
                throw new InvalidOperationException("Fuel usage persistence");
            if(((NumericUpDown)reopened.Controls.Find("faRateValue0",true).Single()).Value!=.55m)throw new InvalidOperationException("Adaptation persistence");
            if(((NumericUpDown)reopened.Controls.Find("lcPosValue0",true).Single()).Value!=29)throw new InvalidOperationException("Lambda persistence");
            if(((NumericUpDown)reopened.Controls.Find("manualPump",true).Single()).Value!=1.2m)throw new InvalidOperationException("Prime persistence");
            if(((NumericUpDown)reopened.Controls.Find("wuTime5",true).Single()).Value!=0.125m)
                throw new InvalidOperationException("Warmup persistence or invalid axis");
            if(((NumericUpDown)reopened.Controls.Find("revValue2",true).Single()).Value!=5100 ||
                ((NumericUpDown)reopened.Controls.Find("revValue29",true).Single()).Value!=21) throw new InvalidOperationException("Rev persistence");
            if(((NumericUpDown)reopened.Controls.Find("bcValue25",true).Single()).Value!=276 ||
                ((NumericUpDown)reopened.Controls.Find("bcValue3",true).Single()).Value!=0.125m)
                throw new InvalidOperationException("Boost persistence");
            if(((NumericUpDown)reopened.Controls.Find("lcField9",true).Single()).Value!=0.8m ||
                ((ComboBox)reopened.Controls.Find("lcField4",true).Single()).SelectedIndex!=1)
                throw new InvalidOperationException("Lean persistence");
            if(((NumericUpDown)reopened.Controls.Find("warnValue1",true).Single()).Value!=185)
                throw new InvalidOperationException("Warning persistence");
            if(reopened.BenchWarnings.Channels[1][0]!=8) throw new InvalidOperationException("Advanced persistence");
            if(((NumericUpDown)reopened.Controls.Find("oilPressure1",true).Single()).Value!=185 ||
                ((ComboBox)reopened.Controls.Find("oilMode",true).Single()).SelectedIndex!=1)
                throw new InvalidOperationException("Oil persistence");
            if(((NumericUpDown)reopened.Controls.Find("afr0_0",true).Single()).Value!=9.7m ||
                reopened.Controls.Find("inj16",true).Single().Enabled) throw new InvalidOperationException("Injection persistence");
            if(((ComboBox)reopened.Controls.Find("inj14",true).Single()).SelectedIndex<=0)
                throw new InvalidOperationException("Saved injector");
            if(((ComboBox)reopened.Controls.Find("sec_inj54",true).Single()).SelectedIndex!=2 ||
                ((NumericUpDown)reopened.Controls.Find("sec_stageMin",true).Single()).Value!=0.25m ||
                ((NumericUpDown)reopened.Controls.Find("sec_inj25",true).Single()).Value!=1688)
                throw new InvalidOperationException("Secondary persistence");
            if(((ReportGrid)reopened.Controls.Find("tuneProblemList",true).Single()).Rows.Count!=2)
                throw new InvalidOperationException("Restored staged warning");
            if(((ComboBox)reopened.Controls.Find("inj5",true).Single()).SelectedIndex!=(code=="de"?0:1) ||
               ((ComboBox)reopened.Controls.Find("inj18",true).Single()).SelectedIndex!=2)
                throw new InvalidOperationException("MAP and injector count persistence");
            if(reopened.Usb.PollInterval!=5000) throw new InvalidOperationException("Preference persistence");
            if (reopened.SelectedProfile != null || reopened.Ecu.SelectedIndex != -1 || reopened.Features.Enabled)
                throw new InvalidOperationException("Profile persisted across offline sessions");
        }
        // Compare independent windows on this same runner, after the main navigation suite.
        int enginePass=0;
        foreach(bool prime in new[]{false,true,true,false}){
            using var sample=new StartWindow(start,"en",new Preferences(),Path.Combine(directory,$"engine-probe-{++enginePass}.xml")){
                WindowState=FormWindowState.Normal,ClientSize=new Size(920,480),PrimeEnginePaint=prime
            };
            sample.Show();
            sample.Ecu.SelectedIndex=0;
            var target=sample.Controls.Find("navigation",true).OfType<TreeView>().Single();
            var view=sample.Controls.Find("pageViewport",false).Single();
            var timer=System.Diagnostics.Stopwatch.StartNew();
            sample.WarmTable(6);
            long setup=timer.ElapsedMilliseconds;
            target.Nodes[1].Expand();
            Application.DoEvents();
            timer.Restart();
            target.SelectedNode=target.Nodes[1].Nodes[0];
            long selection=timer.ElapsedMilliseconds;
            if(!RedrawWindow(view.Handle,IntPtr.Zero,IntPtr.Zero,0x180))throw new InvalidOperationException("Engine paint");
            long total=timer.ElapsedMilliseconds;
            if(!sample.Controls.Find("count",true).Single().Visible)throw new InvalidOperationException("Engine probe");
            File.AppendAllText(Path.Combine(directory,"navigation.txt"),$"Engine probe {enginePass} prime {prime} setup {setup} selection {selection} paint {total-selection} total {total} ms\n");
            var scopeNode=target.Nodes[13].Nodes.Cast<TreeNode>().Single(n=>n.Text=="Trigger oscilloscope (F10)");
            target.Nodes[13].Expand();
            Application.DoEvents();
            if(prime)sample.PreparePages(45);
            timer.Restart();
            target.SelectedNode=scopeNode;
            long scopeSelect=timer.ElapsedMilliseconds;
            if(!RedrawWindow(view.Handle,IntPtr.Zero,IntPtr.Zero,0x180))throw new InvalidOperationException("Scope paint");
            long scopeTotal=timer.ElapsedMilliseconds;
            if(!sample.Controls.Find("scopePage",true).Single().Visible)throw new InvalidOperationException("Scope probe");
            File.AppendAllText(Path.Combine(directory,"navigation.txt"),$"Scope probe {enginePass} prepare {prime} selection {scopeSelect} paint {scopeTotal-scopeSelect} total {scopeTotal} ms\n");
            var correction=target.Nodes[3].Nodes.Cast<TreeNode>().Single(n=>n.Text=="EGT Correction");
            target.Nodes[3].Expand();
            Application.DoEvents();
            if(prime)sample.PreparePages(45);
            int gen2=GC.CollectionCount(2);
            timer.Restart();
            target.SelectedNode=correction;
            long ecSelect=timer.ElapsedMilliseconds;
            if(!RedrawWindow(view.Handle,IntPtr.Zero,IntPtr.Zero,0x180))throw new InvalidOperationException("EGT paint");
            long ecTotal=timer.ElapsedMilliseconds;
            var axis=sample.Controls.Find("ecListX0",true).Single();
            if(!StartWindow.MatrixCanvas.Displayed(axis)||axis.IsHandleCreated)throw new InvalidOperationException("EGT axis virtualization");
            StartWindow.MatrixCanvas.FocusCell(axis);
            if(!axis.Parent!.Controls.OfType<StartWindow.MatrixCanvas>().Any(b=>b.Controls.OfType<NumericUpDown>().Any(n=>n.Visible&&n.Tag==axis)))
                throw new InvalidOperationException("EGT X axis selection");
            File.AppendAllText(Path.Combine(directory,"navigation.txt"),$"EGT probe {enginePass} prepare {prime} selection {ecSelect} paint {ecTotal-ecSelect} total {ecTotal} ms GC2={GC.CollectionCount(2)-gen2}\n");
        }
        // Keep the cold probes above. Also exercise the actual startup sequence
        // before selecting EGT directly, without opening another fuel editor.
        for(int pass=1;pass<=3;pass++){
            using var launched=new StartWindow(start,"en",new Preferences(),Path.Combine(directory,$"egt-start-{pass}.xml")){
                WindowState=FormWindowState.Normal,ClientSize=new Size(920,480)
            };
            launched.Show();
            var timer=System.Diagnostics.Stopwatch.StartNew();
            for(int tick=1;tick<=24;tick++){
                int index=StartWindow.StartupPage(tick);
                if(index>=0)launched.WarmTable(index);
                int remaining=tick*30-(int)timer.ElapsedMilliseconds;
                if(tick>=18&&remaining>3)launched.PreparePages(Math.Min(remaining,16));
            }
            launched.ContinuePreparation();
            launched.Ecu.SelectedIndex=0;
            var target=launched.Controls.Find("navigation",true).OfType<TreeView>().Single();
            var view=launched.Controls.Find("pageViewport",false).Single();
            var egtNode=target.Nodes[3].Nodes.Cast<TreeNode>().Single(n=>n.Text=="EGT Correction");
            target.Nodes[3].Expand();
            Application.DoEvents();
            int gen2=GC.CollectionCount(2);
            timer.Restart();
            target.SelectedNode=egtNode;
            long selection=timer.ElapsedMilliseconds;
            if(!RedrawWindow(view.Handle,IntPtr.Zero,IntPtr.Zero,0x180))throw new InvalidOperationException("EGT startup paint");
            long total=timer.ElapsedMilliseconds;
            if(!launched.Controls.Find("egtCorrectionPage",true).Single().Visible)throw new InvalidOperationException("EGT startup");
            File.AppendAllText(Path.Combine(directory,"navigation.txt"),$"EGT startup {pass} selection {selection} paint {total-selection} total {total} ms GC2={GC.CollectionCount(2)-gen2}\n");
        }
    }

    static void CheckFreshEgt(XElement start,string directory){
        using var splash=new LaunchPanel();
        splash.Show();
        splash.Refresh();
        using var app=new StartWindow(start,"en",new Preferences(),Path.Combine(directory,"offline.xml")){
            WindowState=FormWindowState.Normal,ClientSize=new Size(920,480)
        };
        var timer=System.Diagnostics.Stopwatch.StartNew();
        splash.LoadWindow(app);
        app.Show();
        while(!splash.IsDisposed&&splash.Visible&&timer.ElapsedMilliseconds<15000){
            Application.DoEvents();
            System.Threading.Thread.Sleep(1);
        }
        if(splash.Visible)throw new TimeoutException("EGT splash");
        long startup=timer.ElapsedMilliseconds;
        app.Ecu.SelectedIndex=0;
        var tree=app.Controls.Find("navigation",true).OfType<TreeView>().Single();
        var view=app.Controls.Find("pageViewport",false).Single();
        tree.Nodes[3].Expand();
        var node=tree.Nodes[3].Nodes.Cast<TreeNode>().Single(n=>n.Text=="EGT Correction");
        Application.DoEvents();
        int gen2=GC.CollectionCount(2);
        timer.Restart();
        tree.SelectedNode=node;
        long select=timer.ElapsedMilliseconds;
        if(!RedrawWindow(view.Handle,IntPtr.Zero,IntPtr.Zero,0x180))throw new InvalidOperationException("EGT fresh paint");
        long total=timer.ElapsedMilliseconds;
        if(!app.Controls.Find("egtCorrectionPage",true).Single().Visible)throw new InvalidOperationException("EGT fresh selection");
        File.WriteAllText(Path.Combine(directory,"egt.txt"),$"EGT fresh splash {startup} selection {select} paint {total-select} total {total} ms GC2={GC.CollectionCount(2)-gen2}");
    }

    static void ReportReaction(string directory,string name,List<double> times){
        times.Sort();
        File.AppendAllText(Path.Combine(directory,"navigation.txt"),FormattableString.Invariant(
            $"Reaction {name} n={times.Count} median={times[times.Count/2]:F2} p95={times[(int)Math.Ceiling(times.Count*.95)-1]:F2} max={times.Last():F2} over30={times.Count(t=>t>=30)} ms\n"));
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern uint MsgWaitForMultipleObjectsEx(uint count,IntPtr handles,uint timeout,uint mask,uint flags);

    // Offline verification only. A producer posts simulated samples and logs a
    // separate copy, while the actual VE editor saves to the disposable test tune.
    static void CheckLiveReaction(string directory,Form form,Control grid,NumericUpDown editor,NumericUpDown cell){
        const int count=100;
        var path=Path.Combine(directory,"reaction-test.csv");
        using var display=new Label{AutoSize=false,Bounds=new Rectangle(4,4,125,24),BackColor=Color.Black,ForeColor=Color.White};
        form.Controls.Add(display);
        display.BringToFront();
        display.Update();
        int received=0;
        var painted=new HashSet<int>();
        var corrections=new List<double>();
        var point=grid.Controls.OfType<NumericUpDown>().Single(n=>n.Name=="fuelVEValue1");
        decimal saved=point.Value;
        var surface=grid.Controls.OfType<SourceGrid.GridVirtual>().Single();
        var scheduled=new List<double>();
        var correctionSchedule=new List<double>();
        var logSchedule=new List<double>();
        var arrival=new List<double>();
        var edits=new List<double>();
        var writes=new List<double>();
        var clock=System.Diagnostics.Stopwatch.StartNew();
        var initial=editor.Value;
        display.Paint+=(_,_)=>{
            if(int.TryParse(display.Text.Split(' ')[0],out int rpm))painted.Add((rpm-1200)/10);
        };
        var producer=System.Threading.Tasks.Task.Run(()=>{
            using var log=new StreamWriter(path,false);
            double start=clock.Elapsed.TotalMilliseconds;
            for(int i=0;i<count;i++){
                double target=start+i*20;
                while(clock.Elapsed.TotalMilliseconds<target)System.Threading.Thread.Sleep(1);
                int sequence=i;
                int rpm=1200+sequence*10;
                double stamp=clock.Elapsed.TotalMilliseconds;
                form.BeginInvoke((Action)(()=>{
                    if(received++!=sequence)throw new InvalidOperationException("Sample order");
                    display.Text=rpm+" rpm";
                    display.Update();
                    var drawn=clock.Elapsed.TotalMilliseconds;
                    arrival.Add(drawn-stamp);
                    scheduled.Add(drawn-target);
                    // Replay precomputed offline corrections only. No ECU command
                    // or fuel calculation. Include the queue, local save and redraw.
                    if(sequence%5==2){
                        point.Value=sequence%10==2?saved+point.Increment:saved;
                        if(!RedrawWindow(grid.Handle,IntPtr.Zero,IntPtr.Zero,0x180))throw new InvalidOperationException("Correction refresh");
                        var refreshed=clock.Elapsed.TotalMilliseconds;
                        corrections.Add(refreshed-stamp);
                        correctionSchedule.Add(refreshed-target);
                        if(!Equals(((SourceGrid.Cells.Cell)surface.GetCell(0,1)).Value,point.Value.ToString("F"+point.DecimalPlaces)))
                            throw new InvalidOperationException("Stale VE correction");
                    }
                    if(sequence%5!=0)return;
                    double editStart=clock.Elapsed.TotalMilliseconds;
                    editor.Value=sequence%10==0?initial+editor.Increment:initial;
                    if(editor.Value!=cell.Value)throw new InvalidOperationException("VE sample update");
                    if(!RedrawWindow(grid.Handle,IntPtr.Zero,IntPtr.Zero,0x180))throw new InvalidOperationException("VE refresh");
                    edits.Add(clock.Elapsed.TotalMilliseconds-editStart);
                }));
                log.WriteLine(sequence+","+rpm);
                log.Flush();
                var logged=clock.Elapsed.TotalMilliseconds;
                writes.Add(logged-stamp);
                logSchedule.Add(logged-target);
            }
        });
        while((!producer.IsCompleted||received<count)&&clock.ElapsedMilliseconds<15000){
            Application.DoEvents();
            if(producer.IsFaulted)break;
            // Wait for posted WinForms messages instead of sleeping through them.
            if(received<count)MsgWaitForMultipleObjectsEx(0,IntPtr.Zero,20,0x04FF,4);
            else if(!producer.IsCompleted)producer.Wait(5);
        }
        producer.GetAwaiter().GetResult();
        if(received!=count||!painted.SetEquals(Enumerable.Range(0,count))||point.Value!=saved||corrections.Count!=20||cell.Value!=initial||!File.ReadLines(path).SequenceEqual(
            Enumerable.Range(0,count).Select(i=>i+","+(1200+i*10))))throw new InvalidOperationException($"Live reaction {received} / {painted.Count}");
        ReportReaction(directory,"Synthetic50Hz",arrival);
        ReportReaction(directory,"CorrectionReplay",corrections);
        ReportReaction(directory,"VEEdit",edits);
        ReportReaction(directory,"CsvFlush",writes);
        ReportReaction(directory,"ScheduledDisplay",scheduled);
        ReportReaction(directory,"ScheduledCorrection",correctionSchedule);
        ReportReaction(directory,"ScheduledCsv",logSchedule);
    }

    private static void CheckTransfer()
    {
        var b=new byte[944];
        void Put(int offset,uint value)=>System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(offset),value);
        "TNF42707"u8.CopyTo(b);
        Put(8,1); Put(12,0x08008200); Put(16,432); Put(24,0x102);
        b.AsSpan(32,480).Fill(255);
        Put(512,0x2002fff0);
        foreach(int i in new[]{1,15,83}) Put(512+i*4,0x080083ad);
        Put(20,ProteusUsb.Crc(b.AsSpan(512)));
        Put(28,ProteusUsb.Crc(b.AsSpan(0,28)));
        var img=ProteusUsb.Validate(b);
        if(img.Version!="0.1.2" || FrameworkApi.ToHexString(ProteusUsb.Frame("TUNUINO:BOOT"u8))!="000C54554E55494E4F3A424F4F5493B2B640")
            throw new InvalidOperationException();
        foreach(int i in new[]{0,8,12,16,20,24,28,511,512,943})
        {
            var bad=b.ToArray(); bad[i]^=1;
            try { ProteusUsb.Validate(bad); throw new InvalidOperationException("Invalid package"); }
            catch(InvalidDataException) {}
        }
        for(int fail=0;fail<=3;fail++)
        {
            string[] replies=["TUNUINO F427 0.7 BOOT 1","SEND","READY"];
            var writes=new List<byte[]>();
            int n=0;
            try {
                ProteusUsb.SendImage(img,writes.Add,()=>n==fail?"INVALID":replies[n++],_=>{});
                if(fail!=3 || writes.Count!=4 || !writes[0].AsSpan().SequenceEqual("TNINFO000001"u8) ||
                    !writes[1].AsSpan(0,8).SequenceEqual("TNUPDATE"u8) || BitConverter.ToInt32(writes[1],8)!=b.Length ||
                    !writes[2].SequenceEqual(b) || !writes[3].AsSpan(0,8).SequenceEqual("TNCOMMIT"u8) ||
                    !writes[3].AsSpan(8).SequenceEqual(b.AsSpan(20,4))) throw new InvalidOperationException();
            } catch(IOException) when(fail<3 && writes.Count==fail+1) {}
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll",SetLastError=true)]
    private static extern bool GetUpdateRect(IntPtr window,IntPtr rect,bool erase);
    [System.Runtime.InteropServices.DllImport("user32.dll",SetLastError=true)]
    private static extern bool RedrawWindow(IntPtr hwnd,IntPtr rect,IntPtr region,uint flags);

    private static void Capture(Form form, string path)
    {
        void CheckNumbers(Control parent){
            if(!parent.Visible)return;
            if(parent is NumericUpDown n){
                if(n.Controls.Cast<Control>().Any(c=>c is not TextBoxBase && c.Visible) ||
                    !n.Controls.OfType<TextBoxBase>().Single().Visible)
                    throw new InvalidOperationException("Unexpected spinner or hidden editor: "+n.Name);
                var editor=n.Controls.OfType<TextBoxBase>().Single();
                int inset=n.BorderStyle==BorderStyle.None?0:1;
                if(editor.Left!=inset || editor.Right!=n.ClientSize.Width-inset || n.Controls.OfType<Panel>().Any())
                    throw new InvalidOperationException($"Reserved numeric space: {n.Name} {editor.Bounds} in {n.ClientSize} {path}");
                return;
            }
            foreach(Control child in parent.Controls)CheckNumbers(child);
        }
        CheckNumbers(form);
        void CheckGrids(Control node){
            if(!node.Visible)return;
            if(node is StartWindow.MatrixCanvas canvas){
                var data=canvas.Controls.OfType<SourceGrid.GridVirtual>().SingleOrDefault();
                if(data!=null && (data.GetCell(0,0)==null || data.Width<1 || data.Height<1))
                    throw new InvalidOperationException("Matrix geometry "+canvas.Name+" "+path);
            }
            foreach(Control c in node.Controls)CheckGrids(c);
        }
        CheckGrids(form);
        using var bitmap = new Bitmap(form.Width, form.Height);
        form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, form.Size));
        bitmap.Save(path, System.Drawing.Imaging.ImageFormat.Png);
    }
}
