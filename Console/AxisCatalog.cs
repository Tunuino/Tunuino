namespace Tunuino;
internal sealed partial class StartWindow
{
    private const string ChannelList="""
#Accelerometer
Acceleration Forward (G)
Acceleration Right (G)
Acceleration Up (G)
Gyro Pitch (deg)
Gyro Roll (deg)
Acc calculated speed (km/h)
#Analog Inputs (raw voltage)
TPS input voltage (V)
IAT input voltage (V)
CLT input voltage (V)
USER AIN1 input voltage (V)
USER AIN2 input voltage (V)
USER AIN3 input voltage (V)
USER AIN4 input voltage (V)
USER AIN5 input voltage (V)
USER AIN6 input voltage (V)
USER AIN7 input voltage (V)
USER AIN8 input voltage (V)
USER AIN9 input voltage (V)
USER AIN10 input voltage (V)
USER AIN11 input voltage (V)
USER AIN12 input voltage (V)
USER AIN13 input voltage (V)
USER AIN14 input voltage (V)
USER AIN15 input voltage (V)
USER AIN16 input voltage (V)
USER AIN17 input voltage (V)
USER AIN18 input voltage (V)
USER AIN19 input voltage (V)
USER AIN20 input voltage (V)
USER AIN21 input voltage (V)
USER AIN22 input voltage (V)
USER AIN23 input voltage (V)
USER AIN24 input voltage (V)
CAN temp1 input voltage (V)
CAN temp2 input voltage (V)
CAN temp3 input voltage (V)
CAN temp4 input voltage (V)
CAN ain1 input voltage (V)
CAN ain2 input voltage (V)
CAN ain3 input voltage (V)
CAN ain4 input voltage (V)
CAN ain5 input voltage (V)
E-throttle Mod AIN1 voltage (V)
E-throttle Mod AIN2 voltage (V)
E-throttle Mod AIN3 voltage (V)
E-throttle Mod AIN4 voltage (V)
#Analog Inputs
User AIN1
User AIN2
User AIN3
User AIN4
User AIN5
User AIN6
User AIN7
User AIN8
User AIN9
User AIN10
User AIN11
User AIN12
User AIN13
User AIN14
User AIN15
User AIN16
User AIN17
User AIN18
User AIN19
User AIN20
User AIN21
User AIN22
User AIN23
User AIN24
AIN on TPS in
CAN Temp1
CAN Temp2
CAN Temp3
CAN Temp4
CAN AIN1
CAN AIN2
CAN AIN3
CAN AIN4
CAN AIN5
ExpMod 1 AIN1
ExpMod 1 AIN2
ExpMod 1 AIN3
ExpMod 1 AIN4
ExpMod 1 AIN5
ExpMod 1 AIN6
ExpMod 1 AIN7
ExpMod 1 AIN8
ExpMod 1 AIN9
ExpMod 1 AIN10
ExpMod 1 AIN11
ExpMod 1 AIN12
ExpMod 2 AIN1
ExpMod 2 AIN2
ExpMod 2 AIN3
ExpMod 2 AIN4
ExpMod 2 AIN5
ExpMod 2 AIN6
ExpMod 2 AIN7
ExpMod 2 AIN8
ExpMod 2 AIN9
ExpMod 2 AIN10
ExpMod 2 AIN11
ExpMod 2 AIN12
ExpMod 3 AIN1
ExpMod 3 AIN2
ExpMod 3 AIN3
ExpMod 3 AIN4
ExpMod 3 AIN5
ExpMod 3 AIN6
ExpMod 3 AIN7
ExpMod 3 AIN8
ExpMod 3 AIN9
ExpMod 3 AIN10
ExpMod 3 AIN11
ExpMod 3 AIN12
ExpMod 4 AIN1
ExpMod 4 AIN2
ExpMod 4 AIN3
ExpMod 4 AIN4
ExpMod 4 AIN5
ExpMod 4 AIN6
ExpMod 4 AIN7
ExpMod 4 AIN8
ExpMod 4 AIN9
ExpMod 4 AIN10
ExpMod 4 AIN11
ExpMod 4 AIN12
E-throttle Mod AIN1
E-throttle Mod AIN2
E-throttle Mod AIN3
E-throttle Mod AIN4
#Auto Transmission Control
Transmission speed (km/h)
Selector position
Target gear
Commanded gear
Pressure % (%)
Pressure sol % (%)
TCC Status
Transmission slip (%)
Auto shift load axis (%)
Shift Mode
#BSD Bus
BSD Errors
BSD Alternator Load (%)
BSD Waterpump Speed (%)
BSD Waterpump Current (A)
BSD Waterpump Flags
#Boost control
Boost solenoid duty (%)
Boost openloop duty (%)
Active boost table
Boost Target MAP (kPa)
Boost Stage
Boost PID P Term (%)
Boost PID I Term (%)
Boost PID D Term (%)
Wastegate/Dome Pressure (kPa)
Boost Pressure Error (kPa)
#Cruise Control
CruiseCtrl Locked Speed (km/h)
CruiseCtrl Filtered Speed (km/h)
CruiseCtrl P Term (%)
CruiseCtrl I Term (%)
CruiseCtrl D Term (%)
CruiseCtrl Target Pos (%)
CruiseCtrl State
#DCT Transmission
DCT gear
DCT Shift Status
DCT Transmission Mode
DCT Selector Switch
DCT Oil Temp (unsupported) (°C)
DCT Clutch Kick Mode
DCT Engine Torque (Nm)
DCT Commanded Gear
DCT Sport Button
DCT Drivelogic Mode
DCT Torque Reduction Request
DCT Last Shift Time (ms)
DCT Calculated Driveshaft Speed (rpm)
DCT Reported Speed Front (km/h)
DCT Reported Speed Rear (km/h)
DCT Torque Target Request (Nm)
DCT Torque Request Helper
#DSG Transmission
DSG Shifter Mode
DSG Paddle Status
DSG Transmission Mode
DSG gear
DSG Engine Torque (Nm)
DSG Shift status
DSG Torque Target Request (Nm)
#Digital Input States
DIN 1 Active
DIN 2 Active
DIN 3 Active
DIN 4 Active
DIN 5 Active
DIN 6 Active
DIN 7 Active
DIN 8 Active
DIN 9 Active
DIN 10 Active
DIN 11 Active
Keyin Active
Pulse 1 Active
Pulse 2 Active
Pulse 3 Active
Pulse 4 Active
Pulse 5 Active
Pulse 6 Active
Pulse 7 Active
Pulse 8 Active
AIN 1 Active
AIN 2 Active
AIN 3 Active
AIN 4 Active
AIN 5 Active
AIN 6 Active
AIN 7 Active
AIN 8 Active
AIN 9 Active
AIN 10 Active
AIN 11 Active
AIN 12 Active
AIN 13 Active
AIN 14 Active
AIN 15 Active
AIN 16 Active
AIN 17 Active
AIN 18 Active
AIN 19 Active
AIN 20 Active
AIN 21 Active
AIN 22 Active
AIN 23 Active
AIN 24 Active
BT Switch 1
BT Switch 2
BT Switch 3
BT Switch 4
BT Switch 5
BT Switch 6
BT Switch 7
BT Switch 8
BT Switch 9
BT Switch 10
BT Switch 11
BT Switch 12
CAN-mod DIN 1 Active
CAN-mod DIN 2 Active
CAN-mod DIN 3 Active
CAN-mod DIN 4 Active
Expmod 1 AIN1 Active
Expmod 1 AIN2 Active
Expmod 1 AIN3 Active
Expmod 1 AIN4 Active
Expmod 1 AIN5 Active
Expmod 1 AIN6 Active
Expmod 1 AIN7 Active
Expmod 1 AIN8 Active
Expmod 1 AIN9 Active
Expmod 1 AIN10 Active
Expmod 1 AIN11 Active
Expmod 1 AIN12 Active
Expmod 1 Pulse1 Active
Expmod 1 Pulse2 Active
Expmod 1 Pulse3 Active
Expmod 1 Pulse4 Active
Expmod 2 AIN1 Active
Expmod 2 AIN2 Active
Expmod 2 AIN3 Active
Expmod 2 AIN4 Active
Expmod 2 AIN5 Active
Expmod 2 AIN6 Active
Expmod 2 AIN7 Active
Expmod 2 AIN8 Active
Expmod 2 AIN9 Active
Expmod 2 AIN10 Active
Expmod 2 AIN11 Active
Expmod 2 AIN12 Active
Expmod 2 Pulse1 Active
Expmod 2 Pulse2 Active
Expmod 2 Pulse3 Active
Expmod 2 Pulse4 Active
Expmod 3 AIN1 Active
Expmod 3 AIN2 Active
Expmod 3 AIN3 Active
Expmod 3 AIN4 Active
Expmod 3 AIN5 Active
Expmod 3 AIN6 Active
Expmod 3 AIN7 Active
Expmod 3 AIN8 Active
Expmod 3 AIN9 Active
Expmod 3 AIN10 Active
Expmod 3 AIN11 Active
Expmod 3 AIN12 Active
Expmod 3 Pulse1 Active
Expmod 3 Pulse2 Active
Expmod 3 Pulse3 Active
Expmod 3 Pulse4 Active
Expmod 4 AIN1 Active
Expmod 4 AIN2 Active
Expmod 4 AIN3 Active
Expmod 4 AIN4 Active
Expmod 4 AIN5 Active
Expmod 4 AIN6 Active
Expmod 4 AIN7 Active
Expmod 4 AIN8 Active
Expmod 4 AIN9 Active
Expmod 4 AIN10 Active
Expmod 4 AIN11 Active
Expmod 4 AIN12 Active
Expmod 4 Pulse1 Active
Expmod 4 Pulse2 Active
Expmod 4 Pulse3 Active
Expmod 4 Pulse4 Active
OEM CAN Button 1 Active
OEM CAN Button 2 Active
OEM CAN Button 3 Active
OEM CAN Button 4 Active
OEM CAN Button 5 Active
OEM CAN Button 6 Active
OEM CAN Button 7 Active
OEM CAN Button 8 Active
OEM CAN Button 9 Active
OEM CAN Button 10 Active
#Dodge 8HP Transmission
Dodge 8HP Engine Torque (Nm)
Dodge 8HP Transbrake
Dodge 8HP Torque Reduction Target (Nm)
Dodge 8HP Target Gear
Dodge 8HP Last Shift Time (ms)
Dodge 8HP Converter Lockup
Dodge 8HP Driveshaft (rpm)
Dodge 8HP Turbine Speed (unfiltered) (rpm)
Dodge 8HP Paddle Status
Dodge 8HP Transmission Mode
Dodge 8HP Torque Reduction Request
Dodge 8HP Drive Mode
Dodge 8HP Limp Home Mode
Dodge 8HP Clutch Control Correction (%)
Dodge 8HP Temp warning
Dodge 8HP Torque ctrl mode req
Dodge 8HP Trans fault
Dodge 8HP Selector Switch
Dodge 8HP Shift Status
Dodge 8HP Clutch Control Reason
Dodge 8HP Shift ID
Dodge 8HP Temporary Manual Mode
#E-Throttle Voltages
Main throttle 1 voltage (V)
Backup throttle 1 voltage (V)
Main throttle 2 voltage (V)
Backup throttle 2 voltage (V)
Main pedal voltage (V)
Backup pedal voltage (V)
#E-Throttle
Main throttle 1 position (%)
Backup throttle 1 position (%)
Main throttle 2 position (%)
Backup throttle 2 position (%)
Main pedal position (%)
Backup pedal position (%)
Target throttle position 1 (%)
Target throttle position 2 (%)
Pedal position sensor error (%)
Throttle 1 position sensor error (%)
Throttle 2 position sensor error (%)
Throttle 1 target error (%)
Throttle 2 target error (%)
Throttle 1 motor duty (%)
Throttle 2 motor duty (%)
Throttle overload counter
Throttle PID P Term (%)
Throttle PID I Term (%)
Throttle PID D Term (%)
#ECU Diagnostics
5V VRef voltage (V)
5V2 VRef voltage (V)
12V 1 Voltage (V)
12V 2 Voltage (V)
12V 3 Voltage (V)
CPU temp (°C)
Error code count
Last error code
Power on count
Total on time (h)
Top ECU temperature (°C)
Top supply voltage (V)
#Engine Control
RPM
Intake air temp (°C)
Coolant temp (°C)
Throttle position (%)
MAP (kPa)
Battery voltage (V)
Baro pressure (kPa)
Lambda
AFR
Lambda A
Lambda B
Lambda C
Lambda D
Lambda E
Lambda F
Lambda G
Lambda H
Lambda Rich/Lean A
Lambda Rich/Lean B
TPS Rate (%/sec)
MAP Rate (kPa/s)
RPM rate (rpm/sec)
Engine runtime (s)
ECU on time (s)
Rev-limit RPM
Engine total time (h)
Engine total revs (kr)
Engine Max RPM (RPM)
Engine Max MAP (kPa)
Engine total time over limit (s)
Engine total time on launch (s)
#Engine Monitoring
Engine Oil Pressure (kPa)
Engine Oil Temp (°C)
Engine Oil Level (mm)
Coolant Pressure (kPa)
Transmission Oil Temp (°C)
Differential Oil Temp (°C)
AC Pressure (kPa)
Fuel Pump State
Crankcase Pressure (kPa)
Fuel Level (%)
Wastegate 1 Position (%)
Wastegate 2 Position (%)
Air Bleed Position (%)
Exhaust Backpressure (kPa)
Exhaust Backpressure Post Turbo (kPa)
Fuel temperature (°C)
Fuel temperature 2 (°C)
Fuel Flow Engine Power (kW) (kW)
Fuel Flow Engine Torque (Nm) (Nm)
#Expmod 1, Input voltages
Expmod 1 AIN 1 voltage (V)
Expmod 1 AIN 2 voltage (V)
Expmod 1 AIN 3 voltage (V)
Expmod 1 AIN 4 voltage (V)
Expmod 1 AIN 5 voltage (V)
Expmod 1 AIN 6 voltage (V)
Expmod 1 AIN 7 voltage (V)
Expmod 1 AIN 8 voltage (V)
Expmod 1 AIN 9 voltage (V)
Expmod 1 AIN 10 voltage (V)
Expmod 1 AIN 11 voltage (V)
Expmod 1 AIN 12 voltage (V)
#Expmod 2, Input voltages
Expmod 2 AIN 1 voltage (V)
Expmod 2 AIN 2 voltage (V)
Expmod 2 AIN 3 voltage (V)
Expmod 2 AIN 4 voltage (V)
Expmod 2 AIN 5 voltage (V)
Expmod 2 AIN 6 voltage (V)
Expmod 2 AIN 7 voltage (V)
Expmod 2 AIN 8 voltage (V)
Expmod 2 AIN 9 voltage (V)
Expmod 2 AIN 10 voltage (V)
Expmod 2 AIN 11 voltage (V)
Expmod 2 AIN 12 voltage (V)
#Expmod 3, Input voltages
Expmod 3 AIN 1 voltage (V)
Expmod 3 AIN 2 voltage (V)
Expmod 3 AIN 3 voltage (V)
Expmod 3 AIN 4 voltage (V)
Expmod 3 AIN 5 voltage (V)
Expmod 3 AIN 6 voltage (V)
Expmod 3 AIN 7 voltage (V)
Expmod 3 AIN 8 voltage (V)
Expmod 3 AIN 9 voltage (V)
Expmod 3 AIN 10 voltage (V)
Expmod 3 AIN 11 voltage (V)
Expmod 3 AIN 12 voltage (V)
#Expmod 4, Input voltages
Expmod 4 AIN 1 voltage (V)
Expmod 4 AIN 2 voltage (V)
Expmod 4 AIN 3 voltage (V)
Expmod 4 AIN 4 voltage (V)
Expmod 4 AIN 5 voltage (V)
Expmod 4 AIN 6 voltage (V)
Expmod 4 AIN 7 voltage (V)
Expmod 4 AIN 8 voltage (V)
Expmod 4 AIN 9 voltage (V)
Expmod 4 AIN 10 voltage (V)
Expmod 4 AIN 11 voltage (V)
Expmod 4 AIN 12 voltage (V)
#External Transmission Control
Transmission Converter Pressure (kPa)
Transmission Line Pressure (kPa)
Transmission Clutch A Temp (°C)
Transmission Clutch B Temp (°C)
Transmission Clutch C Temp (°C)
Transmission Clutch D Temp (°C)
Transmission Clutch E Temp (°C)
Transmission Clutch A Pressure (kPa)
Transmission Clutch B Pressure (kPa)
Transmission Clutch C Pressure (kPa)
Transmission Clutch D Pressure (kPa)
Transmission Clutch E Pressure (kPa)
Transmission Clutch A Actual Torque (Nm)
Transmission Clutch B Actual Torque (Nm)
Transmission Engine target torque (Nm)
Transmission Mode
Transmission Estimated Engine Torque (Nm)
Transmission Program Mode
External TCU DTC
External TCU Calibration ID
External TCU Code checksum
External TCU Calibration checksum
External TCU Binary ID
External TCU Calibration Version
Transmission Clutch A Pressure Adapt (kPa)
Transmission Clutch B Pressure Adapt (kPa)
Transmission Clutch C Pressure Adapt (kPa)
Transmission Clutch D Pressure Adapt (kPa)
Transmission Clutch E Pressure Adapt (kPa)
Transmission Clutch A Filltime Adapt (ms)
Transmission Clutch B Filltime Adapt (ms)
Transmission Clutch C Filltime Adapt (ms)
Transmission Clutch D Filltime Adapt (ms)
Transmission Clutch E Filltime Adapt (ms)
#Flex fuel
Ethanol concentration (%)
Ethanol concentration used (%)
Ethanol concentration 2 (%)
Ethanol concentration used 2 (%)
#Fuel Aux Injection
Aux Inj pulse primary (ms)
Aux Inj pulse effective primary (ms)
Aux Inj duty primary (%)
#Fuel consumption
Fuel flow
Fuel flow avg
Fuel consumption
Fuel consumption avg
Virtual fuel tank (L)
Fuel Used 1 Primary (L)
Fuel Used 1 Secondary (L)
Fuel Used 2 Primary (L)
Fuel Used 2 Secondary (L)
#Fuel
Fuel pulse primary (ms)
Fuel pulse effective primary (ms)
Fuel duty primary (%)
Fuel load primary (%)
Fuel pulse secondary (ms)
Fuel pulse effective secondary (ms)
Fuel duty secondary (%)
Fuel load secondary (%)
IAT trim (%)
Baro trim (%)
CLT trim (%)
ASE trim (%)
EGT trim (%)
Long term trim 1 (%)
Long term trim 2 (%)
Total fuel trim (%)
VE table 1 (%)
VE table 2 (%)
Extra Fuel Table 1 (%)
Extra Fuel Table 2 (%)
Extra Fuel Table 3 (%)
Extra Fuel Table 4 (%)
Extra Fuel Table 5 (%)
Extra Fuel Table 6 (%)
Extra Fuel Table 7 (%)
Extra Fuel Table 8 (%)
Extra Fuel Table 9 (%)
Adjusted VE 1 (%)
Adjusted VE 2 (%)
Fuel Stoich AFR
Lambda target
Lambda target 2
Lambda target error
Fuel cut (%)
Fuel cut reason
Fuel angle (BTDC)
Lambda corr state
Lambda corr A (%)
Lambda corr B (%)
Lambda corr C (%)
Lambda corr D (%)
Lambda corr E (%)
Lambda corr F (%)
Lambda corr G (%)
Lambda corr H (%)
Total Fueling Target Error (%)
Fueling Target Error Bank A (%)
Fueling Target Error Bank B (%)
Fueling Target Error Bank C (%)
Fueling Target Error Bank D (%)
Fueling Target Error Bank E (%)
Fueling Target Error Bank F (%)
Fueling Target Error Bank G (%)
Fueling Target Error Bank H (%)
Acc enrichment (%)
Acc-enrich TPSDot trigger (%/sec)
Deadtime primary (ms)
Deadtime secondary (ms)
Primary fuel pressure (kPa)
Secondary fuel pressure (kPa)
Primary fuel pressure error (kPa)
Secondary fuel pressure error (kPa)
Cyl 1 Fuel Trim (%)
Cyl 2 Fuel Trim (%)
Cyl 3 Fuel Trim (%)
Cyl 4 Fuel Trim (%)
Cyl 5 Fuel Trim (%)
Cyl 6 Fuel Trim (%)
Cyl 7 Fuel Trim (%)
Cyl 8 Fuel Trim (%)
Cyl 9 Fuel Trim (%)
Cyl 10 Fuel Trim (%)
Cyl 11 Fuel Trim (%)
Cyl 12 Fuel Trim (%)
#Idle control
Idle ctrl duty Ign (%)
Idle ctrl duty Air (%)
Idle step position
Idle PID P
Idle PID I
Idle PID D
Idle Target RPM
Idle RPM error
Idle Fast Ctrl error
#Ignition correction
Antilag correction (degrees)
CLT correction (degrees)
Main Ignition Table (degrees)
Extra Ignition Table 1 (degrees)
Extra Ignition Table 2 (degrees)
Extra Ignition Table 3 (degrees)
Extra Ignition Table 4 (degrees)
Extra Ignition Table 5 (degrees)
Extra Ignition Table 6 (degrees)
IAT correction (degrees)
Knock correction (degrees)
Knock correction 2 (degrees)
Launch ctrl. correction (degrees)
Nitrous correction (degrees)
Rev-limiter correction (degrees)
Shiftcut correction (degrees)
Traction ctrl. correction (degrees)
Power mgm. correction (degrees)
Acceleration correction (degrees)
Cyl 1 Ign Trim (degrees)
Cyl 2 Ign Trim (degrees)
Cyl 3 Ign Trim (degrees)
Cyl 4 Ign Trim (degrees)
Cyl 5 Ign Trim (degrees)
Cyl 6 Ign Trim (degrees)
Cyl 7 Ign Trim (degrees)
Cyl 8 Ign Trim (degrees)
Cyl 9 Ign Trim (degrees)
Cyl 10 Ign Trim (degrees)
Cyl 11 Ign Trim (degrees)
Cyl 12 Ign Trim (degrees)
#Ignition
Ignition angle (BTDC)
Ignition angle 2 (BTDC)
Total ignition correction (degrees)
Target dwell (ms)
Real dwell (ms)
Ignition delay angle (degrees)
Trailing angle (degrees)
Ignition cut (%)
Ignition cut reason
Retard reason
Total Ign Retard for Torque Estimation (degrees)
#Internal EGT
EGT 1 (°C)
EGT 2 (°C)
EGT 3 (°C)
EGT 4 (°C)
EGT 5 (°C)
EGT 6 (°C)
EGT 7 (°C)
EGT 8 (°C)
EGT 9 (°C)
EGT 10 (°C)
EGT 11 (°C)
EGT 12 (°C)
EGT Highest (°C)
EGT Difference (°C)
EGT Ref Temp (°C)
#Internal output states
Internal out 1
Internal out 2
Internal out 3
Internal out 4
Internal out 5
Internal out 6
Internal out 7
Internal out 8
Internal out 9
Internal out 10
Internal out 11
Internal out 12
Internal out 13
Internal out 14
Internal out 15
Internal out 16
Internal out 17
Internal out 18
Internal out 19
Internal out 20
Internal out 21
Internal out 22
Internal out 23
Internal out 24
Virtual input 1 Active
Virtual input 2 Active
Virtual input 3 Active
Virtual input 4 Active
Virtual input 5 Active
Virtual input 6 Active
#Keypad
Keypad 1 Button 1 State
Keypad 1 Button 2 State
Keypad 1 Button 3 State
Keypad 1 Button 4 State
Keypad 1 Button 5 State
Keypad 1 Button 6 State
Keypad 1 Button 7 State
Keypad 1 Button 8 State
Keypad 1 Button 9 State
Keypad 1 Button 10 State
Keypad 1 Button 11 State
Keypad 1 Button 12 State
Keypad 1 Button 13 State
Keypad 1 Button 14 State
Keypad 1 Button 15 State
Keypad 2 Button 1 State
Keypad 2 Button 2 State
Keypad 2 Button 3 State
Keypad 2 Button 4 State
Keypad 2 Button 5 State
Keypad 2 Button 6 State
Keypad 2 Button 7 State
Keypad 2 Button 8 State
Keypad 2 Button 9 State
Keypad 2 Button 10 State
Keypad 2 Button 11 State
Keypad 2 Button 12 State
Keypad 2 Button 13 State
Keypad 2 Button 14 State
Keypad 2 Button 15 State
Keypad 1 Encoder 1 State
Keypad 1 Encoder 2 State
Keypad 1 Encoder 3 State
Keypad 1 Encoder 4 State
Keypad 2 Encoder 1 State
Keypad 2 Encoder 2 State
Keypad 2 Encoder 3 State
Keypad 2 Encoder 4 State
Keypad 1 connected
Keypad 2 connected
#Knock sensing
Knock correction accumulated (degrees)
Knock correction 2 accumulated (degrees)
Knocklevel Cyl 1 peak
Knocklevel Cyl 2 peak
Knocklevel Cyl 3 peak
Knocklevel Cyl 4 peak
Knocklevel Cyl 5 peak
Knocklevel Cyl 6 peak
Knocklevel Cyl 7 peak
Knocklevel Cyl 8 peak
Knocklevel Cyl 9 peak
Knocklevel Cyl 10 peak
Knocklevel Cyl 11 peak
Knocklevel Cyl 12 peak
Knocklevel Cyl 1 fast
Knocklevel Cyl 2 fast
Knocklevel Cyl 3 fast
Knocklevel Cyl 4 fast
Knocklevel Cyl 5 fast
Knocklevel Cyl 6 fast
Knocklevel Cyl 7 fast
Knocklevel Cyl 8 fast
Knocklevel Cyl 9 fast
Knocklevel Cyl 10 fast
Knocklevel Cyl 11 fast
Knocklevel Cyl 12 fast
Knocklevel All Peak
Knock Count
Last knock cylinder
Knock Detected
Knock Sensitivity
Knock Control Active
#Lambda Module 1
LambdaMod 1 Lambda
LambdaMod 1 O2 (%)
LambdaMod 1 Status
LambdaMod 1 Temp (C)
LambdaMod 1 Vref (V)
LambdaMod 1 Heater Duty (%)
LambdaMod 1 RVs (ohm)
LambdaMod 1 VS (mV)
LambdaMod 1 IP (µA)
LambdaMod 1 Pump
#Lambda Module 2
LambdaMod 2 Lambda
LambdaMod 2 O2 (%)
LambdaMod 2 Status
LambdaMod 2 Temp (C)
LambdaMod 2 Vref (V)
LambdaMod 2 Heater Duty (%)
LambdaMod 2 RVs (ohm)
LambdaMod 2 VS (mV)
LambdaMod 2 IP (µA)
LambdaMod 2 Pump
#Lambda Module 3
LambdaMod 3 Lambda
LambdaMod 3 O2 (%)
LambdaMod 3 Status
LambdaMod 3 Temp (C)
LambdaMod 3 Vref (V)
LambdaMod 3 Heater Duty (%)
LambdaMod 3 RVs (ohm)
LambdaMod 3 VS (mV)
LambdaMod 3 IP (µA)
LambdaMod 3 Pump
#Lambda Module 4
LambdaMod 4 Lambda
LambdaMod 4 O2 (%)
LambdaMod 4 Status
LambdaMod 4 Temp (C)
LambdaMod 4 Vref (V)
LambdaMod 4 Heater Duty (%)
LambdaMod 4 RVs (ohm)
LambdaMod 4 VS (mV)
LambdaMod 4 IP (µA)
LambdaMod 4 Pump
#Lambda Module 5
LambdaMod 5 Lambda
LambdaMod 5 O2 (%)
LambdaMod 5 Status
LambdaMod 5 Temp (C)
LambdaMod 5 Vref (V)
LambdaMod 5 Heater Duty (%)
LambdaMod 5 RVs (ohm)
LambdaMod 5 VS (mV)
LambdaMod 5 IP (µA)
LambdaMod 5 Pump
#Lambda Module 6
LambdaMod 6 Lambda
LambdaMod 6 O2 (%)
LambdaMod 6 Status
LambdaMod 6 Temp (C)
LambdaMod 6 Vref (V)
LambdaMod 6 Heater Duty (%)
LambdaMod 6 RVs (ohm)
LambdaMod 6 VS (mV)
LambdaMod 6 IP (µA)
LambdaMod 6 Pump
#Lambda Module 7
LambdaMod 7 Lambda
LambdaMod 7 O2 (%)
LambdaMod 7 Status
LambdaMod 7 Temp (C)
LambdaMod 7 Vref (V)
LambdaMod 7 Heater Duty (%)
LambdaMod 7 RVs (ohm)
LambdaMod 7 VS (mV)
LambdaMod 7 IP (µA)
LambdaMod 7 Pump
#Lambda Module 8
LambdaMod 8 Lambda
LambdaMod 8 O2 (%)
LambdaMod 8 Status
LambdaMod 8 Temp (C)
LambdaMod 8 Vref (V)
LambdaMod 8 Heater Duty (%)
LambdaMod 8 RVs (ohm)
LambdaMod 8 VS (mV)
LambdaMod 8 IP (µA)
LambdaMod 8 Pump
#Logging
Log Ptr
Log Page
Log Start nr
Log Status
Log Fail Counter
Log Overrun Cnt
Log Mem at write
Log Mem at write top
Log Timestamp (ms)
#Math channels
Math 1
Math 2
Math 3
Math 4
Math 5
Math 6
Math 7
Math 8
Math 9
Math 10
Bit Builder 1
Bit Builder 2
Bit Builder 3
Rate of change 1
Rate of change 2
Rate of change 3
Rate of change 4
Rate of change 5
Rate of change 6
Rate of change 7
Rate of change 8
#Misc
Multiposition Switch 1
Multiposition Switch 2
Multiposition Switch 3
Waterpump duty
CANbus Load Bus 1 (%)
CANbus Load Bus 2 (%)
CAN TX Duplicate Pending Count
Alternator voltage error (V)
Alternator control duty (%)
OBD2 Torque (%)
Tachometer RPM
PWM Input 1 Frequency (Hz)
PWM Input 1 Duty (%)
PWM Input 2 Frequency (Hz)
PWM Input 2 Duty (%)
Shift Force
ShiftCut RPM Drop
External Lambda status 1
External Lambda status 2
External Lambda status 3
External Lambda status 4
Analog Output 1 (V)
Analog Output 2 (V)
Analog Output 3 (V)
Brake Pressure (bar)
CAN Shifter Selector Position
Revs since sync
Internal MAP (kPa)
#Nitrous
Nitrous Stage 1 Active
Nitrous Stage 2 Active
Nitrous Stage 3 Active
Nitrous Stage 4 Active
Nitrous Stage 5 Active
Nitrous Stage 6 Active
Nitrous Stage 1 Duty (%)
Nitrous Stage 2 Duty (%)
Nitrous Stage 3 Duty (%)
Nitrous Stage 4 Duty (%)
Nitrous Stage 5 Duty (%)
Nitrous Stage 6 Duty (%)
Nitrous Stage 1 Active Time (s)
Nitrous Stage 2 Active Time (s)
Nitrous Stage 3 Active Time (s)
Nitrous Stage 4 Active Time (s)
Nitrous Stage 5 Active Time (s)
Nitrous Stage 6 Active Time (s)
Nitrous Est HP
Nitrous Fuel Flow (lb/hr)
Nitrous Flow (lb/hr)
Nitrous-Fuel Ratio (NFR)
Nitrous Timer (s)
Nitrous Protection
Nitrous Enabled
#O2 Diagnostics
WBO2 RVs (ohm)
WBO2 VS (mV)
WBO2 IP (µA)
WBO2 Pump
WBO2 Heater Duty (%)
WBO2 Status
WBO2 Lambda
WBO2 Lambda Filter
WBO2 O2 (%)
WBO2 sensor 2 RVs (ohm)
WBO2 sensor 2 VS (mV)
WBO2 sensor 2 IP (µA)
WBO2 sensor 2 Pump
WBO2 sensor 2 Heater Duty (%)
WBO2 sensor 2 Status
WBO2 sensor 2 Lambda
WBO2 sensor 2 Lambda Filter
WBO2 sensor 2 O2 (%)
WBO2 Vref (mV)
#Output states
GPO out 1 (%)
GPO out 2 (%)
GPO out 3 (%)
GPO out 4 (%)
GPO out 5 (%)
GPO out 6 (%)
GPO out 7 (%)
GPO out 8 (%)
GPO out 9 (%)
GPO out 10 (%)
GPO out 11 (%)
GPO out 12 (%)
GPO out 13 (%)
GPO out 14 (%)
GPO out 15 (%)
GPO out 16 (%)
GPO out 17 (%)
GPO out 18 (%)
GPO out 19 (%)
GPO out 20 (%)
GPO out 21 (%)
GPO out 22 (%)
GPO out 23 (%)
GPO out 24 (%)
GPO out 25 (%)
GPO out 26 (%)
GPO out 27 (%)
GPO out 28 (%)
GPO out 29 (%)
GPO out 30 (%)
INJ out 1 (%)
INJ out 2 (%)
INJ out 3 (%)
INJ out 4 (%)
INJ out 5 (%)
INJ out 6 (%)
INJ out 7 (%)
INJ out 8 (%)
INJ out 9 (%)
INJ out 10 (%)
INJ out 11 (%)
INJ out 12 (%)
INJ out 13 (%)
INJ out 14 (%)
INJ out 15 (%)
INJ out 16 (%)
IGN out 1 (%)
IGN out 2 (%)
IGN out 3 (%)
IGN out 4 (%)
IGN out 5 (%)
IGN out 6 (%)
IGN out 7 (%)
IGN out 8 (%)
IGN out 9 (%)
IGN out 10 (%)
IGN out 11 (%)
IGN out 12 (%)
Virtual out 1 (%)
Virtual out 2 (%)
Virtual out 3 (%)
Virtual out 4 (%)
Virtual out 5 (%)
Virtual out 6 (%)
Virtual out 7 (%)
Virtual out 8 (%)
Virtual out 9 (%)
Virtual out 10 (%)
Virtual out 11 (%)
Virtual out 12 (%)
H-Bridge Current 1 (A)
H-Bridge Current 2 (A)
GPO out 7 Current (A)
GPO out 8 Current (A)
Expmod 1 H-Bridge Current 1 (A)
Expmod 1 H-Bridge Current 2 (A)
Expmod 2 H-Bridge Current 1 (A)
Expmod 2 H-Bridge Current 2 (A)
Expmod 3 H-Bridge Current 1 (A)
Expmod 3 H-Bridge Current 2 (A)
Expmod 4 H-Bridge Current 1 (A)
Expmod 4 H-Bridge Current 2 (A)
#PDM1 Analog Inputs
PDM1 AIN1
PDM1 AIN2
PDM1 AIN3
PDM1 AIN4
PDM1 AIN5
PDM1 AIN6
PDM1 AIN7
#PDM1 Bit Builders
PDM1 Bit Builder 1
PDM1 Bit Builder 2
PDM1 Bit Builder 3
PDM1 Bit Builder 4
PDM1 Bit Builder 5
PDM1 Bit Builder 6
#PDM1 CAN Inputs
PDM1 User CAN1
PDM1 User CAN2
PDM1 User CAN3
PDM1 User CAN4
PDM1 User CAN5
PDM1 User CAN6
PDM1 User CAN7
PDM1 User CAN8
PDM1 User CAN9
PDM1 User CAN10
PDM1 User CAN11
PDM1 User CAN12
#PDM1 Counters
PDM1 Counter 1
PDM1 Counter 2
PDM1 Counter 3
PDM1 Counter 4
PDM1 Counter 5
PDM1 Counter 6
#PDM1 Debug
PDM1 Debug 1
PDM1 Debug 2
PDM1 Debug 3
PDM1 Debug 4
#PDM1 Diagnostics
PDM1 Input Voltage (V)
PDM1 5V Out Voltage (V)
PDM1 Temperature (C)
PDM1 Total Current (A)
PDM1 Total faults
PDM1 Last fault output
PDM1 ECU con state
PDM1 Ign On state
PDM1 Brake Light
#PDM1 Inputs
PDM1 In 1 Voltage (V)
PDM1 In 2 Voltage (V)
PDM1 In 3 Voltage (V)
PDM1 In 4 Voltage (V)
PDM1 In 5 Voltage (V)
PDM1 In 6 Voltage (V)
PDM1 In 7 Voltage (V)
PDM1 In 1 State
PDM1 In 2 State
PDM1 In 3 State
PDM1 In 4 State
PDM1 In 5 State
PDM1 In 6 State
PDM1 In 7 State
#PDM1 Internal Outputs
PDM1 Internal Output 1
PDM1 Internal Output 2
PDM1 Internal Output 3
PDM1 Internal Output 4
PDM1 Internal Output 5
PDM1 Internal Output 6
PDM1 Internal Output 7
PDM1 Internal Output 8
PDM1 Internal Output 9
PDM1 Internal Output 10
#PDM1 Keypad
PDM1 Keypad 1 Button 1 State
PDM1 Keypad 1 Button 2 State
PDM1 Keypad 1 Button 3 State
PDM1 Keypad 1 Button 4 State
PDM1 Keypad 1 Button 5 State
PDM1 Keypad 1 Button 6 State
PDM1 Keypad 1 Button 7 State
PDM1 Keypad 1 Button 8 State
PDM1 Keypad 1 Button 9 State
PDM1 Keypad 1 Button 10 State
PDM1 Keypad 1 Button 11 State
PDM1 Keypad 1 Button 12 State
PDM1 Keypad 1 Button 13 State
PDM1 Keypad 1 Button 14 State
PDM1 Keypad 1 Button 15 State
PDM1 Keypad 2 Button 1 State
PDM1 Keypad 2 Button 2 State
PDM1 Keypad 2 Button 3 State
PDM1 Keypad 2 Button 4 State
PDM1 Keypad 2 Button 5 State
PDM1 Keypad 2 Button 6 State
PDM1 Keypad 2 Button 7 State
PDM1 Keypad 2 Button 8 State
PDM1 Keypad 2 Button 9 State
PDM1 Keypad 2 Button 10 State
PDM1 Keypad 2 Button 11 State
PDM1 Keypad 2 Button 12 State
PDM1 Keypad 2 Button 13 State
PDM1 Keypad 2 Button 14 State
PDM1 Keypad 2 Button 15 State
#PDM1 Outputs
PDM1 Out 1 Voltage (V)
PDM1 Out 2 Voltage (V)
PDM1 Out 3 Voltage (V)
PDM1 Out 4 Voltage (V)
PDM1 Out 5 Voltage (V)
PDM1 Out 6 Voltage (V)
PDM1 Out 7 Voltage (V)
PDM1 Out 8 Voltage (V)
PDM1 Out 9 Voltage (V)
PDM1 Out 10 Voltage (V)
PDM1 Out 11 Voltage (V)
PDM1 Out 12 Voltage (V)
PDM1 Out 13 Voltage (V)
PDM1 Out 14 Voltage (V)
PDM1 Out 15 Voltage (V)
PDM1 Out 16 Voltage (V)
PDM1 Out 17 Voltage (V)
PDM1 Out 18 Voltage (V)
PDM1 Out 19 Voltage (V)
PDM1 Out 20 Voltage (V)
PDM1 Out 1 Current (A)
PDM1 Out 2 Current (A)
PDM1 Out 3 Current (A)
PDM1 Out 4 Current (A)
PDM1 Out 5 Current (A)
PDM1 Out 6 Current (A)
PDM1 Out 7 Current (A)
PDM1 Out 8 Current (A)
PDM1 Out 9 Current (A)
PDM1 Out 10 Current (A)
PDM1 Out 11 Current (A)
PDM1 Out 12 Current (A)
PDM1 Out 13 Current (A)
PDM1 Out 14 Current (A)
PDM1 Out 15 Current (A)
PDM1 Out 16 Current (A)
PDM1 Out 17 Current (A)
PDM1 Out 18 Current (A)
PDM1 Out 19 Current (A)
PDM1 Out 20 Current (A)
PDM1 Out 1 State (%)
PDM1 Out 2 State (%)
PDM1 Out 3 State (%)
PDM1 Out 4 State (%)
PDM1 Out 5 State (%)
PDM1 Out 6 State (%)
PDM1 Out 7 State (%)
PDM1 Out 8 State (%)
PDM1 Out 9 State (%)
PDM1 Out 10 State (%)
PDM1 Out 11 State (%)
PDM1 Out 12 State (%)
PDM1 Out 13 State (%)
PDM1 Out 14 State (%)
PDM1 Out 15 State (%)
PDM1 Out 16 State (%)
PDM1 Out 17 State (%)
PDM1 Out 18 State (%)
PDM1 Out 19 State (%)
PDM1 Out 20 State (%)
#PDM1 Switch Decoder
PDM1 Switch Decoder 1 In 1
PDM1 Switch Decoder 1 In 2
PDM1 Switch Decoder 1 In 3
PDM1 Switch Decoder 1 In 4
PDM1 Switch Decoder 1 Voltage Error (mV)
PDM1 Switch Decoder 2 In 1
PDM1 Switch Decoder 2 In 2
PDM1 Switch Decoder 2 In 3
PDM1 Switch Decoder 2 In 4
PDM1 Switch Decoder 2 Voltage Error (mV)
#PDM2 Analog Inputs
PDM2 AIN1
PDM2 AIN2
PDM2 AIN3
PDM2 AIN4
PDM2 AIN5
PDM2 AIN6
PDM2 AIN7
#PDM2 Bit Builders
PDM2 Bit Builder 1
PDM2 Bit Builder 2
PDM2 Bit Builder 3
PDM2 Bit Builder 4
PDM2 Bit Builder 5
PDM2 Bit Builder 6
#PDM2 CAN Inputs
PDM2 User CAN1
PDM2 User CAN2
PDM2 User CAN3
PDM2 User CAN4
PDM2 User CAN5
PDM2 User CAN6
PDM2 User CAN7
PDM2 User CAN8
PDM2 User CAN9
PDM2 User CAN10
PDM2 User CAN11
PDM2 User CAN12
#PDM2 Counters
PDM2 Counter 1
PDM2 Counter 2
PDM2 Counter 3
PDM2 Counter 4
PDM2 Counter 5
PDM2 Counter 6
#PDM2 Debug
PDM2 Debug 1
PDM2 Debug 2
PDM2 Debug 3
PDM2 Debug 4
#PDM2 Diagnostics
PDM2 Input Voltage (V)
PDM2 5V Out Voltage (V)
PDM2 Temperature (C)
PDM2 Total Current (A)
PDM2 Total faults
PDM2 Last fault output
PDM2 ECU con state
PDM2 Ign On state
PDM2 Brake Light
#PDM2 Inputs
PDM2 In 1 Voltage (V)
PDM2 In 2 Voltage (V)
PDM2 In 3 Voltage (V)
PDM2 In 4 Voltage (V)
PDM2 In 5 Voltage (V)
PDM2 In 6 Voltage (V)
PDM2 In 7 Voltage (V)
PDM2 In 1 State
PDM2 In 2 State
PDM2 In 3 State
PDM2 In 4 State
PDM2 In 5 State
PDM2 In 6 State
PDM2 In 7 State
#PDM2 Internal Outputs
PDM2 Internal Output 1
PDM2 Internal Output 2
PDM2 Internal Output 3
PDM2 Internal Output 4
PDM2 Internal Output 5
PDM2 Internal Output 6
PDM2 Internal Output 7
PDM2 Internal Output 8
PDM2 Internal Output 9
PDM2 Internal Output 10
#PDM2 Keypad
PDM2 Keypad 1 Button 1 State
PDM2 Keypad 1 Button 2 State
PDM2 Keypad 1 Button 3 State
PDM2 Keypad 1 Button 4 State
PDM2 Keypad 1 Button 5 State
PDM2 Keypad 1 Button 6 State
PDM2 Keypad 1 Button 7 State
PDM2 Keypad 1 Button 8 State
PDM2 Keypad 1 Button 9 State
PDM2 Keypad 1 Button 10 State
PDM2 Keypad 1 Button 11 State
PDM2 Keypad 1 Button 12 State
PDM2 Keypad 1 Button 13 State
PDM2 Keypad 1 Button 14 State
PDM2 Keypad 1 Button 15 State
PDM2 Keypad 2 Button 1 State
PDM2 Keypad 2 Button 2 State
PDM2 Keypad 2 Button 3 State
PDM2 Keypad 2 Button 4 State
PDM2 Keypad 2 Button 5 State
PDM2 Keypad 2 Button 6 State
PDM2 Keypad 2 Button 7 State
PDM2 Keypad 2 Button 8 State
PDM2 Keypad 2 Button 9 State
PDM2 Keypad 2 Button 10 State
PDM2 Keypad 2 Button 11 State
PDM2 Keypad 2 Button 12 State
PDM2 Keypad 2 Button 13 State
PDM2 Keypad 2 Button 14 State
PDM2 Keypad 2 Button 15 State
#PDM2 Outputs
PDM2 Out 1 Voltage (V)
PDM2 Out 2 Voltage (V)
PDM2 Out 3 Voltage (V)
PDM2 Out 4 Voltage (V)
PDM2 Out 5 Voltage (V)
PDM2 Out 6 Voltage (V)
PDM2 Out 7 Voltage (V)
PDM2 Out 8 Voltage (V)
PDM2 Out 9 Voltage (V)
PDM2 Out 10 Voltage (V)
PDM2 Out 11 Voltage (V)
PDM2 Out 12 Voltage (V)
PDM2 Out 13 Voltage (V)
PDM2 Out 14 Voltage (V)
PDM2 Out 15 Voltage (V)
PDM2 Out 16 Voltage (V)
PDM2 Out 17 Voltage (V)
PDM2 Out 18 Voltage (V)
PDM2 Out 19 Voltage (V)
PDM2 Out 20 Voltage (V)
PDM2 Out 1 Current (A)
PDM2 Out 2 Current (A)
PDM2 Out 3 Current (A)
PDM2 Out 4 Current (A)
PDM2 Out 5 Current (A)
PDM2 Out 6 Current (A)
PDM2 Out 7 Current (A)
PDM2 Out 8 Current (A)
PDM2 Out 9 Current (A)
PDM2 Out 10 Current (A)
PDM2 Out 11 Current (A)
PDM2 Out 12 Current (A)
PDM2 Out 13 Current (A)
PDM2 Out 14 Current (A)
PDM2 Out 15 Current (A)
PDM2 Out 16 Current (A)
PDM2 Out 17 Current (A)
PDM2 Out 18 Current (A)
PDM2 Out 19 Current (A)
PDM2 Out 20 Current (A)
PDM2 Out 1 State (%)
PDM2 Out 2 State (%)
PDM2 Out 3 State (%)
PDM2 Out 4 State (%)
PDM2 Out 5 State (%)
PDM2 Out 6 State (%)
PDM2 Out 7 State (%)
PDM2 Out 8 State (%)
PDM2 Out 9 State (%)
PDM2 Out 10 State (%)
PDM2 Out 11 State (%)
PDM2 Out 12 State (%)
PDM2 Out 13 State (%)
PDM2 Out 14 State (%)
PDM2 Out 15 State (%)
PDM2 Out 16 State (%)
PDM2 Out 17 State (%)
PDM2 Out 18 State (%)
PDM2 Out 19 State (%)
PDM2 Out 20 State (%)
#PDM2 Switch Decoder
PDM2 Switch Decoder 1 In 1
PDM2 Switch Decoder 1 In 2
PDM2 Switch Decoder 1 In 3
PDM2 Switch Decoder 1 In 4
PDM2 Switch Decoder 1 Voltage Error (mV)
PDM2 Switch Decoder 2 In 1
PDM2 Switch Decoder 2 In 2
PDM2 Switch Decoder 2 In 3
PDM2 Switch Decoder 2 In 4
PDM2 Switch Decoder 2 Voltage Error (mV)
#PWM Module 2
PWMMod 2 Temperature (°C)
PWMMod 2 Current (A)
#PWM Module 3
PWMMod 3 Temperature (°C)
PWMMod 3 Current (A)
#PWM Module 4
PWMMod 4 Temperature (°C)
PWMMod 4 Current (A)
#PWM Module
PWMMod Temperature (°C)
PWMMod Current (A)
#Power Management
Target Speed (km/h)
Target RPM (RPM)
Tune Selector
Speed Deviation (km/h)
RPM Deviation (RPM)
Power Adder Adjustment
Power Management Enabled
Time after launch (s)
Time after shift (s)
#SENT
SENT1 CH1 data
SENT1 CH2 data
SENT2 CH1 data
SENT2 CH2 data
SENT1 CH1
SENT1 CH2
SENT2 CH1
SENT2 CH2
#Speed/Gear
VSS Speed (km/h)
VSS Gear
Delayed Gear
Wheel Setup
Wheelspeed Rear Left (km/h)
Wheelspeed Rear Right (km/h)
Wheelspeed Front Left (km/h)
Wheelspeed Front Right (km/h)
Transmission Input RPM (rpm)
Driveshaft RPM (rpm)
Undriven wheels avg spd (km/h)
Driven wheels avg spd (km/h)
Wheel Slip (%)
Clutch Slip (%)
GPS Speed (km/h)
Engine-Driveshaft Ratio
Driveshaft-Engine Ratio
Odometer (km)
Tripmeter 1 (km)
Tripmeter 2 (km)
Distance counter (m)
Propeller Theoretical Speed (km/h)
Propeller Slip (%)
Vehicle speed (km/h)
Gear
#Switch Decoder
Switch Decoder 1 In 1
Switch Decoder 1 In 2
Switch Decoder 1 In 3
Switch Decoder 1 In 4
Switch Decoder 1 Voltage Error (mV)
Switch Decoder 2 In 1
Switch Decoder 2 In 2
Switch Decoder 2 In 3
Switch Decoder 2 In 4
Switch Decoder 2 Voltage Error (mV)
#System States
Brake switch active
Clutch switch active
Antilag active
Antilag cooldown active
Launchcontrol stage
Shiftcut active
Analog gear position (%)
Downshift lockout
Throttle Blip Active
Throttle Blip Target RPM (rpm)
Throttle Blip Target Error (rpm)
Throttle Blip Revmatch RPM Limit (rpm)
Warning System Active
Warning System Channel
GP Limiter 1 RPM (rpm)
GP Limiter 2 RPM (rpm)
GP Limiter 3 RPM (rpm)
Speed Limiter Active
Speed Limiter Current (km/h)
User RPM Limiter Active
User Cut Table Active
Launch RPM
BMW Buttons
AC Active
Water/Methanol Inj Active
#Timers/Counters
Timer 1 (s)
Timer 2 (s)
Timer 3 (s)
Timer 4 (s)
Timer 5 (s)
Timer 6 (s)
Counter 1
Counter 2
Counter 3
Counter 4
Counter 5
Counter 6
#Traction Control
Target slip (%)
Power limit (%)
Tractioncontrol Reached
Tractioncontrol Enabled
#Trigger Debug
Lasttooth ticks (µs)
Lasttooth angle (°)
Lasttooth corr (µs/°)
Sync without cam
TIM5 stop interrupt
Fuelcalc Tooth1
Fuelcalc Time1
Fuel late event
Spark late event
Dwell late event
Fuel extention count
Spark event angle
Dwell event angle
Sparkcalc Tooth1
Sparkcalc Time1
Dwellcalc Tooth1
Dwellcalc Time1
Dwell tooth retrig
Spark tooth retrig
Fuel tooth retrig
Fuel event reorder
Spark late handled
Dwell late handled
Spark late length
Dwell late length
Pulse Time Trigger (µs)
Pulse Time Cam (µs)
Cnt at sync loss
Tick at sync loss 0 (µs)
Tick at sync loss 1 (µs)
Tick at sync loss 2 (µs)
Tick at sync loss 3 (µs)
Tick at sync loss 4 (µs)
Tick at sync loss 5 (µs)
Tick at sync loss 6 (µs)
Cam at sync loss 0 (ms)
Cam at sync loss 1 (ms)
Cam at sync loss 2 (ms)
Cam at sync loss 3 (ms)
Cam at sync loss 4 (ms)
Cam at sync loss 5 (ms)
AVG time (µs)
Short trigger cntr
Adaptive level (%)
Trigger Duty (%)
Home Duty (%)
#Trigger
In Sync
Trigger counter
Home counter
Lost sync count
Last sync error
Home position (%)
Filter counter trig
Filter counter home
#Trigger/Pulse inputs
Trig Voltage Max (V)
Trig Voltage Min (V)
Trig Arm Voltage (V)
Home Voltage Max (V)
Home Voltage Min (V)
Home Arm Voltage (V)
Pulse 1 Voltage Max (V)
Pulse 2 Voltage Max (V)
Pulse 3 Voltage Max (V)
Pulse 4 Voltage Max (V)
Pulse 5 Voltage Max (V)
Pulse 6 Voltage Max (V)
Pulse 7 Voltage Max (V)
Pulse 8 Voltage Max (V)
Pulse 1 Voltage Min (V)
Pulse 2 Voltage Min (V)
Pulse 3 Voltage Min (V)
Pulse 4 Voltage Min (V)
Pulse 5 Voltage Min (V)
Pulse 6 Voltage Min (V)
Pulse 7 Voltage Min (V)
Pulse 8 Voltage Min (V)
Pulse 1 Arm Voltage (V)
Pulse 2 Arm Voltage (V)
Pulse 3 Arm Voltage (V)
Pulse 4 Arm Voltage (V)
Pulse 5 Arm Voltage (V)
Pulse 6 Arm Voltage (V)
Pulse 7 Arm Voltage (V)
Pulse 8 Arm Voltage (V)
#Turbo speed
Turbo 1 RPM
Turbo 2 RPM
#User CAN inputs
User CAN1
User CAN2
User CAN3
User CAN4
User CAN5
User CAN6
User CAN7
User CAN8
User CAN9
User CAN10
User CAN11
User CAN12
User CAN13
User CAN14
User CAN15
User CAN16
User CAN17
User CAN18
User CAN19
User CAN20
User CAN21
User CAN22
User CAN23
User CAN24
User CAN25
User CAN26
User CAN27
User CAN28
User CAN29
User CAN30
User CAN31
User CAN32
User CAN33
User CAN34
User CAN35
User CAN36
#User PID
User PID 1 Duty (%)
User PID 2 Duty (%)
User PID 3 Duty (%)
User PID 4 Duty (%)
User PID 1 Target
User PID 2 Target
User PID 3 Target
User PID 4 Target
User PID 1 Error
User PID 2 Error
User PID 3 Error
User PID 4 Error
Stepper Motor Target % (%)
Stepper Motor Target Step
Stepper Motor Position
#User PWM Channels
User PWM Table 1 (%)
User PWM Table 2 (%)
User PWM Table 3 (%)
User PWM Table 4 (%)
User PWM Table 5 (%)
User PWM Table 6 (%)
#User Scripts
Script 1
Script 2
Script 3
Script 4
Script 5
Script 6
Script 7
Script 8
Script 9
Script 10
Script 11
Script 12
Script 13
Script 14
Script 15
Script 16
Script 17
Script 18
Script 19
Script 20
Script 21
Script 22
Script 23
Script 24
Script 25
Script 26
Script 27
Script 28
Script 29
Script 30
Script 31
Script 32
Script 33
Script 34
Script 35
Script 36
Script 37
Script 38
Script 39
Script 40
Script 41
Script 42
Script 43
Script 44
Script 45
Script 46
Script 47
Script 48
Script 49
Script 50
Script 51
Script 52
Script 53
Script 54
Script 55
Script 56
Script 57
Script 58
Script 59
Script 60
Script 61
Script 62
Script 63
Script 64
Script 65
Script 66
Script 67
Script 68
Script 69
Script 70
Script 71
Script 72
Script 73
Script 74
Script 75
Script 76
Script 77
Script 78
Script 79
Script 80
Script 81
Script 82
Script 83
Script 84
Script 85
Script 86
Script 87
Script 88
Script 89
Script 90
Script 91
Script 92
Script 93
Script 94
Script 95
Script 96
Script State 1
Script State 2
Script State 3
Script State 4
Script Memory (%)
#User Tables
User table 1
User table 2
User table 3
User table 4
User table 5
User table 6
User table 7
User table 8
User table 9
User table 10
User table 11
User table 12
User table 13
User table 14
User table 15
User table 16
User table 17
User table 18
User table 19
User table 20
#VVT PID
Intake cam 1 P Term (%)
Exhaust cam 1 P Term (%)
Intake cam 2 P Term (%)
Exhaust cam 2 P Term (%)
Intake cam 1 I Term (%)
Exhaust cam 1 I Term (%)
Intake cam 2 I Term (%)
Exhaust cam 2 I Term (%)
Intake cam 1 D Term (%)
Exhaust cam 1 D Term (%)
Intake cam 2 D Term (%)
Exhaust cam 2 D Term (%)
#VVT
Intake cam 1 position (°)
Exhaust cam 1 position (°)
Intake cam 2 position (°)
Exhaust cam 2 position (°)
Intake cam 1 ctrl duty (%)
Exhaust cam 1 ctrl duty (%)
Intake cam 2 ctrl duty (%)
Exhaust cam 2 ctrl duty (%)
Intake cam 1 target error (°)
Exhaust cam 1 target error (°)
Intake cam 2 target error (°)
Exhaust cam 2 target error (°)
Intake cam 1 active (%)
Exhaust cam 1 active (%)
Intake cam 2 active (%)
Exhaust cam 2 active (%)
Intake cam target angle (°)
Exhaust cam target angle (°)
""";
}
