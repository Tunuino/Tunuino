using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace Tunuino;

internal sealed partial class ProteusUsb
{
    internal record OutputRecord(uint Revision,byte[] Data);
    internal static OutputRecord ParseOutputs(Identity ecu,byte[] packet){
        if(packet.Length!=BodySize+6 || BinaryPrimitives.ReadUInt16BigEndian(packet)!=BodySize)
            throw new InvalidDataException();
        var body=packet.AsSpan(2,BodySize);
        if(!body.StartsWith("TNOCLIN1"u8)||FrameworkApi.ToHexString(body[8..20])!=ecu.Serial||
           Crc(body)!=BinaryPrimitives.ReadUInt32BigEndian(packet.AsSpan(BodySize+2))||
           body[116..].ContainsAnyExcept((byte)0))throw new InvalidDataException("Output Config USB");
        return new(BinaryPrimitives.ReadUInt32LittleEndian(body[20..]),body[24..116].ToArray());
    }
    internal OutputRecord ExchangeOutputs(Identity board,OutputRecord? edit=null){
        lock(gate){
            var state=Poll();
            if(state.Board!=board || port==null || !Version.TryParse(board.Firmware,out var version) ||
               version<new Version(0,1,42))throw new IOException("Proteus 0.1.42+");
            byte[] body=new byte[BodySize];
            FrameworkApi.FromHexString(board.Serial).CopyTo(body,8);
            "TNOCGET1"u8.CopyTo(body);
            if(edit==null)return ParseOutputs(board,Query(port,body,BodySize+6,6000));
            if(edit.Data.Length!=92)throw new InvalidDataException();
            byte[] put=(byte[])body.Clone();
            "TNOCPUT1"u8.CopyTo(put);
            BinaryPrimitives.WriteUInt32LittleEndian(put.AsSpan(20),edit.Revision);
            edit.Data.CopyTo(put,24);
            var ack=ParseOutputs(board,Query(port,put,BodySize+6,8000));
            var check=ParseOutputs(board,Query(port,body,BodySize+6,6000));
            if(check.Revision!=ack.Revision || !check.Data.SequenceEqual(edit.Data) ||
               !ack.Data.SequenceEqual(edit.Data))throw new InvalidDataException("Output Config readback");
            return check;
        }
    }
}

internal sealed partial class StartWindow
{
    private sealed class OutputCodec {
        readonly List<(string Id,string[] Choices)> fields=new();
        readonly byte[] digest;
        internal OutputCodec(){
            var names=new StringBuilder();
            foreach(var (bank,n) in new[]{("GP",16),("INJ",16),("IGN",12),("Virtual",12)}){
                var choices=OutputChoices(bank).Select(x=>x.Value).ToArray();
                names.Append(bank).Append('\0').Append(string.Join("\0",choices)).Append('\0');
                for(int i=1;i<=n;i++)fields.Add((bank+i,choices));
            }
            using var sha=SHA256.Create();
            digest=sha.ComputeHash(Encoding.UTF8.GetBytes(names.ToString()));
        }
        internal byte[] Encode(Dictionary<string,string> values){
            byte[] data=new byte[92];
            "OC01"u8.CopyTo(data);digest.CopyTo(data,4);
            int found=0;
            for(int i=0;i<fields.Count;i++){
                var (id,choices)=fields[i];
                if(!values.TryGetValue(id,out var value))continue;
                int index=Array.IndexOf(choices,value);
                if(index<0)throw new InvalidDataException(id);
                data[36+i]=checked((byte)(index+1));found++;
            }
            if(found!=values.Count)throw new InvalidDataException();
            return data;
        }
        internal Dictionary<string,string> Decode(byte[] data){
            if(data.Length!=92 || !data.AsSpan(0,4).SequenceEqual("OC01"u8) ||
                !data.Skip(4).Take(32).SequenceEqual(digest))throw new InvalidDataException("Output Config OC01");
            var result=new Dictionary<string,string>();
            for(int i=0;i<fields.Count;i++){
                var (id,choices)=fields[i];
                int v=data[36+i];
                if(v>choices.Length)throw new InvalidDataException(id);
                if(v!=0)result.Add(id,choices[v-1]);
            }
            return result;
        }
    }
    internal static void VerifyOutputStorage(){
        var codec=new OutputCodec();
        var sample=new Dictionary<string,string>{{"INJ1","Disabled"},{"IGN12","Ignition output"},{"Virtual12","Disabled"},{"GP16","Always on"}};
        var bytes=codec.Encode(sample);
        if(!codec.Encode(codec.Decode(bytes)).SequenceEqual(bytes)||codec.Decode(bytes).Count!=4)throw new InvalidDataException();
        var identity=new ProteusUsb.Identity("0.1.42",new string('0',24));
        var body=new byte[2056];
        "TNOCLIN1"u8.CopyTo(body);
        body[20]=3;bytes.CopyTo(body,24);
        var packet=ProteusUsb.Frame(body);
        var parsed=ProteusUsb.ParseOutputs(identity,packet);
        if(parsed.Revision!=3 || !parsed.Data.SequenceEqual(bytes))throw new InvalidDataException("Output readback");
        packet[62]^=1;
        try{ProteusUsb.ParseOutputs(identity,packet);throw new Exception("Invalid CRC accepted");}catch(InvalidDataException){}
        bytes[91]=255;
        try{codec.Decode(bytes);throw new Exception("Invalid slot accepted");}catch(InvalidDataException){}
        bytes[91]=0;bytes[4]^=1;
        try{codec.Decode(bytes);throw new Exception("Invalid catalogue accepted");}catch(InvalidDataException){}
    }
}
