using System.Buffers.Binary;
using System.Text;

namespace Tunuino;

internal sealed partial class ProteusUsb
{
    internal record Note(uint Revision,string Text);
    const int BodySize=2056;
    static readonly UTF8Encoding Utf8=new(false,true);

    internal static byte[] NoteRequest(Identity ecu,Note? edit)
    {
        byte[] body=new byte[BodySize];
        (edit==null?"TNREAD01"u8:"TNWRITE1"u8).CopyTo(body);
        FrameworkApi.FromHexString(ecu.Serial).CopyTo(body,8);
        if(edit!=null)
        {
            if(edit.Text.Contains('\0') || Utf8.GetByteCount(edit.Text)>2031)
                throw new ArgumentException();
            BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(20),edit.Revision);
            Utf8.GetBytes(edit.Text,body.AsSpan(24));
        }
        return body;
    }
    internal static Note DecodeNote(Identity ecu,byte[] packet)
    {
        if(packet.Length!=BodySize+6 || BinaryPrimitives.ReadUInt16BigEndian(packet)!=BodySize)
            throw new InvalidDataException();
        var body=packet.AsSpan(2,BodySize);
        if(!body.StartsWith("TNNOTE01"u8) || FrameworkApi.ToHexString(body.Slice(8,12))!=ecu.Serial ||
            Crc(body)!=BinaryPrimitives.ReadUInt32BigEndian(packet.AsSpan(BodySize+2))) throw new InvalidDataException();
        var text=body[24..];
        int end=text.IndexOf((byte)0);
        if(end<0 || text[end..].ContainsAnyExcept((byte)0)) throw new InvalidDataException();
        return new(BinaryPrimitives.ReadUInt32LittleEndian(body[20..]),Utf8.GetString(text[..end]));
    }

    internal Note ExchangeNote(Identity ecu,Note? edit)
    {
        var request=NoteRequest(ecu,edit);
        lock(gate)
        {
            var state=Poll();
            if(state.Board!=ecu || state.Info==null || (state.Info.Features&4)==0 || port==null)
                throw new IOException();
            var response=DecodeNote(ecu,Query(port,request,BodySize+6,6000));
            if(edit!=null && response.Text!=edit.Text) throw new InvalidDataException();
            return response;
        }
    }
}