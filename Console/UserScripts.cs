using Loretta.CodeAnalysis.Lua;

namespace Tunuino;

internal sealed partial class StartWindow
{
    private static readonly string[] ScriptPages=["Script Code","Script Input Control","Output Functions","Script RT-values"];
    private static readonly HelpTopic[] ScriptHelp=[HelpTopic.ScriptCode,HelpTopic.ScriptInputs,HelpTopic.ScriptOutputs,HelpTopic.ScriptValues];
    private static readonly string[] ScriptAnalog=[
        "Not used as AIN",
        "AC pressure sensor",
        "Accelerometer, X",
        "Accelerometer, Y",
        "Accelerometer, Z",
        "BARO-sensor (kPa)",
        "Brake pressure (bar)",
        "CAN System EKP control (0-100%)",
        "CAN System Exhaust valve",
        "CAN System Fuel Consumption Meter",
        "CAN System Power steering control (0-100%)",
        "CAN System Torque Value",
        "CAN System User input 1",
        "CAN System User input 2",
        "Coolant Pressure (kPa)",
        "Coolant Temperature Sensor (deg C)",
        "Crankcase Pressure",
        "Clutch Position (0-100%=depressed) (8HP)",
        "Differential Temperature",
        "E-Throttle 1, position BACKUP",
        "E-Throttle 1, position MAIN",
        "E-Throttle 2, position BACKUP",
        "E-Throttle 2, position MAIN",
        "E-Throttle, pedal position BACKUP",
        "E-Throttle, pedal position MAIN",
        "EGT Sensor 1",
        "EGT Sensor 2",
        "EGT Sensor 3",
        "EGT Sensor 4",
        "EGT Sensor 5",
        "EGT Sensor 6",
        "EGT Sensor 7",
        "EGT Sensor 8",
        "EGT External Cold Junction Temp Sensor",
        "Engine Compartment temperature sensor",
        "Engine Oil Pressure (kPa)",
        "Engine Oil Temperature (deg C)",
        "Ethanol % sensor 1 (analog) (0-100%)",
        "Ethanol % sensor 2 (analog) (0-100%)",
        "Exhaust Backpressure Post Turbo (kPa)",
        "Exhaust Backpressure (kPa)",
        "Fuel Level 1 (0-100%)",
        "Fuel Level 2 (0-100%)",
        "Fuel Temperature",
        "Fuel pressure sensor 1 (kPa)",
        "Fuel pressure sensor 2 (kPa)",
        "Gear position sensor",
        "Intake temperature sensor (deg C)",
        "Lambda sensor bank A",
        "Lambda sensor bank B",
        "Lambda sensor bank C",
        "Lambda sensor bank D",
        "Lambda sensor bank E",
        "Lambda sensor bank F",
        "Lambda sensor bank G",
        "Lambda sensor bank H",
        "MAP-sensor (kPa)",
        "MAP-sensor, with BARO sampling (kPa)",
        "MAP-sensor for CAM reference (kPa)",
        "MAP-sensor, internal sensor for CAM reference (kPa)",
        "Multi position switch 1",
        "Multi position switch 2",
        "Multi position switch 3",
        "Pattern generator RPM",
        "RPM, Engine (not for fuel/ignition control)",
        "Shift Force sensor",
        "Speed, Driveshaft RPM",
        "Speed, Front Left",
        "Speed, Front Right",
        "Speed, Front",
        "Speed, Rear Left",
        "Speed, Rear Right",
        "Speed, Rear",
        "Speed, Transmission Input RPM",
        "Speed, GPS",
        "Switch Decoder 1",
        "Switch Decoder 2",
        "Throttle position sensor, TPS (0-100%)",
        "Transmission Drivemode",
        "Transmission Temperature (deg C)",
        "Tune selector",
        "Wastegate/Dome pressure-sensor (kPa)",
        "Wastegate Position 1",
        "Wastegate Position 2",
        "Air Bleed Valve Position"];

    // Parse only. Script text is never loaded into an interpreter or sent to a device.
    internal static string LuaDiagnostic(string source){
        var diagnostic=LuaSyntaxTree.ParseText(source).GetDiagnostics().FirstOrDefault();
        return diagnostic?.ToString()??"";
    }

    internal Form LuaEditor(int slot,string initial,Func<string,bool> saveLocal){
        string title=$"Tunuino LUA Script Editor - Script {slot}";
        var form=new Form{Text=title,StartPosition=FormStartPosition.CenterParent,BackColor=PanelColor,ForeColor=Color.White,
            MinimumSize=new Size(780,450),ClientSize=new Size(990,650),KeyPreview=true};
        var toolbar=new Panel{Dock=DockStyle.Top,Height=36,BackColor=Color.FromArgb(43,43,48)};
        toolbar.Controls.Add(Caption(title,8,4,270,26));
        var cursor=Caption("",0,0,130,23);cursor.Dock=DockStyle.Bottom;
        var errors=new TextBox{Name="luaErrors",ReadOnly=true,Multiline=true,Height=68,ScrollBars=ScrollBars.Vertical,
            Dock=DockStyle.Bottom,BackColor=PanelColor,ForeColor=Color.Salmon,BorderStyle=BorderStyle.FixedSingle};
        var log=Caption($"Script {slot} log monitor — offline",0,0,300,42);log.Dock=DockStyle.Bottom;
        var code=new RichTextBox{Name="luaSource",Dock=DockStyle.Fill,BackColor=Color.FromArgb(30,30,30),ForeColor=Color.WhiteSmoke,
            Font=new Font("Consolas",11),WordWrap=false,DetectUrls=false,AcceptsTab=true,BorderStyle=BorderStyle.None,Text=initial};
        form.Controls.AddRange([code,errors,log,cursor,toolbar]);
        Button Tool(string id,string label,int offset,int width,bool enabled=true){
            var b=new Button{Name=id,Text=label,Left=toolbar.Width-offset,Top=4,Width=width,Height=27,Anchor=AnchorStyles.Top|AnchorStyles.Right,
                FlatStyle=FlatStyle.Flat,Enabled=enabled,ForeColor=Color.White,BackColor=Color.FromArgb(60,60,65)};
            b.FlatAppearance.BorderColor=Color.Gray;toolbar.Controls.Add(b);return b;
        }
        toolbar.Width=form.ClientSize.Width;
        var save=Tool("luaSave","Save",480,78);
        Tool("luaDeploy","Deploy",396,84,false);
        Tool("luaRestart","Restart Script",306,125,false);
        Tool("luaHelp","Help",175,80).Click+=(_,_)=>OpenDocumentation(HelpTopic.ScriptCode);
        Tool("luaClose","Close",89,82).Click+=(_,_)=>form.Close();
        string saved=code.Text;
        void Position(){
            int line=code.GetLineFromCharIndex(code.SelectionStart);
            cursor.Text=$"Ln {line+1}, Col {code.SelectionStart-code.GetFirstCharIndexFromLine(line)+1}";
        }
        void Check(){
            errors.Text=LuaDiagnostic(code.Text);
        }
        bool Store(){
            Check();
            if(!saveLocal(code.Text)){errors.Text="Unable to save the local script.";return false;}
            saved=code.Text;form.Text=title;
            if(errors.Text.Length==0)errors.Text="Saved locally.";
            return true;
        }
        var timer=new System.Windows.Forms.Timer{Interval=450};
        timer.Tick+=(_,_)=>{timer.Stop();Check();};
        var suggestions=new ContextMenuStrip();
        form.Disposed+=(_,_)=>{timer.Dispose();suggestions.Dispose();};
        code.TextChanged+=(_,_)=>{
            form.Text=title+(code.Text==saved?"":" *");
            timer.Stop();timer.Start();
        };
        code.SelectionChanged+=(_,_)=>Position();
        save.Click+=(_,_)=>{timer.Stop();Store();};
        form.FormClosing+=(_,e)=>{
            if(code.Text==saved)return;
            var answer=MessageBox.Show(form,"Save changes locally?",title,MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button3);
            e.Cancel=answer==DialogResult.Cancel||answer==DialogResult.Yes&&!Store();
        };
        void Complete(){
            int end=code.SelectionStart,start=end;
            string text=code.Text;
            while(start>0&&(char.IsLetterOrDigit(text[start-1])||text[start-1] is '_' or '.'))start--;
            string prefix=text[start..end];
            suggestions.Items.Clear();
            string[] words=["and","break","do","else","elseif","end","false","for","function","if","in","local","nil","not","or","repeat","return","then","true","until","while","print","ecu.getf","ecu.set","io.set","io.din","io.ain","can.filter","can.count","can.recv","time.delay","RTDATA.RPM","RTDATA.COOLANT_TEMP"];
            foreach(string word in words.Where(w=>w.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))){
                suggestions.Items.Add(word,null,(_,_)=>{code.Select(start,end-start);code.SelectedText=word;code.Focus();});
            }
            if(suggestions.Items.Count>0){
                var p=code.GetPositionFromCharIndex(end);
                suggestions.Show(code,p.X,p.Y+code.Font.Height);
            }
        }
        code.KeyDown+=(_,e)=>{
            if(e.Control&&e.KeyCode==Keys.S){e.SuppressKeyPress=true;save.PerformClick();}
            if(e.Control&&e.KeyCode==Keys.Space){e.SuppressKeyPress=true;Complete();}
        };
        code.KeyUp+=(_,e)=>{if(e.KeyCode==Keys.OemPeriod)Complete();};
        form.Shown+=(_,_)=>{code.Focus();Check();};
        Position();return form;
    }
}
