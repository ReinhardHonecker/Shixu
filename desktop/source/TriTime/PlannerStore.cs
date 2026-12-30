using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace TriTime
{
    internal sealed class PlannerEvent
    {
        public string Id { get; set; }
        public DateTime Date { get; set; }
        public string Title { get; set; }
        public bool IsHighPriority { get; set; }
        public bool Completed { get; set; }
        public string Notes { get; set; }
    }

    internal sealed class PlannerCourse
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public string Location { get; set; }
        public string Folder { get; set; }
        public DayOfWeek Day { get; set; }
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        public DateTime SemesterStart { get; set; }
        public int FirstWeek { get; set; }
        public int LastWeek { get; set; }
        public int WeekPattern { get; set; }
    }

    internal sealed class PlannerAgendaItem
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public string Detail { get; set; }
        public string Location { get; set; }
        public string Folder { get; set; }
        public bool IsCourse { get; set; }
        public bool IsHighPriority { get; set; }
        public bool Completed { get; set; }
        public DateTime Date { get; set; }
        public TimeSpan? StartTime { get; set; }
        public TimeSpan? EndTime { get; set; }
    }

    /// <summary>Local date-only planner data. A null directory creates an isolated in-memory store.</summary>
    internal sealed partial class PlannerStore
    {
        private readonly string _file;
        private List<PlannerEvent> _events = new List<PlannerEvent>();
        private List<PlannerCourse> _courses = new List<PlannerCourse>();
        private bool _blocked, _hadFile;
        private long _unreadLength=-1;
        private DateTime _unreadWriteTime;
        private string _fileHash;
        internal string Warning { get; private set; }
        internal long Revision { get; private set; }
        internal IList<PlannerEvent> Events { get { return new ReadOnlyCollection<PlannerEvent>(CloneEvents(_events, false)); } }
        internal IList<PlannerCourse> Courses { get { return new ReadOnlyCollection<PlannerCourse>(CloneCourses(_courses, false)); } }

        internal PlannerStore(string directory)
        {
            Warning = "";
            if (directory == null) return;
            _file = Path.Combine(Path.GetFullPath(directory), "planner.xml");
            try
            {
                if (!File.Exists(_file)) return;
                _hadFile=true;
                var original=new FileInfo(_file);
                _unreadLength=original.Length;_unreadWriteTime=original.LastWriteTimeUtc;
                byte[] bytes = ReadBounded(_file);
                _fileHash = Hash(bytes);
                List<PlannerEvent> events;
                List<PlannerCourse> courses;
                Deserialize(bytes, out events, out courses);
                ValidateIds(events, courses);
                _events = events; _courses = courses; Revision = 1;
            }
            catch (Exception error)
            {
                if (!(error is IOException || error is UnauthorizedAccessException || error is XmlException || error is ArgumentException || error is FormatException || error is OverflowException)) throw;
                _blocked = true;
                Warning = "日程数据文件无法读取或格式无效；原文件已保留，保存已暂停。请查看「备份与恢复」或修复文件后重新打开。";
            }
        }

        internal void ReplaceData(IList<PlannerEvent> events, IList<PlannerCourse> courses)
        {
            if (_blocked) throw new InvalidOperationException(Warning);
            List<PlannerEvent> nextEvents = CloneEvents(events, true);
            List<PlannerCourse> nextCourses = CloneCourses(courses, true);
            ValidateIds(nextEvents, nextCourses);
            if (_file != null)
            {
                bool exists = File.Exists(_file);
                if (exists != _hadFile || (exists && Hash(ReadBounded(_file)) != _fileHash))
                {
                    _blocked = true; Warning = "日程文件已被其他程序修改；为保留原文件，保存已暂停。请重新打开程序后再编辑。";
                    throw new InvalidOperationException(Warning);
                }
                byte[] bytes = Serialize(nextEvents, nextCourses);
                if (bytes.Length > 2 * 1024 * 1024) throw new ArgumentException("日程数据超过本地文件大小限制。");
                string hash = Hash(bytes);
                SaveAtomically(bytes,PreviousFile);
                _fileHash = hash; _hadFile = true;
            }
            _events = nextEvents; _courses = nextCourses; Revision++; Warning = "";
        }

        internal void ToggleCompleted(string id)
        {
            List<PlannerEvent> next = CloneEvents(_events, false);
            PlannerEvent found = next.Find(delegate(PlannerEvent item) { return string.Equals(item.Id, id, StringComparison.Ordinal); });
            if (found == null) throw new ArgumentException("找不到要更新的事项。", "id");
            found.Completed = !found.Completed; ReplaceData(next, _courses);
        }

        // Calculate only dots. Building and sorting up to 49 daily agendas is
        // unnecessary when navigating months, especially with a large archive.
        internal HashSet<DateTime> MarkedDays(DateTime first,int days)
        {
            DateTime limit=first.Date.AddDays(days);
            first=first.Date;
            var result=new HashSet<DateTime>();
            foreach(PlannerEvent item in _events)
                if(!item.Completed && item.Date>=first && item.Date<limit)result.Add(item.Date);
            foreach(PlannerCourse c in _courses)
            {
                DateTime start=c.SemesterStart.AddDays((c.FirstWeek-1)*7);
                if(start<first)start=first;
                DateTime end=c.SemesterStart.AddDays(c.LastWeek*7);
                if(end>limit)end=limit;
                int offset=((int)c.Day-(int)start.DayOfWeek+7)%7;
                for(DateTime d=start.AddDays(offset);d<end;d=d.AddDays(7))
                {
                    int week=(d-c.SemesterStart).Days/7+1;
                    if(d.Year<=2100 && (c.WeekPattern==0 || c.WeekPattern==1+((week-1)%2)))result.Add(d);
                }
            }
            return result;
        }

        internal IList<PlannerAgendaItem> AgendaForDate(DateTime date)
        {
            date = DateOnly(date);
            List<PlannerAgendaItem> result = new List<PlannerAgendaItem>();
            foreach (PlannerCourse course in _courses)
            {
                int elapsed = (date - course.SemesterStart).Days;
                if (elapsed < 0 || date.DayOfWeek != course.Day) continue;
                int week = elapsed / 7 + 1;
                if (week < course.FirstWeek || week > course.LastWeek || (course.WeekPattern == 1 && week % 2 == 0) || (course.WeekPattern == 2 && week % 2 != 0)) continue;
                result.Add(new PlannerAgendaItem { Id = course.Id, Title = course.Title, Date = date, StartTime = course.StartTime, EndTime = course.EndTime, Location = course.Location, IsCourse = true, Folder = course.Folder,
                    Detail = FormatTime(course.StartTime) + "–" + FormatTime(course.EndTime) + (course.Location.Length == 0 ? "" : " · " + course.Location) + " · 第" + week.ToString(CultureInfo.InvariantCulture) + "周" });
            }
            foreach (PlannerEvent item in _events)
                if (item.Date == date) result.Add(new PlannerAgendaItem { Id = item.Id, Title = item.Title, Date = date, IsCourse = false, IsHighPriority = item.IsHighPriority, Completed = item.Completed, Detail = item.Notes, Folder = "" });
            result.Sort(delegate(PlannerAgendaItem first, PlannerAgendaItem second)
            {
                if (first.IsCourse != second.IsCourse) return first.IsCourse ? -1 : 1;
                int time = Nullable.Compare<TimeSpan>(first.StartTime, second.StartTime); if (time != 0) return time;
                if (first.Completed != second.Completed) return first.Completed ? 1 : -1;
                if (first.IsHighPriority != second.IsHighPriority) return first.IsHighPriority ? -1 : 1;
                int title = string.Compare(first.Title, second.Title, StringComparison.Ordinal); return title != 0 ? title : string.Compare(first.Id, second.Id, StringComparison.Ordinal);
            });
            return new ReadOnlyCollection<PlannerAgendaItem>(result);
        }

        internal IList<PlannerEvent> UpcomingEvents(DateTime today, int count)
        {
            today = DateOnly(today); List<PlannerEvent> result = new List<PlannerEvent>();
            if (count <= 0) return new ReadOnlyCollection<PlannerEvent>(result);
            foreach (PlannerEvent item in _events) if (!item.Completed && item.Date >= today) result.Add(Copy(item));
            result.Sort(delegate(PlannerEvent first, PlannerEvent second)
            {
                int date = first.Date.CompareTo(second.Date); if (date != 0) return date;
                if (first.IsHighPriority != second.IsHighPriority) return first.IsHighPriority ? -1 : 1;
                int title = string.Compare(first.Title, second.Title, StringComparison.Ordinal); return title != 0 ? title : string.Compare(first.Id, second.Id, StringComparison.Ordinal);
            });
            if (result.Count > count) result.RemoveRange(count, result.Count - count);
            return new ReadOnlyCollection<PlannerEvent>(result);
        }

        private void SaveAtomically(byte[] bytes,string previous)
        {
            string directory = Path.GetDirectoryName(_file); Directory.CreateDirectory(directory);
            string temporary = Path.Combine(directory, ".planner-" + Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                using (FileStream stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { stream.Write(bytes, 0, bytes.Length); stream.Flush(true); }
                if (_hadFile) File.Replace(temporary, _file, previous); else File.Move(temporary, _file);
            }
            finally { if (File.Exists(temporary)) { try { File.Delete(temporary); } catch (IOException) { } catch (UnauthorizedAccessException) { } } }
        }

        private static byte[] Serialize(List<PlannerEvent> events, List<PlannerCourse> courses)
        {
            using (MemoryStream stream = new MemoryStream())
            {
                XmlWriterSettings settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true, NewLineHandling = NewLineHandling.Entitize, CloseOutput = false };
                using (XmlWriter writer = XmlWriter.Create(stream, settings))
                {
                    writer.WriteStartElement("TriTimePlanner"); writer.WriteAttributeString("version", "1"); writer.WriteStartElement("Events");
                    foreach (PlannerEvent item in events)
                    {
                        writer.WriteStartElement("Event"); Attribute(writer, "id", item.Id); Attribute(writer, "date", item.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)); Attribute(writer, "title", item.Title);
                        Attribute(writer, "high", XmlConvert.ToString(item.IsHighPriority)); Attribute(writer, "completed", XmlConvert.ToString(item.Completed)); writer.WriteElementString("Notes", item.Notes); writer.WriteEndElement();
                    }
                    writer.WriteEndElement(); writer.WriteStartElement("Courses");
                    foreach (PlannerCourse course in courses)
                    {
                        writer.WriteStartElement("Course"); Attribute(writer, "id", course.Id); Attribute(writer, "title", course.Title); Attribute(writer, "location", course.Location); Attribute(writer, "folder", course.Folder);
                        Attribute(writer, "day", ((int)course.Day).ToString(CultureInfo.InvariantCulture)); Attribute(writer, "start", FormatTime(course.StartTime)); Attribute(writer, "end", FormatTime(course.EndTime));
                        Attribute(writer, "semester", course.SemesterStart.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)); Attribute(writer, "first", course.FirstWeek.ToString(CultureInfo.InvariantCulture)); Attribute(writer, "last", course.LastWeek.ToString(CultureInfo.InvariantCulture)); Attribute(writer, "pattern", course.WeekPattern.ToString(CultureInfo.InvariantCulture)); writer.WriteEndElement();
                    }
                    writer.WriteEndElement(); writer.WriteEndElement();
                }
                return stream.ToArray();
            }
        }

        private static void Deserialize(byte[] bytes, out List<PlannerEvent> events, out List<PlannerCourse> courses)
        {
            XmlReaderSettings settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 2 * 1024 * 1024 };
            XmlDocument document = new XmlDocument(); document.XmlResolver = null;
            using (MemoryStream stream = new MemoryStream(bytes))
            {
                using (XmlReader probe = XmlReader.Create(stream,settings))
                    while(probe.Read()) if(probe.Depth>4)throw new FormatException("日程 XML 嵌套过深。");
                stream.Position=0;
                using (XmlReader reader = XmlReader.Create(stream,settings))document.Load(reader);
            }
            XmlElement root = document.DocumentElement;
            if (root == null || root.Name != "TriTimePlanner" || root.GetAttribute("version") != "1" || root.SelectNodes("Events").Count != 1 || root.SelectNodes("Courses").Count != 1) throw new FormatException("日程文件结构无效。");
            EnsureAttributes(root, new[] { "version" });
            foreach (XmlNode node in root.ChildNodes)
                if (node is XmlElement && node.Name != "Events" && node.Name != "Courses") throw new FormatException("日程文件包含不支持的数据类型。");
            EnsureAttributes((XmlElement)root.SelectSingleNode("Events"), new string[0]);
            EnsureAttributes((XmlElement)root.SelectSingleNode("Courses"), new string[0]);
            events = new List<PlannerEvent>(); courses = new List<PlannerCourse>();
            foreach (XmlNode node in root.SelectSingleNode("Events").ChildNodes)
            {
                XmlElement item = node as XmlElement; if (item == null) continue; if (item.Name != "Event") throw new FormatException("事项记录格式无效。");
                EnsureAttributes(item, new[] { "id", "date", "title", "high", "completed" });
                if (item.SelectNodes("Notes").Count != 1) throw new FormatException("事项备注格式无效。");
                foreach (XmlNode child in item.ChildNodes) if (child is XmlElement && child.Name != "Notes") throw new FormatException("事项包含不支持的数据字段。");
                XmlElement notes = (XmlElement)item.SelectSingleNode("Notes"); EnsureAttributes(notes, new string[0]);
                foreach (XmlNode child in notes.ChildNodes) if (child is XmlElement) throw new FormatException("事项备注包含不支持的格式。");
                events.Add(new PlannerEvent { Id = Required(item, "id"), Date = ParseDate(Required(item, "date")), Title = Required(item, "title"), IsHighPriority = XmlConvert.ToBoolean(Required(item, "high")), Completed = XmlConvert.ToBoolean(Required(item, "completed")), Notes = item.SelectSingleNode("Notes") == null ? "" : item.SelectSingleNode("Notes").InnerText });
            }
            foreach (XmlNode node in root.SelectSingleNode("Courses").ChildNodes)
            {
                XmlElement item = node as XmlElement; if (item == null) continue; if (item.Name != "Course") throw new FormatException("课程记录格式无效。");
                EnsureAttributes(item, new[] { "id", "title", "location", "folder", "day", "start", "end", "semester", "first", "last", "pattern" });
                foreach (XmlNode child in item.ChildNodes) if (child is XmlElement) throw new FormatException("课程包含不支持的数据字段。");
                courses.Add(new PlannerCourse { Id = Required(item, "id"), Title = Required(item, "title"), Location = item.GetAttribute("location"), Folder = item.GetAttribute("folder"), Day = (DayOfWeek)ParseInt(item, "day"), StartTime = ParseTime(Required(item, "start")), EndTime = ParseTime(Required(item, "end")), SemesterStart = ParseDate(Required(item, "semester")), FirstWeek = ParseInt(item, "first"), LastWeek = ParseInt(item, "last"), WeekPattern = ParseInt(item, "pattern") });
            }
            events = CloneEvents(events, false); courses = CloneCourses(courses, false);
        }

        private static string Required(XmlElement item, string name) { if (!item.HasAttribute(name)) throw new FormatException("日程记录缺少必要字段。"); return item.GetAttribute(name); }
        private static void EnsureAttributes(XmlElement item, string[] allowed)
        {
            foreach (XmlAttribute attribute in item.Attributes)
                if (Array.IndexOf<string>(allowed, attribute.Name) < 0) throw new FormatException("日程文件包含不支持的属性。");
        }
        private static int ParseInt(XmlElement item, string name) { return int.Parse(Required(item, name), NumberStyles.Integer, CultureInfo.InvariantCulture); }
        private static void Attribute(XmlWriter writer, string name, string value) { writer.WriteAttributeString(name, value); }
        internal static DateTime DateOnly(DateTime value) { return DateTime.SpecifyKind(value.Date, DateTimeKind.Unspecified); }
        internal static string FormatTime(TimeSpan value) { return ((int)value.TotalHours).ToString("00", CultureInfo.InvariantCulture) + ":" + value.Minutes.ToString("00", CultureInfo.InvariantCulture); }
        internal static DateTime ParseDate(string text) { return DateTime.ParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None); }
        internal static TimeSpan ParseTime(string text)
        {
            Match match = Regex.Match(text ?? "", @"^(\d{1,2}):(\d{2})$"); int hour, minute;
            if (!match.Success || !int.TryParse(match.Groups[1].Value, out hour) || !int.TryParse(match.Groups[2].Value, out minute) || hour > 24 || minute > 59 || (hour == 24 && minute != 0)) throw new FormatException("课程时间格式无效。");
            return new TimeSpan(hour, minute, 0);
        }
        private static string Text(string value, string field, int maximum, bool required)
        {
            value = (value ?? "").Trim(); if ((required && value.Length == 0) || value.Length > maximum) throw new ArgumentException(field + "为空或过长。");
            try { XmlConvert.VerifyXmlChars(value); } catch (XmlException) { throw new ArgumentException(field + "含无效字符。"); } return value;
        }
        private static DateTime ValidDate(DateTime value)
        { value = DateOnly(value); if (value.Year < 1900 || value.Year > 2100) throw new ArgumentException("日期必须在1900至2100年之间。"); return value; }
        private static string Id(string id, bool allowNew)
        {
            if (string.IsNullOrWhiteSpace(id) && allowNew) return Guid.NewGuid().ToString("N");
            id = (id ?? "").Trim(); if (!Regex.IsMatch(id, @"^[A-Za-z0-9][A-Za-z0-9._:-]{0,99}$")) throw new ArgumentException("记录ID无效。"); return id;
        }
        private static PlannerEvent Copy(PlannerEvent item) { return new PlannerEvent { Id = item.Id, Date = item.Date, Title = item.Title, IsHighPriority = item.IsHighPriority, Completed = item.Completed, Notes = item.Notes }; }
        private static List<PlannerEvent> CloneEvents(IList<PlannerEvent> items, bool allowNew)
        {
            if (items == null) throw new ArgumentNullException("events"); if (items.Count > 5000) throw new ArgumentException("事项数量过多。");
            List<PlannerEvent> result = new List<PlannerEvent>();
            foreach (PlannerEvent source in items)
            {
                if (source == null) throw new ArgumentException("事项记录为空。");
                PlannerEvent item = Copy(source); item.Id = Id(item.Id, allowNew); item.Date = ValidDate(item.Date); item.Title = Text(item.Title, "事项标题", 300, true); item.Notes = Text(item.Notes, "备注", 4000, false); result.Add(item);
            }
            return result;
        }
        private static List<PlannerCourse> CloneCourses(IList<PlannerCourse> items, bool allowNew)
        {
            if (items == null) throw new ArgumentNullException("courses"); if (items.Count > 2000) throw new ArgumentException("课程数量过多。");
            List<PlannerCourse> result = new List<PlannerCourse>();
            foreach (PlannerCourse source in items)
            {
                if (source == null) throw new ArgumentException("课程记录为空。");
                PlannerCourse item = new PlannerCourse { Id = Id(source.Id, allowNew), Title = Text(source.Title, "课程标题", 300, true), Location = Text(source.Location, "课程地点", 300, false), Folder = Text(source.Folder, "关联文件夹", 1024, false), Day = source.Day, StartTime = source.StartTime, EndTime = source.EndTime, SemesterStart = ValidDate(source.SemesterStart), FirstWeek = source.FirstWeek, LastWeek = source.LastWeek, WeekPattern = source.WeekPattern };
                if ((int)item.Day < 0 || (int)item.Day > 6 || item.StartTime < TimeSpan.Zero || item.EndTime > TimeSpan.FromHours(24) || item.StartTime >= item.EndTime || item.StartTime.Ticks % TimeSpan.TicksPerMinute != 0 || item.EndTime.Ticks % TimeSpan.TicksPerMinute != 0) throw new ArgumentException("课程星期或起止时间无效。");
                if (item.FirstWeek < 1 || item.LastWeek > 60 || item.FirstWeek > item.LastWeek || item.WeekPattern < 0 || item.WeekPattern > 2) throw new ArgumentException("课程周次或单双周无效。"); result.Add(item);
            }
            return result;
        }
        private static void ValidateIds(List<PlannerEvent> events, List<PlannerCourse> courses)
        {
            HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (PlannerEvent item in events) if (!ids.Add(item.Id)) throw new ArgumentException("记录ID重复。");
            foreach (PlannerCourse item in courses) if (!ids.Add(item.Id)) throw new ArgumentException("记录ID重复。");
        }
        private static byte[] ReadBounded(string path)
        {
            using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
            {
                if(stream.Length>2*1024*1024)throw new FormatException("日程文件过大。");
                using(var reader=new BinaryReader(stream))return reader.ReadBytes((int)stream.Length);
            }
        }
        internal static string Hash(byte[] bytes)
        { using (SHA256 algorithm = SHA256.Create()) { byte[] hash = algorithm.ComputeHash(bytes); StringBuilder text = new StringBuilder(); foreach (byte value in hash) text.Append(value.ToString("x2", CultureInfo.InvariantCulture)); return text.ToString(); } }
    }

    internal sealed class PlannerImportResult<T>
    {
        internal IList<T> Items { get; private set; }
        internal IList<string> Warnings { get; private set; }
        internal PlannerImportResult(List<T> items, List<string> warnings) { Items = new ReadOnlyCollection<T>(items); Warnings = new ReadOnlyCollection<string>(warnings); }
    }

    /// <summary>Reads data and a restricted INI grammar; never invokes Rainmeter actions or scripts.</summary>
    internal static class RainmeterImporter
    {
        private sealed class IniSection
        {
            internal string Name; internal int Line; internal Dictionary<string, string> Values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            internal string Get(string key) { string value; return Values.TryGetValue(key, out value) ? value : ""; }
        }
        private sealed class CourseVariant
        {
            internal Dictionary<string, string> Variables; internal int First = 1, Last = 18;
        }

        internal static PlannerImportResult<PlannerEvent> ReadEvents(string path)
        {
            List<PlannerEvent> result = new List<PlannerEvent>(); List<string> warnings = new List<string>(); HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
            string[] lines = ReadText(path).Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i]; if (string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith("#", StringComparison.Ordinal)) continue;
                string[] fields = line.Split('\t'); DateTime date;
                if (fields.Length == 3 && fields[0].Trim().Equals("date", StringComparison.OrdinalIgnoreCase) && fields[1].Trim().Equals("title", StringComparison.OrdinalIgnoreCase)) continue;
                if (fields.Length != 3 || !DateTime.TryParseExact(fields[0].Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date) || date.Year < 1900 || date.Year > 2100 || string.IsNullOrWhiteSpace(fields[1]) || fields[1].Trim().Length > 300 || !(fields[2].Trim().Equals("normal", StringComparison.OrdinalIgnoreCase) || fields[2].Trim().Equals("high", StringComparison.OrdinalIgnoreCase)))
                { warnings.Add("第" + (i + 1).ToString(CultureInfo.InvariantCulture) + "行事项格式无效，已跳过。"); continue; }
                PlannerEvent item = new PlannerEvent { Date = PlannerStore.DateOnly(date), Title = fields[1].Trim(), IsHighPriority = fields[2].Trim().Equals("high", StringComparison.OrdinalIgnoreCase), Notes = "" };
                try { XmlConvert.VerifyXmlChars(item.Title); } catch (XmlException) { warnings.Add("第" + (i + 1).ToString(CultureInfo.InvariantCulture) + "行含无效字符，已跳过。"); continue; }
                item.Id = StableId("rainmeter-event-", item.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "\n" + item.Title + "\n" + item.IsHighPriority);
                if (ids.Add(item.Id)) result.Add(item); else warnings.Add("第" + (i + 1).ToString(CultureInfo.InvariantCulture) + "行是重复事项，已合并。");
            }
            return new PlannerImportResult<PlannerEvent>(result, warnings);
        }

        internal static PlannerImportResult<PlannerCourse> ReadCourses(string path)
        {
            List<PlannerCourse> result = new List<PlannerCourse>(); List<string> warnings = new List<string>();
            List<IniSection> sections = ParseIni(ReadText(path)); Dictionary<string, string> variables = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (IniSection section in sections) if (section.Name.Equals("Variables", StringComparison.OrdinalIgnoreCase)) foreach (KeyValuePair<string, string> pair in section.Values) variables[pair.Key] = pair.Value;
            DateTime semester = SemesterStart(sections, variables, warnings);
            List<CourseVariant> variants = ReadVariants(sections, variables, warnings); HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
            bool assumedRange = false;
            foreach (IniSection section in sections)
            {
                if (!section.Get("Meter").Equals("String", StringComparison.OrdinalIgnoreCase)) continue;
                DayOfWeek day; if (!CourseDay(section.Name, section.Get("Group"), out day)) continue;
                Match time = Regex.Match(section.Get("Text"), @"^\s*(\d{1,2}:\d{2})\s*[-–—]\s*(\d{1,2}:\d{2})\s+(.+?)\s*$"); if (!time.Success) continue;
                TimeSpan start, end;
                try { start = PlannerStore.ParseTime(time.Groups[1].Value); end = PlannerStore.ParseTime(time.Groups[2].Value); if (start >= end) throw new FormatException(); }
                catch (FormatException) { warnings.Add(LineWarning(section, "课程时间无效，已跳过")); continue; }
                string raw = time.Groups[3].Value;
                List<CourseVariant> choices = raw.IndexOf("#CourseText#", StringComparison.OrdinalIgnoreCase) >= 0 ? variants : new List<CourseVariant> { new CourseVariant { Variables = variables } };
                foreach (CourseVariant variant in choices)
                {
                    string title = Expand(raw, variant.Variables); string location = ""; Match place = Regex.Match(title, @"\s*\[([^\[\]]*)\]\s*$");
                    if (place.Success) { location = place.Groups[1].Value.Trim(); title = title.Substring(0, place.Index).Trim(); }
                    int first = variant.First, last = variant.Last; Match range = Regex.Match(title, @"[（(]?\s*第?\s*(\d{1,2})\s*[-–—~至]\s*(\d{1,2})\s*周\s*[）)]?");
                    if (range.Success)
                    {
                        first = Math.Max(first, int.Parse(range.Groups[1].Value, CultureInfo.InvariantCulture)); last = Math.Min(last, int.Parse(range.Groups[2].Value, CultureInfo.InvariantCulture)); title = title.Remove(range.Index, range.Length).Trim();
                    }
                    else assumedRange = true;
                    int pattern = title.IndexOf("单周", StringComparison.Ordinal) >= 0 ? 1 : title.IndexOf("双周", StringComparison.Ordinal) >= 0 ? 2 : 0;
                    title = Regex.Replace(title, @"[（(]?\s*[单双]周\s*[）)]?", "").Trim();
                    if (title.IndexOf('#') >= 0 || title.Length == 0 || title.Length > 300 || location.Length > 300 || first < 1 || last > 60 || first > last) { warnings.Add(LineWarning(section, "课程标题、变量或周次无法可靠识别，已跳过")); continue; }
                    string folder = ""; Match action = Regex.Match(section.Get("LeftMouseUpAction"), "^\\s*\\[\\s*\"([^\"]+)\"\\s*\\]\\s*$");
                    if (action.Success) folder = Expand(action.Groups[1].Value, variant.Variables);
                    else if (section.Get("LeftMouseUpAction").Length != 0) warnings.Add(LineWarning(section, "关联动作不是单一目录入口，已忽略该动作"));
                    if (folder.IndexOf('#') >= 0 || folder.Length > 1024) { folder = ""; warnings.Add(LineWarning(section, "关联目录含未解析变量或过长，已留空")); }
                    PlannerCourse item = new PlannerCourse { Title = title, Location = location, Folder = folder, Day = day, StartTime = start, EndTime = end, SemesterStart = semester, FirstWeek = first, LastWeek = last, WeekPattern = pattern };
                    try { XmlConvert.VerifyXmlChars(item.Title); XmlConvert.VerifyXmlChars(item.Location); XmlConvert.VerifyXmlChars(item.Folder); }
                    catch (XmlException) { warnings.Add(LineWarning(section, "课程含无效字符，已跳过")); continue; }
                    item.Id = StableId("rainmeter-course-", ((int)item.Day).ToString(CultureInfo.InvariantCulture) + "|" + PlannerStore.FormatTime(start) + "|" + PlannerStore.FormatTime(end) + "|" + title + "|" + semester.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "|" + first + "|" + last + "|" + pattern + "|" + location);
                    if (ids.Add(item.Id)) result.Add(item);
                }
            }
            if (assumedRange) warnings.Add("未注明完整周次范围的课程暂按第1–18周并结合原切换条件导入，请核对。 ");
            if (result.Count == 0) warnings.Add("没有找到可可靠识别的课程；支持按星期分组、起止时间和文本课程的皮肤格式。");
            return new PlannerImportResult<PlannerCourse>(result, warnings);
        }

        private static List<CourseVariant> ReadVariants(List<IniSection> sections, Dictionary<string, string> variables, List<string> warnings)
        {
            List<CourseVariant> result = new List<CourseVariant>();
            foreach (IniSection section in sections) foreach (KeyValuePair<string, string> pair in section.Values)
            {
                if (!Regex.IsMatch(pair.Key, @"^IfCondition\d*$", RegexOptions.IgnoreCase)) continue;
                string suffix = pair.Key.Substring("IfCondition".Length); string action = section.Get("IfTrueAction" + suffix);
                if (!Regex.IsMatch(action, @"!SetVariable\s+CourseText\s+""", RegexOptions.IgnoreCase)) continue;
                if (pair.Value.Contains("||")) { warnings.Add(LineWarning(section, "课程切换规则包含不支持的逻辑，已忽略该规则")); continue; }
                const string comparison = @"\bMeasureCurrentWeek\s*(>=|<=|=|>|<)\s*(\d{1,2})\b";
                MatchCollection conditions = Regex.Matches(pair.Value, comparison, RegexOptions.IgnoreCase);
                string remainder = Regex.Replace(pair.Value, comparison, "", RegexOptions.IgnoreCase);
                remainder = remainder.Replace("&&", "").Replace("(", "").Replace(")", "").Trim();
                if (conditions.Count == 0 || remainder.Length != 0) { warnings.Add(LineWarning(section, "课程切换规则无法识别，已忽略该规则")); continue; }
                CourseVariant variant = new CourseVariant { Variables = new Dictionary<string, string>(variables, StringComparer.OrdinalIgnoreCase) };
                foreach (Match condition in conditions)
                {
                    int number = int.Parse(condition.Groups[2].Value, CultureInfo.InvariantCulture); string operation = condition.Groups[1].Value;
                    if (operation == ">=") variant.First = Math.Max(variant.First, number); else if (operation == ">") variant.First = Math.Max(variant.First, number + 1); else if (operation == "<=") variant.Last = Math.Min(variant.Last, number); else if (operation == "<") variant.Last = Math.Min(variant.Last, number - 1); else { variant.First = Math.Max(variant.First, number); variant.Last = Math.Min(variant.Last, number); }
                }
                foreach (Match variable in Regex.Matches(action, @"!SetVariable\s+([A-Za-z]\w*)\s+""([^""]*)""", RegexOptions.IgnoreCase)) variant.Variables[variable.Groups[1].Value] = variable.Groups[2].Value;
                if (variant.First <= variant.Last) result.Add(variant);
            }
            if (result.Count == 0) result.Add(new CourseVariant { Variables = variables });
            return result;
        }
        private static DateTime SemesterStart(List<IniSection> sections, Dictionary<string, string> variables, List<string> warnings)
        {
            foreach (string key in new[] { "SemesterStart", "TermStart", "SemesterStartDate" })
            {
                string value; DateTime date;
                if (variables.TryGetValue(key, out value) && DateTime.TryParseExact(value.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date) && date.Year >= 1900 && date.Year <= 2100) return PlannerStore.DateOnly(date);
            }
            int dayOfYear = 0;
            foreach (IniSection section in sections)
            {
                if (!section.Name.Equals("MeasureCurrentWeek", StringComparison.OrdinalIgnoreCase)) continue;
                Match match = Regex.Match(section.Get("Formula"), @"MeasureDayOfYear\s*-\s*(\d{1,3})", RegexOptions.IgnoreCase);
                if (match.Success) int.TryParse(match.Groups[1].Value, out dayOfYear);
            }
            int year = DateTime.Today.Year;
            if (dayOfYear >= 1 && dayOfYear <= (DateTime.IsLeapYear(year) ? 366 : 365))
            { warnings.Add("原课表未声明学期年份；候选按本机当前年份与原年内起始日生成，请确认学期起始日期。"); return new DateTime(year, 1, 1).AddDays(dayOfYear - 1); }
            warnings.Add("原课表未声明可识别的学期起始日；候选暂以本周一开始，请先确认学期日期。");
            DateTime today = DateTime.Today; return PlannerStore.DateOnly(today.AddDays(-(((int)today.DayOfWeek + 6) % 7)));
        }
        private static bool CourseDay(string section, string group, out DayOfWeek day)
        {
            string[] names = { "Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat" };
            for (int i = 0; i < names.Length; i++)
                if (Regex.IsMatch(section, @"^Meter" + names[i] + @"C\d+$", RegexOptions.IgnoreCase) || Regex.IsMatch(group, @"(?:^|\|)\s*" + names[i] + @"Text\s*(?:\||$)", RegexOptions.IgnoreCase)) { day = (DayOfWeek)i; return true; }
            day = DayOfWeek.Sunday; return false;
        }
        private static string Expand(string text, Dictionary<string, string> variables)
        {
            return Regex.Replace(text ?? "", @"#([A-Za-z]\w*)#", delegate(Match match) { string value; return variables.TryGetValue(match.Groups[1].Value, out value) ? value : match.Value; });
        }
        private static List<IniSection> ParseIni(string text)
        {
            List<IniSection> result = new List<IniSection>(); IniSection current = null; string[] lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim(); if (line.Length == 0 || line.StartsWith(";", StringComparison.Ordinal)) continue;
                Match header = Regex.Match(line, @"^\[([^\]]+)\]$"); if (header.Success) { current = new IniSection { Name = header.Groups[1].Value, Line = i + 1 }; result.Add(current); continue; }
                int equals = line.IndexOf('='); if (current != null && equals > 0) current.Values[line.Substring(0, equals).Trim()] = line.Substring(equals + 1).Trim();
            }
            return result;
        }
        private static string ReadText(string path)
        {
            if (new FileInfo(path).Length > 2 * 1024 * 1024) throw new FormatException("导入文件过大。");
            byte[] bytes = File.ReadAllBytes(path); if (bytes.Length > 2 * 1024 * 1024) throw new FormatException("导入文件过大。");
            if (bytes.Length >= 2 && bytes[0] == 255 && bytes[1] == 254) return new UnicodeEncoding(false, true, true).GetString(bytes, 2, bytes.Length - 2);
            if (bytes.Length >= 2 && bytes[0] == 254 && bytes[1] == 255) return new UnicodeEncoding(true, true, true).GetString(bytes, 2, bytes.Length - 2);
            int offset = bytes.Length >= 3 && bytes[0] == 239 && bytes[1] == 187 && bytes[2] == 191 ? 3 : 0;
            try { return new UTF8Encoding(false, true).GetString(bytes, offset, bytes.Length - offset); }
            catch (DecoderFallbackException) { return Encoding.GetEncoding(936, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback).GetString(bytes); }
        }
        private static string StableId(string prefix, string content) { return prefix + PlannerStore.Hash(Encoding.UTF8.GetBytes(content)).Substring(0, 32); }
        private static string LineWarning(IniSection section, string message) { return "第" + section.Line.ToString(CultureInfo.InvariantCulture) + "行课程：" + message + "。"; }
    }
}
