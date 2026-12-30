using System;
using System.Linq;

namespace TriTime
{
    public sealed class ZoneDefinition
    {
        public string Key {get;private set;}
        public string DisplayName {get;private set;}
        public string PlaceName {get;private set;}
        public string Region {get;private set;}
        public string IanaId {get;private set;}
        public string ShortName {get;private set;}
        public string WindowsId {get;private set;}
        public string StandardAbbreviation {get;private set;}
        public string DaylightAbbreviation {get;private set;}
        public int AccentArgb {get;private set;}
        public bool NeverHasDaylightSaving {get{return Zone!=null && !Zone.SupportsDaylightSavingTime;}}
        public TimeZoneInfo Zone {get;private set;}
        public string FullName {get{return Region==PlaceName?PlaceName:Region+" · "+PlaceName;}}
        private readonly string _index;
        private readonly string[] _words;

        internal ZoneDefinition(string key,string city,string region,string iana,string shortName,string aliases,string windowsId,TimeZoneInfo zone,int accent)
        {
            Key=key; PlaceName=city; Region=region; IanaId=iana; ShortName=shortName;
            DisplayName=city; WindowsId=windowsId; Zone=zone; AccentArgb=accent;
            string searchable=city+" "+region+" "+iana+" "+windowsId+" "+aliases;
            _words=searchable.Split(new[]{' ',','},StringSplitOptions.RemoveEmptyEntries).Select(ZoneCatalog.Normalize).ToArray();
            _index=ZoneCatalog.Normalize(searchable);
            StandardAbbreviation=DaylightAbbreviation="";
            if(key=="china"){StandardAbbreviation="CST";DaylightAbbreviation="CDT";}
            if(key=="western"){StandardAbbreviation="PST";DaylightAbbreviation="PDT";}
            if(key=="finland"){StandardAbbreviation="EET";DaylightAbbreviation="EEST";}
        }
        internal CivilTimeRules Rules {get{return CivilTimeRules.For(IanaId);}}
        internal TimeSpan OffsetAt(DateTimeOffset instant)
        {
            if(CivilTimeRules.Covers(instant))return Rules.OffsetAt(instant);
            if(Zone==null)throw new ArgumentOutOfRangeException("instant","请选择 1970 至 2100 年的日期。");
            return Zone.GetUtcOffset(instant);
        }
        internal int Match(string query)
        {
            if(ZoneCatalog.Normalize(PlaceName)==query || ZoneCatalog.Normalize(IanaId)==query)return 0;
            if(_words.Contains(query))return 1;
            if(_words.Any(word=>word.StartsWith(query,StringComparison.Ordinal)))return 2;
            return _index.Contains(query)?3:99;
        }
        public string Abbreviation(bool isDaylight){return isDaylight?DaylightAbbreviation:StandardAbbreviation;}
        public override string ToString(){return FullName;}
    }
}
