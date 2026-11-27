using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using VividUnity;

public static class VerifyAllChartFiles
{
    public static void Main(string[] args)
    {
        var rows=new List<object>();
        int failed=0;
        string original="E:/SteamLibrary/steamapps/common/vividstasis/Charts";
        foreach(string path in Directory.GetFiles(original,"*.vsb",SearchOption.AllDirectories)
            .OrderBy(path=>path,StringComparer.Ordinal)) {
            string relative=path.Substring(original.Length+1).Replace('\\','/');
            var row=new Dictionary<string,object> {{"file",relative}};
            try {
                var chart=Chart.Load(path);
                row["notes"]=chart.notes.Length;row["end"]=chart.end;row["gimmicks"]=chart.hasGimmicks;
                row["controller"]=chart.effects?.controller??"";
                row["status"]="pass";
            }
            catch(Exception exception) {row["status"]="fail";row["error"]=exception.ToString();failed++;}
            rows.Add(row);
        }
        File.WriteAllText(Path.Combine(args[0],"Verification/original-chart-inventory.json"),
            new JavaScriptSerializer {MaxJsonLength=int.MaxValue}.Serialize(rows));
        Console.WriteLine("Original chart parsing: "+rows.Count+" files, "+failed+" failures.");
        Environment.ExitCode=failed==0?0:1;
    }
}
