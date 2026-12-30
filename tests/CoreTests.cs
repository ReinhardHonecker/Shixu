using System;
using TriTime;

internal static class CoreTests
{
    private static int checks;
    private static DateTime W(int y, int m, int d, int h, int n) { return new DateTime(y,m,d,h,n,0,DateTimeKind.Unspecified); }
    private static DateTime U(int y, int m, int d, int h, int n) { return new DateTime(y,m,d,h,n,0,DateTimeKind.Utc); }
    private static void Check(bool ok, string name) { if (!ok) throw new Exception("FAIL: " + name); checks++; Console.WriteLine("PASS: " + name); }
    private static ConversionResult C(ZoneDefinition z, DateTime w, bool later) { return TimeMath.ConvertFromWall(z,w,later); }
    private static void Main()
    {
        ConversionResult c=C(ZoneCatalog.China,W(2026,1,1,0,0),false);
        Check(c.Utc.UtcDateTime==U(2025,12,31,16,0),"China midnight UTC cross-year");
        Check(c.MomentFor(ZoneCatalog.Western).Local.DateTime==W(2025,12,31,8,0),"Western prior date");
        Check(c.MomentFor(ZoneCatalog.Finland).Local.DateTime==W(2025,12,31,18,0),"Finland winter");
        Check(c.Source.Offset==TimeSpan.FromHours(8),"China current standard offset");
        Check(c.MomentFor(ZoneCatalog.Western).Offset==TimeSpan.FromHours(-8) && c.MomentFor(ZoneCatalog.Western).Abbreviation=="PST","Western winter offset and abbreviation");
        Check(ZoneCatalog.Western.WindowsId=="Pacific Standard Time" && ZoneCatalog.Western.PlaceName=="洛杉矶","Western uses Los Angeles Windows rules and city");
        Check(object.ReferenceEquals(ZoneCatalog.FindByKey("pacific"),ZoneCatalog.Western) && ZoneCatalog.Western.Key=="western","Legacy third-region preference migrates to Western");
        Check(object.ReferenceEquals(ZoneCatalog.FindByKey("eastern"),ZoneCatalog.Western),"Interim third-region preference migrates to Western");
        Check(ZoneCatalog.DetectLocalZone("Eastern Standard Time")==null,"New York must not be marked as the local Los Angeles region");
        Check(object.ReferenceEquals(ZoneCatalog.DetectLocalZone("Pacific Standard Time"),ZoneCatalog.Western),"Western system zone is recognized");
        c=C(ZoneCatalog.China,W(2026,7,1,20,0),false);
        Check(c.MomentFor(ZoneCatalog.Finland).Offset==TimeSpan.FromHours(3),"Finland summer offset");
        Check(c.MomentFor(ZoneCatalog.Western).Offset==TimeSpan.FromHours(-7),"Western summer offset");
        Check(c.MomentFor(ZoneCatalog.Western).Abbreviation=="PDT","Western summer abbreviation");
        foreach(ZoneMoment moment in c.Moments) Check(moment.Local.UtcDateTime==c.Utc.UtcDateTime,"Same UTC instant: "+moment.Zone.Key);
        c=C(ZoneCatalog.Western,W(2026,3,8,2,30),false);
        Check(c.InputInvalid && c.EffectiveSourceWall==W(2026,3,8,3,30),"Western gap shifts full hour");
        Check(c.Utc.UtcDateTime==U(2026,3,8,10,30),"Western gap UTC");
        c=C(ZoneCatalog.Finland,W(2026,3,29,3,30),false);
        Check(c.InputInvalid && c.EffectiveSourceWall==W(2026,3,29,4,30),"Finland gap retains minute");
        Check(c.Utc.UtcDateTime==U(2026,3,29,1,30),"Finland gap UTC");
        ConversionResult first=C(ZoneCatalog.Western,W(2026,11,1,1,30),false),second=C(ZoneCatalog.Western,W(2026,11,1,1,30),true);
        Check(first.InputAmbiguous && !first.UsedSecondOccurrence && first.Utc.UtcDateTime==U(2026,11,1,8,30),"Western first overlap instant");
        Check(second.UsedSecondOccurrence && second.Utc.UtcDateTime==U(2026,11,1,9,30),"Western second overlap instant");
        first=C(ZoneCatalog.Finland,W(2026,10,25,3,30),false); second=C(ZoneCatalog.Finland,W(2026,10,25,3,30),true);
        Check(first.InputAmbiguous && first.Utc.UtcDateTime==U(2026,10,25,0,30),"Finland first overlap instant");
        Check(second.Utc.UtcDateTime==U(2026,10,25,1,30) && second.Utc-first.Utc==TimeSpan.FromHours(1),"Finland second overlap instant");
        IntervalResult interval=TimeMath.ConvertInterval(ZoneCatalog.Western,W(2026,3,8,1,30),W(2026,3,8,3,30),false);
        Check(interval.IsValid && interval.UtcDuration==TimeSpan.FromHours(1),"Spring real elapsed");
        Check(interval.LocalClockSpanFor(ZoneCatalog.Western)==TimeSpan.FromHours(2),"Spring wall elapsed");
        interval=TimeMath.ConvertInterval(ZoneCatalog.Western,W(2026,11,1,0,30),W(2026,11,1,2,30),false);
        Check(interval.UtcDuration==TimeSpan.FromHours(3),"Fall real elapsed");
        Check(interval.LocalClockSpanFor(ZoneCatalog.Western)==TimeSpan.FromHours(2),"Fall wall elapsed");
        Check(!TimeMath.ConvertInterval(ZoneCatalog.China,W(2026,1,1,1,0),W(2026,1,1,1,0),false).IsValid,"Equal endpoints invalid");
        Check(!TimeMath.ConvertInterval(ZoneCatalog.China,W(2026,1,2,1,0),W(2026,1,1,1,0),false).IsValid,"Reverse endpoints invalid");
        c=C(ZoneCatalog.China,W(2028,2,29,12,34),false);
        Check(c.Utc.UtcDateTime==U(2028,2,29,4,34),"Leap day retained");
        Check(TimeMath.TodayIn(ZoneCatalog.China,new DateTimeOffset(U(2026,1,1,20,0)))==W(2026,1,2,0,0),"Today in source zone");
        Check(TimeMath.DayDifference(W(2026,1,1,0,0),W(2026,1,1,23,59))=="同日","Same-day label");
        Check(TimeMath.DayDifference(W(2026,1,1,0,0),W(2026,1,2,0,0))=="晚 1 天","Next-day label");
        Check(TimeMath.DayDifference(W(2026,1,2,0,0),W(2026,1,1,0,0))=="早 1 天","Prior-day label");
        Check(TimeMath.FormatOffset(TimeSpan.FromHours(8))=="UTC+08:00","Positive offset text");
        Check(TimeMath.FormatOffset(TimeSpan.FromHours(-7))=="UTC-07:00","Negative offset text");
        Check(TimeMath.FormatDuration(TimeSpan.Zero)=="0 分钟","Zero duration text");
        Check(TimeMath.FormatDuration(TimeSpan.FromMinutes(1501))=="1 天 1 小时 1 分","Long duration text");
        Check(TimeMath.FormatDuration(TimeSpan.FromMinutes(-61))=="−1 小时 1 分","Negative duration text");
        Console.WriteLine(checks+" checks passed.");
    }
}
