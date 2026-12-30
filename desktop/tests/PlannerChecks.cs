using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using TriTime;

internal static class PlannerChecks
{
    private static int _assertions;
    private static void Check(bool value, string message) { if (!value) throw new Exception("FAIL: " + message); _assertions++; }
    private static void Throws<T>(Action action, string message) where T : Exception
    { try { action(); } catch (T) { _assertions++; return; } throw new Exception("FAIL: " + message); }
    private static PlannerEvent Event(string id, DateTime date, string title, bool high)
    { return new PlannerEvent { Id = id, Date = date, Title = title, IsHighPriority = high, Notes = "合成备注" }; }
    private static PlannerCourse Course(string id, DayOfWeek day, int first, int last, int pattern)
    { return new PlannerCourse { Id = id, Title = "合成课程", Day = day, StartTime = TimeSpan.FromHours(9), EndTime = TimeSpan.FromHours(10), SemesterStart = new DateTime(2026, 3, 2), FirstWeek = first, LastWeek = last, WeekPattern = pattern, Location = "合成地点", Folder = "C:\\Synthetic\\Course" }; }
    private static void CoreChecks()
    {
        PlannerStore store = new PlannerStore(null);
        Check(store.Events.Count == 0 && store.Courses.Count == 0 && store.Revision == 0 && store.Warning == "", "empty isolated store");
        DateTime monday = new DateTime(2026, 3, 2); List<PlannerEvent> events = new List<PlannerEvent> { Event("normal", monday, "普通", false), Event("high", monday, "优先", true), Event("future", monday.AddDays(1), "未来", false), Event("past", monday.AddDays(-1), "过去", true) };
        List<PlannerCourse> courses = new List<PlannerCourse> { Course("odd", DayOfWeek.Monday, 1, 5, 1), Course("even", DayOfWeek.Monday, 1, 4, 2), Course("all", DayOfWeek.Monday, 2, 3, 0) };
        courses[0].StartTime = TimeSpan.FromHours(8); courses[0].EndTime = TimeSpan.FromHours(9);
        store.ReplaceData(events, courses);
        Check(store.Revision == 1 && store.Events.Count == 4 && store.Courses.Count == 3, "replacement commits data");
        events[0].Title = "外部变更"; courses[0].Title = "外部变更";
        Check(store.Events[0].Title == "普通" && store.Courses[0].Title == "合成课程", "input snapshots are deep copied");
        IList<PlannerEvent> snapshot = store.Events; snapshot[0].Title = "快照变更";
        Check(store.Events[0].Title == "普通", "output event objects cannot mutate store");
        IList<PlannerCourse> courseSnapshot = store.Courses; courseSnapshot[0].Location = "快照变更";
        Check(store.Courses[0].Location == "合成地点", "output course objects cannot mutate store");
        Throws<NotSupportedException>(delegate { snapshot.Add(Event("extra", monday, "额外", false)); }, "snapshot collection readonly");
        IList<PlannerAgendaItem> agenda = store.AgendaForDate(monday);
        Check(agenda.Count == 3 && agenda[0].Id == "odd" && agenda[1].Id == "high" && agenda[2].Id == "normal", "course time and priority order");
        Check(agenda[0].IsCourse && agenda[0].StartTime == TimeSpan.FromHours(8) && agenda[0].Folder == "C:\\Synthetic\\Course", "course agenda metadata");
        Check(store.AgendaForDate(monday.AddDays(7)).Count == 2, "week2 even and every week");
        Check(store.AgendaForDate(monday.AddDays(14)).Count == 2, "week3 odd and every week");
        Check(store.AgendaForDate(monday.AddDays(21)).Count == 1, "week4 even only");
        Check(store.AgendaForDate(monday.AddDays(28)).Count == 1, "week5 inclusive last week");
        Check(store.AgendaForDate(monday.AddDays(35)).Count == 0, "outside semester week range");
        Check(store.AgendaForDate(monday.AddDays(-7)).Count == 0, "before semester");
        Check(store.AgendaForDate(monday.AddDays(1)).Count == 1, "course weekday filters");
        Check(store.UpcomingEvents(monday, 10).Count == 3 && store.UpcomingEvents(monday, 10)[0].Id == "high", "upcoming excludes past and prioritizes same date");
        Check(store.UpcomingEvents(monday, 1).Count == 1 && store.UpcomingEvents(monday, 0).Count == 0 && store.UpcomingEvents(monday, -1).Count == 0, "upcoming count bounds");
        store.ToggleCompleted("high");
        Check(store.Revision == 2 && store.Events[1].Completed && store.UpcomingEvents(monday, 10).Count == 2, "completion persisted to state and filtered");
        Check(store.AgendaForDate(monday)[2].Id == "high" && store.AgendaForDate(monday)[2].Completed, "completed event remains in agenda after active items");
        store.ToggleCompleted("high"); Check(!store.Events[1].Completed, "completion can restore");
        Throws<ArgumentException>(delegate { store.ToggleCompleted("missing"); }, "missing toggle rejected");

        long revision = store.Revision; string title = store.Events[0].Title;
        Throws<ArgumentException>(delegate { store.ReplaceData(new[] { Event("duplicate", monday, "a", false), Event("duplicate", monday, "b", false) }, new PlannerCourse[0]); }, "duplicate ids rejected");
        Throws<ArgumentException>(delegate { store.ReplaceData(new[] { Event("same", monday, "a", false) }, new[] { Course("same", DayOfWeek.Monday, 1, 2, 0) }); }, "cross-type duplicate ids rejected");
        Throws<ArgumentException>(delegate { store.ReplaceData(new[] { Event("invalid", monday, " ", false) }, new PlannerCourse[0]); }, "empty title rejected");
        Throws<ArgumentException>(delegate { store.ReplaceData(new[] { Event("invalid", new DateTime(1800, 1, 1), "a", false) }, new PlannerCourse[0]); }, "date bounds rejected");
        Throws<ArgumentException>(delegate { store.ReplaceData(new[] { Event("invalid", monday, "bad\0title", false) }, new PlannerCourse[0]); }, "invalid XML character rejected");
        Check(store.Revision == revision && store.Events[0].Title == title, "failed validation leaves state unchanged");
        PlannerStore dateStore = new PlannerStore(null);
        dateStore.ReplaceData(new[] { Event(null, DateTime.SpecifyKind(monday.AddHours(23), DateTimeKind.Utc), "日期", false) }, new PlannerCourse[0]);
        Check(dateStore.Events[0].Date == monday && dateStore.Events[0].Date.Kind == DateTimeKind.Unspecified && !string.IsNullOrEmpty(dateStore.Events[0].Id), "dates remain local date-only without UTC conversion and ID auto generated");
        foreach (PlannerCourse bad in new[] { Course("bad", (DayOfWeek)7, 1, 2, 0), Course("bad", DayOfWeek.Monday, 0, 2, 0), Course("bad", DayOfWeek.Monday, 3, 2, 0), Course("bad", DayOfWeek.Monday, 1, 61, 0), Course("bad", DayOfWeek.Monday, 1, 2, 3) })
            Throws<ArgumentException>(delegate { store.ReplaceData(new PlannerEvent[0], new[] { bad }); }, "invalid course limits rejected");
        PlannerCourse badTime = Course("bad-time", DayOfWeek.Monday, 1, 2, 0); badTime.EndTime = badTime.StartTime;
        Throws<ArgumentException>(delegate { store.ReplaceData(new PlannerEvent[0], new[] { badTime }); }, "empty duration rejected");
        badTime.EndTime = TimeSpan.FromHours(25);
        Throws<ArgumentException>(delegate { store.ReplaceData(new PlannerEvent[0], new[] { badTime }); }, "beyond midnight rejected");
        PlannerCourse midnight = Course("midnight", DayOfWeek.Monday, 1, 2, 0); midnight.StartTime = TimeSpan.FromHours(23); midnight.EndTime = TimeSpan.FromHours(24);
        dateStore.ReplaceData(new PlannerEvent[0], new[] { midnight }); Check(dateStore.Courses[0].EndTime == TimeSpan.FromHours(24), "midnight course end allowed");
    }

    private static void PersistenceChecks(string root)
    {
        DateTime date = new DateTime(2026, 5, 1); string directory = Path.Combine(root, "storage");
        PlannerStore store = new PlannerStore(directory); Check(!Directory.Exists(directory), "constructor does not create empty storage");
        PlannerEvent item = Event("roundtrip", date, "合成 <标题> & 中文", true); item.Notes = "第一行\r\n第二行 & <>";
        store.ReplaceData(new[] { item }, new[] { Course("course", DayOfWeek.Monday, 1, 18, 2) });
        string path = Path.Combine(directory, "planner.xml"); byte[] original = File.ReadAllBytes(path);
        Check(original.Length > 0 && !(original[0] == 239 && original[1] == 187 && original[2] == 191), "UTF8 local data without BOM");
        PlannerStore loaded = new PlannerStore(directory);
        Check(loaded.Warning.Length == 0 && loaded.Events.Count == 1 && loaded.Courses.Count == 1, "file reload");
        Check(loaded.Events[0].Title == item.Title && loaded.Events[0].Notes == item.Notes && loaded.Events[0].Date == date, "XML escapes text and preserves notes/date");
        Check(loaded.Courses[0].WeekPattern == 2 && loaded.Courses[0].Folder == "C:\\Synthetic\\Course", "course fields roundtrip");
        loaded.ToggleCompleted("roundtrip"); Check(new PlannerStore(directory).Events[0].Completed, "atomic replacement and reload");
        Check(Directory.GetFiles(directory).Length == 2 && loaded.HasPrevious && Directory.GetFiles(directory,"*.tmp").Length==0, "successful writes retain one revision and leave no temp files");
        byte[] current = File.ReadAllBytes(path);
        List<PlannerEvent> invalid = new List<PlannerEvent> { Event("invalid", date, "", false) };
        Throws<ArgumentException>(delegate { loaded.ReplaceData(invalid, new PlannerCourse[0]); }, "invalid data not persisted");
        Check(Convert.ToBase64String(current) == Convert.ToBase64String(File.ReadAllBytes(path)), "invalid replacement preserves bytes");

        File.WriteAllText(path, "<broken>"); PlannerStore broken = new PlannerStore(directory);
        Check(broken.Warning.Length > 0 && broken.Events.Count == 0, "corruption visible to caller");
        Throws<InvalidOperationException>(delegate { broken.ReplaceData(new PlannerEvent[0], new PlannerCourse[0]); }, "corruption blocks overwrite");
        Check(File.ReadAllText(path) == "<broken>", "corrupted original kept");
        File.WriteAllText(path, "<!DOCTYPE x [<!ENTITY external SYSTEM 'file:///never-read'>]><TriTimePlanner version='1'><Events/><Courses/></TriTimePlanner>");
        Check(new PlannerStore(directory).Warning.Length > 0, "DTD and external entities prohibited");
        File.WriteAllText(path, "<TriTimePlanner version='1'><Events/><Courses/><Unknown>keep me</Unknown></TriTimePlanner>");
        PlannerStore unknown = new PlannerStore(directory);
        Throws<InvalidOperationException>(delegate { unknown.ReplaceData(new PlannerEvent[0], new PlannerCourse[0]); }, "unknown XML data cannot silently disappear");
        Check(File.ReadAllText(path).Contains("keep me"), "unknown XML data preserved");
        File.WriteAllText(path, "<TriTimePlanner version='1'><Events><Event id='x' date='2026-05-01' title='合成' high='false' completed='false'/></Events><Courses/></TriTimePlanner>");
        Check(new PlannerStore(directory).Warning.Length > 0, "incomplete record considered invalid");
        File.WriteAllBytes(path, original); PlannerStore stale = new PlannerStore(directory); File.AppendAllText(path, " ");
        Throws<InvalidOperationException>(delegate { stale.ReplaceData(new PlannerEvent[0], new PlannerCourse[0]); }, "external change detected");
        Check(stale.Warning.Length > 0 && File.ReadAllText(path).EndsWith(" ", StringComparison.Ordinal), "external data kept with warning");

        string failedDirectory = Path.Combine(root, "failed"); PlannerStore failed = new PlannerStore(failedDirectory); Directory.CreateDirectory(failedDirectory); Directory.CreateDirectory(Path.Combine(failedDirectory, "planner.xml"));
        Throws<IOException>(delegate { failed.ReplaceData(new[] { Event("new", date, "新数据", false) }, new PlannerCourse[0]); }, "failed file move propagated");
        Check(failed.Events.Count == 0 && failed.Revision == 0 && Directory.GetFiles(failedDirectory).Length == 0, "failed save leaves memory and temp storage unchanged");
    }

    private static void TransferChecks(string root)
    {
        var first=new DateTime(2026,3,2);
        string folder=Path.Combine(root,"source");
        var a=new PlannerStore(folder);
        var e=Event("one",first,"A & Ω",true);
        e.Notes="a\r\nb · 😀";
        var c=Course("sun",DayOfWeek.Sunday,1,16,2);c.EndTime=TimeSpan.FromHours(24);
        a.ReplaceData(new[]{e},new[]{c});
        string exported=Path.Combine(root,"copy.xml");
        a.ExportXml(exported);
        Check(!File.ReadAllText(exported).Contains("Synthetic") && a.Courses[0].Folder.Length>0,"Export strips local folder links without changing originals.");
        Throws<IOException>(delegate{a.ExportXml(exported);},"Never overwrite an existing export.");
        Throws<ArgumentException>(delegate{a.ExportXml(Path.Combine(folder,"planner.xml"));},"Never target the live store.");
        var b=new PlannerStore(Path.Combine(root,"dest"));
        var preview=b.PreviewFile(exported);
        Check(b.Revision==0 && preview.Count==2,"Preview is read-only.");
        b.ConfirmTransfer(preview);
        Check(b.Events[0].Notes==e.Notes && b.Courses[0].EndTime.TotalHours==24 && b.Courses[0].Day==DayOfWeek.Sunday,"Interop fields round-trip.");
        Throws<InvalidOperationException>(delegate{b.ConfirmTransfer(preview);},"Stale preview rejected.");
        var again=b.PreviewFile(exported);b.ConfirmTransfer(again);
        Check(again.Duplicate==2 && again.Count==0 && b.Revision==1,"Reimport is a no-op.");
        b.ToggleCompleted("one");
        var diff=b.PreviewFile(exported);
        Check(diff.Conflict==1 && diff.Duplicate==1 && diff.Count==0,"An edited task is a conflict, not a duplicate.");
        b.ConfirmTransfer(b.PreviewPrevious());
        Check(!b.Events[0].Completed && b.PreviewPrevious().Events[0].Completed,"Restore keeps the current revision available for undo.");
        var marked=b.MarkedDays(first,49);
        for(int i=0;i<49;i++){
            var day=first.AddDays(i);bool expected=false;
            foreach(var item in b.AgendaForDate(day))if(item.IsCourse||!item.Completed)expected=true;
            Check(expected==marked.Contains(day),"Fast calendar dots match the full agenda.");
        }
        string current=Path.Combine(root,"dest","planner.xml");
        File.WriteAllText(current,"<damaged>");
        var damaged=new PlannerStore(Path.GetDirectoryName(current));
        Check(damaged.Warning.Length>0 && damaged.HasPrevious,"Damage is visible without auto-restoring.");
        damaged.ConfirmTransfer(damaged.PreviewPrevious());
        Check(damaged.Warning.Length==0 && new PlannerStore(Path.GetDirectoryName(current)).Events[0].Completed,"Confirmation restores a valid revision.");
        var quarantine=Directory.GetFiles(Path.GetDirectoryName(current),"*.damaged-*.bak");
        Check(quarantine.Length==1 && File.ReadAllText(quarantine[0])=="<damaged>","Damaged bytes preserved separately.");
        var external=new PlannerStore(null);
        var old=external.PreviewFile(Path.Combine(folder,"planner.xml"));
        Check(old.IgnoredFolders==1 && old.Courses[0].Folder=="","External paths are never activated.");
        var stale=damaged.PreviewPrevious();
        File.AppendAllText(Path.Combine(root,"dest","planner.previous.xml")," ");
        Throws<InvalidOperationException>(delegate{damaged.ConfirmTransfer(stale);},"A changed backup cannot silently replace the preview.");
        var newer=damaged.PreviewPrevious();File.AppendAllText(current," ");
        Throws<InvalidOperationException>(delegate{damaged.ConfirmTransfer(newer);},"External writes block restore.");
        var copy=Path.Combine(root,"normalized.xml");
        File.WriteAllText(copy,File.ReadAllText(exported).Replace("id=\"one\"","id=\"other\"").Replace("id=\"sun\"","id=\"new-id\""));
        Check(a.PreviewFile(copy).Duplicate==2,"Portable duplicate detection ignores generated IDs and local folder.");
        File.WriteAllText(copy,File.ReadAllText(copy).Replace("Ω","Ω new"));
        Check(a.PreviewFile(copy).Count==1,"Nonidentical items remain independent.");
        File.WriteAllText(copy,"<!DOCTYPE t><TriTimePlanner version='1'><Events/><Courses/></TriTimePlanner>");
        Throws<System.Xml.XmlException>(delegate{a.PreviewFile(copy);},"External DTD rejected.");
        File.WriteAllBytes(copy,new byte[2097153]);
        Throws<FormatException>(delegate{a.PreviewFile(copy);},"Oversize document rejected.");
        File.Copy(copy,current,true);
        var oversized=new PlannerStore(Path.GetDirectoryName(current));
        var recovery=oversized.PreviewPrevious();oversized.ConfirmTransfer(recovery);
        Check(oversized.Warning=="" && oversized.Events.Count==1,"Explicit restore handles an oversized primary.");
        Check(Array.Exists(Directory.GetFiles(Path.GetDirectoryName(current),"*.damaged-*.bak"),f=>new FileInfo(f).Length==2097153),"Oversized original is kept without parsing.");
    }
    private static void ImportChecks(string root)
    {
        string eventsPath = Path.Combine(root, "events.tsv");
        File.WriteAllText(eventsPath, "date\ttitle\tpriority\n2026-05-01\t合成中文事项\thigh\n2026-05-01\t合成中文事项\thigh\n2026-05-02\t另一个事项\tnormal\nwrong\t私人标题不应出现在告警\thigh\n2026-02-30\t无效日期\tnormal\n2026-05-03\t坏优先级\turgent\n", Encoding.GetEncoding(936));
        PlannerImportResult<PlannerEvent> imported = RainmeterImporter.ReadEvents(eventsPath);
        Check(imported.Items.Count == 2 && imported.Warnings.Count == 4, "GBK TSV valid, invalid and duplicate rows");
        Check(imported.Items[0].Title == "合成中文事项" && imported.Items[0].IsHighPriority && imported.Items[1].Date.Kind == DateTimeKind.Unspecified, "GBK event fields");
        Check(imported.Items[0].Id == RainmeterImporter.ReadEvents(eventsPath).Items[0].Id, "event stable import ids");
        foreach (string warning in imported.Warnings) Check(!warning.Contains("私人标题") && !warning.Contains("合成中文事项"), "warnings exclude private contents");
        File.WriteAllText(eventsPath, "2026-05-03\tUTF8 合成事项\tnormal", new UTF8Encoding(false));
        Check(RainmeterImporter.ReadEvents(eventsPath).Items[0].Title == "UTF8 合成事项", "UTF8 TSV autodetection");

        string schedule = Path.Combine(root, "Schedule.ini");
        string text = "[Rainmeter]\nUpdate=1000\n[Variables]\nSemesterStart=2026-03-02\nCourseText=默认合成课程\nCoursePath=C:\\Synthetic\\Default\n[MeasureCurrentWeek]\nMeasure=Calc\nIfCondition=(MeasureCurrentWeek >= 1) && (MeasureCurrentWeek <= 9)\nIfTrueAction=[!SetVariable CourseText \"合成前半课程\"][!SetVariable CoursePath \"C:\\Synthetic\\First\"]\nIfCondition2=(MeasureCurrentWeek >= 10)\nIfTrueAction2=[!SetVariable CourseText \"合成后半课程\"][!SetVariable CoursePath \"C:\\Synthetic\\Second\"]\n[MeterMonC1]\nMeter=String\nGroup=MonText\nText=08:00-09:30 #CourseText# [合成教室]\nLeftMouseUpAction=[\"#CoursePath#\"]\n[MeterWedC1]\nMeter=String\nGroup=WedText\nText=14:00-15:30 合成单周课（5-16周）（单周） [合成地点]\nLeftMouseUpAction=[!Execute \"do-not-run\"]\n[MeterFriC1]\nMeter=String\nText=23:00-24:00 合成双周课 (2-12周) (双周)\n";
        File.WriteAllText(schedule, text, Encoding.Unicode);
        PlannerImportResult<PlannerCourse> result = RainmeterImporter.ReadCourses(schedule);
        Check(result.Items.Count == 4, "UTF16 INI expands explicit conditional course variants");
        Check(result.Items[0].Title == "合成前半课程" && result.Items[0].FirstWeek == 1 && result.Items[0].LastWeek == 9 && result.Items[0].Folder == "C:\\Synthetic\\First", "first range and path expansion");
        Check(result.Items[1].Title == "合成后半课程" && result.Items[1].FirstWeek == 10 && result.Items[1].LastWeek == 18 && result.Items[1].Location == "合成教室", "second range and location");
        Check(result.Items[2].Day == DayOfWeek.Wednesday && result.Items[2].FirstWeek == 5 && result.Items[2].LastWeek == 16 && result.Items[2].WeekPattern == 1 && result.Items[2].Folder == "", "odd week range and unsafe action ignored");
        Check(result.Items[3].Day == DayOfWeek.Friday && result.Items[3].WeekPattern == 2 && result.Items[3].EndTime == TimeSpan.FromHours(24), "even week and midnight parse");
        Check(result.Items[0].SemesterStart == new DateTime(2026, 3, 2) && result.Items[0].Id == RainmeterImporter.ReadCourses(schedule).Items[0].Id, "explicit semester and stable course ids");
        PlannerStore candidateStore = new PlannerStore(null); candidateStore.ReplaceData(new PlannerEvent[0], result.Items); Check(candidateStore.Courses.Count == 4, "import candidate validation");
        foreach (string warning in result.Warnings) Check(!warning.Contains("合成前半课程") && !warning.Contains("do-not-run"), "course warnings exclude private/action contents");
        text = "[MeasureCurrentWeek]\nFormula=(MeasureDayOfYear >= 61) ? (Trunc((MeasureDayOfYear - 61) / 7) + 1) : 0\n[MeterThuC1]\nMeter=String\nText=09:00-10:00 合成缺失年份课程\n";
        File.WriteAllText(schedule, text, new UTF8Encoding(false)); result = RainmeterImporter.ReadCourses(schedule);
        Check(result.Items.Count == 1 && result.Items[0].SemesterStart == new DateTime(DateTime.Today.Year, 1, 1).AddDays(60) && result.Warnings.Count >= 2, "legacy day-of-year origin warns about missing year/range");
        text = "[Variables]\nSemesterStart=2026-03-02\n[MeterMonC1]\nMeter=String\nText=25:00-26:00 合成坏时间\n[MeterTueC1]\nMeter=String\nText=10:00-11:00 #UnknownVariable#\n";
        File.WriteAllText(schedule, text, new UTF8Encoding(false)); result = RainmeterImporter.ReadCourses(schedule);
        Check(result.Items.Count == 0 && result.Warnings.Count >= 2, "bad time and unresolved variables skipped");
    }

    private static int Main(string[] args)
    {
        string root = Path.Combine(Path.GetTempPath(), "tritime-planner-tests-" + Guid.NewGuid().ToString("N"));
        try
        {
            if (args.Length == 1 && args[0] == "--inspect-rainmeter")
            {
                string skins = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Rainmeter", "Skins");
                PlannerImportResult<PlannerEvent> events = RainmeterImporter.ReadEvents(Path.Combine(skins, "MajorEvents", "@Resources", "events.tsv"));
                PlannerImportResult<PlannerCourse> courses = RainmeterImporter.ReadCourses(Path.Combine(skins, "schedule", "Schedule.ini"));
                PlannerStore validation = new PlannerStore(null); validation.ReplaceData(events.Items, courses.Items);
                Console.WriteLine("Local import inspection: events=" + events.Items.Count + ", courses=" + courses.Items.Count + ", warnings=" + (events.Warnings.Count + courses.Warnings.Count) + ". Private contents omitted; source files unchanged."); return 0;
            }
            Directory.CreateDirectory(root); CoreChecks(); PersistenceChecks(root); ImportChecks(root); TransferChecks(root);
            Console.WriteLine("Planner checks passed: " + _assertions.ToString(CultureInfo.InvariantCulture)); return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error.GetType().Name + ": " + error.Message); return 1; }
        finally
        {
            string full = Path.GetFullPath(root), prefix = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && Path.GetFileName(full).StartsWith("tritime-planner-tests-", StringComparison.Ordinal) && Directory.Exists(full)) Directory.Delete(full, true);
        }
    }
}
