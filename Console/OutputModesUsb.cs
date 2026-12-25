using System.Buffers.Binary;

namespace Tunuino;

internal sealed partial class ProteusUsb
{
    internal record ModeRecord(uint Revision,bool Stored);
    static readonly byte[] ModeProfile=[79,77,48,49,7,5,12,1,2,2,16,3];
    internal static ModeRecord ParseModes(Identity board,byte[] packet){
        if(packet.Length!=BodySize+6||BinaryPrimitives.ReadUInt16BigEndian(packet)!=BodySize)
            throw new InvalidDataException();
        var body=packet.AsSpan(2,BodySize);
        if(!body.StartsWith("TNOMLIN1"u8)||FrameworkApi.ToHexString(body.Slice(8,12))!=board.Serial||
           Crc(body)!=BinaryPrimitives.ReadUInt32BigEndian(packet.AsSpan(BodySize+2))||
           !body.Slice(24,12).SequenceEqual(ModeProfile)||body[36]>1||body[37..].ContainsAnyExcept((byte)0))
            throw new InvalidDataException("Proteus v0.7 · OM01");
        uint revision=BinaryPrimitives.ReadUInt32LittleEndian(body[20..]);
        if(body[36]!=0&&revision==0)throw new InvalidDataException();
        return new(revision,body[36]==1);
    }
    internal ModeRecord ExchangeModes(Identity board,uint? revision=null){
        lock(gate){
            var state=Poll();
            if(state.Board!=board || port==null || !Version.TryParse(board.Firmware,out var version) ||
               version<new Version(0,1,43))throw new IOException("Proteus 0.1.43+");
            byte[] body=new byte[BodySize];
            FrameworkApi.FromHexString(board.Serial).CopyTo(body,8);
            "TNOMGET1"u8.CopyTo(body);
            if(!revision.HasValue)return ParseModes(board,Query(port,body,BodySize+6,6000));
            byte[] put=(byte[])body.Clone();
            "TNOMPUT1"u8.CopyTo(put);
            BinaryPrimitives.WriteUInt32LittleEndian(put.AsSpan(20),revision.Value);
            ModeProfile.CopyTo(put,24);
            var ack=ParseModes(board,Query(port,put,BodySize+6,8000));
            var check=ParseModes(board,Query(port,body,BodySize+6,6000));
            if(!check.Stored || ack!=check)throw new InvalidDataException("Output Modes readback");
            return check;
        }
    }
    internal static void VerifyModes(){
        var board=new Identity("0.1.43",new string('0',24));
        byte[] body=new byte[BodySize];
        "TNOMLIN1"u8.CopyTo(body);
        ModeProfile.CopyTo(body,24);
        if(ParseModes(board,Frame(body)).Stored)throw new InvalidDataException();
        body[20]=1;body[36]=1;
        var packet=Frame(body);
        if(ParseModes(board,packet)!=new ModeRecord(1,true))throw new InvalidDataException();
        packet[26]^=1;
        try{ParseModes(board,packet);throw new Exception("Invalid CRC");}catch(InvalidDataException){}
        body[29]=12;
        try{ParseModes(board,Frame(body));throw new Exception("12V accepted");}catch(InvalidDataException){}
    }
}
