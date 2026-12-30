using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Reflection;
using System.Windows.Forms;
using TriTime;

internal static class WorkspaceIntegrationChecks
{
    private static int assertions;
    private static readonly BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static void Check(bool condition, string description)
    {
        if (!condition) throw new Exception("FAIL: " + description);
        assertions++;
    }
    private static T Field<T>(object instance, string name)
    {
        return (T)instance.GetType().GetField(name, Flags).GetValue(instance);
    }
    private static void Set(object instance, string name, object value)
    {
        instance.GetType().GetField(name, Flags).SetValue(instance, value);
    }
    private static void Pump() { Application.DoEvents(); }
    private static bool Key(MiniClockForm form, Keys key)
    {
        object[] args = { Message.Create(form.Handle, 0, IntPtr.Zero, IntPtr.Zero), key };
        return (bool)typeof(MiniClockForm).GetMethod("ProcessCmdKey", Flags).Invoke(form, args);
    }
    private static ToolStripMenuItem Menu(MiniClockForm form, string name)
    {
        ToolStripItem[] items = form.ContextMenuStrip.Items.Find(name, true);
        Check(items.Length == 1 && items[0] is ToolStripMenuItem, "Missing workspace menu action: " + name);
        return (ToolStripMenuItem)items[0];
    }
    private static WorkspaceCardView View(MiniClockForm form)
    {
        using (Bitmap image = form.RenderSnapshot()) { }
        return Field<WorkspaceCardView>(form, "_workspaceView");
    }
    private static void CheckBounds(MiniClockForm form, int expectedCount)
    {
        AccessibleObject root = form.AccessibilityObject;
        Check(root.GetChildCount() == expectedCount, "The accessible tree must match visible workspace rows.");
        Rectangle surface = form.RectangleToScreen(form.ClientRectangle);
        for (int i = 0; i < root.GetChildCount(); i++)
        {
            AccessibleObject child = root.GetChild(i);
            Check(child != null && !child.Bounds.IsEmpty && surface.Contains(child.Bounds), "Every visible accessible target must stay within the combined card.");
            Check(!string.IsNullOrWhiteSpace(child.Name), "Every visible accessible target must have a name.");
        }
    }
    private static void CheckAlpha(MiniClockForm form)
    {
        using (Bitmap image = form.RenderSnapshot())
        {
            float scale = image.Width / 520f;
            int top = form.CalendarVisible ? 624 : 260;
            Check(image.GetPixel(0, 0).A == 0 && image.GetPixel(image.Width - 1, image.Height - 1).A == 0, "The extended card must retain transparent rounded corners.");
            int alpha = SystemInformation.HighContrast ? 255 : form.BackgroundAlpha;
            Check(image.GetPixel((int)(10 * scale), (int)((top + 160) * scale)).A == alpha, "The workspace must use the same independent background alpha as the clocks.");
            bool opaqueText = false;
            for (int y = (int)((top + 42) * scale); y < (int)((top + 79) * scale) && !opaqueText; y++)
                for (int x = (int)(28 * scale); x < (int)(300 * scale); x++)
                    if (image.GetPixel(x, y).A == 255) { opaqueText = true; break; }
            Check(opaqueText, "Countdown glyph cores must stay opaque.");
        }
    }
    private static bool Different(Bitmap first, Bitmap second, RectangleF logical)
    {
        float scale = first.Width / 520f;
        Rectangle area = Rectangle.Round(new RectangleF(logical.X * scale, logical.Y * scale, logical.Width * scale, logical.Height * scale));
        area.Intersect(new Rectangle(Point.Empty, first.Size));
        for (int y = area.Top; y < area.Bottom; y++)
            for (int x = area.Left; x < area.Right; x++)
                if (first.GetPixel(x, y).ToArgb() != second.GetPixel(x, y).ToArgb()) return true;
        return false;
    }
    private static void CheckPresentationAndAgenda()
    {
        Check(typeof(MiniClockForm).GetMethod("ResetFocus",Flags,null,new[]{typeof(IWin32Window)},null)!=null,"The shared widget must accept an explicit visible owner for reset confirmation.");
        using (MiniClockForm mini = new MiniClockForm(false))
        {
            Check(mini.WorkspaceVisible && mini.CalendarVisible && mini.CardLogicalHeight == 862, "The combined workspace must be the default isolated view.");
            Check(!mini.IsLightTheme && mini.BackgroundAlpha == 220, "The workspace must preserve the dark translucent default.");
            Check(!mini.ClockActive, "An idle unshown workspace must not run its timer.");
            Check(Field<Bitmap>(Field<WidgetRenderer>(mini,"_renderer"),"_frame")==null,"A dashboard-owned hidden card must not allocate an unused render bitmap before it is shown.");
            mini.ShowInTaskbar = false; mini.Show(); Pump();
            Check(mini.ClockActive, "Visible clocks must keep the workspace timer active.");
            Check(mini.AccessibilityObject.GetChild(48).Name.Contains("25:00"), "The empty workspace must expose its default countdown.");
            Check(mini.AccessibilityObject.GetChild(49).Role == AccessibleRole.PushButton && mini.AccessibilityObject.GetChild(49).Name.Contains("开始"), "Start must be a named accessible button.");
            Check(mini.AccessibilityObject.GetChild(50).Name.Contains("重置") && mini.AccessibilityObject.GetChild(51).Name.Contains("编辑"), "Reset and editor actions must remain discoverable.");
            CheckBounds(mini, 52); CheckAlpha(mini);
            Menu(mini, "MiniSize80").PerformClick();
            int compactWidth = mini.Width;
            mini.SetCalendarVisible(false);
            Check(mini.CardLogicalHeight == 498, "Hiding the calendar must retain the workspace below the clocks.");
            CheckBounds(mini, 7); CheckAlpha(mini);
            Menu(mini, "MiniWorkspaceMenu").PerformClick();
            Check(!mini.WorkspaceVisible && mini.CardLogicalHeight == 260 && mini.AccessibilityObject.GetChildCount() == 3, "Hiding both optional modules must leave only three clocks.");
            mini.SetCalendarVisible(true);
            Check(mini.CardLogicalHeight == 624 && mini.AccessibilityObject.GetChildCount() == 48, "The original clock/calendar view must remain available.");
            mini.SetWorkspaceVisible(true);
            Check(mini.CardLogicalHeight == 862 && mini.Width == compactWidth && !mini.IsLightTheme && mini.BackgroundAlpha == 220,
                "Restoring modules must preserve the compact width and dark appearance.");

            DateTime today = mini.Calendar.Today, tomorrow = today.AddDays(1);
            List<PlannerEvent> events = new List<PlannerEvent> {
                new PlannerEvent { Id = "workspace-test-a", Date = today, Title = "A 测试事项", IsHighPriority = true, Notes = "测试备注" },
                new PlannerEvent { Id = "workspace-test-b", Date = today, Title = "B 测试事项" },
                new PlannerEvent { Id = "workspace-test-c", Date = today, Title = "C 测试事项" },
                new PlannerEvent { Id = "workspace-test-d", Date = tomorrow, Title = "D 次日事项" }
            };
            using (Bitmap before = mini.RenderSnapshot())
            {
                mini.Planner.ReplaceData(events, new List<PlannerCourse>());
                WorkspaceCardView view = View(mini);
                Check(view.Rows.Length == 2 && view.Rows[0].Title == "A 测试事项" && view.AgendaFooter.Contains("3"), "The card must show two agenda rows and disclose additional items.");
                Check(view.MarkedDays.Contains(today) && view.MarkedDays.Contains(tomorrow), "Unfinished event dates must receive calendar markers.");
                int dayIndex = Array.IndexOf(mini.Calendar.Days, today);
                RectangleF cell = Field<WidgetRenderer>(mini, "_renderer").CellBounds(dayIndex);
                using (Bitmap after = mini.RenderSnapshot())
                    Check(Different(before, after, new RectangleF(cell.X + cell.Width / 2 - 3, cell.Bottom - 6, 6, 5)), "The marked day must render a visible calendar dot.");
            }
            CheckBounds(mini, 57);
            Check(mini.AccessibilityObject.GetChild(52).Name.Contains("A 测试事项") && mini.AccessibilityObject.GetChild(53).Name.Contains("标记完成"), "Agenda rows must expose their content and completion action.");
            mini.Calendar.SelectDate(tomorrow);
            WorkspaceCardView selected = View(mini);
            Check(selected.Rows.Length == 1 && selected.Rows[0].Title == "D 次日事项" && selected.AgendaHeading.Contains(tomorrow.ToString("M月d日", CultureInfo.InvariantCulture)), "Selecting a date must switch the agenda immediately.");
            CheckBounds(mini, 54);
            long revision = mini.Planner.Revision;
            mini.ActOnAgenda(0);
            Check(mini.Planner.Revision == revision + 1 && mini.Planner.AgendaForDate(tomorrow)[0].Completed, "The row action must persist completion through the planner.");
            selected = View(mini);
            Check(!selected.MarkedDays.Contains(tomorrow) && mini.AccessibilityObject.GetChild(53).Name.Contains("撤回完成"), "Completing the only event must clear its day marker and expose undo.");
            mini.AccessibilityObject.GetChild(53).DoDefaultAction();
            Check(!mini.Planner.AgendaForDate(tomorrow)[0].Completed && View(mini).MarkedDays.Contains(tomorrow), "The accessible undo action must restore the unfinished marker.");

            mini.Calendar.SelectDate(today);
            DateTime monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
            mini.Planner.ReplaceData(events, new List<PlannerCourse> {
                new PlannerCourse { Id = "workspace-test-course", Title = "测试课程", Day = today.DayOfWeek, StartTime = TimeSpan.FromHours(8), EndTime = TimeSpan.FromHours(9), SemesterStart = monday, FirstWeek = 1, LastWeek = 18, Location = "测试地点" }
            });
            selected = View(mini);
            Check(selected.Rows.Length == 2 && selected.Rows[0].IsCourse && selected.Rows[0].Title == "测试课程", "Matching courses must appear before date-only events.");
            Check(selected.Rows[0].Detail.Contains("测试地点") && mini.AccessibilityObject.GetChild(52).Name.Contains("测试地点"), "Course details must remain available to assistive technology.");
            CheckBounds(mini, 57);
            long unchanged = mini.Planner.Revision;
            mini.ActOnAgenda(-1); mini.ActOnAgenda(99);
            Check(mini.Planner.Revision == unchanged, "Out-of-range agenda actions must not modify data.");
            mini.Hide(); Pump();
            Check(!mini.ClockActive, "An idle hidden workspace must stop its timer.");
        }
    }
    private static void CheckBackgroundFocus()
    {
        using (MiniClockForm mini = new MiniClockForm(false))
        {
            long monotonic = 0;
            FocusTimerEngine focus = new FocusTimerEngine(Field<string>(mini, "_isolatedFocusFile"), delegate { return monotonic; });
            focus.Configure("计时集成测试", "W1,B1");
            Set(mini, "<FocusTimer>k__BackingField", focus);
            mini.ShowInTaskbar = false; mini.Show(); Pump();
            DateTime beforeNavigation = mini.Calendar.DisplayMonth;
            Set(mini, "_keyboardFocus", true); Set(mini, "_focusPart", 1);
            Check(Key(mini, Keys.Space) && mini.Calendar.DisplayMonth == beforeNavigation.AddMonths(-1) && focus.Status == FocusStatus.Idle,
                "Space on the previous-month button must navigate without starting focus.");
            mini.GoToToday();
            int beforeToggle=mini.RenderCount;
            mini.ToggleFocus();
            Check(mini.RenderCount==beforeToggle+1,"One focus action submits just one visible frame.");
            Check(focus.Status == FocusStatus.Running && mini.ClockActive, "Starting focus must activate timing.");
            Check(mini.AccessibilityObject.GetChild(49).Name.Contains("暂停"), "The primary action must expose pause while running.");
            using (Bitmap first = mini.RenderSnapshot())
            {
                string staticKey = Field<string>(Field<WidgetRenderer>(mini, "_renderer"), "_cacheKey");
                monotonic += 1000; mini.WorkspaceTick();
                using (Bitmap second = mini.RenderSnapshot())
                    Check(Different(first, second, new RectangleF(28, 658, 292, 55)), "Elapsed focus time must update the rendered countdown.");
                Check(Field<string>(Field<WidgetRenderer>(mini, "_renderer"), "_cacheKey") == staticKey, "A countdown-only change must reuse the cached static calendar/workspace background.");
            }
            Check(mini.AccessibilityObject.GetChild(48).Name.Contains("00:59"), "The accessible countdown must follow elapsed monotonic time.");
            mini.ToggleFocus();
            TimeSpan paused = focus.Remaining;
            monotonic += 9000; mini.WorkspaceTick();
            Check(focus.Status == FocusStatus.Paused && focus.Remaining == paused, "A paused plan must not consume elapsed time.");
            mini.Hide(); Pump();
            Check(!mini.ClockActive, "A hidden paused plan must not keep its UI timer alive.");
            mini.ToggleFocus();
            Check(focus.Status == FocusStatus.Running && mini.ClockActive && !mini.Visible, "A hidden running plan must retain its timing scheduler.");
            Check(Field<Timer>(mini,"_clockTimer").Interval==1000,"Hidden focus uses the lower-frequency scheduler.");
            int rendered = mini.RenderCount;
            monotonic += 9000; mini.WorkspaceTick();
            Check(focus.Remaining == TimeSpan.FromSeconds(50), "Hidden focus must keep advancing from the monotonic clock.");
            Check(mini.RenderCount == rendered, "Background timing must not submit hidden window frames.");
            mini.Show(); mini.WindowState = FormWindowState.Minimized; Pump();
            Check(mini.ClockActive, "Minimizing a running plan must retain its scheduler.");
            rendered = mini.RenderCount; monotonic += 3000; mini.WorkspaceTick();
            Check(focus.Remaining == TimeSpan.FromSeconds(47) && mini.RenderCount == rendered, "Minimized timing must advance without drawing a frame.");
            mini.SuspendFocus();
            paused = focus.Remaining;
            Check(focus.Status == FocusStatus.Paused && !mini.ClockActive, "System suspension must explicitly pause a minimized plan.");
            monotonic += 360000; mini.WorkspaceTick();
            Check(focus.Remaining == paused && focus.Status == FocusStatus.Paused, "Time spent suspended must not count as focus.");
            mini.WindowState = FormWindowState.Normal; Pump();
            Check(mini.ClockActive && focus.Status == FocusStatus.Paused, "Restoring the card must not silently restart paused focus.");
            Check(Field<Timer>(mini,"_clockTimer").Interval==250,"Restored widget keeps the responsive visible interval.");
            mini.ToggleFocus(); monotonic += 47001; mini.WorkspaceTick();
            Check(focus.StageIndex == 1 && focus.CurrentLabel == "休息" && focus.Status == FocusStatus.Running, "A delayed scheduler tick must cross into the correct next stage.");
            Check(!focus.Tick(), "A stage boundary handled by the workspace must not report completion again.");
            Check(mini.AccessibilityObject.GetChild(48).Name.Contains("休息") && mini.AccessibilityObject.GetChild(48).Name.Contains("2 / 2"), "The accessible summary must reflect a stage transition.");
            monotonic += 60000; mini.WorkspaceTick();
            Check(focus.Status == FocusStatus.Completed && focus.Remaining == TimeSpan.Zero, "The last stage must finish exactly once.");
            Check(!focus.Tick() && mini.AccessibilityObject.GetChild(49).Name.Contains("再来一轮"), "Completed focus must expose restart without repeating its boundary.");
            mini.Hide(); Pump();
            Check(!mini.ClockActive, "A completed hidden plan must release its scheduler.");
            mini.ResetFocus();
            Check(focus.Status == FocusStatus.Idle && focus.StageIndex == 0 && focus.Remaining == TimeSpan.FromMinutes(1) && !mini.ClockActive, "Reset must return a hidden plan to its idle first stage.");
            mini.Show(); Pump();
            Check(Key(mini, Keys.Control | Keys.P) && focus.Status == FocusStatus.Running, "Ctrl+P must start focus.");
            Check(Key(mini, Keys.Space) && focus.Status == FocusStatus.Paused, "Space must pause focus while its workspace is shown.");
            Menu(mini, "MiniFocusMenu").PerformClick();
            Check(focus.Status == FocusStatus.Running, "The context menu must resume focus.");
            Menu(mini, "MiniSkipFocusMenu").PerformClick();
            Check(focus.StageIndex == 1, "The skip action must advance to the next stage.");
            Set(mini, "_keyboardFocus", true); Set(mini, "_focusPart", 5);
            Check(Key(mini, Keys.Space) && focus.Status == FocusStatus.Idle && focus.StageIndex == 0 && focus.Remaining == TimeSpan.FromMinutes(1),
                "Space on reset must reset the plan rather than toggling its running state.");
            mini.ResetFocus(); mini.Hide(); Pump();
        }
    }

    private static void CheckExpandedAgenda()
    {
        using(MiniClockForm mini=new MiniClockForm(false))
        {
            mini.ShowInTaskbar=false;mini.Show();Pump();
            DateTime today=mini.Calendar.Today;
            List<PlannerEvent> events=new List<PlannerEvent>();
            for(int i=0;i<7;i++)events.Add(new PlannerEvent{Id="agenda-expand-"+i,Date=today,Title=((char)('A'+i))+" 事项标题",Notes="完整说明"});
            mini.Planner.ReplaceData(events,new List<PlannerCourse>());mini.RefreshWorkspace();
            WorkspaceCardView view=View(mini);
            Check(!mini.AgendaExpanded && mini.AgendaLimit==2 && view.Rows.Length==2 && view.TotalRows==7,"The initial agenda must show at most two rows and retain the complete item count.");
            Check(view.CanToggleAgenda && view.AgendaToggleText.Contains("5"),"Additional agenda items must expose a bounded expand action.");
            CheckBounds(mini,57);
            int normalWidth=mini.Width,normalHeight=mini.Height;
            mini.AccessibilityObject.GetChild(56).DoDefaultAction();
            view=View(mini);
            Check(mini.AgendaExpanded && mini.AgendaLimit==5 && view.Rows.Length==5,"The accessible expand action must show at most five rows.");
            Check(view.Rows[4].Title.StartsWith("E") && !view.Rows[4].Title.StartsWith("F"),"Expansion must retain sorted order and cap the visible slice at the fifth item.");
            Check(view.AgendaFooter.Contains("7") && view.AgendaFooter.Contains("2"),"Expanded mode must disclose items still available in the full workspace.");
            Check(mini.CardLogicalHeight==1032 && mini.Height>normalHeight,"Five two-line rows must receive additional card height.");
            CheckBounds(mini,63);
            WidgetRenderer renderer=Field<WidgetRenderer>(mini,"_renderer");
            RectangleF last=renderer.AgendaRowBounds(true,4),footer=renderer.AgendaFooterBounds(true,5);
            Check(last.Bottom<footer.Top && footer.Bottom<mini.CardLogicalHeight,"The fifth row, footer and rounded bottom must not overlap.");
            Check(mini.AccessibilityObject.GetChild(62).Role==AccessibleRole.PushButton && mini.AccessibilityObject.GetChild(62).Name.Contains("收起"),"The expanded footer must remain a named keyboard-accessible collapse button.");
            mini.AccessibilityObject.GetChild(62).DoDefaultAction();
            Check(!mini.AgendaExpanded && View(mini).Rows.Length==2 && mini.Width==normalWidth,"Collapsing must restore the two-row view and its preferred width.");
            Check(Key(mini,Keys.Control|Keys.Shift|Keys.A) && mini.AgendaExpanded,"The expand shortcut must work.");
            Menu(mini,"MiniAgendaExpandMenu").PerformClick();
            Check(!mini.AgendaExpanded,"The context command must collapse the agenda.");
            Set(mini,"_keyboardFocus",true);Set(mini,"_focusPart",12);
            Check(Key(mini,Keys.Space) && mini.AgendaExpanded,"Space on the expand action must expand rather than start a focus timer.");
            Check(mini.FocusTimer.Status==FocusStatus.Idle,"Agenda expansion must not change the focus plan.");
            mini.SetAgendaExpanded(false);

            int routes=0;mini.AgendaRequested+=delegate{routes++;};
            mini.AccessibilityObject.GetChild(51).DoDefaultAction();
            mini.AccessibilityObject.GetChild(52).DoDefaultAction();
            Check(routes==2,"All-agenda and row-content actions must route to the owning main workspace without opening a second editor.");
            DateTime monday=today.AddDays(-(((int)today.DayOfWeek+6)%7));
            mini.Planner.ReplaceData(new List<PlannerEvent>(),new List<PlannerCourse>{new PlannerCourse{Id="agenda-course-detail",Title="完整课程名称（教师信息）",Day=today.DayOfWeek,StartTime=TimeSpan.FromHours(9.25),EndTime=TimeSpan.FromHours(15.75),SemesterStart=monday,FirstWeek=1,LastWeek=18,Location="创意实验室 A",Folder=""}});
            mini.RefreshWorkspace();view=View(mini);
            Check(view.Rows.Length==1 && mini.CardLogicalHeight==872,"One real row must reclaim the second row's blank space.");
            string detail=WidgetRenderer.AgendaDetail(view.Rows[0]);
            Check(detail.Contains("09:15–15:45") && detail.Contains("创意实验室 A"),"The visible second line must include the complete start/end range and location.");
            Check(mini.AccessibilityObject.GetChild(52).Name.Contains("完整课程名称（教师信息）") && mini.AccessibilityObject.GetChild(52).Name.Contains("15:45"),"Assistive content must retain the untruncated title and full time range.");
            CheckBounds(mini,54);
            mini.ActOnAgenda(0);Check(routes==3,"A course without a folder must open its date in the main workspace.");
            mini.SetAgendaExpanded(true);Check(!mini.AgendaExpanded,"A one-row agenda must not offer an empty expansion.");
            mini.Planner.ReplaceData(new List<PlannerEvent>(),new List<PlannerCourse>());mini.RefreshWorkspace();
            Check(View(mini).Rows.Length==0 && mini.CardLogicalHeight==862,"An empty agenda must use its compact empty state.");
            CheckBounds(mini,52);
            List<PlannerEvent> future=new List<PlannerEvent>();
            for(int i=0;i<8;i++)future.Add(new PlannerEvent{Id="future-expand-"+i,Date=today.AddDays(i+1),Title="未来事项 "+i});
            mini.Planner.ReplaceData(future,new List<PlannerCourse>());mini.RefreshWorkspace();
            Check(View(mini).Upcoming && View(mini).TotalRows==8 && View(mini).Rows.Length==2,"Upcoming mode must retain the real total rather than reporting a truncated six-item count.");
            mini.SetAgendaExpanded(true);Check(View(mini).Rows.Length==5,"Upcoming mode must also cap expanded content at five rows.");
            mini.AccessibilityObject.GetChild(52).DoDefaultAction();
            Check(routes==4 && mini.Calendar.SelectedDate==today.AddDays(1),"Opening a future row must route the main workspace to the future item's actual date.");
        }
    }

    private static void CheckMidnightPreview()
    {
        using(var mini=new MiniClockForm(false))
        {
            var eve=new DateTimeOffset(2026,12,30,15,59,59,TimeSpan.Zero);
            var selected=new DateTime(2026,12,31);
            mini.RefreshClocks(eve);
            mini.Calendar.SelectDate(selected);
            mini.Planner.ReplaceData(new[]{new PlannerEvent{Id="next",Date=selected.AddDays(1),Title="跨年待办"}},new PlannerCourse[0]);
            Check(!View(mini).Upcoming,"Tomorrow is an empty preview.");
            mini.RefreshClocks(eve.AddSeconds(1));
            Check(View(mini).Upcoming && View(mini).Rows[0].Detail=="还有 1 天","A preselected empty day becomes today at Beijing midnight.");
            mini.RefreshClocks(eve.AddDays(1).AddSeconds(1));
            Check(!View(mini).Upcoming && View(mini).Rows[0].Date==selected.AddDays(1),"Follow Beijing through New Year.");
        }
    }
    [STAThread]
    private static void Main()
    {
        Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
        CheckPresentationAndAgenda(); CheckBackgroundFocus();CheckExpandedAgenda();CheckMidnightPreview();
        Console.WriteLine("PASS: " + assertions + " workspace rendering / agenda / background-focus assertions.");
    }
}
