using Microsoft.Win32;
using System.IO.Ports;
using System.Runtime.InteropServices;
using System.Buffers.Binary;
using System.Diagnostics;

namespace Tunuino;

internal sealed partial class ProteusUsb
{
    internal record Identity(string Firmware,string Serial);
    internal record Details(uint Checksum,byte Loader,byte Keys,byte Features);
    internal record State(string Status, Identity? Board = null,Details? Info = null,Policy? Access = null);

    internal static Details DecodeDetails(byte[] packet, Identity board)
    {
        if(packet.Length!=38 || BinaryPrimitives.ReadUInt16BigEndian(packet)!=32 ||
            !packet.AsSpan(2,8).SequenceEqual("TNINFO01"u8) ||
            BinaryPrimitives.ReadUInt32BigEndian(packet.AsSpan(34))!=Crc(packet.AsSpan(2,32)) ||
            FrameworkApi.ToHexString(packet.AsSpan(22,12))!=board.Serial) throw new IOException("TNINFO01");
        return new(BinaryPrimitives.ReadUInt32BigEndian(packet.AsSpan(10)),packet[14],packet[15],packet[16]);
    }
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern uint CM_Locate_DevNodeW(out uint node,string instance,uint flags);

    internal static bool Matches(string id) =>
        id.Equals("VID_CAFE&PID_4001",StringComparison.OrdinalIgnoreCase) ||
        id.StartsWith("VID_CAFE&PID_4001&MI_",StringComparison.OrdinalIgnoreCase);

    internal static string[] Ports(bool loader=false)
    {
        using var usb=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\USB");
        if(usb==null) return [];
        var active=SerialPort.GetPortNames();
        var result=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var id in usb.GetSubKeyNames().Where(id=>loader ? id is "VID_CAFE&PID_4002" or "VID_CAFE&PID_4002&MI_00" : Matches(id)))
        {
            using var device=usb.OpenSubKey(id);
            if(device==null) continue;
            foreach(var instance in device.GetSubKeyNames())
            {
                if(CM_Locate_DevNodeW(out _,@"USB\"+id+@"\"+instance,0)!=0) continue;
                using var settings=device.OpenSubKey(instance+@"\Device Parameters");
                if(settings?.GetValue("PortName") is string port && active.Contains(port,StringComparer.OrdinalIgnoreCase))
                    result.Add(port);
            }
        }
        return result.ToArray();
    }

    internal static uint Crc(ReadOnlySpan<byte> data)
    {
        uint crc=0xffffffff;
        foreach(byte b in data)
        {
            crc^=b;
            for(int i=0;i<8;i++) crc=(crc>>1)^((crc&1)!=0 ? 0xedb88320u : 0u);
        }
        return ~crc;
    }

    internal static byte[] Frame(ReadOnlySpan<byte> body)
    {
        var packet=new byte[body.Length+6];
        BinaryPrimitives.WriteUInt16BigEndian(packet,checked((ushort)body.Length));
        body.CopyTo(packet.AsSpan(2));
        BinaryPrimitives.WriteUInt32BigEndian(packet.AsSpan(body.Length+2),Crc(body));
        return packet;
    }

    internal static Identity? Decode(ReadOnlySpan<byte> packet)
    {
        if(packet.Length!=38 || BinaryPrimitives.ReadUInt16BigEndian(packet)!=32) return null;
        var body=packet.Slice(2,32);
        if(BinaryPrimitives.ReadUInt32BigEndian(packet[34..])!=Crc(body) ||
           !body.StartsWith("\0TUNUINO\x01\x01\x01\0\x07"u8)) return null;
        var uid=body[20..];
        if(!uid.ContainsAnyExcept((byte)0) || !uid.ContainsAnyExcept((byte)255)) return null;
        return new Identity($"{body[13]}.{body[14]}.{body[15]}",FrameworkApi.ToHexString(uid));
    }

    // TinyUSB CDC can overwrite queued TX bytes without DTR on multi-packet replies.
    internal static SerialPort CreatePort(string name) =>
        new(name,115200,Parity.None,8,StopBits.One){WriteTimeout=3000,DtrEnable=true};

    SerialPort? port;
    void Close()
    {
        var old=port;
        port=null;
        try { old?.Dispose(); } catch(IOException) {}
    }
    readonly object gate=new();
    State Poll()
    {
        if(paused)return new("offlineUsb");
        var names=Ports();
        if(names.Length!=1)
        {
            Close();
            if(names.Length==0 && Ports(true) is [var loader])
                return new("fwBoot",new Identity("BOOT",LoaderUid(loader)));
            return new(names.Length==0?"offlineUsb":"manyUsb");
        }
        if(port?.PortName!=names[0])
        {
            Close();
            port=CreatePort(names[0]);
            port.Open();
        }
        var packet=Query(port,"TUNUINO?"u8);
        if(Decode(packet) is not Identity board) { Close(); return new("invalidUsb"); }
        var details=packet.AsSpan(18,4).SequenceEqual("TN01"u8)
            ? DecodeDetails(Query(port,"TNINFO01"u8),board) : null;
        Policy? access=null;
        if(details!=null && (details.Features&8)!=0)
            access=ReadPolicy(board,LockMessage(board,"TNLOCK01"u8,0));
        return new("connectedUsb",board,details,access);
    }

    static byte[] Query(SerialPort port,ReadOnlySpan<byte> command,int length=38,int timeout=1500)
    {
        port.DiscardInBuffer();
        var request=Frame(command);
        try { port.Write(request,0,request.Length); }
        finally { Array.Clear(request,0,request.Length); }
        var packet=new byte[length];
        var timer=Stopwatch.StartNew();
        int received=0;
        while(received<packet.Length)
        {
            int remaining=timeout-(int)timer.ElapsedMilliseconds;
            if(remaining<=0) throw new TimeoutException();
            port.ReadTimeout=remaining;
            received+=port.Read(packet,received,packet.Length-received);
        }
        return packet;
    }

    internal volatile int PollInterval=2500;
    internal async Task Watch(Action<State> display,CancellationToken cancel)
    {
        try
        {
            while(!cancel.IsCancellationRequested)
            {
                lock(gate) {
                State state;
                try { state=Poll(); }
                catch(Exception e) when(e is IOException or InvalidDataException or TimeoutException or UnauthorizedAccessException
                    or InvalidOperationException or ArgumentException or System.Security.SecurityException)
                {
                    Close();
                    state=new(e is TimeoutException?"timeoutUsb":e is UnauthorizedAccessException?"busyUsb":"errorUsb");
                }
                if(cancel.IsCancellationRequested) break;
                display(state);
                }
                await wake.WaitAsync(port==null?900:PollInterval,cancel);
            }
        }
        catch(OperationCanceledException) when(cancel.IsCancellationRequested) {}
        finally { lock(gate) Close(); }
    }
}