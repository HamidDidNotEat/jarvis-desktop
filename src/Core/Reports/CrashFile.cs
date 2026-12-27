using System.Buffers.Binary;
using System.Diagnostics;
using System.Text;

namespace JarvisDesktop.Reports;

public static class CrashFile
{
    record Mod(ulong Start,uint Size,string Name);
    public static string? Explain(string file)
    {
        try
        {
            var info=new FileInfo(file);if(!info.Exists||info.Length<32||info.Length>64*1024*1024)return null;byte[] b=File.ReadAllBytes(file);uint U(int o)=>BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(o,4));ulong Q(int o)=>BinaryPrimitives.ReadUInt64LittleEndian(b.AsSpan(o,8));if(Encoding.ASCII.GetString(b,0,4)!="MDMP")return null;int n=checked((int)U(8)), at=checked((int)U(12));if(n>1000||at<0||at+n*12>b.Length)return null;var streams=new Dictionary<uint,(uint size,int off)>();for(int i=0;i<n;i++){int s=at+i*12;streams[U(s)]=(U(s+4),checked((int)U(s+8)));}if(!streams.TryGetValue(4,out var ms))return null;int mo=ms.off;if(mo<0||mo+ms.size>b.Length)return null;uint mc=U(mo);var mods=new List<Mod>();for(int i=0;i<mc&&i<5000;i++){int m=mo+4+checked(i*108);uint name=U(m+20);if(name+4>b.Length)continue;uint len=U((int)name);if(len>4096||name+4+len>b.Length)continue;string nm=Encoding.Unicode.GetString(b,checked((int)name+4),(int)len).TrimEnd('\0');mods.Add(new(Q(m),U(m+8),nm));}
            if(!streams.TryGetValue(6,out var es)||es.off+48>b.Length)return null;int e=es.off;uint code=U(e+8);ulong addr=Q(e+24);var mod=mods.FirstOrDefault(x=>addr>=x.Start&&addr-x.Start<x.Size);string where=mod==null?$"0x{addr:x}":$"{Path.GetFileName(mod.Name)}+0x{addr-mod.Start:x}";string meaning=code switch{0xc0000005=>"access violation",0xc0000374=>"heap corruption",0xc0000409=>"stack buffer overrun",0xc00000fd=>"stack overflow",_=>"exception"};string operation=code==0xc0000005&&U(e+32)>0?U(e+40) switch{0=>" while reading",1=>" while writing",8=>" while executing",_=>""}:"";string extras=string.Join(", ",mods.Where(x=>!x.Name.Contains("\\Windows\\",StringComparison.OrdinalIgnoreCase)&&!x.Name.Contains("edgewebview",StringComparison.OrdinalIgnoreCase)).Take(12).Select(x=>x.Name));string program=mods.FirstOrDefault(x=>x.Name.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))?.Name is string exe?Path.GetFileName(exe):Path.GetFileName(file);return $"{info.LastWriteTime:yyyy-MM-dd HH:mm:ss} {program}: {meaning} (0x{code:x8}){operation} address 0x{addr:x}, in {where}"+(extras.Length>0?"; modules from other companies: "+extras:"");
        }catch{return null;}
    }
    public static List<string> Lines(string dataFolder,DateTime since)
    {
        var rows=new List<string>();try{string dir=Path.Combine(dataFolder,"webview","EBWebView","Crashpad","reports");if(!Directory.Exists(dir))return rows;foreach(FileInfo f in Directory.GetFiles(dir,"*.dmp").Select(x=>new FileInfo(x)).Where(x=>x.LastWriteTime>=since).OrderByDescending(x=>x.LastWriteTime).Take(5)){try{rows.Add(Explain(f.FullName)??$"{f.LastWriteTime:yyyy-MM-dd HH:mm:ss} dump: not readable: invalid or unsupported minidump");}catch(Exception e){rows.Add($"{f.Name}: not readable: {e.GetType().Name} {Log.One(e.Message)}");}}}catch(Exception e){rows.Add("Crash files: not readable: "+e.GetType().Name+" "+Log.One(e.Message));}return rows;
    }
}
