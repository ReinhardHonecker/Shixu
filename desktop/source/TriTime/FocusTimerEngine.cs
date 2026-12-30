using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace TriTime
{
    internal enum FocusStatus { Idle, Running, Paused, Completed }

    /// <summary>Monotonic, date-independent focus timing. The UI supplies Tick and Suspend calls.</summary>
    internal sealed class FocusTimerEngine
    {
        private sealed class Stage
        {
            internal bool Break;
            internal int Minutes;
            internal long Duration { get { return Minutes * 60000L; } }
            internal string Label { get { return Break ? "休息" : "专注"; } }
        }

        private const string Header = "TRITIME_FOCUS_V1";
        private const long CheckpointInterval = 15000;
        private static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(false, true);
        private readonly string _statePath;
        private readonly Func<long> _clock;
        private List<Stage> _stages;
        private string _name;
        private string _sequence;
        private int _stageIndex;
        private FocusStatus _status;
        private long _remaining;
        private long _runningSince;
        private long _lastCheckpoint;
        private bool _pendingCompletion;
        private bool _protectedState;
        private string _corruptBackup;

        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool QueryUnbiasedInterruptTime(out ulong unbiasedTime);

        internal FocusTimerEngine(string statePath)
            : this(statePath, CreateClock()) { }

        internal FocusTimerEngine(string statePath, Func<long> monotonicMilliseconds)
        {
            if (string.IsNullOrWhiteSpace(statePath)) throw new ArgumentException("请指定专注存档路径。", "statePath");
            if (monotonicMilliseconds == null) throw new ArgumentNullException("monotonicMilliseconds");
            _statePath = Path.GetFullPath(statePath);
            _clock = monotonicMilliseconds;
            string ignored;
            ParseSequence("W25,B5,W25,B5", out _stages, out _sequence, out ignored);
            _name = "标准专注";
            _status = FocusStatus.Idle;
            _remaining = _stages[0].Duration;
            _runningSince = _lastCheckpoint = _clock();
            Warning = string.Empty;
            Load();
        }

        internal string PlanName { get { return _name; } }
        internal string Sequence { get { return _sequence; } }
        internal int StageIndex { get { return _stageIndex; } }
        internal int StageCount { get { return _stages.Count; } }
        internal FocusStatus Status { get { return _status; } }
        internal TimeSpan Remaining
        {
            get
            {
                long remaining = _remaining;
                if (_status == FocusStatus.Running) remaining = Math.Max(0, remaining - Math.Min(remaining, Elapsed(_runningSince, _clock())));
                return TimeSpan.FromMilliseconds(remaining);
            }
        }
        internal double Progress
        {
            get
            {
                if (_status == FocusStatus.Completed) return 1;
                return Math.Max(0, Math.Min(1, 1 - Remaining.TotalMilliseconds / _stages[_stageIndex].Duration));
            }
        }
        internal string CurrentLabel { get { return _stages[_stageIndex].Label; } }
        internal string NextLabel
        {
            get
            {
                if (_stageIndex + 1 >= _stages.Count) return "本轮完成";
                Stage stage = _stages[_stageIndex + 1];
                return stage.Label + " · " + stage.Minutes.ToString(CultureInfo.InvariantCulture) + " 分钟";
            }
        }
        internal string Warning { get; private set; }

        internal static bool ValidateSequence(string sequence, out string error)
        {
            List<Stage> stages;
            string normalized;
            return ParseSequence(sequence, out stages, out normalized, out error);
        }

        internal void Configure(string name, string sequence)
        {
            string normalizedName = ValidateName(name);
            List<Stage> stages;
            string normalized, error;
            if (!ParseSequence(sequence, out stages, out normalized, out error)) throw new ArgumentException(error, "sequence");
            // Persist the candidate before changing the active plan: failed editing cannot reset progress.
            string contents = Serialize(normalizedName, normalized, 0, FocusStatus.Idle, stages[0].Duration);
            WriteState(contents, true);
            _name = normalizedName;
            _stages = stages;
            _sequence = normalized;
            _stageIndex = 0;
            _status = FocusStatus.Idle;
            _remaining = stages[0].Duration;
            _runningSince = _lastCheckpoint = _clock();
            _pendingCompletion = false;
        }

        internal void Start()
        {
            if (_status == FocusStatus.Running) return;
            if (_status == FocusStatus.Completed)
            {
                _stageIndex = 0;
                _remaining = _stages[0].Duration;
            }
            _pendingCompletion = false;
            _status = FocusStatus.Running;
            _runningSince = _clock();
            TryAutoSave();
        }

        internal void Pause()
        {
            if (_status != FocusStatus.Running) return;
            Advance(_clock());
            if (_status == FocusStatus.Running) _status = FocusStatus.Paused;
            TryAutoSave();
        }

        internal void Suspend() { Pause(); }

        internal void Reset()
        {
            _stageIndex = 0;
            _remaining = _stages[0].Duration;
            _status = FocusStatus.Idle;
            _pendingCompletion = false;
            TryAutoSave();
        }

        internal void Skip()
        {
            if (_status == FocusStatus.Idle || _status == FocusStatus.Completed) return;
            Advance(_clock());
            if (_status == FocusStatus.Completed) { TryAutoSave(); return; }
            if (_stageIndex + 1 == _stages.Count)
            {
                _status = FocusStatus.Completed;
                _remaining = 0;
            }
            else
            {
                _stageIndex++;
                _remaining = _stages[_stageIndex].Duration;
                _runningSince = _clock();
            }
            // A deliberate skip is already acknowledged by the user, rather than a timed alert.
            _pendingCompletion = false;
            TryAutoSave();
        }

        internal bool Tick()
        {
            long now = _clock();
            Advance(now);
            bool completed = _pendingCompletion;
            _pendingCompletion = false;
            if (completed || (_status == FocusStatus.Running && Elapsed(_lastCheckpoint, now) >= CheckpointInterval)) TryAutoSave();
            return completed;
        }

        internal void Save()
        {
            Advance(_clock());
            WriteState(Serialize(_name, _sequence, _stageIndex, _status, _remaining), false);
            _lastCheckpoint = _clock();
        }

        private void TryAutoSave()
        {
            try { Save(); }
            catch (IOException) { /* Warning is retained; the clock must keep operating. */ }
            _lastCheckpoint = _clock();
        }

        private void Advance(long now)
        {
            if (_status != FocusStatus.Running) return;
            long elapsed = Elapsed(_runningSince, now);
            // Resetting the sample anchor backwards would double-count a later recovery.
            if (now < _runningSince) return;
            _runningSince = now;
            while (elapsed >= _remaining)
            {
                elapsed -= _remaining;
                _pendingCompletion = true;
                if (_stageIndex + 1 == _stages.Count)
                {
                    _remaining = 0;
                    _status = FocusStatus.Completed;
                    return;
                }
                _stageIndex++;
                _remaining = _stages[_stageIndex].Duration;
            }
            _remaining -= elapsed;
        }

        private static long Elapsed(long start, long now)
        {
            if (now <= start) return 0;
            long difference = unchecked(now - start);
            return difference < 0 ? long.MaxValue : difference;
        }

        private static Func<long> CreateClock()
        {
            // This Windows clock is monotonic and explicitly excludes sleep/hibernation.
            // Suspend still changes the UI state to Paused; this also protects against a late power event.
            try
            {
                ulong initial;
                if (QueryUnbiasedInterruptTime(out initial))
                {
                    long last = (long)(initial / 10000);
                    long fallbackAnchor = Stopwatch.GetTimestamp();
                    return delegate
                    {
                        ulong current;
                        long fallbackNow = Stopwatch.GetTimestamp();
                        if (QueryUnbiasedInterruptTime(out current))
                        {
                            last = (long)(current / 10000);
                            fallbackAnchor = fallbackNow;
                            return last;
                        }
                        return last + (long)((fallbackNow - fallbackAnchor) * 1000.0 / Stopwatch.Frequency);
                    };
                }
            }
            catch (EntryPointNotFoundException) { }
            catch (DllNotFoundException) { }
            return delegate { return (long)(Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency); };
        }

        private static string ValidateName(string name)
        {
            string value = (name ?? string.Empty).Trim();
            if (value.Length == 0 || value.Length > 120) throw new ArgumentException("计划名称须为1–120个字符。", "name");
            foreach (char c in value) if (char.IsControl(c)) throw new ArgumentException("计划名称不能包含换行或控制字符。", "name");
            return value;
        }

        private static bool ParseSequence(string sequence, out List<Stage> stages, out string normalized, out string error)
        {
            stages = null;
            normalized = null;
            error = null;
            if (string.IsNullOrWhiteSpace(sequence) || sequence.Length > 4096) { error = "请输入分段计划，例如 W25,B5,W25。"; return false; }
            string[] pieces = sequence.Split(',');
            if (pieces.Length > 100) { error = "计划最多包含100段。"; return false; }
            List<Stage> parsed = new List<Stage>();
            List<string> canonical = new List<string>();
            int total = 0;
            foreach (string piece in pieces)
            {
                string token = piece.Trim().ToUpperInvariant();
                int minutes;
                if (token.Length < 2 || (token[0] != 'W' && token[0] != 'B')
                    || !int.TryParse(token.Substring(1), NumberStyles.None, CultureInfo.InvariantCulture, out minutes)
                    || minutes < 1 || minutes > 180)
                { error = "每段须写成 W分钟 或 B分钟，时长为1–180分钟。"; return false; }
                total += minutes;
                if (total > 1440) { error = "整份计划不能超过24小时。"; return false; }
                parsed.Add(new Stage { Break = token[0] == 'B', Minutes = minutes });
                canonical.Add(token[0] + minutes.ToString(CultureInfo.InvariantCulture));
            }
            stages = parsed;
            normalized = string.Join(",", canonical.ToArray());
            return true;
        }

        private static string Serialize(string name, string sequence, int index, FocusStatus status, long remaining)
        {
            string body = Header + "\nName=" + Convert.ToBase64String(StrictUtf8.GetBytes(name))
                + "\nSequence=" + sequence + "\nStage=" + index.ToString(CultureInfo.InvariantCulture)
                + "\nStatus=" + status + "\nRemainingMs=" + remaining.ToString(CultureInfo.InvariantCulture) + "\n";
            return body + "SHA256=" + Hash(body) + "\n";
        }

        private static string Hash(string value)
        {
            using (SHA256 sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(StrictUtf8.GetBytes(value))).Replace("-", string.Empty).ToLowerInvariant();
        }

        private void Load()
        {
            if (!File.Exists(_statePath)) return;
            try
            {
                if (new FileInfo(_statePath).Length > 65536) throw new FormatException("存档过大。");
                string contents = File.ReadAllText(_statePath, StrictUtf8).Replace("\r\n", "\n");
                string[] lines = contents.Split('\n');
                if (lines.Length != 8 || lines[0] != Header || lines[7] != string.Empty) throw new FormatException("存档格式不正确。");
                string body = string.Join("\n", lines, 0, 6) + "\n";
                if (Value(lines[6], "SHA256=") != Hash(body)) throw new FormatException("存档校验失败。");
                string name = ValidateName(StrictUtf8.GetString(Convert.FromBase64String(Value(lines[1], "Name="))));
                List<Stage> stages;
                string sequence, error;
                if (!ParseSequence(Value(lines[2], "Sequence="), out stages, out sequence, out error)) throw new FormatException(error);
                int index;
                long remaining;
                FocusStatus status;
                string rawStatus = Value(lines[4], "Status=");
                if (!int.TryParse(Value(lines[3], "Stage="), NumberStyles.None, CultureInfo.InvariantCulture, out index)
                    || index < 0 || index >= stages.Count
                    || !Enum.TryParse<FocusStatus>(rawStatus, false, out status) || status.ToString() != rawStatus
                    || !Enum.IsDefined(typeof(FocusStatus), status)
                    || !long.TryParse(Value(lines[5], "RemainingMs="), NumberStyles.None, CultureInfo.InvariantCulture, out remaining)
                    || remaining < 0 || remaining > stages[index].Duration) throw new FormatException("存档状态超出范围。");
                if ((status == FocusStatus.Completed && (index != stages.Count - 1 || remaining != 0))
                    || ((status == FocusStatus.Running || status == FocusStatus.Paused) && remaining == 0)
                    || (status == FocusStatus.Idle && (index != 0 || remaining != stages[0].Duration))) throw new FormatException("存档进度不一致。");
                _name = name;
                _sequence = sequence;
                _stages = stages;
                _stageIndex = index;
                _remaining = remaining;
                // Never count offline time as focus time, and never auto-resume after restarting.
                _status = status == FocusStatus.Running ? FocusStatus.Paused : status;
            }
            catch (Exception exception)
            {
                if (!(exception is IOException || exception is UnauthorizedAccessException || exception is FormatException
                    || exception is ArgumentException || exception is DecoderFallbackException)) throw;
                _protectedState = true;
                Warning = "专注存档无法读取，原文件已保留；当前使用默认计划。" + exception.Message;
            }
        }

        private static string Value(string line, string prefix)
        {
            if (!line.StartsWith(prefix, StringComparison.Ordinal)) throw new FormatException("存档字段缺失。");
            return line.Substring(prefix.Length);
        }

        private void WriteState(string contents, bool allowRecovery)
        {
            string temporary = null;
            try
            {
                if (_protectedState && !allowRecovery) throw new IOException("已有专注存档损坏，未覆盖；请在设置中明确保存新计划。");
                string directory = Path.GetDirectoryName(_statePath);
                Directory.CreateDirectory(directory);
                if (_protectedState && File.Exists(_statePath))
                {
                    string backup = _statePath + ".corrupt-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfff", CultureInfo.InvariantCulture)
                        + "-" + Guid.NewGuid().ToString("N") + ".bak";
                    File.Copy(_statePath, backup, false);
                    _corruptBackup = backup;
                }
                temporary = _statePath + ".tmp-" + Guid.NewGuid().ToString("N");
                byte[] bytes = StrictUtf8.GetBytes(contents);
                using (FileStream stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }
                if (File.Exists(_statePath)) File.Replace(temporary, _statePath, null);
                else File.Move(temporary, _statePath);
                temporary = null;
                _protectedState = false;
                Warning = _corruptBackup == null ? string.Empty : "已保留原损坏存档备份：" + _corruptBackup;
            }
            catch (Exception exception)
            {
                if (!(exception is IOException || exception is UnauthorizedAccessException || exception is NotSupportedException
                    || exception is System.Security.SecurityException)) throw;
                Warning = "专注进度未能保存：" + exception.Message;
                throw new IOException(Warning, exception);
            }
            finally
            {
                if (temporary != null)
                {
                    try { File.Delete(temporary); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                    catch (System.Security.SecurityException) { }
                }
            }
        }
    }
}
