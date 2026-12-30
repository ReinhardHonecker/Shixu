using System;
using System.Collections.Generic;
using System.Diagnostics;
using TriTime;

internal static class CalendarBenchmark
{
    static long Legacy(PlannerStore store, DateTime first)
    {
        long mask=0;
        for(int d=0;d<49;d++)
            foreach(var row in store.AgendaForDate(first.AddDays(d)))
                if(row.IsCourse||!row.Completed){mask|=1L<<d;break;}
        return mask;
    }
    static long Fast(PlannerStore store,DateTime first)
    {
        long mask=0;
        foreach(var date in store.MarkedDays(first,49))mask|=1L<<(date-first).Days;
        return mask;
    }
    static double Median(Func<long> read,long expected)
    {
        var samples=new List<double>();
        for(int i=0;i<13;i++){
            var timer=Stopwatch.StartNew();long result=read();timer.Stop();
            if(result!=expected)throw new InvalidOperationException("Calendar markings changed");
            if(i>1)samples.Add(timer.Elapsed.TotalMilliseconds);
        }
        samples.Sort();return samples[5];
    }
    static void Compare(int events,int courses)
    {
        var first=new DateTime(2026,12,7);
        var store=new PlannerStore(null);
        var tasks=new List<PlannerEvent>();var rules=new List<PlannerCourse>();
        for(int i=0;i<events;i++)tasks.Add(new PlannerEvent{Id="e"+i,Title="合成事项",Date=first.AddDays(i%365),Completed=i%4==0});
        for(int i=0;i<courses;i++)rules.Add(new PlannerCourse{Id="c"+i,Title="合成课程",Day=(DayOfWeek)(i%5+1),SemesterStart=first.AddDays(i%4==1?-364:-7),FirstWeek=1,LastWeek=17,WeekPattern=i%3,StartTime=TimeSpan.FromHours(8),EndTime=TimeSpan.FromHours(9)});
        store.ReplaceData(tasks,rules);
        long expected=Legacy(store,first);
        double a=Median(()=>Legacy(store,first),expected),b=Median(()=>Fast(store,first),expected);
        Console.WriteLine("49 days, {0} tasks, {1} courses. Equal mask. Median of 11 samples in ms: {2:F4} -> {3:F4}",events,courses,a,b);
    }
    static void Main(){Compare(50,25);Compare(5000,2000);}
}
