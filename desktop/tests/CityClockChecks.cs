using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using TriTime;

internal static class CityClockChecks
{
    static int count;
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);count++;}
    static T Get<T>(object owner,string name){return (T)owner.GetType().GetField(name,Flags).GetValue(owner);}
    static void Call(object owner,string method,params object[] args){owner.GetType().GetMethod(method,Flags).Invoke(owner,args);}
    static ZoneDefinition City(string key){var z=ZoneCatalog.Lookup(key);if(z==null)throw new Exception("Unknown city: "+key);return z;}
    static TimeZoneInfo FixedZone(string id,int hours)
    {
        return TimeZoneInfo.CreateCustomTimeZone(id,TimeSpan.FromHours(hours),id,id);
    }
    static void CheckLocalChoice()
    {
        var winter=new DateTimeOffset(2027,1,1,0,0,0,TimeSpan.Zero);
        var summer=winter.AddMonths(6);
        var china=FixedZone("China Standard Time",8);
        var draft=new[]{City("cnsha"),City("usnyc"),City("finland")};
        Check(ZoneCatalog.LocalChoice(draft,china,winter).Key=="cnsha","Prefer a matching draft city");
        Check(ZoneCatalog.MatchLocal(new[]{City("sgsin")},china,winter)==null,"Equal UTC offsets alone never identify the device time zone");
        var pacific=FixedZone("Central Pacific Standard Time",11);
        Check(ZoneCatalog.MatchLocal(new[]{City("aqcas")},pacific,winter)==null,"Casey does not match UTC+11 despite sharing the Windows ID");
        Check(ZoneCatalog.LocalChoice(ZoneCatalog.Defaults(),pacific,winter).OffsetAt(winter)==TimeSpan.FromHours(11),"Skip stale Pacific mappings");
        var asia=FixedZone("Central Asia Standard Time",6);
        var central=ZoneCatalog.LocalChoice(new[]{City("aqvos"),City("cnurc"),City("finland")},asia,winter);
        Check(central.Key=="cnurc","UTC+6 skips Vostok in the draft");
        Check(ZoneCatalog.LocalChoice(ZoneCatalog.Defaults(),FixedZone("Central Asia Standard Time",9),winter)==null,"Unknown combination never selects a mismatched city");
        // Model Denver's 2027–28 seasons independently of the host region and update level.
        var atTwo=new DateTime(1,1,1,2,0,0);
        var dst=TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(new DateTime(2027,1,1),new DateTime(2028,12,31),TimeSpan.FromHours(1),
            TimeZoneInfo.TransitionTime.CreateFloatingDateRule(atTwo,3,2,DayOfWeek.Sunday),
            TimeZoneInfo.TransitionTime.CreateFloatingDateRule(atTwo,11,1,DayOfWeek.Sunday));
        var mountain=TimeZoneInfo.CreateCustomTimeZone("Mountain Standard Time",TimeSpan.FromHours(-7),"Mountain","MST","MDT",new[]{dst});
        var denver=City("usden");
        var delayed=TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(new DateTime(2027,1,1),new DateTime(2028,12,31),TimeSpan.FromHours(1),
            TimeZoneInfo.TransitionTime.CreateFloatingDateRule(atTwo,3,3,DayOfWeek.Sunday),
            TimeZoneInfo.TransitionTime.CreateFloatingDateRule(atTwo,11,1,DayOfWeek.Sunday));
        var shifted=TimeZoneInfo.CreateCustomTimeZone("Mountain Standard Time",TimeSpan.FromHours(-7),"Shifted","MST","MDT",new[]{delayed});
        var jan=new DateTimeOffset(2027,1,1,0,0,0,TimeSpan.Zero);
        Check(Enumerable.Range(0,13).All(i=>shifted.GetUtcOffset(jan.AddMonths(i))==denver.OffsetAt(jan.AddMonths(i))),"Monthly samples alone would match this one-week DST difference");
        Check(ZoneCatalog.MatchLocal(new[]{denver},shifted,jan)==null,"Check both sides of the actual DST transition.");
        var edmonton=City("caedm");
        Check(denver.OffsetAt(summer)==edmonton.OffsetAt(summer) && denver.OffsetAt(winter)!=edmonton.OffsetAt(winter),"Seasonal collision fixture");
        Check(ZoneCatalog.LocalChoice(new[]{edmonton,denver,City("china")},mountain,summer)==denver,"Same summer offset must not mask different winter policies");
        Check(ZoneCatalog.MatchLocal(new[]{edmonton},mountain,summer)==null,"Do not mark incompatible city as local when no closer choice is visible");
        var current=ZoneCatalog.LocalSelection(winter);
        Check(ZoneCatalog.LocalSelection(winter.AddSeconds(59))==current,"Stable local match within a minute");
        TimeZoneInfo.ClearCachedData();
        Check(ZoneCatalog.LocalSelection(winter)==current,"A rule cache refresh preserves a valid match");
    }
    static void Picture(Control form,string name)
    {
        string folder=Environment.GetEnvironmentVariable("SHIXU_TEST_PREVIEWS");
        if(string.IsNullOrEmpty(folder))return;
        Directory.CreateDirectory(folder);
        using(var b=new Bitmap(form.Width,form.Height))
        {
            form.DrawToBitmap(b,new Rectangle(Point.Empty,form.Size));
            b.Save(Path.Combine(folder,name+".png"),ImageFormat.Png);
        }
    }
    [STAThread]
    static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        var now=new DateTimeOffset(2026,1,1,16,5,0,TimeSpan.Zero);
        string dir=Path.Combine(Path.GetTempPath(),"Shixu-cities-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            ZoneCatalog.Load(dir);
            Check(ZoneCatalog.IsDefault && !File.Exists(Path.Combine(dir,"clock-cities.txt")),"New installs should not write a selection");
            Check(ZoneCatalog.Available.Count>=400,"Offline catalogue is missing");
            foreach(string query in new[]{"纽约","New York","NYC","niuyue","America/New_York"})
                Check(ZoneCatalog.Search(query,now).First().Key=="usnyc","Search failed: "+query);
            Check(ZoneCatalog.Search("UTC+5:45",now).Any(z=>z.PlaceName=="加德满都"),"45-minute offset lookup");
            Check(ZoneCatalog.Search("UTC−8",now).Contains(ZoneCatalog.Western),"Winter offset lookup");
            Check(!ZoneCatalog.Search("UTC-8",now.AddMonths(6)).Contains(ZoneCatalog.Western),"Summer offset search must use live rules");
            var swapped=ZoneCatalog.WithReplacement(ZoneCatalog.All,0,ZoneCatalog.Western);
            Check(swapped[2]==ZoneCatalog.China&&swapped[0]==ZoneCatalog.Western&&ZoneCatalog.IsDefault,"Swaps only edit the draft");
            bool rejected=false;
            try{ZoneCatalog.Save(new[]{ZoneCatalog.China,ZoneCatalog.China,ZoneCatalog.Finland},dir);}catch(ArgumentException){rejected=true;}
            Check(rejected && ZoneCatalog.IsDefault,"Duplicate selections must not overwrite the previous set");
            ZoneCatalog.Save(new[]{City("usnyc"),City("npktm"),City("jptyo")},dir);
            ZoneCatalog.Save(ZoneCatalog.Defaults(),null);
            ZoneCatalog.Load(dir);
            Check(ZoneCatalog.All[0].PlaceName=="纽约" && ZoneCatalog.All[1].PlaceName=="加德满都" && ZoneCatalog.All[2].PlaceName=="东京","A clean restart restores the chosen order");
            Check(TimeMath.At(ZoneCatalog.All[1],now).Offset==TimeSpan.FromMinutes(345),"Quarter-hour rule");
            Check(TimeMath.At(ZoneCatalog.All[0],now).Offset==TimeSpan.FromHours(-5) && TimeMath.At(ZoneCatalog.All[0],now.AddMonths(6)).Offset==TimeSpan.FromHours(-4),"New York seasons");
            var lordHowe=ZoneCatalog.Available.First(z=>z.IanaId=="Australia/Lord_Howe");
            var early=TimeMath.ConvertFromWall(lordHowe,new DateTime(2024,4,7,1,45,0),false);
            var late=TimeMath.ConvertFromWall(lordHowe,new DateTime(2024,4,7,1,45,0),true);
            Check(early.InputAmbiguous && late.Utc-early.Utc==TimeSpan.FromMinutes(30),"Lord Howe should have a 30-minute repeated time");
            var kiri=ZoneCatalog.Available.First(z=>z.IanaId=="Pacific/Kiritimati");
            var pago=ZoneCatalog.Available.First(z=>z.IanaId=="Pacific/Pago_Pago");
            var dateLine=new DateTimeOffset(2024,1,1,10,0,0,TimeSpan.Zero);
            Check((TimeMath.TodayIn(kiri,dateLine)-TimeMath.TodayIn(pago,dateLine)).Days==2,"Two-day date-line differences");
            CheckLocalChoice();
            var apia=TimeMath.ConvertFromWall(City("wsapw"),new DateTime(2011,12,30,12,0,0),false);
            Check(apia.InputInvalid && apia.EffectiveSourceWall==new DateTime(2011,12,31,12,0,0),"A skipped calendar day retains the requested wall time");
            var winter26=new DateTimeOffset(2026,12,13,10,0,0,TimeSpan.Zero);
            Check(TimeMath.At(City("caedm"),winter26).Offset==TimeSpan.FromHours(-6),"Edmonton follows 2026 rule change");
            Check(TimeMath.At(City("cuhav"),winter26).Offset==TimeSpan.FromHours(-4),"Havana follows 2026 rule change");
            Check(TimeMath.At(City("macas"),winter26).Offset==TimeSpan.Zero,"Casablanca follows 2026 rule change");
            var interval=TimeMath.ConvertInterval(ZoneCatalog.All[0],new DateTime(2026,11,1,1,45,0),new DateTime(2026,11,1,1,15,0),false,true);
            Check(interval.IsValid && interval.UtcDuration==TimeSpan.FromMinutes(30),"Independent endpoints within a repeated hour");
            File.WriteAllText(Path.Combine(dir,"clock-cities.txt"),"obsolete|finland|western");
            ZoneCatalog.Load(dir);
            Check(ZoneCatalog.IsDefault && ZoneCatalog.LoadWarning.Length>0,"Unknown IDs must fall back safely");
            ZoneCatalog.Save(ZoneCatalog.Defaults(),dir);
            Check(ZoneCatalog.LoadWarning.Length==0,"Explicit correction clears the warning");
            using(var form=new DashboardForm(false))
            {
                form.ShowInTaskbar=false;form.Show();Application.DoEvents();
                Check(form.Controls.Find("DashboardEditCities",true).Length==1,"Keyboard-accessible city action");
                var widget=form.Widget;
                Check(widget.ContextMenuStrip.Items.Find("MiniEditCitiesMenu",true).Length==1,"No permanent controls needed to edit from widget");
                float scale=Get<float>(form,"_scale");
                Check(widget.Width<=Math.Round(416*scale)+1 && MiniClockForm.DefaultWidthPercent==80,"Desktop starts at 80% (or fits a smaller screen)");
                form.OpenConverter();Application.DoEvents();
                var converter=form.EmbeddedConverter;
                Get<NumericUpDown>(converter,"_hourBox").Value=17;
                Get<ComboBox>(converter,"_sourceCombo").SelectedIndex=1;
                using(var editor=new ClockCityDialog(0,dir))
                {
                    editor.ShowInTaskbar=false;editor.Show();Application.DoEvents();
                    var search=Get<TextBox>(editor,"_search");search.Text="纽约";Application.DoEvents();
                    var results=Get<ListBox>(editor,"_results");
                    Check(results.Items.Count==1,"Exact city search");
                    Call(editor,"Pick",results.Items[0]);
                    Check(ZoneCatalog.IsDefault,"Changing an unsaved slot must not update other windows");
                    search.Clear();Application.DoEvents();
                    Picture(editor,"windows-editor");
                    Call(editor,"SaveDraft");
                    Application.DoEvents();
                }
                Check(form.EmbeddedConverter==converter && Get<NumericUpDown>(converter,"_hourBox").Value==17,"Do not recreate pages or drop conversion input");
                Check(Get<ZoneDefinition>(converter,"_sourceZone").Key=="finland","Keep the source city when still present");
                Check(Get<Label[,]>(converter,"_resultLabels")[0,0].Text.Contains("纽约"),"Single conversion updates region");
                Check(Get<TableLayoutPanel>(converter,"_commonTable").GetControlFromPosition(2,0).Text=="纽约","Reference table updates headers");
                Check(Get<Label[,]>(converter,"_intervalResultLabels")[0,0].Text.Contains("纽约"),"Interval conversion updates region");
                Check(Get<Label[]>(form,"_worldCities")[0].Text=="纽约","Dashboard city refresh");
                ZoneCatalog.Save(ZoneCatalog.WithReplacement(ZoneCatalog.All,0,ZoneCatalog.Finland),dir);
                Check(Get<ComboBox>(converter,"_sourceCombo").SelectedIndex==0 && Get<ZoneDefinition>(converter,"_sourceZone").Key=="finland","Input city follows a new position");
                ZoneCatalog.Save(ZoneCatalog.WithReplacement(ZoneCatalog.All,1,ZoneCatalog.Finland),dir);
                widget.RefreshClocks(now);
                Check(widget.Calendar.Today==new DateTime(2026,1,2),"Widget calendar remains in Beijing after replacing slot 1");
                Check(widget.AccessibilityObject.GetChild(0).Name.Contains("纽约"),"Widget accessibility labels refresh");
                ZoneCatalog.Save(new[]{City("sgsin"),City("cnsha"),City("china")},dir);
                widget.RefreshClocks(now);
                using(var frame=widget.RenderSnapshot()){}
                string before=Get<string>(Get<WidgetRenderer>(widget,"_renderer"),"_cacheKey");
                ZoneCatalog.Save(new[]{City("china"),City("cnsha"),City("sgsin")},dir);
                widget.RefreshClocks(now);
                using(var frame=widget.RenderSnapshot()){}
                Check(before!=Get<string>(Get<WidgetRenderer>(widget,"_renderer"),"_cacheKey"),"Equal-offset city changes invalidate static pixels");
                Check(Get<Label[,]>(converter,"_resultLabels")[1,0].Text.Contains("上海"),"Distinct city names for identical rule sets");
                ZoneCatalog.Save(new[]{City("arbue"),City("npktm"),City("usnyc")},dir);
                Application.DoEvents();
                Picture(form,"windows-converter");
                form.SelectWorkspacePage();Application.DoEvents();
                Picture(form,"windows-dashboard");
                widget.RefreshClocks(now);
                string preview=Environment.GetEnvironmentVariable("SHIXU_TEST_PREVIEWS");
                if(!string.IsNullOrEmpty(preview))using(var frame=widget.RenderSnapshot())frame.Save(Path.Combine(preview,"windows-widget.png"),ImageFormat.Png);
                form.ClientSize=new Size((int)(960*scale),(int)(640*scale));Application.DoEvents();
                Picture(form,"windows-narrow");
                var panel=Get<Panel>(form,"_timelineScroll");
                Check(!panel.HorizontalScroll.Visible && form.Timeline.Width<=panel.ClientSize.Width,"Narrow dashboard must not retain the previous horizontal extent");
                form.OpenConverter();Application.DoEvents();
                Get<Button>(converter,"_intervalNavButton").PerformClick();
                Check(!Get<Panel>(form,"_converterHost").HorizontalScroll.Visible,"Conversion fits the minimum window width");
                Get<ComboBox>(converter,"_intervalSourceCombo").SelectedIndex=2;
                Get<DateTimePicker>(converter,"_intervalStartDate").Value=new DateTime(2026,11,1);
                Get<DateTimePicker>(converter,"_intervalEndDate").Value=new DateTime(2026,11,1);
                Get<NumericUpDown>(converter,"_intervalStartHour").Value=1;
                Get<NumericUpDown>(converter,"_intervalEndHour").Value=1;
                Get<NumericUpDown>(converter,"_intervalStartMinute").Value=45;
                Get<NumericUpDown>(converter,"_intervalEndMinute").Value=15;
                Application.DoEvents();
                Check(Get<Button>(converter,"_intervalBannerActionButton").Visible && Get<Button>(converter,"_intervalEndActionButton").Visible,"Both interval controls must be available when both endpoints repeat");
                Get<Button>(converter,"_intervalEndActionButton").PerformClick();Application.DoEvents();
                Check(Get<Label>(converter,"_intervalSummaryLabel").Text.Contains("30 分"),"Choosing the later end creates a valid 30-minute interval");
                Picture(form,"windows-overlap");
                Get<Button>(converter,"_commonNavButton").PerformClick();Application.DoEvents();
                Check(Get<Label[,]>(converter,"_commonLabels")[0,1].Text=="布宜诺斯艾利斯","References use the first custom clock");
                Picture(form,"windows-common");
                ZoneCatalog.Save(new[]{City("wsapw"),City("npktm"),City("usnyc")},dir);
                Get<Button>(converter,"_singleNavButton").PerformClick();
                Get<ComboBox>(converter,"_sourceCombo").SelectedIndex=0;
                Get<DateTimePicker>(converter,"_datePicker").Value=new DateTime(2011,12,30);
                Get<NumericUpDown>(converter,"_hourBox").Value=12;
                Get<NumericUpDown>(converter,"_minuteBox").Value=0;
                string singleGap=Get<Label>(converter,"_bannerLabel").Text;
                Check(singleGap.Contains("2011-12-30 12:00") && singleGap.Contains("2011-12-31 12:00"),"Skipped date notice includes both dates");
                Check(!singleGap.Contains("夏令时"),"Dateline jumps are not identified as seasonal changes");
                Get<Button>(converter,"_intervalNavButton").PerformClick();
                Get<ComboBox>(converter,"_intervalSourceCombo").SelectedIndex=0;
                Get<DateTimePicker>(converter,"_intervalStartDate").Value=new DateTime(2011,12,30);
                Get<DateTimePicker>(converter,"_intervalEndDate").Value=new DateTime(2011,12,31);
                Get<NumericUpDown>(converter,"_intervalStartHour").Value=12;
                Get<NumericUpDown>(converter,"_intervalStartMinute").Value=0;
                Get<NumericUpDown>(converter,"_intervalEndHour").Value=13;
                Get<NumericUpDown>(converter,"_intervalEndMinute").Value=0;
                string gap=Get<Label>(converter,"_intervalBannerLabel").Text;
                Check(gap.Contains("2011-12-30 12:00") && gap.Contains("2011-12-31 12:00"),"Interval gap shows the effective date");
                Check(Get<Label>(converter,"_intervalSummaryLabel").Text.Contains("1 小时"),"Apia date adjustment leaves one hour");
                Get<NumericUpDown>(converter,"_intervalEndHour").Value=11;
                gap=Get<Label>(converter,"_intervalBannerLabel").Text;
                Check(gap.Contains("2011-12-31 12:00")&&gap.Contains("晚于"),"An invalid interval explains the date adjustment");
                form.SelectWorkspacePage();Application.DoEvents();
                ZoneCatalog.Save(ZoneCatalog.Defaults(),dir);Application.DoEvents();
                Check(ZoneCatalog.IsDefault && Get<Label[]>(form,"_worldCities")[2].Text=="洛杉矶","Reset from any ordering");
                form.Close();
            }
            Check(Directory.GetFiles(dir).Length==1,"Synthetic clock settings do not create personal or planner data");
        }
        finally
        {
            string file=Path.Combine(dir,"clock-cities.txt");
            if(File.Exists(file))File.Delete(file);
            if(Directory.Exists(dir))Directory.Delete(dir,false);
        }
        Console.WriteLine("PASS: "+count+" city selection, persistence, live refresh, DST and calendar checks.");
    }
}
