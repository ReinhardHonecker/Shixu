using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Windows.Forms;
using TriTime;

internal static class StartupChecks
{
    private static int _checks;
    private static void Check(bool value,string message)
    {if(!value)throw new Exception("FAIL: "+message);_checks++;}
    private static void Throws(Action action,string message)
    {bool failed=false;try{action();}catch{failed=true;}Check(failed,message);}
    private static bool SamePath(string a,string b)
    {return string.Equals(Path.GetFullPath(a),Path.GetFullPath(b),StringComparison.OrdinalIgnoreCase);}
    private static string Hash(string path)
    {using(SHA256 sha=SHA256.Create())return Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(path)));}

    private sealed class MemoryApprovalStore:IStartupApprovalStore
    {
        internal readonly HashSet<string> Disabled=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        internal readonly List<string> Clears=new List<string>();
        public bool IsDisabled(string name){return Disabled.Contains(name);}
        public void ClearDisabled(string name){Clears.Add(name);Disabled.Remove(name);}
    }

    private sealed class ShortcutInfo
    {internal string Target,Arguments,Directory,Description;}
    private static object Get(object value,string name)
    {return value.GetType().InvokeMember(name,BindingFlags.GetProperty,null,value,null);}
    private static void Put(object value,string name,object content)
    {value.GetType().InvokeMember(name,BindingFlags.SetProperty,null,value,new[]{content});}
    private static ShortcutInfo Shortcut(string path,string target,string arguments,string description)
    {
        object shell=null,link=null;
        try
        {
            shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
            link=shell.GetType().InvokeMember("CreateShortcut",BindingFlags.InvokeMethod,null,shell,new object[]{path});
            if(target!=null)
            {
                Put(link,"TargetPath",target);Put(link,"Arguments",arguments??"");Put(link,"WorkingDirectory",Path.GetDirectoryName(target));Put(link,"Description",description??"");
                link.GetType().InvokeMember("Save",BindingFlags.InvokeMethod,null,link,null);
            }
            return new ShortcutInfo{Target=(string)Get(link,"TargetPath"),Arguments=(string)Get(link,"Arguments"),Directory=(string)Get(link,"WorkingDirectory"),Description=(string)Get(link,"Description")};
        }
        finally
        {
            if(link!=null && Marshal.IsComObject(link))Marshal.FinalReleaseComObject(link);
            if(shell!=null && Marshal.IsComObject(shell))Marshal.FinalReleaseComObject(shell);
        }
    }
    private static StartupRegistrationManager Manager(string startup,string exe,string name,string profile,MemoryApprovalStore store)
    {return new StartupRegistrationManager(startup,exe,name,profile,store);}
    private static Control Named(Control parent,string name)
    {
        if(parent.Name==name)return parent;
        foreach(Control child in parent.Controls){Control match=Named(child,name);if(match!=null)return match;}
        return null;
    }
    private static void CheckUiSafety()
    {
        using(DashboardForm dashboard=new DashboardForm(false))
        {
            CheckBox toggle=Named(dashboard,"DashboardStartupToggle") as CheckBox;
            Check(toggle!=null && toggle.Text=="开机自启动","The main window exposes a clearly labelled startup switch.");
            Check(!toggle.Enabled && !toggle.Checked,"Synthetic dashboards cannot change the real user's startup configuration.");
            bool initial=toggle.Checked;toggle.Checked=!initial;
            Check(toggle.Checked!=initial,"Synthetic UI checkbox changes remain local and cannot invoke system registration.");
            MiniClockForm widget=dashboard.Widget;
            ContextMenuStrip menu=(ContextMenuStrip)typeof(MiniClockForm).GetField("_actions",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(widget);
            ToolStripMenuItem startup=menu.Items["MiniStartupMenu"] as ToolStripMenuItem;
            Check(startup!=null && startup.Text=="开机自启动","The desktop widget exposes the setting through its context menu.");
            Check(!startup.Enabled,"Synthetic widget menus cannot change real startup registration.");
            Check(Named(widget,"DashboardStartupToggle")==null && widget.Controls.Count==0,"Startup adds no permanent buttons or checkbox to the widget surface.");
        }
    }

    [STAThread]
    private static void Main()
    {
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        string temp=Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
        string root=Path.GetFullPath(Path.Combine(temp,"Shixu-startup-check-"+Guid.NewGuid().ToString("N")));
        Check(root.StartsWith(temp,StringComparison.OrdinalIgnoreCase),"The entire test must remain in its unique temporary sandbox.");
        Directory.CreateDirectory(root);
        try
        {
            string bin=Path.Combine(root,"program folder");Directory.CreateDirectory(bin);
            string personalExe=Path.Combine(bin,"个人版 时序.exe"),shareableExe=Path.Combine(bin,"可分享 时序.exe"),foreignExe=Path.Combine(bin,"other.exe");
            File.WriteAllText(personalExe,"synthetic-personal");File.WriteAllText(shareableExe,"synthetic-shareable");File.WriteAllText(foreignExe,"synthetic-foreign");
            string startup=Path.Combine(root,"startup");
            string personalName="时序桌面组件.lnk",publicName="时序桌面组件（通用版）.lnk";
            string personalLink=Path.Combine(startup,personalName),publicLink=Path.Combine(startup,publicName);
            MemoryApprovalStore approval=new MemoryApprovalStore();
            StartupRegistrationManager personal=Manager(startup,personalExe,personalName,"personal",approval);
            StartupRegistrationManager shareable=Manager(startup,shareableExe,publicName,"shareable",approval);

            Check(!personal.IsEnabled && !shareable.IsEnabled,"Both profiles default off when no startup registration exists.");
            Check(!string.IsNullOrWhiteSpace(personal.StatusText),"Disabled status has a readable explanation.");
            Check(!Directory.Exists(startup),"Constructing and reading status cannot create a startup directory or registration.");
            personal.SetEnabled(false);shareable.SetEnabled(false);
            Check(!Directory.Exists(startup) && approval.Clears.Count==0,"Disabling an absent entry has no persistent side effects.");

            personal.SetEnabled(true);
            Check(personal.IsEnabled && File.Exists(personalLink),"Enabling creates a working personal startup link.");
            Check(!shareable.IsEnabled && !File.Exists(publicLink),"Enabling personal startup never enables public startup.");
            ShortcutInfo link=Shortcut(personalLink,null,null,null);
            Check(SamePath(link.Target,personalExe),"The real shell shortcut targets the selected executable, including spaces and Unicode.");
            Check(link.Arguments=="--widget","Startup launches directly into widget mode.");
            Check(SamePath(link.Directory,bin),"The shortcut working directory is the executable directory.");
            Check(!string.IsNullOrWhiteSpace(link.Description),"Registration records its ownership description.");
            personal.SetEnabled(true);
            Check(personal.IsEnabled && Directory.GetFiles(startup).Length==1,"Repeated enable is idempotent, with no duplicate startup entries.");

            shareable.SetEnabled(true);
            Check(personal.IsEnabled && shareable.IsEnabled && Directory.GetFiles(startup).Length==2,"Personal and public startup can coexist.");
            string publicHash=Hash(publicLink);
            approval.Disabled.Add(personalName);approval.Disabled.Add(publicName);
            Check(!personal.IsEnabled && !shareable.IsEnabled,"Windows-disabled startup entries must appear off.");
            personal.SetEnabled(true);
            Check(personal.IsEnabled,"Explicit enable restores the current profile after external disable.");
            Check(approval.Disabled.Contains(publicName) && !shareable.IsEnabled,"Restoring personal startup must preserve the public profile disable flag.");
            Check(Hash(publicLink)==publicHash,"Changing personal startup cannot rewrite the public shortcut.");
            personal.SetEnabled(false);
            Check(!personal.IsEnabled && !File.Exists(personalLink),"Disabling removes only the current profile startup link.");
            Check(File.Exists(publicLink) && Hash(publicLink)==publicHash && approval.Disabled.Contains(publicName),"Disabling personal startup preserves the public file and approval state.");
            personal.SetEnabled(false);
            Check(!personal.IsEnabled,"Repeated disable remains off.");
            shareable.SetEnabled(false);
            Check(!shareable.IsEnabled && !File.Exists(publicLink),"The public profile can be independently disabled.");

            string relocatedExe=Path.Combine(bin,"relocated.exe");File.WriteAllText(relocatedExe,"synthetic-relocated");
            Shortcut(personalLink,relocatedExe,"--widget",link.Description);
            Check(!personal.IsEnabled,"An owned shortcut pointing to a previous executable location must not appear enabled for this copy.");
            personal.SetEnabled(true);
            Check(personal.IsEnabled && SamePath(Shortcut(personalLink,null,null,null).Target,personalExe),"Explicit enable safely repairs the owned registration after moving the application.");
            Shortcut(personalLink,relocatedExe,"--widget",link.Description);
            personal.SetEnabled(false);
            Check(!File.Exists(personalLink),"An owned stale registration can be disabled after moving the application.");

            // Compatibility with the shortcut already installed by the previous release.
            Shortcut(personalLink,personalExe,"--widget","登录 Windows 后启动时序桌面组件（个人版）");
            Check(personal.IsEnabled,"The previously created personal shortcut is recognized without a new ownership marker.");
            personal.SetEnabled(false);Check(!File.Exists(personalLink),"The existing personal startup shortcut is removable through the new switch.");

            // A same-name registration belonging to another application is never ours to alter.
            Shortcut(personalLink,foreignExe,"--safe","Unrelated application");
            string foreignHash=Hash(personalLink);int clearsBefore=approval.Clears.Count;
            Check(!personal.IsEnabled,"A foreign same-name shortcut cannot report this application enabled.");
            Throws(delegate{personal.SetEnabled(true);},"Enabling refuses to replace another application's same-name shortcut.");
            Throws(delegate{personal.SetEnabled(false);},"Disabling refuses to remove another application's same-name shortcut.");
            Check(File.Exists(personalLink) && Hash(personalLink)==foreignHash,"Foreign shortcut contents are preserved after both rejected mutations.");
            Check(approval.Clears.Count==clearsBefore,"Rejected mutations do not clear any startup approval metadata.");

            Shortcut(personalLink,personalExe,"--widget","Shixu startup; profile=shareable");
            string otherProfileHash=Hash(personalLink);
            Check(!personal.IsEnabled,"Another profile's ownership marker cannot be claimed even when its target is this executable.");
            Throws(delegate{personal.SetEnabled(true);},"Enabling refuses another profile's explicitly owned same-name registration.");
            Throws(delegate{personal.SetEnabled(false);},"Disabling refuses another profile's explicitly owned same-name registration.");
            Check(File.Exists(personalLink) && Hash(personalLink)==otherProfileHash,"The other profile's same-name registration remains unchanged.");

            string missingStartup=Path.Combine(root,"missing-program");
            StartupRegistrationManager missingProgram=Manager(missingStartup,Path.Combine(bin,"absent.exe"),personalName,"personal",approval);
            Check(!missingProgram.IsEnabled,"A missing executable cannot report enabled.");
            Throws(delegate{missingProgram.SetEnabled(true);},"An absent executable cannot be registered for startup.");
            Check(!Directory.Exists(missingStartup),"Failed registration with an absent executable leaves no startup artifacts.");

            string directoryStartup=Path.Combine(root,"directory-collision");Directory.CreateDirectory(directoryStartup);
            Directory.CreateDirectory(Path.Combine(directoryStartup,personalName));
            StartupRegistrationManager directoryCollision=Manager(directoryStartup,personalExe,personalName,"personal",approval);
            Check(!directoryCollision.IsEnabled,"A same-name directory cannot be mistaken for a startup link.");
            Check(!string.IsNullOrWhiteSpace(directoryCollision.StatusText),"A directory collision must yield readable safe status text.");
            Throws(delegate{directoryCollision.SetEnabled(true);},"Enabling refuses a same-name directory.");
            Throws(delegate{directoryCollision.SetEnabled(false);},"Disabling refuses to remove a same-name directory.");
            Check(Directory.Exists(Path.Combine(directoryStartup,personalName)),"The conflicting directory remains intact.");

            string corruptedStartup=Path.Combine(root,"broken-shortcut");Directory.CreateDirectory(corruptedStartup);
            string brokenLink=Path.Combine(corruptedStartup,personalName);File.WriteAllText(brokenLink,"not a shortcut");
            StartupRegistrationManager corrupted=Manager(corruptedStartup,personalExe,personalName,"personal",approval);
            string brokenHash=Hash(brokenLink);
            Check(!corrupted.IsEnabled,"A corrupt shortcut must not report enabled or throw during status display.");
            Check(!string.IsNullOrWhiteSpace(corrupted.StatusText),"A corrupt shortcut must yield readable safe status text.");
            Throws(delegate{corrupted.SetEnabled(true);},"Enabling refuses an unrecognized corrupt shortcut.");
            Throws(delegate{corrupted.SetEnabled(false);},"Disabling refuses to delete an unrecognized corrupt shortcut.");
            Check(File.Exists(brokenLink) && Hash(brokenLink)==brokenHash,"Corrupt unrelated file bytes are preserved.");

#if SHIXU_SHAREABLE
            Check(StartupRegistration.ShortcutFileName==publicName,"The distributable build uses the independent public startup identity.");
#else
            Check(StartupRegistration.ShortcutFileName==personalName,"The personal build keeps the existing startup shortcut identity.");
#endif
            CheckUiSafety();
            Console.WriteLine("PASS: "+_checks+" startup registration assertions (temporary links and in-memory approval only).");
        }
        finally
        {
            string checkedRoot=Path.GetFullPath(root);
            if(checkedRoot.StartsWith(temp,StringComparison.OrdinalIgnoreCase) && Directory.Exists(checkedRoot))Directory.Delete(checkedRoot,true);
        }
    }
}
