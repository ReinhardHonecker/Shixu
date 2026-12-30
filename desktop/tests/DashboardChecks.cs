using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using TriTime;

internal static class DashboardChecks
{
    private static int count;
    private static readonly BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    private static void Check(bool ok,string message){if(!ok)throw new Exception("FAIL: "+message);count++;}
    private static T Field<T>(object owner,string name){return (T)owner.GetType().GetField(name,Flags).GetValue(owner);}
    private static Control Named(Control root,string name)
    {
        if(root.Name==name)return root;
        foreach(Control child in root.Controls){Control found=Named(child,name);if(found!=null)return found;}return null;
    }
    private static void Layout(Control control){control.PerformLayout();foreach(Control child in control.Controls)Layout(child);}
    private static PlannerCourse Course(string id,string title,double start,double end)
    {
        return new PlannerCourse{Id=id,Title=title,Day=DayOfWeek.Monday,StartTime=TimeSpan.FromHours(start),EndTime=TimeSpan.FromHours(end),
            SemesterStart=new DateTime(2026,9,7),FirstWeek=1,LastWeek=14,WeekPattern=0,Location="测试地点",Folder=""};
    }
    private static void CheckShortTimeline()
    {
        DateTime date=new DateTime(2026,9,7);
        using(DayTimelineControl timeline=new DayTimelineControl(1f))
        {
            timeline.SetAgenda(date,new List<PlannerAgendaItem>{
                new PlannerAgendaItem{Id="short-a",Title="五分钟",StartTime=TimeSpan.FromMinutes(600),EndTime=TimeSpan.FromMinutes(605)},
                new PlannerAgendaItem{Id="short-b",Title="相邻五分钟",StartTime=TimeSpan.FromMinutes(605),EndTime=TimeSpan.FromMinutes(610)},
                new PlannerAgendaItem{Id="last",Title="午夜前一分钟",StartTime=TimeSpan.FromMinutes(1439),EndTime=TimeSpan.FromMinutes(1440)}
            },date);
            Check(!timeline.BlockBounds[0].IntersectsWith(timeline.BlockBounds[1]),"Adjacent short intervals must not be inflated into overlap.");
            Check(timeline.BlockBounds[2].Bottom<=16+24*54,"The last minute must not extend beyond the midnight line.");
            AccessibleObject stale=timeline.AccessibilityObject.GetChild(0);
            Rectangle first=timeline.BlockBounds[0];Point point=new Point(first.Left+1,first.Top+1);
            typeof(DayTimelineControl).GetMethod("OnMouseMove",Flags).Invoke(timeline,new object[]{new MouseEventArgs(MouseButtons.None,0,point.X,point.Y,0)});
            ToolTip tip=Field<ToolTip>(timeline,"_tips");Check(!string.IsNullOrEmpty(tip.GetToolTip(timeline)),"A short interval must retain a complete tooltip.");
            typeof(DayTimelineControl).GetMethod("OnMouseLeave",Flags).Invoke(timeline,new object[]{EventArgs.Empty});
            Check(tip.GetToolTip(timeline)=="","Leaving an interval must clear its tooltip.");
            timeline.SetAgenda(date,new List<PlannerAgendaItem>(),date);
            Check(tip.GetToolTip(timeline)=="","Replacing a day must clear the previous tooltip.");
            Check(stale.Name=="" && stale.Bounds.IsEmpty && stale.DefaultAction=="","An accessibility object from an old day must be safely empty.");
            Check((stale.State&AccessibleStates.Unavailable)!=0,"Stale accessible items must be unavailable.");stale.DoDefaultAction();
            timeline.SetAgenda(date,new List<PlannerAgendaItem>{new PlannerAgendaItem{Id="long",Title="九小时安排",Location="测试地点",StartTime=TimeSpan.FromHours(8.5),EndTime=TimeSpan.FromHours(17.5)}},date);
            Rectangle longBlock=timeline.BlockBounds[0];int scrolledTop=16+13*54;
            Rectangle caption=timeline.CaptionBoundsForBlock(0,scrolledTop);
            Check(caption.Top>=scrolledTop && caption.Top>longBlock.Top,"A long block caption must move to the visible viewport top after scrolling.");
            Check(longBlock.Contains(caption),"A sticky caption must remain inside the event's original time geometry.");
            Check(timeline.CaptionBoundsForBlock(0,longBlock.Bottom-2).Bottom<=longBlock.Bottom,"A caption near the event end must not extend its duration.");
        }
    }
    private static void CheckEmbeddingWithoutShowing()
    {
        using(DashboardForm dashboard=new DashboardForm(false))
        {
            dashboard.OpenConverter();MainForm converter=dashboard.EmbeddedConverter;
            Check(converter!=null && !converter.TopLevel && converter.FormBorderStyle==FormBorderStyle.None,"Conversion must be a borderless child, never a second application window.");
            Check(converter.Parent==Named(dashboard,"DashboardConverterPage"),"The conversion form must belong to the permanent page container.");
            Check(!dashboard.Visible && !converter.Visible,"Preparing the child page must not show a hidden application.");
            Check(dashboard.ConverterPageActive && !dashboard.UiClockActive && !Field<Timer>(converter,"_clockTimer").Enabled,"Neither hidden page may refresh UI in a headless embedding check.");
            Check(converter.MinimumSize.IsEmpty && ((Panel)converter.Parent).AutoScroll,"Legacy window minima must not force an oversized embedded window.");
            Check(Named(dashboard,"DashboardBrand")!=null && Named(dashboard,"DashboardWorkspaceTab")!=null && Named(dashboard,"DashboardConverter")!=null && Named(dashboard,"DashboardWidget")!=null,"Permanent brand, page navigation and widget entry must exist outside both pages.");
            dashboard.SelectWorkspacePage();Check(!dashboard.ConverterPageActive,"Workspace navigation must select the primary page.");
            dashboard.OpenConverter();Check(object.ReferenceEquals(converter,dashboard.EmbeddedConverter),"Page changes must reuse the existing conversion controls.");
            Check(Field<MiniClockForm>(converter,"_miniWindow")==null,"Embedding must not allocate a second widget/controller.");
        }
    }
    [STAThread]
    private static void Main(string[] args)
    {
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        CheckEmbeddingWithoutShowing();
        if(args.Contains("--embedding-only")){Console.WriteLine("PASS: "+count+" headless embedded-page assertions.");return;}
        CheckShortTimeline();
        using(DashboardForm dashboard=new DashboardForm(false))
        {
            Check(dashboard.Text==AppIdentity.MainTitle,"The primary window must carry the new identity.");
            Check(!dashboard.UiClockActive,"A not-yet-shown dashboard must not refresh UI.");
            Check(dashboard.Widget!=null && dashboard.Widget.Planner.Events.Count==0,"A test dashboard must use isolated planner state.");
            Check(!dashboard.Widget.Visible,"The shared widget must begin hidden.");
            dashboard.ShowInTaskbar=false;dashboard.Show();Application.DoEvents();Layout(dashboard);
            Check(dashboard.UiClockActive,"The visible dashboard must refresh its UI clock.");
            foreach(Label clock in Field<Label[]>(dashboard,"_worldTimes"))
            {
                Check(clock.Parent.Parent.Dock==DockStyle.Fill,"Each world-clock card must fill its table column.");
                Check(clock.Width>100,"Time labels must not remain clipped in badge-sized cards.");
            }
            float scale=Field<float>(dashboard,"_scale");Size regular=dashboard.ClientSize;
            dashboard.ClientSize=new Size((int)(960*scale),(int)(640*scale));Layout(dashboard);Application.DoEvents();
            Check(Field<FlowLayoutPanel>(dashboard,"_tasks").ClientSize.Height>=(int)(61*scale),"A small main window must retain a usable task list instead of clipping the first row.");
            Check(((Panel)Named(dashboard,"DashboardRightScroll")).AutoScroll,"The right column must remain scrollable on short screens.");
            dashboard.ClientSize=regular;Layout(dashboard);
            dashboard.Widget.Planner.ReplaceData(new List<PlannerEvent>{
                new PlannerEvent{Id="note-a",Title="无时段待办",Date=new DateTime(2026,9,7),Notes="说明",IsHighPriority=true},
                new PlannerEvent{Id="note-b",Title="已完成事项",Date=new DateTime(2026,9,7),Completed=true,Notes=""},
                new PlannerEvent{Id="note-c",Title="隔日事项",Date=new DateTime(2026,9,8),Notes=""}
            },new List<PlannerCourse>{Course("a","上午课程",9,10),Course("b","交叠安排",9.5,11),Course("c","午间课程",12,13)});
            dashboard.SelectDate(new DateTime(2026,9,7));Application.DoEvents();Layout(dashboard);
            Check(dashboard.SelectedDate==new DateTime(2026,9,7),"Date selection must be date-only.");
            Check(dashboard.SelectedAgenda.Count==5 && dashboard.Timeline.ItemCount==3 && dashboard.UntimedItemCount==2,"Timed and untimed items must be separated.");
            Check(dashboard.Widget.Calendar.SelectedDate==dashboard.SelectedDate,"Dashboard selection must transfer to the same widget.");
            Check(dashboard.Timeline.FirstMinute==540,"The first timed item must be available for scroll positioning.");
            Check(dashboard.Timeline.BlockBounds.Count==3,"All timed items must receive blocks.");
            Check(dashboard.Timeline.BlockBounds[0].Left!=dashboard.Timeline.BlockBounds[1].Left,"Overlapping intervals must use separate columns.");
            foreach(Rectangle block in dashboard.Timeline.BlockBounds)
            {
                Check(block.Width>0 && block.Height>0,"Timeline blocks must have visible area.");
                Check(block.Left>=0 && block.Right<=dashboard.Timeline.Width,"Timeline blocks must stay inside the canvas.");
            }
            Check(dashboard.Timeline.AccessibilityObject.GetChildCount()==3,"Timed blocks must be accessible.");
            Check(dashboard.Timeline.AccessibilityObject.GetChild(0).Name.Contains("09:00") && dashboard.Timeline.AccessibilityObject.GetChild(0).Name.Contains("测试地点"),"The accessible item must contain complete time and place.");
            CheckBox task=Named(dashboard,"DashboardTask_note-a") as CheckBox;
            Check(task!=null && !task.Checked,"Incomplete untimed items must show an operable checkbox.");
            task.Checked=true;
            Check(dashboard.Widget.Planner.Events.First(x=>x.Id=="note-a").Completed,"Completing a dashboard task must update the shared planner.");
            dashboard.SelectDate(new DateTime(2026,9,8));Check(dashboard.Timeline.ItemCount==0 && dashboard.UntimedItemCount==1,"Selecting another day must refresh both sections.");
            dashboard.SelectDate(new DateTime(2026,9,9));Check(dashboard.SelectedAgenda.Count==0,"An empty day must remain usable.");
            dashboard.SelectDate(new DateTime(2026,9,10));dashboard.SelectDate(new DateTime(2026,9,11));
            Check(Named(dashboard,"DashboardUntimedList").Controls.Count==1,"Repeated empty-day refresh must not dispose its shared empty state.");
            DateTime today=TimeMath.At(ZoneCatalog.China,DateTimeOffset.UtcNow).Local.Date;
            dashboard.SelectDate(today);dashboard.RefreshNow(new DateTimeOffset(today.AddDays(1).AddHours(8),TimeSpan.FromHours(8)));
            Check(dashboard.SelectedDate==today.AddDays(1),"Following today must advance at Beijing midnight.");
            dashboard.SelectDate(new DateTime(2026,9,7));dashboard.RefreshNow(new DateTimeOffset(today.AddDays(1).AddHours(8),TimeSpan.FromHours(8)));
            Check(dashboard.SelectedDate==new DateTime(2026,9,7),"Browsing an old date must not jump at midnight.");
            dashboard.RefreshNow(DateTimeOffset.UtcNow);
            MiniClockForm widget=dashboard.Widget;widget.ToggleFocus();
            Check(widget.FocusTimer.Status==FocusStatus.Running && widget.ClockActive,"Starting from the dashboard must activate its shared background timing.");
            dashboard.Hide();Application.DoEvents();
            Check(!dashboard.UiClockActive && widget.ClockActive,"Hidden main UI must stop refreshing while focus remains active.");
            Message suspend=Message.Create(dashboard.Handle,0x218,new IntPtr(4),IntPtr.Zero);
            object[] parameters={suspend};typeof(DashboardForm).GetMethod("WndProc",Flags).Invoke(dashboard,parameters);
            Check(widget.FocusTimer.Status==FocusStatus.Paused && !widget.ClockActive,"Dashboard must receive suspend even if its widget has never been shown.");
            dashboard.ShowDashboard();Application.DoEvents();Check(dashboard.Visible && dashboard.UiClockActive,"The main workspace must restore immediately.");
            dashboard.EnterMiniMode();Application.DoEvents();
            Check(!dashboard.Visible && widget.Visible && !dashboard.UiClockActive,"Widget mode must hide the main workspace.");
            typeof(MiniClockForm).GetMethod("RequestExpand",Flags).Invoke(widget,null);Application.DoEvents();
            Check(dashboard.Visible && !widget.Visible && object.ReferenceEquals(widget,dashboard.Widget),"Returning must reuse the shared model/widget.");
            dashboard.OpenConverter();Application.DoEvents();
            MainForm converter=Field<MainForm>(dashboard,"_converter");converter.ShowInTaskbar=false;
            Check(converter.Visible && converter.Text==AppIdentity.ConverterTitle && !converter.TopLevel,"The complete conversion tool must be visible inside the same main window.");
            Check(dashboard.Visible && dashboard.ConverterPageActive && converter.Parent==Named(dashboard,"DashboardConverterPage"),"Conversion navigation must preserve the top-level dashboard shell.");
            Check(!dashboard.UiClockActive && Field<Timer>(converter,"_clockTimer").Enabled,"Only the currently visible page's UI clock must run.");
            Check(Application.OpenForms.Cast<Form>().Count(x=>x.TopLevel && x.Visible)==1,"The conversion page must not create a second visible top-level window.");
            NumericUpDown hour=Field<NumericUpDown>(converter,"_hourBox");hour.Value=17;
            dashboard.SelectWorkspacePage();Application.DoEvents();
            Check(!converter.Visible && dashboard.UiClockActive && !Field<Timer>(converter,"_clockTimer").Enabled,"Hiding the conversion page must stop its old UI timer.");
            dashboard.OpenConverter();Application.DoEvents();
            Check(object.ReferenceEquals(converter,dashboard.EmbeddedConverter) && hour.Value==17,"Switching pages must retain conversion input state.");
            Check(converter.ExternalWidgetRequest!=null,"The conversion tool must delegate the widget rather than creating its own.");
            converter.EnterMiniMode();Application.DoEvents();
            Check(!converter.Visible && widget.Visible && !dashboard.Visible,"Conversion-to-widget navigation must hide both main windows.");
            Check(Application.OpenForms.OfType<MiniClockForm>().Count()==1,"Navigation must never create a duplicate widget controller.");
            dashboard.ShowDashboard();dashboard.Close();Application.DoEvents();
            Check(widget.IsDisposed && converter.IsDisposed,"Closing the application must release the shared widget and conversion form.");
        }
        Console.WriteLine("PASS: "+count+" dashboard / day-timeline / shared-state assertions.");
    }
}
