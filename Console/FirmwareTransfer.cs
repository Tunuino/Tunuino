using System.Buffers.Binary;
using System.IO.Ports;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace Tunuino;

internal sealed partial class ProteusUsb
{
    internal record Image(byte[] Bytes,string Version);
    static uint Word(byte[] b,int at)=>BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(at));
    internal static Image Validate(byte[] b)
    {
        const uint address=0x08008200;
        if(b.Length is <940 or >98304 || b.Length%4!=0 ||
            !b.AsSpan(0,8).SequenceEqual("TNF42707"u8) || Word(b,8)!=1 ||
            Word(b,12)!=address || Word(b,16)!=b.Length-512 ||
            Word(b,28)!=Crc(b.AsSpan(0,28)) || Word(b,20)!=Crc(b.AsSpan(512)) ||
            b.AsSpan(32,480).ContainsAnyExcept((byte)255) || Word(b,512)!=0x2002fff0 ||
            Word(b,24) is <0x101 or >0xffffff) throw new InvalidDataException();
        for(int i=1;i<107;i++)
        {
            uint pc=Word(b,512+4*i);
            if(pc==0 && i!=1 && i!=15 && i!=83) continue;
            if((pc&1)==0 || pc<address+428 || pc>=address+Word(b,16)) throw new InvalidDataException();
        }
        return new(b,$"{b[26]}.{b[25]}.{b[24]}");
    }

    [DllImport("cfgmgr32.dll")]
    static extern uint CM_Get_Parent(out uint parent,uint node,uint flags);
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern uint CM_Get_Device_IDW(uint node,StringBuilder id,uint length,uint flags);

    // Composite USB interfaces have a generated instance ID. Use the parent UID.
    static string LoaderUid(string portName)
    {
        const string prefix=@"USB\VID_CAFE&PID_4002\";
        using var root=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\USB");
        foreach(string id in new[]{"VID_CAFE&PID_4002&MI_00","VID_CAFE&PID_4002"})
        {
            using var dev=root?.OpenSubKey(id);
            if(dev==null) continue;
            foreach(string instance in dev.GetSubKeyNames())
            {
                using var settings=dev.OpenSubKey(instance+@"\Device Parameters");
                if(settings?.GetValue("PortName") as string!=portName ||
                    CM_Locate_DevNodeW(out uint node,@"USB\"+id+@"\"+instance,0)!=0) continue;
                if(id.Contains("&MI_") && CM_Get_Parent(out node,node,0)!=0) continue;
                var name=new StringBuilder(256);
                if(CM_Get_Device_IDW(node,name,256,0)!=0) continue;
                string path=name.ToString();
                if(path.StartsWith(prefix,StringComparison.OrdinalIgnoreCase) && path.Length==prefix.Length+24 &&
                    path[prefix.Length..].All(Uri.IsHexDigit)) return path[prefix.Length..].ToUpperInvariant();
            }
        }
        throw new IOException();
    }

    internal static void SendImage(Image image,Action<byte[]> write,Func<string> read,Action<string> progress)
    {
        void Expect(string match) { if(read()!=match) throw new IOException(); }
        write("TNINFO000001"u8.ToArray());
        Expect("TUNUINO F427 0.7 BOOT 1");
        byte[] init=new byte[12];
        "TNUPDATE"u8.CopyTo(init);
        BinaryPrimitives.WriteInt32LittleEndian(init.AsSpan(8),image.Bytes.Length);
        write(init);
        Expect("SEND");
        progress("fwSend");
        write(image.Bytes);
        Expect("READY");
        progress("fwWrite");
        byte[] cmd=new byte[12];
        "TNCOMMIT"u8.CopyTo(cmd);
        image.Bytes.AsSpan(20,4).CopyTo(cmd.AsSpan(8));
        write(cmd);
    }

    internal State Install(Identity expected,Image image,Action<string> progress)
    {
        lock(gate)
        {
            try
            {
                if(expected.Firmware!="BOOT")
                {
                    if(Ports(true).Length!=0 || Poll().Board!=expected || port==null) throw new IOException();
                    var request=Frame("TUNUINO:BOOT"u8);
                    port.Write(request,0,request.Length);
                    Thread.Sleep(350);
                    Close();
                }
                string? loader=null;
                for(int i=0;i<80;i++)
                {
                    var found=Ports(true);
                    if(found.Length>1) throw new IOException();
                    if(found.Length==1) { loader=found[0]; break; }
                    Thread.Sleep(250);
                }
                if(loader==null || LoaderUid(loader)!=expected.Serial || Ports().Length!=0) throw new IOException();
                using(var device=new SerialPort(loader,115200){ReadTimeout=4000,WriteTimeout=6000,DtrEnable=true})
                {
                    device.Open();
                    if(LoaderUid(loader)!=expected.Serial) throw new IOException();
                    device.DiscardInBuffer();
                    SendImage(image,b=>device.Write(b,0,b.Length),device.ReadLine,progress);
                    Thread.Sleep(1500);
                }
                progress("fwVerify");
                for(int i=0;i<60;i++)
                {
                    Thread.Sleep(300);
                    if(Ports().Length!=1) continue;
                    var result=Poll();
                    if(result.Board==new Identity(image.Version,expected.Serial) &&
                        (result.Info!=null ? result.Info.Checksum==Word(image.Bytes,20)
                            : image.Version is "0.1.1" or "0.1.2")) return result;
                    throw new IOException();
                }
                throw new TimeoutException();
            }
            catch { Close(); throw; }
        }
    }
}