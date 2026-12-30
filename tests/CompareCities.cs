using System;
using System.IO;
using System.Globalization;
using TriTime;
class CompareCities
{
    static void Main(string[] args){
        int count=0;
        var epoch=new DateTimeOffset(1970,1,1,0,0,0,TimeSpan.Zero);
        foreach(var line in File.ReadLines(args[0])){
            var field=line.Split('\t');
            var city=ZoneCatalog.Lookup(field[0]);
            var instant=epoch.AddSeconds(long.Parse(field[1],CultureInfo.InvariantCulture));
            var moment=TimeMath.At(city,instant);
            if((int)moment.Offset.TotalSeconds!=int.Parse(field[2]))throw new Exception("Offset differs "+line);
            if(moment.IsDaylight!=(field[4]=="1"))throw new Exception("Summer label differs "+line);
            var resolved=TimeMath.ConvertFromWall(city,moment.Wall,field[3]=="1");
            if(resolved.Utc!=instant)throw new Exception("Reverse differs "+line+" at "+moment.Wall+" actual "+resolved.Utc);
            count++;
        }
        Console.WriteLine("Windows: "+count+" offsets, seasonal labels and local-time round trips match IANA snapshots.");
    }
}
