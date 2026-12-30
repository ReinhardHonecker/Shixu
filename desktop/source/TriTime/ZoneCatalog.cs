using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace TriTime
{
    // One immutable selection at a time. The Beijing calendar is independent of all three clocks.
    public static class ZoneCatalog
    {
        private static readonly List<ZoneDefinition> Places = new List<ZoneDefinition>();
        private static readonly Dictionary<string,ZoneDefinition> ByKey =
            new Dictionary<string,ZoneDefinition>(StringComparer.OrdinalIgnoreCase);
        private static ReadOnlyCollection<ZoneDefinition> _selected;
        private static readonly int[] Accents = { unchecked((int)0xff99682e), unchecked((int)0xff176d67), unchecked((int)0xff596ba0) };
        private static readonly string[] OriginalKeys = { "china", "finland", "western" };
        private static TimeZoneInfo _cachedLocal;
        private static ZoneDefinition _cachedMatch;
        private static long _localMinute;
        private static int _localRevision;

        public static ZoneDefinition China { get { return ByKey["china"]; } }
        public static ZoneDefinition Finland { get { return ByKey["finland"]; } }
        public static ZoneDefinition Western { get { return ByKey["western"]; } }
        public static IList<ZoneDefinition> All { get { return _selected; } }
        public static IList<ZoneDefinition> Available { get; private set; }
        public static bool IsDefault { get { return All.Select(z=>z.Key).SequenceEqual(OriginalKeys); } }
        public static string LoadWarning { get; private set; }
        internal static int Revision { get; private set; }
        internal static event EventHandler Changed;

        static ZoneCatalog()
        {
            var zones = TimeZoneInfo.GetSystemTimeZones().ToDictionary(z=>z.Id, StringComparer.OrdinalIgnoreCase);
            using (Stream input=typeof(ZoneCatalog).Assembly.GetManifestResourceStream("Shixu.Cities"))
            {
                if(input==null)throw new InvalidDataException("时区目录缺失，请重新安装时序。");
                using(var reader=new StreamReader(input,Encoding.UTF8))
                {
                    string line;
                    while((line=reader.ReadLine())!=null)
                    {
                        if(line.Length==0 || line[0]=='#')continue;
                        string[] fields=line.Split('\t');
                        if(fields.Length!=8)throw new InvalidDataException("时区目录格式不正确。");
                        TimeZoneInfo zone;
                        // The bundled IANA rules also serve cities missing from older Windows versions.
                        if(!zones.TryGetValue(fields[4],out zone) && !CivilTimeRules.HasZone(fields[3]))continue;
                        int original=Array.IndexOf(OriginalKeys,fields[0]);
                        var item=new ZoneDefinition(fields[0],fields[1],fields[2],fields[3],fields[5],fields[6]+" "+fields[7],fields[4],zone,
                            Accents[original<0?1:original]);
                        Places.Add(item); ByKey.Add(item.Key,item);
                    }
                }
            }
            foreach(string key in OriginalKeys)
                if(!ByKey.ContainsKey(key))throw new InvalidDataException("缺少系统时区，请更新 Windows 时区数据。");
            Available=Places.AsReadOnly();
            _selected=Array.AsReadOnly(Defaults());
            LoadWarning="";
        }

        internal static ZoneDefinition[] Defaults(){return new[]{China,Finland,Western};}
        internal static int Accent(int index){return Accents[index];}
        internal static ZoneDefinition Lookup(string key)
        {
            if (string.Equals(key,"pacific",StringComparison.OrdinalIgnoreCase) ||
                string.Equals(key,"eastern",StringComparison.OrdinalIgnoreCase))key="western";
            ZoneDefinition value;
            return key!=null && ByKey.TryGetValue(key,out value)?value:null;
        }
        public static ZoneDefinition FindByKey(string key)
        {
            ZoneDefinition saved=Lookup(key);
            if(saved==null)return null;
            return All.FirstOrDefault(z=>z.Key==saved.Key);
        }
        public static ZoneDefinition DetectLocalZone(string localId)
        {
            if(string.IsNullOrEmpty(localId))return null;
            try{return MatchLocal(All,TimeZoneInfo.FindSystemTimeZoneById(localId),DateTimeOffset.UtcNow);}
            catch(TimeZoneNotFoundException){return null;}
            catch(InvalidTimeZoneException){return null;}
        }
        // The two WinForms clocks share this UI-thread cache, including a negative result.
        internal static ZoneDefinition LocalSelection(DateTimeOffset now)
        {
            TimeZoneInfo local=TimeZoneInfo.Local;
            long minute=now.UtcTicks/TimeSpan.TicksPerMinute;
            if(!object.ReferenceEquals(_cachedLocal,local) || _localRevision!=Revision || _localMinute!=minute)
            {
                _cachedMatch=MatchLocal(All,local,now);
                _cachedLocal=local;
                _localRevision=Revision;
                _localMinute=minute;
            }
            return _cachedMatch;
        }
        internal static ZoneDefinition MatchLocal(IEnumerable<ZoneDefinition> candidates,TimeZoneInfo local,DateTimeOffset now)
        {
            // One Windows ID can now cover several different IANA policies. Require
            // the current offset and check all seasons before labelling a city local.
            foreach(var city in candidates)
            {
                if(!string.Equals(city.WindowsId,local.Id,StringComparison.OrdinalIgnoreCase))continue;
                bool match=true;
                for(int month=0;month<=12;month++)
                {
                    DateTimeOffset sample=now.AddMonths(month);
                    if(city.OffsetAt(sample)!=local.GetUtcOffset(sample)){match=false;break;}
                }
                if(match && city.Rules.MatchesTransitions(local,now,now.AddYears(1)))return city;
            }
            return null;
        }
        internal static ZoneDefinition LocalChoice(IList<ZoneDefinition> draft,TimeZoneInfo local,DateTimeOffset now)
        {
            return MatchLocal(draft,local,now) ?? MatchLocal(Available,local,now);
        }
        internal static ZoneDefinition[] WithReplacement(IList<ZoneDefinition> input,int slot,ZoneDefinition item)
        {
            if(input==null || input.Count!=3 || slot<0 || slot>2 || item==null)throw new ArgumentException("请选择要替换的城市。");
            var next=input.ToArray();
            int existing=Array.FindIndex(next,z=>z.Key==item.Key);
            if(existing>=0)next[existing]=next[slot];
            next[slot]=item;
            return next;
        }
        private static ZoneDefinition[] Validate(IEnumerable<ZoneDefinition> items)
        {
            if(items==null)throw new ArgumentNullException("items");
            ZoneDefinition[] next=items.Select(x=>x==null?null:Lookup(x.Key)).ToArray();
            if(next.Length!=3 || next.Any(x=>x==null) || next.Select(x=>x.Key).Distinct().Count()!=3)
                throw new ArgumentException("请选择三个不同的城市。");
            return next;
        }
        internal static void Load(string dataRoot)
        {
            LoadWarning="";
            string path=Path.Combine(dataRoot,"clock-cities.txt");
            var next=Defaults();
            if(File.Exists(path))
            {
                try
                {
                    if(new FileInfo(path).Length>1024)throw new InvalidDataException();
                    string[] keys=File.ReadAllText(path,Encoding.UTF8).Trim().Split('|');
                    next=Validate(keys.Select(Lookup));
                }
                catch(Exception ex)
                {
                    if(!(ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is InvalidDataException))throw;
                    LoadWarning="无法载入保存的城市，已临时使用默认三地。请在「编辑城市」中重新选择。";
                }
            }
            Apply(next);
        }
        internal static void Save(IList<ZoneDefinition> values,string dataRoot)
        {
            ZoneDefinition[] next=Validate(values);
            if(dataRoot!=null)
            {
                Directory.CreateDirectory(dataRoot);
                string path=Path.Combine(dataRoot,"clock-cities.txt");
                string stage=path+"."+Guid.NewGuid().ToString("N")+".tmp";
                try
                {
                    File.WriteAllText(stage,string.Join("|",next.Select(z=>z.Key).ToArray()),new UTF8Encoding(false));
                    if(File.Exists(path))File.Replace(stage,path,null);else File.Move(stage,path);
                }
                finally{if(File.Exists(stage))File.Delete(stage);}
            }
            LoadWarning="";
            Apply(next);
        }
        private static void Apply(ZoneDefinition[] next)
        {
            if(_selected.SequenceEqual(next))return;
            _selected=Array.AsReadOnly(next);
            Revision++;
            EventHandler handler=Changed;
            if(handler!=null)handler(null,EventArgs.Empty);
        }

        internal static IList<ZoneDefinition> Search(string query,DateTimeOffset now)
        {
            string input=Normalize(query);
            if(input.Length==0)return Available;
            string offset=NormalizeOffset(input);
            return Places.Select((z,index)=>new {city=z,index,rank=offset==null?z.Match(input):
                (TimeMath.FormatOffset(z.OffsetAt(now)).Equals(offset,StringComparison.OrdinalIgnoreCase)?0:99)})
                .Where(x=>x.rank<99).OrderBy(x=>x.rank).ThenBy(x=>x.index).Select(x=>x.city).ToList();
        }
        internal static string Normalize(string value)
        {
            return (value??"").Trim().ToLowerInvariant().Replace(" ","").Replace("_","").Replace("−","-").Replace("：",":").Replace("＋","+");
        }
        private static string NormalizeOffset(string text)
        {
            if(text.StartsWith("utc") || text.StartsWith("gmt"))text=text.Substring(3);
            if(text.Length<2 || (text[0]!='+' && text[0]!='-'))return null;
            string[] pair=text.Substring(1).Split(':');
            if(pair.Length==1 && pair[0].Length>=3)
                pair=new[]{pair[0].Substring(0,pair[0].Length-2),pair[0].Substring(pair[0].Length-2)};
            int hours,minutes=0;
            if(pair.Length>2 || !int.TryParse(pair[0],NumberStyles.None,CultureInfo.InvariantCulture,out hours) || hours>14 ||
                (pair.Length==2 && (!int.TryParse(pair[1],NumberStyles.None,CultureInfo.InvariantCulture,out minutes)||minutes>=60)))return null;
            return "UTC"+(hours+minutes==0?'+':text[0])+hours.ToString("00")+":"+minutes.ToString("00");
        }
    }
}
