namespace Tunuino;

internal sealed partial class StartWindow
{
    // Proteus F427 v0.7. Channel positions are also the existing JSON file numbers.
    internal sealed record InputPin(string Kind,string Connector,string Gpio)
    {
        public bool IsVr=>Kind.StartsWith("VR ",StringComparison.Ordinal);
        public bool IsTemperature=>Kind.StartsWith("Analog Temp ",StringComparison.Ordinal);
        public override string ToString()=>$"{Kind}  ·  {Connector}  ·  {Gpio}";
    }

    internal static readonly InputPin[] PulsePins=[
        new("Digital 1","B23-10","PC6"),
        new("Digital 2","B23-1","PE11"),
        new("Digital 3","B23-2","PE12"),
        new("Digital 4","B23-3","PE14"),
        new("Digital 5","B23-9","PE13"),
        new("Digital 6","B23-11","PE15"),
        new("VR 1","B23-5 (+) / 13 (−)","PE7"),
        new("VR 2","B23-4 (+) / 12 (−)","PE8")
    ];
    internal static readonly InputPin[] AnalogPins=[
        new("Analog Volt 1","W35-13","PC0"),
        new("Analog Volt 2","W35-24","PC1"),
        new("Analog Volt 3","W35-14","PC2"),
        new("Analog Volt 4","W35-25","PC3"),
        new("Analog Volt 5","W35-15","PA0"),
        new("Analog Volt 6","W35-26","PA1"),
        new("Analog Volt 7","W35-16","PA2"),
        new("Analog Volt 8","W35-27","PA3"),
        new("Analog Volt 9","W35-17","PA4"),
        new("Analog Volt 10","W35-28","PA5"),
        new("Analog Volt 11","W35-18","PA6"),
        new("Analog Temp 1","W35-19","PC4"),
        new("Analog Temp 2","W35-30","PC5"),
        new("Analog Temp 3","W35-20","PB0"),
        new("Analog Temp 4","W35-31","PB1")
    ];

    // Keep the original function IDs in storage even for a filtered selector.
    internal static bool PulseAllowed(InputPin pin,string function)=>
        !pin.IsVr || function is "No direct function" or "Vehicle speed sensor VSS (simple)" ||
        function.StartsWith("Trigger, ",StringComparison.Ordinal) ||
        function.StartsWith("Speedsensor ",StringComparison.Ordinal) ||
        function.StartsWith("VVT Cam pos.",StringComparison.Ordinal) ||
        function.StartsWith("Angle logger ",StringComparison.Ordinal) ||
        function.StartsWith("Turbo speed sensor ",StringComparison.Ordinal);

    private static int PulseIndex(InputPin pin,decimal stored)=>
        stored>=0&&stored<PulseFunctions.Length&&stored==decimal.Truncate(stored)
        &&PulseAllowed(pin,PulseFunctions[(int)stored])?(int)stored:0;
}
