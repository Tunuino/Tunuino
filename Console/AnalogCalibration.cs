namespace Tunuino;

internal sealed partial class StartWindow
{
    private static readonly string[] AnalogFunctions=[
        "Not used",
        "User-defined input",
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
        "Engine Oil Pressure (kPa)",
        "Engine Oil Temperature (deg C)",
        "Engine compartment temperature sensor",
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
        "Shift Force sensor",
        "Switch Decoder 1",
        "Switch Decoder 2",
        "Throttle position sensor, TPS (0-100%)",
        "Transmission Drivemode",
        "Transmission Temperature (deg C)",
        "Tune selector",
        "Wastegate/Dome pressure-sensor (kPa)",
        "Wastegate Position 1",
        "Wastegate Position 2",
        "Air Bleed Valve Position"
    ];
    private static readonly string[] AnalogDigital=[
        "No direct function",
        "AC clutch disable",
        "AC request/idle up",
        "Actuator 1 target state",
        "Advanced Warning System, Enable",
        "Advanced Warning System, Enable Cut",
        "After launch power limit disable",
        "Anti-lag enable",
        "Auto transmission gear selector A",
        "Auto transmission gear selector B",
        "Auto transmission gear selector C",
        "Auto transmission gear selector D",
        "Auto transmission lockup enable",
        "Auto transmission manual mode switch",
        "Auto transmission, enable WOT RPM shift",
        "Auto transmission, switch to 2nd shift table",
        "Avg fuel consumption reset",
        "Boost Control Enable",
        "Boost target switch (use table 2)",
        "Boost target switch (use table 3)",
        "Brake pedal/stop light active",
        "CAN, Disable TX",
        "Chassis SPORT MODE",
        "Clutch switch",
        "Counter 1 down",
        "Counter 1 reset",
        "Counter 1 up",
        "Counter 2 down",
        "Counter 2 reset",
        "Counter 2 up",
        "Counter 3 down",
        "Counter 3 reset",
        "Counter 3 up",
        "Counter 4 down",
        "Counter 4 reset",
        "Counter 4 up",
        "Counter 5 down",
        "Counter 5 reset",
        "Counter 5 up",
        "Counter 6 down",
        "Counter 6 reset",
        "Counter 6 up",
        "Cruise control, Abort",
        "Cruise control, Accelerate",
        "Cruise control, Decelerate",
        "Cruise control, Enable Switch",
        "Cruise control, Resume",
        "Cruise control, Set",
        "DCT Drivelogic DOWN",
        "DCT Drivelogic UP",
        "Direct ECU Output control 1",
        "Direct ECU Output control 2",
        "Direct ECU Output control 3",
        "Direct ECU Output control 4",
        "Edge-Triggered Pulse output 1 trigger input",
        "Edge-Triggered Pulse output 2 trigger input",
        "Edge-Triggered Pulse output 3 trigger input",
        "Edge-Triggered Pulse output 4 trigger input",
        "EGT Power Cut, Enable",
        "Electric Waterpump Override",
        "Engine runtime+max reset",
        "Error codes, Clear all codes",
        "External Lambda 1, Error",
        "External Lambda 1, Valid",
        "External Lambda 2, Error",
        "External Lambda 2, Valid",
        "Extra fuel 1 table activation switch",
        "Extra fuel 2 table activation switch",
        "Extra fuel 3 table activation switch",
        "Extra fuel/ign table activation switch (all selected tables)",
        "Extra ignition 1 table activation switch",
        "Extra ignition 2 table activation switch",
        "Extra ignition 3 table activation switch",
        "Fan + Electric Waterpump Override",
        "Fan Override",
        "Fuel Adaptation, Enable Adaptation",
        "Fuel Pump Override",
        "Idle control disable",
        "Ignition key",
        "Ignition Trim Table, Reset",
        "Launch control switch, enable stage 1",
        "Launch control switch, enable stage 2",
        "Launch control switch, enable stage 3",
        "Lean Power Cut, Enable",
        "Logging, reset and start new file",
        "Logging, run",
        "MDash page/reset CEL (hold)",
        "Nitrous enable switch",
        "Nitrous purge input",
        "Nitrous stage 1 activate",
        "Nitrous stage 2 activate",
        "Nitrous stage 3 activate",
        "Nitrous stage 4 activate",
        "Nitrous stage 5 activate",
        "Nitrous stage 6 activate",
        "Nitrous timer run",
        "Overrun fuel cut disable",
        "Power management system disable",
        "Power management system enable",
        "Rolling launch control switch",
        "RPM limit, enable GP limiter 1",
        "RPM limit, enable GP limiter 2",
        "RPM limit, enable GP limiter 3",
        "RPM limit, use secondary limit RPM",
        "RPM limit, use secondary mode",
        "SENT Protocol Input 1",
        "SENT Protocol Input 2",
        "Shiftcut",
        "Shiftcut Enable",
        "Speed limit 1 enable/set",
        "Speed limit 2 enable/set",
        "Speed limit 3 enable/set",
        "Speed limit reset",
        "Starter motor input",
        "Stop engine/prevent start",
        "Tachometer/Speedometer, show monitor value 1",
        "Tachometer/Speedometer, show monitor value 2",
        "Tachometer/Speedometer, show monitor value 3",
        "Throttle Blip Enable",
        "Throttle Blip Trigger",
        "Time After Launch/N2O Timer Hold",
        "Timer 1 hold",
        "Timer 1 start",
        "Timer 1 stop/reset",
        "Timer 2 hold",
        "Timer 2 start",
        "Timer 2 stop/reset",
        "Timer 3 hold",
        "Timer 3 start",
        "Timer 3 stop/reset",
        "Timer 4 start",
        "Timer 4 stop/reset",
        "Timer 5 start",
        "Timer 5 stop/reset",
        "Timer 6 start",
        "Timer 6 stop/reset",
        "Traction control, Disable",
        "Transbrake bump/creep button (Auto/8HP/Liberty)",
        "Transbrake hold button (Auto/8HP/Liberty)",
        "Transmission Clutchkick/burnout mode (8HP)",
        "Transmission Converter Slip Request (8HP)",
        "Transmission DOWN shift (Auto/Seq/8HP/DCT/DSG/TCU/Liberty ctrl)",
        "Transmission DRIVE switch (8HP)",
        "Transmission Gear 1 lockout (8HP)",
        "Transmission MANUAL switch (8HP/Liberty)",
        "Transmission Mode Switch M/D (DCT/DSG)",
        "Transmission Neutral switch (8HP/DCT/DSG/Liberty)",
        "Transmission PARK switch (8HP)",
        "Transmission Reverse switch (8HP/DCT/DSG)",
        "Transmission UP shift (Auto/Seq/8HP/DCT/DSG/TCU/Liberty ctrl)",
        "Tripmeter, reset",
        "Tripmeter, use Tripmeter 2/Fuel used 2",
        "User Cut Table 1, enable",
        "User Cut Table 2, enable",
        "User PID 1 enable control",
        "User PID 2 enable control",
        "User PID 3 enable control",
        "User PID 4 enable control",
        "Virtual fuel tank Decrease",
        "Virtual fuel tank Increaase",
        "Virtual fuel tank reset level/Reset fuel used",
        "Water/Methanol Injection, enable",
        "Water/Methanol Injection, low level sensor",
        "Wheel setup, use setup 2 when active",
        "Wheel setup, use setup 3 when active",
        "Wheel setup, use setup 4 when active",
        "WIFI, enable"
    ];
    private static readonly string[] AnalogSensors=[
        "User defined sensor",
        "Acceleration sensor - Tunuino ACC sensor (+/- 3G) (1991)",
        "Ethanol sensor - Innovate ECF-1",
        "Fuel temperature - Innovate ECF-1",
        "MAP sensor - AEM 75PSI (30-2131-75)",
        "MAP sensor - Bosch 400kPa (0281 006 059)",
        "MAP sensor - Generic 300kPa (MPX based)",
        "MAP sensor - Generic 400kPa (MPX based)",
        "MAP sensor - Honda (D,B,H,F motors)",
        "MAP sensor - Honeywell MLH150PS",
        "MAP sensor - Honeywell PX2AN1XX100PAAAX",
        "MAP sensor - Honeywell PX3AN2BS100PAAAX",
        "MAP sensor - Omnipower 300kPa",
        "MAP sensor - Omnipower 400kPa",
        "MAP sensor - Syltech 10BAR (MSPP A10)",
        "MAP sensor - Syltech 3BAR (MSPP A03)",
        "MAP sensor - Syltech 4BAR (MSPP A04)",
        "MAP sensor - Syltech 5BAR (MSPP A05)",
        "MAP sensor - Syltech 7BAR (MSPP A07)",
        "MAP sensor - Syltech Multi 5BAR (MSCS A05)",
        "Pressure sensor - AEM 100PSI (30-2131-100)",
        "Pressure sensor - AEM 150PSI (30-2131-150)",
        "Pressure sensor - AEM 75PSI (30-2131-75)",
        "Pressure sensor - Bosch Multi (0261 230 340)",
        "Pressure sensor - Honeywell MIPAN2XX150PSAAX",
        "Pressure sensor - Honeywell MIPAN2XX500PSAAX",
        "Pressure sensor - Honeywell PX3AN2BH150PAAAX",
        "Pressure sensor - Honeywell PX3AN2BS100PSAAX",
        "Pressure sensor - Honeywell PX3AN2BS150PSAAX (0-1000kPa)",
        "Pressure sensor - Innovate ECF-1 (fuel pressure)",
        "Pressure sensor - Lowdoller Motorsports 100psi",
        "Pressure sensor - Lowdoller Motorsports 130psi",
        "Pressure sensor - Lowdoller Motorsports 1500psi",
        "Pressure sensor - Lowdoller Motorsports 150psi",
        "Pressure sensor - Lowdoller Motorsports 15psi",
        "Pressure sensor - Lowdoller Motorsports 1600psi",
        "Pressure sensor - Lowdoller Motorsports 200psi",
        "Pressure sensor - Lowdoller Motorsports 25psi",
        "Pressure sensor - Lowdoller Motorsports 3000psi",
        "Pressure sensor - Lowdoller Motorsports 300psi",
        "Pressure sensor - Lowdoller Motorsports 30psi",
        "Pressure sensor - Lowdoller Motorsports 5000psi",
        "Pressure sensor - Lowdoller Motorsports 500psi",
        "Pressure sensor - Lowdoller Motorsports 50psi",
        "Pressure sensor - Lowdoller Motorsports 75psi",
        "Pressure sensor - Syltech 10BAR (MSCS G10)",
        "Pressure sensor - Syltech 10BAR (MSPP G10)",
        "Pressure sensor - Syltech 135BAR (MSPP G135)",
        "Pressure sensor - Syltech 17BAR (MSPP G17)",
        "Pressure sensor - Syltech 35BAR (MSPP G35)",
        "Pressure sensor - Syltech 5BAR (MSPP G05)",
        "Pressure sensor (Bar, display only) - Honeywell PX3AN2BH150PAAAX",
        "Rotary switch - AEM 12-pos (30-2056)",
        "Temperature sensor, Bosch NTC",
        "Temperature sensor, Delphi M12",
        "Temperature sensor, DTM Connector 1/8npt CLT",
        "Temperature sensor, DTM Connector 1/8npt IAT",
        "Temperature sensor, Ford Zetec (8E5A-12A648-AA) CLT",
        "Temperature sensor, GM CLT",
        "Temperature sensor, GM IAT",
        "Temperature sensor, Haltech (HT010306)",
        "Temperature sensor, Honda K Series (CLT/IAT)",
        "Temperature sensor, HV Electronics",
        "Temperature sensor, LowdollerMotorsport500F",
        "Temperature sensor, MSEL M6 Stainless (SENTEMSSM6)",
        "Temperature sensor, RIFE Hi-AT Air Temp",
        "Temperature sensor, RIFE Liquid Temp",
        "Temperature sensor, RIFE Lo-AT Air Temp",
        "Temperature sensor, Syltech 150C (MSTS E15)",
        "Temperature sensor, Syltech 150C (MSTS G15)",
        "Temperature sensor, Syltech 200C (MSTS E20)",
        "Temperature sensor, Syltech 250C (MSTS G25)",
        "Temperature sensor, Syltech 300C (MSTS G30)",
        "Temperature sensor, Syltech Multi 140C (MSCS A05)",
        "Temperature sensor, Syltech Multi 140C (MSCS G10)",
        "Temperature sensor, Toyota 2JZ OEM CLT (89422-35010)",
        "Thermocouple amplifier - Reveltronics EGT-K"
    ];

    private static void AnalogFit(NumericUpDown[] x,NumericUpDown[] y,int points)
    {
        bool ntc=points==0;
        using var dialog=new Form{Text=ntc?"NTC Sensor Setup":points==2?"Two point linear calibration":"Three point linear calibration",
            StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,ClientSize=new Size(490,260),
            MaximizeBox=false,MinimizeBox=false,BackColor=Color.FromArgb(36,36,39),ForeColor=Color.White};
        void LabelAt(string text,int left,int top)=>dialog.Controls.Add(new Label{Left=left,Top=top,Text=text,AutoSize=true});
        NumericUpDown Number(int left,int top,decimal value,int digits,decimal min,decimal max){
            var n=new NumericUpDown{Left=left,Top=top,Width=110,DecimalPlaces=digits,Minimum=min,Maximum=max,Value=value};
            dialog.Controls.Add(n);return n;
        }
        LabelAt(ntc?"Temperature":"Value",110,12);
        LabelAt(ntc?"Resistance (ohm)":"Voltage (V)",235,12);
        var values=new List<NumericUpDown>();
        var readings=new List<NumericUpDown>();
        int count=ntc?3:points;
        for(int i=0;i<count;i++){
            int top=38+i*32;
            LabelAt(ntc?$"Point {i+1}":i==0?"Min value":i==count-1?"Max value":"Mid value",12,top);
            values.Add(Number(110,top,ntc?(i==0?0:i==1?25:100):i==0?y[0].Value:i==count-1?y[^1].Value:0,
                ntc?1:y[0].DecimalPlaces,-32768,32767));
            readings.Add(Number(235,top,ntc?(i==0?2336:i==1?1000:164):i==0?x[0].Value:i==count-1?x[^1].Value:0,
                ntc?0:3,ntc?1:0,ntc?9999999:5));
            if(!ntc)dialog.Controls.Add(new Button{Left=360,Top=top,Width=110,Text="Get current",Enabled=false});
        }
        var fahrenheit=new RadioButton{Text="Fahrenheit",Left=230,Top=170};
        NumericUpDown? low=null,high=null;
        if(ntc){
            LabelAt("Range",12,140);
            low=Number(110,138,-40,1,-273,2000);high=Number(235,138,130,1,-273,2000);
            dialog.Controls.AddRange([new RadioButton{Text="Celsius",Left=110,Top=170,Checked=true},fahrenheit]);
            fahrenheit.CheckedChanged+=(_,_)=>{
                foreach(var n in values.Append(low).Append(high))
                    n.Value=FrameworkApi.Clamp(fahrenheit.Checked?n.Value*1.8m+32:(n.Value-32)/1.8m,n.Minimum,n.Maximum);
            };
        }
        var cancel=new Button{Text="Cancel",Left=260,Top=218,DialogResult=DialogResult.Cancel};
        var ok=new Button{Text=ntc?"Save":"OK",Left=360,Top=218};
        dialog.Controls.AddRange([cancel,ok]);dialog.CancelButton=cancel;dialog.AcceptButton=ok;
        ok.Click+=(_,_)=>{
            void Invalid()=>MessageBox.Show(dialog,"Check the point order and range.",dialog.Text);
            decimal Celsius(decimal v)=>fahrenheit.Checked?(v-32)/1.8m:v;
            var t=values.Select(n=>Celsius(n.Value)).ToArray();
            var r=readings.Select(n=>n.Value).ToArray();
            decimal start=ntc?Celsius(low!.Value):t[0],end=ntc?Celsius(high!.Value):t[^1];
            if(start>=end||ntc&&(start<=-273.15m||t[0]<=-273.15m)||!t.SequenceEqual(t.Distinct().Order())||
                !(r.SequenceEqual(r.Distinct().OrderDescending())||!ntc&&r.SequenceEqual(r.Distinct().Order()))){Invalid();return;}
            var xx=new decimal[x.Length];var yy=new decimal[x.Length];
            for(int i=0;i<x.Length;i++){
                decimal v=start+(end-start)*i/(x.Length-1);
                int k=count==3&&v>t[1]?1:0;
                // Piecewise beta fit through the supplied NTC points.
                double Scale(decimal z)=>1/((double)z+273.15);
                if(ntc){
                    double f=(Scale(v)-Scale(t[k]))/(Scale(t[k+1])-Scale(t[k]));
                    double ohms=(double)r[k]*Math.Pow((double)(r[k+1]/r[k]),f);
                    if((double.IsNaN(ohms)||double.IsInfinity(ohms))||ohms<1||ohms>9999999){Invalid();return;}
                    xx[i]=decimal.Round(v,1);yy[i]=(decimal)Math.Round(ohms);
                }else{
                    xx[i]=decimal.Round(r[k]+(v-t[k])*(r[k+1]-r[k])/(t[k+1]-t[k]),3);
                    yy[i]=decimal.Round(v,y[i].DecimalPlaces);
                }
                if(xx[i]<x[i].Minimum||xx[i]>x[i].Maximum||i>0&&xx[i]==xx[i-1]){Invalid();return;}
            }
            for(int i=0;i<x.Length;i++){x[i].Value=xx[i];y[i].Value=yy[i];}
            dialog.DialogResult=DialogResult.OK;
        };
        dialog.ShowDialog(x[0].FindForm());
    }
}
