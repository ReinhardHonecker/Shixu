using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace TriTime
{
    // The shortcut, rather than a saved preference, is the source of truth.
    // Merely displaying a switch never installs or repairs a startup entry.
    internal static class StartupRegistration
    {
        internal static string ShortcutFileName
        {
            get{return RuntimeProfile.IsShareable?"时序桌面组件（通用版）.lnk":"时序桌面组件.lnk";}
        }
        internal static string ProfileId
        {
            get{return RuntimeProfile.IsShareable?"shareable":"personal";}
        }
        private static StartupRegistrationManager CreateManager()
        {
            return new StartupRegistrationManager(Environment.GetFolderPath(Environment.SpecialFolder.Startup),
                Application.ExecutablePath,ShortcutFileName,ProfileId,new RegistryStartupApprovalStore(ShortcutFileName));
        }
        internal static bool IsEnabled {get{return CreateManager().IsEnabled;}}
        internal static string StatusText {get{return CreateManager().StatusText;}}
        internal static void SetEnabled(bool enabled){CreateManager().SetEnabled(enabled);}
    }

    internal interface IStartupApprovalStore
    {
        bool IsDisabled(string shortcutFileName);
        void ClearDisabled(string shortcutFileName);
    }

    internal sealed class RegistryStartupApprovalStore : IStartupApprovalStore
    {
        private const string KeyPath=@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder";
        private readonly string _shortcutFileName;
        internal RegistryStartupApprovalStore(string shortcutFileName){_shortcutFileName=shortcutFileName;}
        private void CheckName(string shortcutFileName)
        {
            if(!string.Equals(shortcutFileName,_shortcutFileName,StringComparison.Ordinal))
                throw new InvalidOperationException("不能修改其他应用的启动状态。");
        }
        public bool IsDisabled(string shortcutFileName)
        {
            CheckName(shortcutFileName);
            using(RegistryKey key=Registry.CurrentUser.OpenSubKey(KeyPath,false))
            {
                if(key==null)return false;
                object value=key.GetValue(shortcutFileName,null,RegistryValueOptions.DoNotExpandEnvironmentNames);
                if(value==null)return false;
                byte[] bytes=value as byte[];
                // Do not guess that an unknown system state grants startup permission.
                if(bytes==null || bytes.Length<12)return true;
                uint state=BitConverter.ToUInt32(bytes,0);
                return state!=2 && state!=6;
            }
        }
        public void ClearDisabled(string shortcutFileName)
        {
            CheckName(shortcutFileName);
            // Only an explicit in-app enable reaches this operation. Removing our
            // own override lets Windows evaluate the newly saved shortcut normally.
            using(RegistryKey key=Registry.CurrentUser.OpenSubKey(KeyPath,true))
                if(key!=null)key.DeleteValue(shortcutFileName,false);
        }
    }

    internal sealed class StartupShortcutInfo
    {
        internal string TargetPath,Arguments,WorkingDirectory,Description;
    }

    internal sealed class StartupRegistrationManager
    {
        private const string DescriptionPrefix="Shixu startup; profile=";
        private readonly string _startupDirectory,_executablePath,_shortcutFileName,_profileId,_shortcutPath;
        private readonly IStartupApprovalStore _approvals;
        internal StartupRegistrationManager(string startupDirectory,string executablePath,string shortcutFileName,
            string profileId,IStartupApprovalStore approvalStore)
        {
            if(string.IsNullOrWhiteSpace(startupDirectory))throw new ArgumentException("未找到当前用户的启动目录。","startupDirectory");
            if(string.IsNullOrWhiteSpace(executablePath))throw new ArgumentException("未找到程序文件。","executablePath");
            if(string.IsNullOrWhiteSpace(shortcutFileName) || Path.GetFileName(shortcutFileName)!=shortcutFileName ||
                !string.Equals(Path.GetExtension(shortcutFileName),".lnk",StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("启动快捷方式名称无效。","shortcutFileName");
            if(string.IsNullOrWhiteSpace(profileId))throw new ArgumentException("启动配置标识无效。","profileId");
            if(approvalStore==null)throw new ArgumentNullException("approvalStore");
            _startupDirectory=Path.GetFullPath(startupDirectory);
            _executablePath=Path.GetFullPath(executablePath);
            _shortcutFileName=shortcutFileName;_profileId=profileId;_approvals=approvalStore;
            _shortcutPath=Path.GetFullPath(Path.Combine(_startupDirectory,_shortcutFileName));
            if(!SamePath(Path.GetDirectoryName(_shortcutPath),_startupDirectory))
                throw new ArgumentException("启动快捷方式必须保存在启动目录内。","shortcutFileName");
        }
        private string Description {get{return DescriptionPrefix+_profileId;}}
        internal string ShortcutPath {get{return _shortcutPath;}}
        private static bool SamePath(string first,string second)
        {
            if(string.IsNullOrWhiteSpace(first) || string.IsNullOrWhiteSpace(second))return false;
            try{return string.Equals(Path.GetFullPath(first).TrimEnd(Path.DirectorySeparatorChar),
                Path.GetFullPath(second).TrimEnd(Path.DirectorySeparatorChar),StringComparison.OrdinalIgnoreCase);}
            catch(ArgumentException){return false;}
            catch(NotSupportedException){return false;}
            catch(PathTooLongException){return false;}
        }
        private static void CheckOrdinaryPath(string path,bool directory)
        {
            FileAttributes attributes;
            try{attributes=File.GetAttributes(path);}
            catch(FileNotFoundException){return;}
            catch(DirectoryNotFoundException){return;}
            if((attributes&FileAttributes.ReparsePoint)!=0 || ((attributes&FileAttributes.Directory)!=0)!=directory)
                throw new InvalidOperationException("启动项路径不是普通的"+(directory?"文件夹":"快捷方式文件")+"，未作修改。");
        }
        private StartupShortcutInfo ReadEntry()
        {
            CheckOrdinaryPath(_startupDirectory,true);CheckOrdinaryPath(_shortcutPath,false);
            return File.Exists(_shortcutPath)?ReadShortcut(_shortcutPath):null;
        }
        private bool IsOwned(StartupShortcutInfo entry)
        {
            if(entry==null)return false;
            if((entry.Description??"").StartsWith(DescriptionPrefix,StringComparison.Ordinal))
                return string.Equals(entry.Description,Description,StringComparison.Ordinal);
            // This accepts the shortcut created for the personal version before
            // the in-app setting existed, without claiming an unrelated target.
            return SamePath(entry.TargetPath,_executablePath);
        }
        private bool IsCurrent(StartupShortcutInfo entry)
        {
            return IsOwned(entry) && SamePath(entry.TargetPath,_executablePath) &&
                string.Equals((entry.Arguments??"").Trim(),"--widget",StringComparison.Ordinal) &&
                SamePath(entry.WorkingDirectory,Path.GetDirectoryName(_executablePath)) && File.Exists(_executablePath);
        }
        internal bool IsEnabled
        {
            get
            {
                try
                {
                    StartupShortcutInfo entry=ReadEntry();
                    return IsCurrent(entry) && !_approvals.IsDisabled(_shortcutFileName);
                }
                catch(Exception error)
                {
                    if(!IsReadFailure(error))throw;
                    return false;
                }
            }
        }
        private static bool IsReadFailure(Exception error)
        {
            return error is IOException || error is UnauthorizedAccessException || error is System.Security.SecurityException ||
                error is COMException || error is TargetInvocationException || error is InvalidOperationException || error is ArgumentException;
        }
        internal string StatusText
        {
            get
            {
                try
                {
                    StartupShortcutInfo entry=ReadEntry();
                    if(entry==null)return "开机自启动已关闭";
                    if(!IsOwned(entry))return "同名启动项属于其他程序，未作修改";
                    if(!IsCurrent(entry))return "启动位置或配置已变化，请重新开启以更新";
                    return _approvals.IsDisabled(_shortcutFileName)?"已被 Windows 禁用，可重新开启":"已开启，登录 Windows 后显示桌面组件";
                }
                catch(Exception error)
                {
                    if(!IsReadFailure(error))throw;
                    return "无法读取启动项，请检查启动目录中的同名项目";
                }
            }
        }
        internal void SetEnabled(bool enabled)
        {
            StartupShortcutInfo entry=ReadEntry();
            if(entry!=null && !IsOwned(entry))
                throw new InvalidOperationException("启动目录中有属于其他程序的同名快捷方式，未作修改。请先在启动目录中检查该项目。");
            if(!enabled)
            {
                if(entry!=null)File.Delete(_shortcutPath);
                return;
            }
            if(!File.Exists(_executablePath))throw new FileNotFoundException("程序文件不存在，无法设置自启动。",_executablePath);
            CheckOrdinaryPath(_executablePath,false);
            Directory.CreateDirectory(_startupDirectory);
            CheckOrdinaryPath(_startupDirectory,true);
            string stagingDirectory=Path.Combine(_startupDirectory,".Shixu-startup-"+Guid.NewGuid().ToString("N"));
            string stagingShortcut=Path.Combine(stagingDirectory,"entry.lnk");
            try
            {
                Directory.CreateDirectory(stagingDirectory);
                SaveShortcut(stagingShortcut,new StartupShortcutInfo{TargetPath=_executablePath,Arguments="--widget",
                    WorkingDirectory=Path.GetDirectoryName(_executablePath),Description=Description});
                StartupShortcutInfo staged=ReadShortcut(stagingShortcut);
                if(!IsCurrent(staged))throw new IOException("启动快捷方式验证失败，未替换原启动项。");
                // Re-check ownership immediately before replacing an existing file.
                StartupShortcutInfo current=ReadEntry();
                if(current!=null && !IsOwned(current))throw new InvalidOperationException("启动项已被其他程序更改，未作修改。");
                if(current==null)File.Move(stagingShortcut,_shortcutPath);
                else File.Replace(stagingShortcut,_shortcutPath,null);
                _approvals.ClearDisabled(_shortcutFileName);
                if(!IsEnabled)throw new IOException("启动项已保存，但 Windows 未启用它。请检查系统的启动应用设置。");
            }
            finally
            {
                if(File.Exists(stagingShortcut))File.Delete(stagingShortcut);
                if(Directory.Exists(stagingDirectory))Directory.Delete(stagingDirectory,false);
            }
        }
        private static object Property(object instance,string name)
        {
            return instance.GetType().InvokeMember(name,BindingFlags.GetProperty,null,instance,null,CultureInfo.InvariantCulture);
        }
        private static void Property(object instance,string name,object value)
        {
            instance.GetType().InvokeMember(name,BindingFlags.SetProperty,null,instance,new[]{value},CultureInfo.InvariantCulture);
        }
        private static object OpenShortcut(object shell,string path)
        {
            return shell.GetType().InvokeMember("CreateShortcut",BindingFlags.InvokeMethod,null,shell,new object[]{path},CultureInfo.InvariantCulture);
        }
        private static object NewShell()
        {
            Type type=Type.GetTypeFromProgID("WScript.Shell");
            if(type==null)throw new InvalidOperationException("当前 Windows 不支持创建启动快捷方式。");
            return Activator.CreateInstance(type);
        }
        private static void Release(object instance)
        {
            if(instance!=null && Marshal.IsComObject(instance))Marshal.FinalReleaseComObject(instance);
        }
        private static StartupShortcutInfo ReadShortcut(string path)
        {
            object shell=null,shortcut=null;
            try
            {
                shell=NewShell();shortcut=OpenShortcut(shell,path);
                return new StartupShortcutInfo{TargetPath=Convert.ToString(Property(shortcut,"TargetPath"),CultureInfo.InvariantCulture),
                    Arguments=Convert.ToString(Property(shortcut,"Arguments"),CultureInfo.InvariantCulture),
                    WorkingDirectory=Convert.ToString(Property(shortcut,"WorkingDirectory"),CultureInfo.InvariantCulture),
                    Description=Convert.ToString(Property(shortcut,"Description"),CultureInfo.InvariantCulture)};
            }
            finally{Release(shortcut);Release(shell);}
        }
        private static void SaveShortcut(string path,StartupShortcutInfo info)
        {
            object shell=null,shortcut=null;
            try
            {
                shell=NewShell();shortcut=OpenShortcut(shell,path);
                Property(shortcut,"TargetPath",info.TargetPath);Property(shortcut,"Arguments",info.Arguments);
                Property(shortcut,"WorkingDirectory",info.WorkingDirectory);Property(shortcut,"Description",info.Description);
                Property(shortcut,"IconLocation",info.TargetPath+",0");Property(shortcut,"WindowStyle",1);
                shortcut.GetType().InvokeMember("Save",BindingFlags.InvokeMethod,null,shortcut,null,CultureInfo.InvariantCulture);
            }
            finally{Release(shortcut);Release(shell);}
        }
    }
}
