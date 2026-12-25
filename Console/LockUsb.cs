using System.Buffers.Binary;
using System.Security.Cryptography;

namespace Tunuino;

internal sealed partial class ProteusUsb
{
    internal record Policy(uint Revision,bool Active,byte Mask,string Salt,string Name,string Contact,bool Open,string Challenge);
    // Open describes authentication for an active policy. An inactive ECU
    // reports both flags clear, including immediately after a USB reset.
    internal static bool RequiresUnlock(Policy? access)=>access is {Active:true,Open:false};
    internal enum LockChange { Set, Remove, Authenticate, Mask }

    static byte[] LockMessage(Identity board,ReadOnlySpan<byte> command,uint revision)
    {
        var b=new byte[BodySize];
        command.CopyTo(b);
        FrameworkApi.FromHexString(board.Serial).CopyTo(b,8);
        BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(20),revision);
        return b;
    }

    internal static Policy DecodePolicy(Identity board,byte[] packet)
    {
        if(packet.Length!=BodySize+6 || BinaryPrimitives.ReadUInt16BigEndian(packet)!=BodySize)
            throw new InvalidDataException();
        var b=packet.AsSpan(2,BodySize);
        if(!b.StartsWith("TNPOLI01"u8) || FrameworkApi.ToHexString(b.Slice(8,12))!=board.Serial ||
            Crc(b)!=BinaryPrimitives.ReadUInt32BigEndian(packet.AsSpan(BodySize+2)) ||
            b[24]>1 || b[25]>7 || b[234]>1 || b[105]!=0 || b[233]!=0 ||
            b[24]==0 && (b[25]!=0 || b[234]!=0)) throw new InvalidDataException();
        return new(BinaryPrimitives.ReadUInt32LittleEndian(b[20..]),b[24]==1,b[25],
            FrameworkApi.ToHexString(b.Slice(26,16)),Utf8.GetString(b.Slice(42,64)).TrimEnd('\0'),
            Utf8.GetString(b.Slice(106,128)).TrimEnd('\0'),b[234]==1,FrameworkApi.ToHexString(b.Slice(235,16)));
    }

    Policy ReadPolicy(Identity board,byte[] request) =>
        DecodePolicy(board,Query(port!,request,BodySize+6,6000));

    internal State ChangeLock(State expected,LockChange change,string password="",string name="",string contact="",byte mask=0)
    {
        lock(gate)
        {
            var state=Poll();
            if(state.Board is not Identity ecu || ecu!=expected.Board || state.Access is not Policy p ||
                p.Revision!=expected.Access?.Revision || port==null) throw new IOException();
            if(p.Active && !p.Open && change!=LockChange.Authenticate) throw new UnauthorizedAccessException();
            var b=LockMessage(ecu,change switch {
                LockChange.Authenticate=>"TNAUTH01"u8, LockChange.Mask=>"TNMASK01"u8, _=>"TNSETL01"u8
            },p.Revision);
            try {
                if(change==LockChange.Mask) b[25]=mask;
                if(change is LockChange.Set or LockChange.Authenticate)
                {
                    if(string.IsNullOrWhiteSpace(password)) throw new ArgumentException();
                    bool setup=change==LockChange.Set;
                    byte[] salt=setup?FrameworkApi.RandomBytes(16):FrameworkApi.FromHexString(p.Salt);
                    var key=Microsoft.AspNetCore.Cryptography.KeyDerivation.KeyDerivation.Pbkdf2(password,salt,Microsoft.AspNetCore.Cryptography.KeyDerivation.KeyDerivationPrf.HMACSHA256,600000,32);
                    try {
                        if(setup) {
                            if(string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(contact) ||
                                Utf8.GetByteCount(name)>63 || Utf8.GetByteCount(contact)>127) throw new ArgumentException();
                            b[24]=1; b[25]=p.Mask;
                            salt.CopyTo(b,26);
                            Utf8.GetBytes(name,b.AsSpan(42));
                            Utf8.GetBytes(contact,b.AsSpan(106));
                            key.CopyTo(b,234);
                        } else {
                            var input=new byte[40];
                            FrameworkApi.FromHexString(p.Challenge).CopyTo(input,0);
                            b.AsSpan(0,24).CopyTo(input.AsSpan(16));
                            FrameworkApi.Mac(key,input).CopyTo(b,24);
                        }
                    } finally { Array.Clear(key,0,key.Length); }
                }
                var result=ReadPolicy(ecu,b);
                if(change==LockChange.Remove ? result.Active : !result.Open ||
                    change==LockChange.Mask && result.Mask!=mask) throw new IOException();
                return state with {Access=result};
            } finally { Array.Clear(b,0,b.Length); }
        }
    }
}