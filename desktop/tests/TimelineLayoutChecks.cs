using System;
using System.Collections.Generic;
using System.Linq;
using TriTime;

internal static class TimelineLayoutChecks
{
    static int checks;
    static void Check(bool ok,string label){if(!ok)throw new Exception(label);checks++;}
    static DayTimelineSpan Span(int id,double start,double end){return new DayTimelineSpan{SourceIndex=id,StartMinute=start,EndMinute=end};}
    static bool Overlap(DayTimelineSpan a,DayTimelineSpan b){return a.StartMinute<b.EndMinute && b.StartMinute<a.EndMinute;}
    static void Bad(IList<DayTimelineSpan> input,string label)
    {
        bool failed=false;try{DayTimelineLayout.Arrange(input);}catch(ArgumentException){failed=true;}
        Check(failed,label);
    }
    static void Verify(List<DayTimelineSpan> spans)
    {
        double[] starts=spans.Select(s=>s.StartMinute).ToArray(),ends=spans.Select(s=>s.EndMinute).ToArray();
        var result=DayTimelineLayout.Arrange(spans);
        Check(result.Count==spans.Count,"Every valid item must be placed.");
        var map=result.ToDictionary(p=>p.SourceIndex);
        for(int i=0;i<spans.Count;i++)
        {
            Check(starts[i]==spans[i].StartMinute && ends[i]==spans[i].EndMinute,"Input must not mutate.");
            var p=map[spans[i].SourceIndex];
            Check(p.Lane>=0 && p.Lane<p.LaneCount,"Lane must be inside the group.");
            for(int j=i+1;j<spans.Count;j++)
                if(Overlap(spans[i],spans[j]))Check(p.Lane!=map[spans[j].SourceIndex].Lane,"Overlapping blocks cannot share a lane.");
        }
        // Independent reference: graph components plus maximum occupancy at each start.
        HashSet<int> visited=new HashSet<int>();
        for(int i=0;i<spans.Count;i++)
        {
            if(!visited.Add(i))continue;
            var group=new List<int>{i};var pending=new Queue<int>();pending.Enqueue(i);
            while(pending.Count>0)
            {
                int current=pending.Dequeue();
                for(int j=0;j<spans.Count;j++)if(!visited.Contains(j)&&Overlap(spans[current],spans[j]))
                {visited.Add(j);group.Add(j);pending.Enqueue(j);}
            }
            int max=group.Max(k=>group.Count(j=>spans[j].StartMinute<=spans[k].StartMinute && spans[j].EndMinute>spans[k].StartMinute));
            foreach(int k in group)Check(map[spans[k].SourceIndex].LaneCount==max,"Connected group must use its peak occupancy.");
        }
    }
    static void Main()
    {
        Check(DayTimelineLayout.Arrange(new List<DayTimelineSpan>()).Count==0,"Empty input.");
        Verify(new List<DayTimelineSpan>{Span(7,0,1440)});
        Verify(new List<DayTimelineSpan>{Span(9,0,60),Span(2,60,120)});
        Verify(new List<DayTimelineSpan>{Span(50,0,120),Span(4,60,180),Span(99,120,240)});
        Verify(new List<DayTimelineSpan>{Span(7,100,200),Span(8,100,200),Span(9,100,200),Span(10,400,500)});
        var stable=DayTimelineLayout.Arrange(new List<DayTimelineSpan>{Span(9,0,60),Span(2,0,60)});
        Check(stable.First(p=>p.SourceIndex==9).Lane==0 && stable.First(p=>p.SourceIndex==2).Lane==1,"Equal intervals preserve input tie order.");
        Bad(null,"Null input.");Bad(new List<DayTimelineSpan>{null},"Null item.");
        foreach(var span in new[]{Span(0,-1,20),Span(0,0,1441),Span(0,20,20),Span(0,30,20),Span(0,double.NaN,20),Span(0,0,double.PositiveInfinity)})
            Bad(new List<DayTimelineSpan>{span},"Invalid interval rejected.");
        Bad(new List<DayTimelineSpan>{Span(1,0,20),Span(1,30,60)},"Duplicate IDs.");
        Random random=new Random(26007);
        for(int sample=0;sample<120;sample++)
        {
            var spans=new List<DayTimelineSpan>();
            for(int i=0;i<12;i++){int start=random.Next(0,1400),end=Math.Min(1440,start+random.Next(1,180));spans.Add(Span(i,start,end));}
            Verify(spans);
        }
        Console.WriteLine("PASS: "+checks+" timeline layout assertions across fixed and randomized cases.");
    }
}
