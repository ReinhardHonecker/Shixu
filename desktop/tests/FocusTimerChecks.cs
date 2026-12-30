using System;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using TriTime;

internal static class FocusTimerChecks
{
    private static int assertions;
    private static string root;

    private static void Check(bool condition, string description)
    {
        if (!condition) throw new Exception("FAIL: " + description);
        assertions++;
    }

    private static void Milliseconds(FocusTimerEngine engine, long expected, string description)
    {
        Check(Math.Abs(engine.Remaining.TotalMilliseconds - expected) < 0.1, description + ": " + engine.Remaining.TotalMilliseconds);
    }

    private static string FilePath(string name) { return Path.Combine(root, name + ".state"); }

    private static void Throws<T>(Action action, string description) where T : Exception
    {
        try { action(); }
        catch (T) { Check(true, description); return; }
        throw new Exception("FAIL: expected " + typeof(T).Name + ": " + description);
    }

    private static string CheckedState(string name, string sequence, string stage, string status, string remaining)
    {
        string body = "TRITIME_FOCUS_V1\nName=" + Convert.ToBase64String(Encoding.UTF8.GetBytes(name))
            + "\nSequence=" + sequence + "\nStage=" + stage + "\nStatus=" + status + "\nRemainingMs=" + remaining + "\n";
        using (SHA256 sha = SHA256.Create())
            return body + "SHA256=" + BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(body))).Replace("-", string.Empty).ToLowerInvariant() + "\n";
    }

    private static void Validation()
    {
        string error;
        foreach (string sequence in new string[] { null, "", " ", "X1", "W0", "W-1", "W181", "W2147483647", "W+1", "W1.5", "W", "W 1", ",", "W1,", "W1,,B1", "W1;B1" })
        {
            Check(!FocusTimerEngine.ValidateSequence(sequence, out error), "Reject invalid sequence: " + sequence);
            Check(!string.IsNullOrEmpty(error), "Invalid sequence supplies an explanation");
        }
        Check(FocusTimerEngine.ValidateSequence(" w1 , b180 ", out error), "Case and token-edge spaces are supported");
        Check(FocusTimerEngine.ValidateSequence(string.Join(",", new string('x', 100).ToCharArray()).Replace("x", "W1"), out error), "100 stages are accepted");
        Check(!FocusTimerEngine.ValidateSequence(string.Join(",", new string('x', 101).ToCharArray()).Replace("x", "W1"), out error), "101 stages are rejected");
        Check(FocusTimerEngine.ValidateSequence("W180,W180,W180,W180,W180,W180,W180,W180", out error), "Exactly 24 hours is accepted");
        Check(!FocusTimerEngine.ValidateSequence("W180,W180,W180,W180,W180,W180,W180,W180,B1", out error), "More than 24 hours is rejected");
        long now = 0;
        FocusTimerEngine engine = new FocusTimerEngine(FilePath("validation"), delegate { return now; });
        Check(engine.Status == FocusStatus.Idle && engine.StageCount == 4, "Default plan is idle with four stages");
        Check(engine.CurrentLabel == "专注" && engine.NextLabel == "休息 · 5 分钟", "Stage labels are explicit");
        Milliseconds(engine, 1500000, "Default work stage lasts 25 minutes");
        Check(engine.Progress == 0, "Idle progress starts at zero");
        engine.Configure("  检查计划  ", " w1 , b2 , W3 ");
        Check(engine.PlanName == "检查计划" && engine.Sequence == "W1,B2,W3", "Configuration is normalized");
        Check(engine.StageCount == 3 && engine.StageIndex == 0, "Configuration resets the stage index");
        engine.Start();
        now = 1000;
        Throws<ArgumentException>(delegate { engine.Configure("bad", "W0"); }, "Invalid edit is rejected before resetting");
        Check(engine.Status == FocusStatus.Running && engine.Sequence == "W1,B2,W3", "Invalid edit preserves the running plan");
        Milliseconds(engine, 59000, "Invalid edit preserves elapsed progress");
        Throws<ArgumentException>(delegate { engine.Configure("\r\n", "W1"); }, "Blank name is rejected");
        Throws<ArgumentException>(delegate { engine.Configure("bad\nname", "W1"); }, "Control characters in names are rejected");
    }

    private static void Timing()
    {
        long now = 0;
        FocusTimerEngine engine = new FocusTimerEngine(FilePath("timing"), delegate { return now; });
        engine.Configure("计时", "W1,B1,W1");
        engine.Start();
        now = 1000;
        Check(!engine.Tick(), "Ordinary seconds do not request a completion sound");
        Milliseconds(engine, 59000, "Elapsed monotonic milliseconds reduce the current stage");
        Check(Math.Abs(engine.Progress - 1.0 / 60) < 0.000001, "Progress describes the current stage");
        now = 500;
        Check(!engine.Tick(), "A backwards injected clock does not complete a stage");
        Milliseconds(engine, 59000, "A backwards sample cannot add or consume focus time");
        now = 1500;
        engine.Tick();
        Milliseconds(engine, 58500, "Recovering from a backwards sample does not double-count time");
        now = 10000;
        engine.Pause();
        Milliseconds(engine, 50000, "Pause snapshots elapsed time immediately");
        now += 3600000;
        Check(!engine.Tick(), "Paused time does not trigger completion");
        Milliseconds(engine, 50000, "Background elapsed time does not consume a paused stage");
        engine.Start();
        now += 10000;
        engine.Tick();
        Milliseconds(engine, 40000, "Resume continues the paused amount");
        engine.Suspend();
        Check(engine.Status == FocusStatus.Paused, "Suspend explicitly pauses focus");
        now += 86400000;
        engine.Tick();
        Milliseconds(engine, 40000, "Sleep duration is not counted as focus time after Suspend");

        now = 0;
        engine = new FocusTimerEngine(FilePath("cross-stage"), delegate { return now; });
        engine.Configure("跨段", "W1,B1,W1");
        engine.Start();
        now = 65000;
        Check(engine.Tick(), "Finishing a work stage reports completion");
        Check(engine.StageIndex == 1 && engine.CurrentLabel == "休息", "Next stage is a break");
        Milliseconds(engine, 55000, "Delayed ticks carry excess time into the next stage");
        Check(!engine.Tick(), "Completion is delivered once");
        now = 130000;
        Check(engine.Tick() && engine.StageIndex == 2, "Next delayed tick advances into the final stage");
        Milliseconds(engine, 50000, "Cumulative elapsed time does not drift across stages");
        Check(engine.NextLabel == "本轮完成", "Final stage has an explicit terminal label");
        now = 180000;
        Check(engine.Tick() && engine.Status == FocusStatus.Completed, "Exact final deadline completes the plan");
        Milliseconds(engine, 0, "Completed plans have no remaining time");
        Check(engine.Progress == 1 && !engine.Tick(), "Completed progress is stable and alert is not repeated");
        engine.Start();
        Check(engine.Status == FocusStatus.Running && engine.StageIndex == 0, "Start after completion restarts the plan");
        Milliseconds(engine, 60000, "Restart gets a complete first stage");
        engine.Reset();
        Check(engine.Status == FocusStatus.Idle && engine.StageIndex == 0, "Reset returns to idle");
        engine.Skip();
        Check(engine.StageIndex == 0, "Skip is inert before a plan starts");
        engine.Start();
        engine.Pause();
        engine.Skip();
        Check(engine.Status == FocusStatus.Paused && engine.StageIndex == 1, "Skip retains a paused state");
        engine.Skip();
        engine.Skip();
        Check(engine.Status == FocusStatus.Completed && !engine.Tick(), "Manual skipping finishes without a redundant timed sound");

        now = 0;
        engine.Configure("长延迟", "W1,B1,W1");
        engine.Start();
        now = 130001;
        Check(engine.Tick() && engine.StageIndex == 2, "A single tick can span several stages");
        Milliseconds(engine, 49999, "A long delayed tick retains millisecond precision");
        now = long.MaxValue;
        Check(engine.Tick() && engine.Status == FocusStatus.Completed, "Extreme elapsed input is safely capped by plan completion");
    }

    private static void Persistence()
    {
        long now = 0;
        string path = FilePath("restart");
        FocusTimerEngine engine = new FocusTimerEngine(path, delegate { return now; });
        engine.Configure("恢复", "W1,B1");
        engine.Start();
        now = 10000;
        engine.Save();
        long resumedClock = 86400000;
        FocusTimerEngine recovered = new FocusTimerEngine(path, delegate { return resumedClock; });
        Check(recovered.Status == FocusStatus.Paused && recovered.StageIndex == 0, "Running disk state reopens paused");
        Milliseconds(recovered, 50000, "Restart restores saved progress without counting offline time");
        Check(recovered.PlanName == "恢复" && recovered.Sequence == "W1,B1", "Plan configuration survives restart");
        recovered.Start();
        resumedClock += 1000;
        recovered.Tick();
        Milliseconds(recovered, 49000, "Restored progress uses the new process monotonic clock");
        recovered.Pause();
        recovered = new FocusTimerEngine(path, delegate { return 0; });
        Check(recovered.Status == FocusStatus.Paused, "Paused state survives restart");
        Milliseconds(recovered, 49000, "Paused state preserves its exact checkpoint");
        recovered.Reset();
        recovered = new FocusTimerEngine(path, delegate { return 0; });
        Check(recovered.Status == FocusStatus.Idle, "Idle reset survives restart");

        now = 0;
        engine = new FocusTimerEngine(FilePath("checkpoint"), delegate { return now; });
        engine.Configure("检查点", "W1");
        engine.Start();
        now = 16000;
        Check(!engine.Tick(), "Automatic checkpoint is not a stage-completion event");
        recovered = new FocusTimerEngine(FilePath("checkpoint"), delegate { return 0; });
        Check(recovered.Status == FocusStatus.Paused, "Periodic running checkpoints reopen paused");
        Milliseconds(recovered, 44000, "Tick writes a checkpoint after 15 seconds");
        now = 60000;
        engine.Tick();
        recovered = new FocusTimerEngine(FilePath("checkpoint"), delegate { return 0; });
        Check(recovered.Status == FocusStatus.Completed && recovered.Progress == 1, "Completion survives restart");
        Check(Directory.GetFiles(root, "*.tmp-*").Length == 0, "Atomic persistence leaves no normal temporary files");
    }

    private static void NativeClock()
    {
        FocusTimerEngine engine = new FocusTimerEngine(FilePath("native-clock"));
        engine.Configure("本机时钟", "W1");
        engine.Start();
        System.Threading.Thread.Sleep(60);
        engine.Pause();
        Check(engine.Remaining.TotalMilliseconds > 0 && engine.Remaining.TotalMilliseconds < 60000,
            "The production monotonic-clock binding measures real elapsed time");
        TimeSpan paused = engine.Remaining;
        System.Threading.Thread.Sleep(30);
        Check(engine.Remaining == paused && engine.Status == FocusStatus.Paused,
            "The production clock also preserves a paused amount");
    }

    private static void DamagedAndFailedStorage()
    {
        string path = FilePath("damaged");
        string original = "unreadable synthetic state\n";
        File.WriteAllText(path, original, Encoding.UTF8);
        FocusTimerEngine engine = new FocusTimerEngine(path, delegate { return 0; });
        Check(!string.IsNullOrEmpty(engine.Warning) && engine.Status == FocusStatus.Idle, "Damaged input supplies a warning and safe defaults");
        engine.Start();
        Check(File.ReadAllText(path) == original, "Automatic saves do not overwrite damaged input");
        Check(!string.IsNullOrEmpty(engine.Warning), "Automatic save failures remain visible as Warning");
        Throws<IOException>(delegate { engine.Save(); }, "Explicit Save reports a protected damaged file");
        engine.Configure("重建", "W2");
        string[] backups = Directory.GetFiles(root, "damaged.state.corrupt-*.bak");
        Check(backups.Length == 1 && File.ReadAllText(backups[0]) == original, "Explicit reconfiguration retains a byte-readable damaged-file backup");
        FocusTimerEngine recovered = new FocusTimerEngine(path, delegate { return 0; });
        Check(recovered.PlanName == "重建" && recovered.Sequence == "W2", "Explicit recovery creates a usable new state");

        string[] damaged = {
            CheckedState("bad", "W1", "5", "Paused", "1000"),
            CheckedState("bad", "W1", "0", "Paused", "999999999"),
            CheckedState("bad", "W1", "0", "Paused", "0"),
            CheckedState("bad", "W1", "0", "Completed", "1000"),
            CheckedState("bad", "W1", "0", "Idle", "1000"),
            CheckedState("bad", "W0", "0", "Paused", "1000"),
            CheckedState("bad", "W1", "0", "99", "1000"),
            CheckedState("bad", "W1", "0", "Running", "1000").Replace("RemainingMs=1000", "RemainingMs=999"),
            new string('x', 65537)
        };
        for (int i = 0; i < damaged.Length; i++)
        {
            string damagedPath = FilePath("invalid-" + i);
            File.WriteAllText(damagedPath, damaged[i], Encoding.UTF8);
            recovered = new FocusTimerEngine(damagedPath, delegate { return 0; });
            Check(recovered.Status == FocusStatus.Idle && !string.IsNullOrEmpty(recovered.Warning), "Invalid state is rejected atomically: " + i);
            Check(File.ReadAllText(damagedPath) == damaged[i], "Rejected state is preserved: " + i);
        }

        long now = 0;
        path = FilePath("locked");
        engine = new FocusTimerEngine(path, delegate { return now; });
        engine.Configure("旧计划", "W1");
        engine.Start();
        now = 1000;
        string previous = File.ReadAllText(path);
        using (FileStream locked = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Throws<IOException>(delegate { engine.Configure("新计划", "W2"); }, "Save failure prevents a configuration reset");
            Check(engine.PlanName == "旧计划" && engine.Sequence == "W1" && engine.Status == FocusStatus.Running, "Failed candidate edit leaves the previous running plan intact");
            Milliseconds(engine, 59000, "Failed candidate edit preserves progress");
            Check(File.ReadAllText(path) == previous, "Failed atomic replacement preserves the previous disk contents");
            Check(!string.IsNullOrEmpty(engine.Warning), "Save failures are explicit");
        }
        engine.Save();
        Check(string.IsNullOrEmpty(engine.Warning), "A successful later save clears an ordinary storage warning");
        Check(Directory.GetFiles(root, "*.tmp-*").Length == 0, "Failed replacements remove only their own temporary files");

        string blockingFile = Path.Combine(root, "not-a-directory");
        File.WriteAllText(blockingFile, "fixture");
        engine = new FocusTimerEngine(Path.Combine(blockingFile, "state"), delegate { return 0; });
        Throws<IOException>(delegate { engine.Configure("无法保存", "W1"); }, "A file in the parent-directory position reports save failure");
        Check(engine.PlanName == "标准专注" && engine.Sequence == "W25,B5,W25,B5", "Creating a new config is also atomic on failure");
    }

    private static int Main()
    {
        bool passed = false;
        root = Path.Combine(Path.GetTempPath(), "TriTime-FocusChecks-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            Validation();
            Timing();
            Persistence();
            NativeClock();
            DamagedAndFailedStorage();
            passed = true;
            Console.WriteLine("PASS: " + assertions.ToString(CultureInfo.InvariantCulture) + " focus-timer checks");
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(exception);
            Console.Error.WriteLine("Synthetic fixtures retained at " + root);
            return 1;
        }
        finally
        {
            // Every fixture belongs to this run; never remove an application/user state directory.
            string expectedParent = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar);
            if (passed && Path.GetDirectoryName(Path.GetFullPath(root)) == expectedParent
                && Path.GetFileName(root).StartsWith("TriTime-FocusChecks-", StringComparison.Ordinal)
                && Environment.GetEnvironmentVariable("TRITIME_KEEP_FOCUS_FIXTURES") != "1")
                Directory.Delete(root, true);
        }
    }
}
