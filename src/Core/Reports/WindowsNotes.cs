using System.Diagnostics;
using System.Xml.Linq;

namespace JarvisDesktop.Reports;

public static class WindowsNotes
{
    public static List<string> Lines(DateTime since)
    {
        var result=new List<string>();
        try
        {
            var start=new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"System32","wevtutil.exe"),$"qe Application /q:\"*[System[TimeCreated[@SystemTime >= '{since.ToUniversalTime():o}'] and (Provider[@Name='Application Error'] or Provider[@Name='Application Hang'] or Provider[@Name='.NET Runtime'] or Provider[@Name='Windows Error Reporting'])]]\" /rd:true /c:80 /f:xml") {UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
            using var p=Process.Start(start)??throw new InvalidOperationException("wevtutil did not start"); string xml=p.StandardOutput.ReadToEnd();if(!p.WaitForExit(8000)){p.Kill(true);throw new TimeoutException("wevtutil exceeded 8 seconds");}if(p.ExitCode!=0)throw new InvalidOperationException("wevtutil exit code "+p.ExitCode+": "+Log.One(p.StandardError.ReadToEnd()));
            var wrapped=XDocument.Parse("<Events>"+xml+"</Events>");var groups=new Dictionary<string,(int count,DateTime first,DateTime last)>();
            foreach(var e in wrapped.Root!.Elements())try{string data=e.ToString();string? program=new[]{"JarvisDesktop.exe","msedgewebview2.exe","explorer.exe","dwm.exe","ShellExperienceHost.exe","StartMenuExperienceHost.exe","SearchHost.exe"}.FirstOrDefault(n=>data.Contains(n,StringComparison.OrdinalIgnoreCase));if(program==null)continue;DateTime t=DateTime.Parse(e.Descendants().First(x=>x.Name.LocalName=="TimeCreated").Attribute("SystemTime")!.Value).ToLocalTime();string provider=e.Descendants().First(x=>x.Name.LocalName=="Provider").Attribute("Name")!.Value;string what=Describe(e,provider);string key=$"{program}|{provider}|{what}";if(groups.TryGetValue(key,out var old))groups[key]=(old.count+1,t,old.last);else groups[key]=(1,t,t);}catch(Exception ex){result.Add("Event: not readable: "+ex.GetType().Name+" "+Log.One(ex.Message));}
            foreach(var x in groups.OrderByDescending(x=>x.Value.last)){var k=x.Key.Split('|',3); result.Add($"{x.Value.last:yyyy-MM-dd HH:mm:ss} {k[0]}: {k[2]}"+(x.Value.count>1?$"\n  {x.Value.count} times, the first at {x.Value.first:yyyy-MM-dd HH:mm:ss}":""));}
        }
        catch(Exception e){result.Add("Windows events: not readable: "+e.GetType().Name+" "+Log.One(e.Message));}
        return result;
    }
    static string Describe(XElement e,string provider)
    {
        var fields=e.Descendants().Where(x=>x.Name.LocalName=="Data").Select(x=>x.Value).ToArray();string all=string.Join(" ",fields);
        if(provider=="Application Error"){string code=fields.ElementAtOrDefault(6)??"unknown";string meaning=code.ToLowerInvariant() switch{"0xc0000005"=>"access violation","0xc0000374"=>"heap corruption","0xc0000409"=>"stack buffer overrun",_=>"exception"};return $"{meaning} ({code}), module {fields.ElementAtOrDefault(3)??"unknown"}+{fields.ElementAtOrDefault(7)??"unknown"}";}
        if(provider==".NET Runtime"){string report=fields.FirstOrDefault(x=>x.Contains("Exception Info:",StringComparison.OrdinalIgnoreCase))??all;string[] parts=report.Split("Exception Info:",StringSplitOptions.None);string body=Log.One(parts.Last().TrimStart().Split('\n')[0]);var stack=fields.SelectMany(x=>x.Split('\n')).Where(x=>x.TrimStart().StartsWith("at ")&&x.Contains("JarvisDesktop",StringComparison.OrdinalIgnoreCase)).Take(6);return body+string.Concat(stack.Select(x=>"\n  "+Log.One(x)));}
        return provider+": "+Log.One(all);
    }
}
