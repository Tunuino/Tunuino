using System.Drawing.Drawing2D;
using System.Security.Cryptography;

namespace Tunuino;

internal static class FrameworkApi
{
    internal static HashSet<T> ToHashSet<T>(this IEnumerable<T> items,IEqualityComparer<T>? comparer=null)=>new(items,comparer);
    internal static T Clamp<T>(T value,T min,T max) where T:IComparable<T>{
        if(min.CompareTo(max)>0) throw new ArgumentException();
        return value.CompareTo(min)<0?min:value.CompareTo(max)>0?max:value;
    }
    internal static void Move(string source,string target,bool replace){
        if(replace && File.Exists(target))File.Replace(source,target,null);
        else File.Move(source,target);
    }
    internal static DirectoryInfo Temp(string prefix)=>Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),prefix+Guid.NewGuid().ToString("N")));
    internal static string ToHexString(ReadOnlySpan<byte> b)=>BitConverter.ToString(b.ToArray()).Replace("-","");
    internal static byte[] FromHexString(string s){
        if(s.Length%2!=0||s.Any(c=>!Uri.IsHexDigit(c)))throw new FormatException();
        var result=new byte[s.Length/2];
        for(int i=0;i<result.Length;i++)result[i]=Convert.ToByte(s.Substring(2*i,2),16);
        return result;
    }
    internal static byte[] RandomBytes(int size){
        var b=new byte[size];using var rng=RandomNumberGenerator.Create();rng.GetBytes(b);return b;
    }
    internal static byte[] Mac(byte[] key,byte[] input){using var h=new HMACSHA256(key);return h.ComputeHash(input);}
    internal static byte[] Hash(byte[] bytes){using var h=SHA256.Create();return h.ComputeHash(bytes);}
    internal static IEnumerable<T[]> Chunk<T>(this T[] a,int n){
        if(n<1)throw new ArgumentOutOfRangeException(nameof(n));
        for(int i=0;i<a.Length;i+=n){var b=new T[Math.Min(n,a.Length-i)];Array.Copy(a,i,b,0,b.Length);yield return b;}
    }
    static GraphicsPath Round(Rectangle r,Size s){
        var p=new GraphicsPath();
        int w=Math.Min(r.Width,2*s.Width),h=Math.Min(r.Height,2*s.Height);
        if(w<=0||h<=0){p.AddRectangle(r);return p;}
        p.AddArc(r.Left,r.Top,w,h,180,90);p.AddArc(r.Right-w,r.Top,w,h,270,90);
        p.AddArc(r.Right-w,r.Bottom-h,w,h,0,90);p.AddArc(r.Left,r.Bottom-h,w,h,90,90);
        p.CloseFigure();return p;
    }
    internal static void DrawRoundedRectangle(this Graphics g,Pen pen,Rectangle r,Size s){using var p=Round(r,s);g.DrawPath(pen,p);}
    internal static void FillRoundedRectangle(this Graphics g,Brush brush,Rectangle r,Size s){using var p=Round(r,s);g.FillPath(brush,p);}

    internal static V GetValueOrDefault<K,V>(this IDictionary<K,V> d,K key,V fallback=default!)=>d.TryGetValue(key,out var result)?result:fallback;
    internal static void Deconstruct<K,V>(this KeyValuePair<K,V> p,out K k,out V v){k=p.Key;v=p.Value;}
    internal static IEnumerable<(A First,B Second)> Zip<A,B>(this IEnumerable<A> a,IEnumerable<B> b)=>a.Zip(b,(x,y)=>(x,y));
    internal static IEnumerable<T[]> Chunk<T>(this IEnumerable<T> a,int count)=>a.ToArray().Chunk(count);
    internal static IEnumerable<T> Order<T>(this IEnumerable<T> a)=>a.OrderBy(x=>x);
    internal static IEnumerable<T> OrderDescending<T>(this IEnumerable<T> a)=>a.OrderByDescending(x=>x);
    internal static IEnumerable<T> Append<T>(this IEnumerable<T> a,T item)=>a.Concat(new[]{item});
    internal static IEnumerable<T> Prepend<T>(this IEnumerable<T> a,T item)=>new[]{item}.Concat(a);
    internal static IEnumerable<T> TakeLast<T>(this IEnumerable<T> a,int n)=>a.Reverse().Take(n).Reverse();
    internal static bool ContainsAnyExcept(this Span<byte> a,byte v)=>ContainsAnyExcept((ReadOnlySpan<byte>)a,v);
    internal static bool ContainsAnyExcept(this ReadOnlySpan<byte> a,byte v){foreach(var b in a)if(b!=v)return true;return false;}
    internal static int LogicalToDeviceUnits(this Panel panel,int v){
        using var g=Graphics.FromHwnd(panel.IsHandleCreated?panel.Handle:IntPtr.Zero);
        return (int)Math.Round(v*g.DpiX/96);
    }
    internal static void ReadExactly(this Stream s,byte[] buf){
        for(int i=0;i<buf.Length;){int n=s.Read(buf,i,buf.Length-i);if(n==0)throw new EndOfStreamException();i+=n;}
    }
    internal static Task WriteAsync(this Stream stream,byte[] b)=>stream.WriteAsync(b,0,b.Length);
    internal static string RandomText(string abc,int length){
        if(abc.Length<1||abc.Length>256)throw new ArgumentException();
        using var rng=RandomNumberGenerator.Create();
        var result=new char[length];var b=new byte[1];
        for(int i=0;i<length;){rng.GetBytes(b);if(b[0]<256-256%abc.Length)result[i++]=abc[b[0]%abc.Length];}
        return new string(result);
    }
    internal static string GetString(this System.Text.Encoding encoding,ReadOnlySpan<byte> b)=>encoding.GetString(b.ToArray());
    internal static string GetString(this System.Text.Encoding encoding,Span<byte> b)=>encoding.GetString(b.ToArray());
    internal static void GetBytes(this System.Text.Encoding encoding,string text,Span<byte> output)=>encoding.GetBytes(text).AsSpan().CopyTo(output);
}
internal sealed class CueBox:TextBox {
    [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
    static extern IntPtr SendMessage(IntPtr hwnd,int message,IntPtr wp,string lp);
    internal string PlaceholderText {get;set;}="";
    protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);SendMessage(Handle,0x1501,IntPtr.Zero,PlaceholderText);}
}
