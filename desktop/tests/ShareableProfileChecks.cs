using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Security.Cryptography;
using TriTime;

internal static class ShareableProfileChecks
{
    private static int _checks;
    private static void Check(bool value,string message)
    {
        if(!value)throw new Exception("FAIL: "+message);
        _checks++;
    }
    private static bool SamePath(string a,string b)
    {return string.Equals(Path.GetFullPath(a).TrimEnd(Path.DirectorySeparatorChar),Path.GetFullPath(b).TrimEnd(Path.DirectorySeparatorChar),StringComparison.OrdinalIgnoreCase);}
    private static string Hash(string path)
    {using(SHA256 sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path)));}
    private static Dictionary<string,string> Snapshot(string directory)
    {
        var result=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        foreach(string path in Directory.GetFiles(directory,"*",SearchOption.AllDirectories))result.Add(path.Substring(directory.Length),Hash(path));
        return result;
    }
    private static void CheckSnapshot(string directory,Dictionary<string,string> before)
    {
        Dictionary<string,string> after=Snapshot(directory);
        Check(before.Count==after.Count,"Legacy files must not be added or removed.");
        foreach(var pair in before)
            Check(after.ContainsKey(pair.Key) && after[pair.Key]==pair.Value,"Legacy file bytes must be preserved.");
    }
    private static PlannerCourse Course(string id,string title)
    {
        return new PlannerCourse{Id=id,Title=title,Day=DayOfWeek.Monday,StartTime=TimeSpan.FromHours(9),EndTime=TimeSpan.FromHours(10),
            SemesterStart=new DateTime(2026,1,5),FirstWeek=1,LastWeek=4,WeekPattern=0,Location="合成教室",Folder=""};
    }

    // Inspect real production call sites without constructing a Form or reading a user's store.
    private static readonly Dictionary<short,OpCode> Opcodes=typeof(OpCodes).GetFields(BindingFlags.Public|BindingFlags.Static)
        .Where(f=>f.FieldType==typeof(OpCode)).Select(f=>(OpCode)f.GetValue(null)).ToDictionary(c=>c.Value);
    private static bool CallsProfile(Type type,params string[] names)
    {return CallsProfileOrLiteral(type,null,names);}
    private static bool CallsProfileOrLiteral(Type type,string literal,params string[] names)
    {
        var methods=new List<MethodBase>(type.GetMethods(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static|BindingFlags.DeclaredOnly).Cast<MethodBase>());
        methods.AddRange(type.GetConstructors(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static));
        foreach(MethodBase method in methods)
        {
            MethodBody body=method.GetMethodBody();if(body==null)continue;
            byte[] il=body.GetILAsByteArray();int position=0;
            while(position<il.Length)
            {
                short value=il[position++];if(value==0xfe)value=(short)(0xfe00|il[position++]);
                OpCode opcode;if(!Opcodes.TryGetValue(value,out opcode))throw new Exception("Invalid IL during profile wiring check.");
                switch(opcode.OperandType)
                {
                    case OperandType.InlineMethod:
                        int token=BitConverter.ToInt32(il,position);
                        MethodBase target=method.Module.ResolveMethod(token);
                        if(target.DeclaringType==typeof(RuntimeProfile) && names.Contains(target.Name))return true;
                        position+=4;break;
                    case OperandType.InlineSwitch:
                        int count=BitConverter.ToInt32(il,position);position+=4+count*4;break;
                    case OperandType.InlineI8:case OperandType.InlineR:position+=8;break;
                    case OperandType.InlineString:
                        if(literal!=null && string.Equals(method.Module.ResolveString(BitConverter.ToInt32(il,position)),literal,StringComparison.Ordinal))return true;
                        position+=4;break;
                    case OperandType.InlineBrTarget:case OperandType.InlineField:case OperandType.InlineI:
                    case OperandType.InlineSig:case OperandType.InlineTok:
                    case OperandType.InlineType:case OperandType.ShortInlineR:position+=4;break;
                    case OperandType.InlineVar:position+=2;break;
                    case OperandType.ShortInlineBrTarget:case OperandType.ShortInlineI:case OperandType.ShortInlineVar:position++;break;
                    case OperandType.InlineNone:break;
                    default:throw new Exception("Unsupported IL operand type.");
                }
            }
        }
        return false;
    }

    [STAThread]
    private static void Main()
    {
#if SHIXU_SHAREABLE
        bool expectedPublic=true;string expectedFolder="Shixu";
#else
        bool expectedPublic=false;string expectedFolder="TriTime";
#endif
        Check(RuntimeProfile.IsShareable==expectedPublic,"Compile-time profile selection.");
        Check(RuntimeProfile.DataFolderName==expectedFolder,"Data directory must match the selected profile.");
        Check(SamePath(RuntimeProfile.DataRoot,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),expectedFolder)),"Production data root must belong to the current user's selected profile.");
        Check(CallsProfile(typeof(MiniClockForm),"get_DataRoot","DataRootFor"),"The widget must use the profile data root.");
        Check(CallsProfile(typeof(MainForm),"get_DataRoot","DataRootFor"),"Conversion preferences must use the profile data root.");
        Check(CallsProfileOrLiteral(typeof(Program),RuntimeProfile.MutexName,"get_MutexName"),"The process mutex must use the profile.");
        Check(CallsProfile(typeof(Program),"ActivationTitles"),"Existing-window activation must use profile-specific titles.");
        Check(CallsProfile(typeof(DashboardForm),"get_RainmeterSkinsRoot"),"Dashboard import roots must use the selected profile.");
        Check(CallsProfile(typeof(MiniClockForm),"get_RainmeterSkinsRoot"),"Widget import roots must use the selected profile.");
        Check(RuntimeProfile.RainmeterSkinsRoot=="","Neither build may discover a Rainmeter skin directory automatically.");
        string[] titles=RuntimeProfile.ActivationTitles();
        Check(titles!=null && titles.Length>0 && titles.Distinct().Count()==titles.Length,"Activation targets must be nonempty and unique.");
        Check(titles.Contains(AppIdentity.MainTitle) && titles.Contains(AppIdentity.WidgetTitle),"Profile activation must restore the primary windows.");
        if(expectedPublic)
        {
            Check(!string.Equals(RuntimeProfile.MutexName,@"Local\TriTime.Desktop.v2",StringComparison.Ordinal) && RuntimeProfile.MutexName.IndexOf("TriTime",StringComparison.OrdinalIgnoreCase)<0,"Public mutex must not collide with the personal version.");
            Check(AppIdentity.MainTitle.Contains("通用版") && AppIdentity.WidgetTitle.Contains("通用版"),"Public titles must distinguish the personal windows.");
            Check(!titles.Contains("时序 · 每日工作台") && !titles.Contains("时序 · 桌面组件"),"Public activation cannot target personal windows.");
            Check(!titles.Any(t=>t.Contains("TriTime")),"Public activation cannot target legacy windows.");
        }
        else
        {
            Check(RuntimeProfile.MutexName==@"Local\TriTime.Desktop.v2","Personal builds keep the original single-instance mutex.");
            Check(titles.Contains("TriTime · 三地时钟") && titles.Contains("TriTime · 三地时间"),"Personal activation preserves old-version compatibility.");
            Check(!AppIdentity.MainTitle.Contains("通用版"),"Personal window titles remain unchanged.");
        }

        string temp=Path.GetFullPath(Path.GetTempPath());
        string sandbox=Path.Combine(temp,"Shixu-profile-check-"+Guid.NewGuid().ToString("N"));
        Check(sandbox.StartsWith(temp.TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase),"Synthetic test sandbox must stay under temporary storage.");
        Directory.CreateDirectory(sandbox);
        try
        {
            string legacyRoot=Path.Combine(sandbox,"TriTime"),legacyWorkspace=Path.Combine(legacyRoot,"workspace");
            PlannerStore legacy=new PlannerStore(legacyWorkspace);
            legacy.ReplaceData(new List<PlannerEvent>{new PlannerEvent{Id="private-note",Date=new DateTime(2026,1,5),Title="合成旧事项",Notes="PRIVATE_SYNTHETIC_NOTE"}},
                new List<PlannerCourse>{Course("private-course","合成旧课程")});
            FocusTimerEngine oldFocus=new FocusTimerEngine(Path.Combine(legacyWorkspace,"focus.state"));
            oldFocus.Configure("PRIVATE_SYNTHETIC_PLAN","W13,B2");
            File.WriteAllText(Path.Combine(legacyRoot,"source.txt"),"PRIVATE_SYNTHETIC_ZONE");
            File.WriteAllText(Path.Combine(legacyRoot,"widget-preview.settings"),"light=1\nwidth=1234\nx=77\ny=88\n");
            Dictionary<string,string> original=Snapshot(legacyRoot);
            string activeRoot=RuntimeProfile.DataRootFor(sandbox);
            Check(SamePath(activeRoot,Path.Combine(sandbox,expectedFolder)),"A synthetic user root must select the correct directory.");
            PlannerStore selected=new PlannerStore(Path.Combine(activeRoot,"workspace"));
            FocusTimerEngine focus=new FocusTimerEngine(Path.Combine(activeRoot,"workspace","focus.state"));
            if(expectedPublic)
            {
                Check(!Directory.Exists(activeRoot),"Reading a fresh public profile must not create or copy old files.");
                Check(selected.Events.Count==0 && selected.Courses.Count==0 && selected.Warning=="","A new recipient starts with an empty planner.");
                Check(focus.PlanName=="标准专注" && focus.Sequence=="W25,B5,W25,B5" && focus.Status==FocusStatus.Idle,"A new recipient gets only the generic inactive focus plan.");
                Check(!File.Exists(Path.Combine(activeRoot,"source.txt")) && !File.Exists(Path.Combine(activeRoot,"widget-preview.settings")),"Old source and window preferences must not be copied.");
                selected.ReplaceData(new List<PlannerEvent>{new PlannerEvent{Id="public-note",Date=new DateTime(2026,1,6),Title="合成通用事项",Notes=""}},
                    new List<PlannerCourse>{Course("public-course","合成通用课程")});
                focus.Configure("通用测试计划","W20,B5");
                File.WriteAllText(Path.Combine(activeRoot,"source.txt"),"public-zone");
                File.WriteAllText(Path.Combine(activeRoot,"widget-preview.settings"),"light=0\nwidth=832\n");
                PlannerStore reopened=new PlannerStore(Path.Combine(activeRoot,"workspace"));
                FocusTimerEngine reopenedFocus=new FocusTimerEngine(Path.Combine(activeRoot,"workspace","focus.state"));
                Check(reopened.Events.Count==1 && reopened.Events[0].Id=="public-note" && reopened.Courses.Count==1,"Public recipients can save their own planner.");
                Check(reopenedFocus.PlanName=="通用测试计划" && reopenedFocus.Sequence=="W20,B5","Public focus settings round-trip independently.");
                CheckSnapshot(legacyRoot,original);
            }
            else
            {
                Check(selected.Events.Count==1 && selected.Events[0].Id=="private-note" && selected.Courses.Count==1,"Personal builds continue reading the existing planner.");
                Check(focus.PlanName=="PRIVATE_SYNTHETIC_PLAN" && focus.Sequence=="W13,B2","Personal focus compatibility is retained.");
                CheckSnapshot(legacyRoot,original);
            }
        }
        finally
        {
            // Only delete the exact generated sandbox after resolving and checking its parent.
            string resolved=Path.GetFullPath(sandbox),prefix=temp.TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
            if(resolved.StartsWith(prefix,StringComparison.OrdinalIgnoreCase) && Path.GetFileName(resolved).StartsWith("Shixu-profile-check-",StringComparison.Ordinal))
                Directory.Delete(resolved,true);
            else throw new Exception("Synthetic sandbox cleanup boundary failed.");
        }
        Console.WriteLine("PASS: "+_checks+" "+(expectedPublic?"shareable":"personal")+" profile/isolation assertions; no forms shown.");
    }
}
