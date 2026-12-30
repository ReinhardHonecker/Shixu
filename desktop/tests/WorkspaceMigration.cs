using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using TriTime;

internal static class WorkspaceMigration
{
    private sealed class Options
    {
        internal bool Apply;
        internal string DataDirectory;
        internal string SkinsPath;
    }
    private sealed class LegacyPlan
    {
        internal string Name, Sequence;
        internal int Stages;
    }

    private static int Main(string[] args)
    {
        try
        {
            if (args.Length == 1 && args[0] == "--self-test") return SelfTest();
            Options options = ParseOptions(args);
            return Run(options, Console.Out);
        }
        catch (Exception error)
        {
            // Never echo raw exception messages: file paths and source values can be private.
            Console.Error.WriteLine("迁移未完成：本地读取、权限或数据校验失败（" + error.GetType().Name + "）。已有数据不会被自动清空，请检查后重试。");
            return 1;
        }
    }

    private static Options ParseOptions(string[] args)
    {
        Options options = new Options
        {
            DataDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TriTime", "workspace"),
            SkinsPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Rainmeter", "Skins")
        };
        bool preview = false;
        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--preview": preview = true; break;
                case "--apply": options.Apply = true; break;
                case "--data-directory": if (++i >= args.Length) throw new ArgumentException("缺少数据目录参数。"); options.DataDirectory = args[i]; break;
                case "--skins-path": if (++i >= args.Length) throw new ArgumentException("缺少皮肤目录参数。"); options.SkinsPath = args[i]; break;
                default: throw new ArgumentException("未知迁移参数。");
            }
        }
        if (preview && options.Apply) throw new ArgumentException("不能同时指定预览与写入。");
        options.DataDirectory = Path.GetFullPath(options.DataDirectory); options.SkinsPath = Path.GetFullPath(options.SkinsPath);
        return options;
    }

    private static int Run(Options options, TextWriter output)
    {
        output.WriteLine(options.Apply ? "模式：本地导入（Apply）。" : "模式：只读预览（Preview），不会写入工作台数据。");
        if (!Directory.Exists(options.SkinsPath)) { output.WriteLine("未找到指定的 Rainmeter Skins 目录；没有执行迁移。"); return 1; }

        List<string> warnings = new List<string>();
        IList<PlannerEvent> events = new List<PlannerEvent>(); IList<PlannerCourse> courses = new List<PlannerCourse>();
        string eventPath = Path.Combine(options.SkinsPath, "MajorEvents", "@Resources", "events.tsv");
        string coursePath = Path.Combine(options.SkinsPath, "schedule", "Schedule.ini");
        if (File.Exists(eventPath))
        {
            PlannerImportResult<PlannerEvent> result = RainmeterImporter.ReadEvents(eventPath); events = result.Items; AddWarnings(warnings, result.Warnings);
        }
        else warnings.Add("没有找到旧重要事项文件，本次不导入事项。");
        if (File.Exists(coursePath))
        {
            PlannerImportResult<PlannerCourse> result = RainmeterImporter.ReadCourses(coursePath); courses = result.Items; AddWarnings(warnings, result.Warnings);
        }
        else warnings.Add("没有找到旧课表文件，本次不导入课程。");
        // Validate all candidates before the first write. This store has no persistence.
        PlannerStore validation = new PlannerStore(null); validation.ReplaceData(events, courses);
        events = validation.Events; courses = validation.Courses;
        LegacyPlan plan = ReadLegacyPlan(options.SkinsPath, warnings);
        PlannerStore destination = new PlannerStore(options.DataDirectory);
        bool plannerBlocked = destination.Warning.Length != 0;
        bool plannerExisting = destination.Events.Count != 0 || destination.Courses.Count != 0;
        string focusPath = Path.Combine(options.DataDirectory, "focus.state");
        bool focusExisting = File.Exists(focusPath) || Directory.Exists(focusPath);
        output.WriteLine("导入候选：事项 " + events.Count.ToString(CultureInfo.InvariantCulture) + " 条，课程 " + courses.Count.ToString(CultureInfo.InvariantCulture) + " 条。");
        output.WriteLine(plan == null ? "旧专注计划：没有可用候选。" : "旧专注计划：已验证，共 " + plan.Stages.ToString(CultureInfo.InvariantCulture) + " 段；名称和内容不在日志中显示。");
        if (plannerBlocked) output.WriteLine("工作台日程：现有文件无法安全读取，已保留；本工具不会覆盖，请在界面中处理数据警告。");
        else if (plannerExisting) output.WriteLine("工作台日程：已有数据，自动导入将跳过；如需合并，请使用应用内导入预览。");
        else output.WriteLine("工作台日程：当前没有记录，可以导入候选。");
        output.WriteLine(focusExisting ? "专注存档：已经存在，将保留原计划及当前进度。" : "专注存档：当前不存在，可导入旧计划为未开始状态。");
        foreach (string warning in warnings) output.WriteLine("提示：" + warning.Trim());
        output.WriteLine("源皮肤、脚本和旧计划均只读；未执行任何皮肤动作。");
        if (!options.Apply) return 0;

        if (!plannerBlocked && !plannerExisting && (events.Count > 0 || courses.Count > 0))
        {
            destination.ReplaceData(events, courses);
            output.WriteLine("日程导入完成：事项 " + events.Count.ToString(CultureInfo.InvariantCulture) + " 条，课程 " + courses.Count.ToString(CultureInfo.InvariantCulture) + " 条。");
        }
        else output.WriteLine("日程导入：已跳过，没有覆盖已有数据。");

        if (!focusExisting && plan != null)
        {
            if (InstallFocusPlan(options.DataDirectory, focusPath, plan)) output.WriteLine("专注计划导入完成：未开始状态，原计划名称与分段已保留。");
            else output.WriteLine("专注导入：检测到新建存档，已保留该存档及进度，没有覆盖。");
        }
        else output.WriteLine("专注导入：已跳过，没有覆盖已有计划或进度。");
        return 0;
    }

    private static void AddWarnings(List<string> destination, IList<string> source)
    { foreach (string warning in source) destination.Add(warning); }

    private static bool InstallFocusPlan(string directory, string destination, LegacyPlan plan)
    {
        Directory.CreateDirectory(directory);
        if (File.Exists(destination) || Directory.Exists(destination)) return false;
        string temporary = Path.Combine(directory, ".focus-import-" + Guid.NewGuid().ToString("N") + ".state");
        try
        {
            FocusTimerEngine engine = new FocusTimerEngine(temporary);
            engine.Configure(plan.Name, plan.Sequence);
            try { File.Move(temporary, destination); return true; }
            catch (IOException) { if (File.Exists(destination) || Directory.Exists(destination)) return false; throw; }
        }
        finally
        {
            if (File.Exists(temporary)) { try { File.Delete(temporary); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        }
    }

    private static LegacyPlan ReadLegacyPlan(string skins, List<string> warnings)
    {
        string directory = Path.Combine(skins, "FocusTimer", "@Resources"); bool found = false;
        foreach (string name in new[] { "plan.inc", "plan.ini" })
        {
            string path = Path.Combine(directory, name); if (!File.Exists(path)) continue; found = true;
            Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string raw in ReadPlanText(path).Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
            {
                string line = raw.Trim(); if (line.Length == 0 || line.StartsWith(";", StringComparison.Ordinal) || line.StartsWith("#", StringComparison.Ordinal) || line.StartsWith("[", StringComparison.Ordinal)) continue;
                int equals = line.IndexOf('='); if (equals <= 0) continue;
                string value = line.Substring(equals + 1).Trim();
                if (value.Length >= 2 && value[0] == '"' && value[value.Length - 1] == '"') value = value.Substring(1, value.Length - 2);
                values[line.Substring(0, equals).Trim()] = value;
            }
            string planName, sequence, error;
            if (!values.TryGetValue("PlanSequence", out sequence) || !FocusTimerEngine.ValidateSequence(sequence, out error))
            { warnings.Add("旧专注计划文件缺少有效分段序列，已尝试备用文件；不执行文件里的动作。"); continue; }
            if (!values.TryGetValue("PlanName", out planName) || string.IsNullOrWhiteSpace(planName)) planName = "Rainmeter 专注计划";
            planName = planName.Trim(); bool invalid = planName.Length > 120;
            foreach (char character in planName) if (char.IsControl(character)) invalid = true;
            if (invalid) { warnings.Add("旧专注计划名称格式无效，已使用通用名称，原分段保持不变。"); planName = "Rainmeter 专注计划"; }
            return new LegacyPlan { Name = planName, Sequence = sequence, Stages = sequence.Split(',').Length };
        }
        warnings.Add(found ? "没有找到可用的旧专注序列，本次不创建专注存档。" : "没有找到旧专注计划文件，本次不创建专注存档。");
        return null;
    }

    private static string ReadPlanText(string path)
    {
        if (new FileInfo(path).Length > 65536) throw new FormatException("旧专注计划文件过大。");
        byte[] bytes = File.ReadAllBytes(path);
        if (bytes.Length >= 2 && bytes[0] == 255 && bytes[1] == 254) return new UnicodeEncoding(false, true, true).GetString(bytes, 2, bytes.Length - 2);
        if (bytes.Length >= 2 && bytes[0] == 254 && bytes[1] == 255) return new UnicodeEncoding(true, true, true).GetString(bytes, 2, bytes.Length - 2);
        int start = bytes.Length >= 3 && bytes[0] == 239 && bytes[1] == 187 && bytes[2] == 191 ? 3 : 0;
        try { return new UTF8Encoding(false, true).GetString(bytes, start, bytes.Length - start); }
        catch (DecoderFallbackException) { return Encoding.GetEncoding(936, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback).GetString(bytes); }
    }

    private static int _assertions;
    private static void Check(bool condition, string message) { if (!condition) throw new Exception("Self-test failed: " + message); _assertions++; }
    private static string Execute(Options options)
    { using (StringWriter output = new StringWriter(CultureInfo.InvariantCulture)) { int result = Run(options, output); Check(result == 0, "migration return status"); return output.ToString(); } }
    private static int SelfTest()
    {
        string root = Path.Combine(Path.GetTempPath(), "tritime-migration-tests-" + Guid.NewGuid().ToString("N"));
        try
        {
            string skins = Path.Combine(root, "skins"), data = Path.Combine(root, "data");
            string events = Path.Combine(skins, "MajorEvents", "@Resources"), courses = Path.Combine(skins, "schedule"), focus = Path.Combine(skins, "FocusTimer", "@Resources");
            Directory.CreateDirectory(events); Directory.CreateDirectory(courses); Directory.CreateDirectory(focus);
            File.WriteAllText(Path.Combine(events, "events.tsv"), "2026-05-01\t合成私人事项\thigh\n", Encoding.GetEncoding(936));
            File.WriteAllText(Path.Combine(courses, "Schedule.ini"), "[Variables]\nSemesterStart=2026-03-02\n[MeterMonC1]\nMeter=String\nText=09:00-10:00 合成私人课程 (1-18周) [合成教室]\nLeftMouseUpAction=[\"C:\\Synthetic\\PrivateFolder\"]\n", Encoding.Unicode);
            File.WriteAllText(Path.Combine(focus, "plan.inc"), "PlanName=合成私人计划\nPlanSequence=W25,B5,W15\n", new UTF8Encoding(true));
            Options options = new Options { DataDirectory = data, SkinsPath = skins };
            string preview = Execute(options);
            Check(!Directory.Exists(data), "preview never creates destination");
            Check(preview.Contains("事项 1 条，课程 1 条") && preview.Contains("共 3 段"), "preview shows counts");
            Check(!preview.Contains("合成私人") && !preview.Contains("PrivateFolder") && !preview.Contains(root), "preview excludes titles names and paths");
            options.Apply = true; string applied = Execute(options);
            PlannerStore store = new PlannerStore(data); string focusPath = Path.Combine(data, "focus.state");
            Check(store.Events.Count == 1 && store.Courses.Count == 1 && File.Exists(focusPath), "apply writes both models");
            FocusTimerEngine engine = new FocusTimerEngine(focusPath, delegate { return 1000; });
            Check(engine.PlanName == "合成私人计划" && engine.Sequence == "W25,B5,W15" && engine.Status == FocusStatus.Idle, "focus candidate keeps name and stages idle");
            Check(!applied.Contains("合成私人") && !applied.Contains(root), "apply output excludes private values");
            engine.Start(); engine.Save(); string state = Convert.ToBase64String(File.ReadAllBytes(focusPath)), planner = Convert.ToBase64String(File.ReadAllBytes(Path.Combine(data, "planner.xml")));
            File.WriteAllText(Path.Combine(events, "events.tsv"), "2026-05-02\t不能覆盖的候选\tnormal\n", Encoding.GetEncoding(936));
            string repeated = Execute(options);
            Check(state == Convert.ToBase64String(File.ReadAllBytes(focusPath)), "repeated apply preserves focus progress bytes");
            Check(planner == Convert.ToBase64String(File.ReadAllBytes(Path.Combine(data, "planner.xml"))), "repeated apply preserves existing planner bytes");
            Check(repeated.Contains("已有数据") && repeated.Contains("已跳过"), "repeat explains UI merge requirement");
            string separate = Path.Combine(root, "separate"); Directory.CreateDirectory(separate); File.WriteAllText(Path.Combine(separate, "planner.xml"), "<broken>");
            Options protectedOptions = new Options { Apply = true, DataDirectory = separate, SkinsPath = skins };
            string protectedOutput = Execute(protectedOptions);
            Check(File.ReadAllText(Path.Combine(separate, "planner.xml")) == "<broken>", "corrupt planner is never overwritten");
            Check(File.Exists(Path.Combine(separate, "focus.state")) && protectedOutput.Contains("无法安全读取"), "independent focus can migrate while planner protected");
            string existingFocusData = Path.Combine(root, "existing-focus"); Directory.CreateDirectory(existingFocusData); File.WriteAllText(Path.Combine(existingFocusData, "focus.state"), "keep-corrupt-or-private-progress");
            Execute(new Options { Apply = true, DataDirectory = existingFocusData, SkinsPath = skins });
            Check(File.ReadAllText(Path.Combine(existingFocusData, "focus.state")) == "keep-corrupt-or-private-progress", "existing focus including corrupt state remains untouched");
            File.WriteAllText(Path.Combine(focus, "plan.inc"), "PlanName=bad\nPlanSequence=invalid\n", new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(focus, "plan.ini"), "[Variables]\nPlanName=合成备用计划\nPlanSequence=W10,B2\n", Encoding.Unicode);
            string fallbackData = Path.Combine(root, "fallback"); string fallback = Execute(new Options { DataDirectory = fallbackData, SkinsPath = skins });
            Check(fallback.Contains("共 2 段") && fallback.Contains("备用文件") && !Directory.Exists(fallbackData), "invalid inc falls back to ini without writes");
            Execute(new Options { Apply = true, DataDirectory = fallbackData, SkinsPath = skins });
            Check(new FocusTimerEngine(Path.Combine(fallbackData, "focus.state")).Sequence == "W10,B2", "fallback candidate can be installed");
            Check(Directory.GetFiles(data, ".focus-import-*").Length == 0 && Directory.GetFiles(fallbackData, ".focus-import-*").Length == 0, "import temp files cleaned");
            Console.WriteLine("Workspace migration self-test passed: " + _assertions.ToString(CultureInfo.InvariantCulture) + ". Synthetic files only; no user workspace modified.");
            return 0;
        }
        finally
        {
            string full = Path.GetFullPath(root), prefix = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && Path.GetFileName(full).StartsWith("tritime-migration-tests-", StringComparison.Ordinal) && Directory.Exists(full)) Directory.Delete(full, true);
        }
    }
}
