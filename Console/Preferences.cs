using System.Xml;
using System.Xml.Linq;
using System.Runtime.InteropServices;

namespace Tunuino;

internal sealed class Preferences
{
    internal static readonly Dictionary<string,string[]> Choices=new()
    {
        ["uiLanguage"]=["autoLang","English","Português","Deutsch"],
        ["pollSpeed"]=["fastPoll","slowPoll"],
        ["powerMode"]=["disabled","enabled"],
        ["tableSize"]=["smallTable","largeTable"],
        ["starterKey"]=["disabled"],
        ["wifiScan"]=["disabled"],
        ["tempUnit"]=["Celsius","Fahrenheit"],
        ["pressureUnit"]=["kPa","bar","psi"],
        ["speedUnit"]=["km/h","mph"],
        ["volumeUnit"]=["L / cc","US gal / in³"],
        ["distanceUnit"]=["m / km","ft / mi"],
        ["consumptionUnit"]=["L/100 km","km/L","mpg (US)","mpg (UK)"]
    };
    readonly Dictionary<string,string> values=Choices.ToDictionary(x=>x.Key,x=>x.Value[0]);
    internal string this[string key] {
        get=>values[key];
        set {
            if(!Choices[key].Contains(value)) throw new InvalidDataException();
            values[key]=value;
        }
    }
    internal static string Location=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Tunuino","preferences.xml");
    internal static Preferences Load(string path)
    {
        using var reader=XmlReader.Create(path,new XmlReaderSettings { DtdProcessing=DtdProcessing.Prohibit,
            XmlResolver=null,MaxCharactersInDocument=32768 });
        var root=XDocument.Load(reader).Root;
        if(root==null || root.Name!="TunuinoSettings" || (string?)root.Attribute("version")!="1" ||
           root.HasElements || root.Attributes().Count()!=Choices.Count+1) throw new InvalidDataException();
        var result=new Preferences();
        foreach(var key in Choices.Keys) result[key]=(string?)root.Attribute(key)??throw new InvalidDataException();
        return result;
    }
    internal void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            new XElement("TunuinoSettings",new XAttribute("version",1),
                values.Select(x=>new XAttribute(x.Key,x.Value))).Save(tmp);
            FrameworkApi.Move(tmp,path,true);
        }
        finally { if(File.Exists(tmp)) File.Delete(tmp); }
    }
    internal string Locale(string fallback)=>this["uiLanguage"] switch {
        "English"=>"en","Português"=>"pt","Deutsch"=>"de",_=>fallback };
    internal decimal PressureFactor=>this["pressureUnit"] switch { "bar"=>0.01m,"psi"=>0.14503773773m,_=>1m };
    internal int RowHeight=>this["tableSize"]=="largeTable"?34:25;
}

internal sealed class PowerPlan : IDisposable
{
    [DllImport("powrprof.dll")] static extern uint PowerGetActiveScheme(IntPtr key,out IntPtr scheme);
    [DllImport("powrprof.dll")] static extern uint PowerSetActiveScheme(IntPtr key,ref Guid scheme);
    [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);
    static Guid Active()
    {
        if(PowerGetActiveScheme(IntPtr.Zero,out var ptr)!=0) return Guid.Empty;
        try { return Marshal.PtrToStructure<Guid>(ptr); }
        finally { LocalFree(ptr); }
    }
    Guid original,applied;
    internal bool Enable()
    {
        original=Active();
        if(original==Guid.Empty) return false;
        Guid high=new("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");
        Guid ultimate=new("e9a42b02-d5df-448d-aa00-03f14749eb61");
        if(original==ultimate || original==high) return true;
        if(PowerSetActiveScheme(IntPtr.Zero,ref ultimate)==0) applied=ultimate;
        else if(PowerSetActiveScheme(IntPtr.Zero,ref high)==0) applied=high;
        return applied!=Guid.Empty;
    }
    public void Dispose()
    {
        if(applied!=Guid.Empty && Active()==applied) PowerSetActiveScheme(IntPtr.Zero,ref original);
        applied=Guid.Empty;
    }
}