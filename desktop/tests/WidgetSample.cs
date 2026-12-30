using System;
using System.Windows.Forms;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.IO;

// Reproducible short measurement on an isolated instance in this process.
// No personal state, window lookup, or system-wide performance counters.
internal static class WidgetSample
{
    const BindingFlags Private=BindingFlags.NonPublic|BindingFlags.Instance;
    [STAThread] static void Main(string[] args)
    {
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        var app=Assembly.LoadFile(Path.GetFullPath(args[0]));
        Type type=app.GetType("TriTime.MiniClockForm",true);
        var renders=type.GetProperty("RenderCount",Private);
        var toggle=type.GetMethod("ToggleFocus",Private);
        using(var proc=Process.GetCurrentProcess())
        using(var form=(Form)Activator.CreateInstance(type,Private,null,new object[]{false},null))
        using(var timer=new Timer{Interval=200})
        {
            form.ShowInTaskbar=false;
            form.Show();
            var clock=Stopwatch.StartNew();
            int phase=-1,frames=0,handles=0;
            double cpu=0;
            timer.Tick+=delegate{
                if(clock.Elapsed.TotalSeconds<(phase<0?2:15))return;
                proc.Refresh();
                if(phase>=0)
                {
                    double duration=clock.Elapsed.TotalSeconds;
                    double machine=(proc.TotalProcessorTime.TotalSeconds-cpu)*100/duration/Environment.ProcessorCount;
                    Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                        "{0} {1:F2}s, total CPU {2:F3}%, WS {3:F1} MiB, handles {4:+0;-0;0}, frames {5}",
                        new[]{"idle","running","hidden-running","hidden-paused"}[phase],duration,machine,
                        proc.WorkingSet64/1048576.0,proc.HandleCount-handles,(int)renders.GetValue(form,null)-frames));
                }
                phase++;
                if(phase==4){timer.Stop();Application.ExitThread();return;}
                if(phase==1||phase==3)
                {
                    int before=(int)renders.GetValue(form,null);
                    toggle.Invoke(form,null);
                    Console.WriteLine("Frames for toggle: "+((int)renders.GetValue(form,null)-before));
                }
                if(phase==2)form.Hide();
                proc.Refresh();frames=(int)renders.GetValue(form,null);cpu=proc.TotalProcessorTime.TotalSeconds;handles=proc.HandleCount;
                clock.Restart();
            };
            Console.WriteLine("Isolated {0} / {1} logical cores / {2}x{3}",FileVersionInfo.GetVersionInfo(args[0]).ProductVersion,Environment.ProcessorCount,form.Width,form.Height);
            timer.Start();Application.Run();
        }
    }
}
