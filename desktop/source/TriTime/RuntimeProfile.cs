using System;
using System.IO;

namespace TriTime
{
    // The distributable build has no compatibility reads from the author's profile.
    internal static class RuntimeProfile
    {
#if SHIXU_SHAREABLE
        internal const bool IsShareable = true;
        internal const string DataFolderName = "Shixu";
        internal const string MutexName = "Local\\Shixu.Desktop.Shareable.v1";
#else
        internal const bool IsShareable = false;
        internal const string DataFolderName = "TriTime";
        internal const string MutexName = "Local\\TriTime.Desktop.v2";
#endif
        internal static string DataRootFor(string localAppData)
        {
            if(localAppData==null)throw new ArgumentNullException("localAppData");
            if(string.IsNullOrWhiteSpace(localAppData))throw new ArgumentException("A local application-data directory is required.","localAppData");
            return Path.Combine(localAppData,DataFolderName);
        }
        internal static string DataRoot
        {
            get{return DataRootFor(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));}
        }
        internal static string RainmeterSkinsRoot
        {
            // Legacy files are an optional import source, never a runtime dependency.
            // Both builds require an explicit folder choice when importing them.
            get{return string.Empty;}
        }
        internal static string[] ActivationTitles()
        {
#if SHIXU_SHAREABLE
            return new[]{AppIdentity.WidgetTitle,AppIdentity.MainTitle,AppIdentity.ConverterTitle};
#else
            return new[]{AppIdentity.WidgetTitle,AppIdentity.MainTitle,AppIdentity.ConverterTitle,"TriTime · 三地时钟","TriTime · 三地时间"};
#endif
        }
    }
}
