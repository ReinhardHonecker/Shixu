using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace TriTime
{
    /// <summary>UTC transition instants from the same IANA snapshot used on older Android systems.</summary>
    internal sealed class CivilTimeRules
    {
        private static readonly long Epoch=new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).Ticks;
        private static readonly Dictionary<string,Lazy<CivilTimeRules>> Zones=new Dictionary<string,Lazy<CivilTimeRules>>();
        private static readonly long First,Limit;
        private readonly long[] _utcTicks;
        private readonly TimeSpan[] _offsets,_distinct;
        private readonly bool[] _summer;

        static CivilTimeRules()
        {
            using(var stream=typeof(CivilTimeRules).Assembly.GetManifestResourceStream("Shixu.Transitions"))
            using(var zip=new GZipStream(stream,CompressionMode.Decompress))
            using(var reader=new StreamReader(zip,Encoding.ASCII))
            {
                var header=reader.ReadLine().Split('\t');
                First=Ticks(header[1]);Limit=Ticks(header[2]);
                string line;
                while((line=reader.ReadLine())!=null)
                {
                    int tab=line.IndexOf('\t');
                    string data=line.Substring(tab+1);
                    var rules=new Lazy<CivilTimeRules>(()=>new CivilTimeRules(data));
                    foreach(string id in line.Substring(0,tab).Split('|'))Zones.Add(id,rules);
                }
            }
        }

        private static long Ticks(string seconds){return checked(Epoch+long.Parse(seconds,CultureInfo.InvariantCulture)*TimeSpan.TicksPerSecond);}
        internal static bool HasZone(string id){return Zones.ContainsKey(id);}
        internal static CivilTimeRules For(string id){return Zones[id].Value;}
        internal static bool Covers(DateTimeOffset instant){long t=instant.UtcTicks;return t>=First && t<Limit;}

        private CivilTimeRules(string data)
        {
            string[] list=data.Split(',');
            _utcTicks=new long[list.Length];_offsets=new TimeSpan[list.Length];_summer=new bool[list.Length];
            for(int i=0;i<list.Length;i++)
            {
                var part=list[i].Split(':');
                _utcTicks[i]=Ticks(part[0]);
                _offsets[i]=TimeSpan.FromSeconds(int.Parse(part[1],CultureInfo.InvariantCulture));
                _summer[i]=int.Parse(part[2],CultureInfo.InvariantCulture)>0;
            }
            _distinct=_offsets.Distinct().OrderByDescending(x=>x).ToArray();
        }
        private int Index(long ticks)
        {
            int i=Array.BinarySearch(_utcTicks,ticks);
            return i>=0?i:Math.Max(0,~i-1);
        }
        internal TimeSpan OffsetAt(DateTimeOffset instant){return _offsets[Index(instant.UtcTicks)];}
        internal bool IsSummer(DateTimeOffset instant){return _summer[Index(instant.UtcTicks)];}
        internal bool MatchesTransitions(TimeZoneInfo local,DateTimeOffset from,DateTimeOffset through)
        {
            for(int i=Index(from.UtcTicks)+1;i<_utcTicks.Length && _utcTicks[i]<=through.UtcTicks;i++)
            {
                var boundary=new DateTimeOffset(_utcTicks[i],TimeSpan.Zero);
                if(local.GetUtcOffset(boundary.AddTicks(-1))!=_offsets[i-1] ||
                   local.GetUtcOffset(boundary)!=_offsets[i])return false;
            }
            return true;
        }

        internal TimeSpan[] ValidOffsets(DateTime wall)
        {
            // Test actual UTC candidates. Equal offsets are deduplicated, earlier instant first.
            var valid=new List<TimeSpan>(2);
            foreach(TimeSpan offset in _distinct)
            {
                long t=wall.Ticks-offset.Ticks;
                if(t>=First && t<Limit && _offsets[Index(t)]==offset)valid.Add(offset);
            }
            return valid.ToArray();
        }
        internal DateTime AfterGap(DateTime wall)
        {
            for(int i=1;i<_utcTicks.Length;i++)
            {
                if(_offsets[i]<=_offsets[i-1])continue;
                long start=_utcTicks[i]+_offsets[i-1].Ticks;
                long end=_utcTicks[i]+_offsets[i].Ticks;
                if(wall.Ticks>=start && wall.Ticks<end)return wall.AddTicks(end-start);
            }
            throw new ArgumentOutOfRangeException("wall","请选择 1970 至 2100 年的日期。");
        }
    }
}
