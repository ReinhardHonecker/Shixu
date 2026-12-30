using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Reflection;
using System.Windows.Forms;
using TriTime;

internal static class MiniModeChecks
{
    private static int assertions;
    private static readonly BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static void Check(bool condition, string description)
    {
        if (!condition) throw new Exception("FAIL: " + description);
        assertions++;
    }
    private static T Field<T>(object instance, string name)
    {
        FieldInfo field = instance.GetType().GetField(name, Flags);
        if (field == null) throw new Exception("Missing field: " + name);
        return (T)field.GetValue(instance);
    }
    private static void Set(object instance, string name, object value)
    {
        instance.GetType().GetField(name, Flags).SetValue(instance, value);
    }
    private static object Invoke(object instance, string name, params object[] args)
    {
        MethodInfo method = instance.GetType().GetMethod(name, Flags);
        if (method == null) throw new Exception("Missing action: " + name);
        return method.Invoke(instance, args);
    }
    private static ToolStripMenuItem Menu(MiniClockForm form, string name)
    {
        Check(form.ContextMenuStrip != null, "The widget must have a keyboard-accessible context menu.");
        ToolStripItem[] items = form.ContextMenuStrip.Items.Find(name, true);
        Check(items.Length == 1 && items[0] is ToolStripMenuItem, "Missing widget command: " + name);
        return (ToolStripMenuItem)items[0];
    }
    private static void Pump() { Application.DoEvents(); }
    private static bool Key(MiniClockForm form, Keys key)
    {
        object[] args = new object[] { Message.Create(form.Handle, 0, IntPtr.Zero, IntPtr.Zero), key };
        return (bool)typeof(MiniClockForm).GetMethod("ProcessCmdKey", Flags).Invoke(form, args);
    }
    private static int VisibleMiniCount()
    {
        int count = 0;
        foreach (Form form in Application.OpenForms) if (form is MiniClockForm && form.Visible && !form.IsDisposed) count++;
        return count;
    }
    private static AccessibleObject Clock(MiniClockForm form, int index)
    {
        AccessibleObject child = form.AccessibilityObject.GetChild(index);
        Check(child != null && child.Role == AccessibleRole.StaticText, "Each location must have a readable virtual clock node.");
        return child;
    }
    private static void CheckAlpha(Bitmap frame, byte expectedAlpha, string description)
    {
        Check(frame.GetPixel(0, 0).A == 0 && frame.GetPixel(frame.Width - 1, frame.Height - 1).A == 0,
            description + ": rounded corners must remain transparent.");
        float scale = frame.Width / 520f;
        Check(frame.GetPixel((int)(10 * scale), (int)(180 * scale)).A == expectedAlpha,
            description + ": the background must use its own alpha independently of text.");
        bool opaqueText = false;
        for (int y = (int)(20 * scale); y < (int)(58 * scale) && !opaqueText; y++)
            for (int x = (int)(195 * scale); x < (int)(490 * scale); x++)
                if (frame.GetPixel(x, y).A == 255) { opaqueText = true; break; }
        Check(opaqueText, description + ": clock glyph cores must remain fully opaque.");
    }
    private static ZoneMoment[] At(DateTimeOffset instant)
    {
        ZoneMoment[] moments = new ZoneMoment[3];
        for (int i = 0; i < 3; i++) moments[i] = TimeMath.At(ZoneCatalog.All[i], instant);
        return moments;
    }
    private static void CheckAccessibleLayout(MiniClockForm mini)
    {
        Rectangle surface = mini.RectangleToScreen(mini.ClientRectangle);
        AccessibleObject root = mini.AccessibilityObject;
        Check(root.GetChildCount() == 48, "The combined widget must expose three clocks, navigation and all 42 dates.");
        Rectangle previousClock = Rectangle.Empty;
        for (int i = 0; i < 3; i++)
        {
            Rectangle bounds = Clock(mini, i).Bounds;
            Check(!bounds.IsEmpty && surface.Contains(bounds), "Each clock node must stay inside the actual widget surface.");
            if (i > 0) Check(previousClock.Bottom <= bounds.Top, "The clock rows must not overlap.");
            previousClock = bounds;
        }
        for (int i = 3; i < 6; i++)
        {
            AccessibleObject action = root.GetChild(i);
            Check(action.Role == AccessibleRole.PushButton && !action.Bounds.IsEmpty && surface.Contains(action.Bounds),
                "Calendar navigation must expose operable bounded virtual buttons.");
        }
        DateTime[] dates = mini.Calendar.Days;
        HashSet<Point> centers = new HashSet<Point>();
        for (int i = 0; i < dates.Length; i++)
        {
            AccessibleObject day = root.GetChild(i + 6);
            Rectangle bounds = day.Bounds;
            Check(day.Role == AccessibleRole.Cell && day.Value == dates[i].ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                "Each calendar cell must expose the actual date rather than only its day number.");
            Check(!bounds.IsEmpty && surface.Contains(bounds), "All 42 calendar cells must remain inside the widget.");
            Check(centers.Add(new Point(bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2)),
                "Calendar cells must have distinct hit targets.");
        }
    }
    private static void CheckClockView()
    {
        using (MiniClockForm mini = new MiniClockForm(false))
        {
            mini.SetWorkspaceVisible(false);
            Check(mini.FormBorderStyle == FormBorderStyle.None, "The widget must not show a title bar or standard window buttons.");
            Check(mini.ShowInTaskbar, "The frameless widget must remain recoverable from the taskbar.");
            Check(mini.Text == AppIdentity.WidgetTitle, "The fixed title must continue to support single-instance restoration.");
            Check(mini.CalendarVisible && !mini.IsLightTheme && mini.BackgroundAlpha == 220,
                "An isolated widget must default to the calendar and dark light-transparency theme.");
            Check(!mini.ClockActive, "A widget that has not been shown must not run its clock timer.");
            mini.ShowInTaskbar = false;
            mini.Show(); Pump();
            Check(mini.Controls.Count == 0, "The widget must use one composited surface without permanent child controls.");
            Check(mini.ClockActive, "A visible widget must refresh its clocks.");
            DateTimeOffset instant = new DateTimeOffset(2026, 10, 25, 0, 30, 0, TimeSpan.Zero);
            mini.RefreshClocks(instant);
            Check(Clock(mini, 0).Name.Contains("2026-10-25 08:30:00"), "China must render the same UTC instant and full local date.");
            Check(Clock(mini, 1).Name.Contains("03:30:00") && Clock(mini, 1).Name.Contains("UTC+03:00"),
                "The first Finnish repeated hour must retain the summer offset.");
            Check(Clock(mini, 2).Name.Contains("美西") && Clock(mini, 2).Name.Contains("2026-10-24 17:30:00"),
                "Los Angeles must expose its previous-day date and western label.");
            Check(mini.Calendar.Today == new DateTime(2026, 10, 25), "The calendar must use the Beijing date.");
            int rendered = mini.RenderCount;
            mini.RefreshClocks(instant.AddMilliseconds(500));
            Check(mini.RenderCount == rendered, "Ticks within the same second must not submit another frame.");
            mini.RefreshClocks(instant.AddHours(1));
            Check(Clock(mini, 1).Name.Contains("03:30:00") && Clock(mini, 1).Name.Contains("UTC+02:00") && Clock(mini, 1).Name.Contains("标准时"),
                "Repeated wall time must update its real offset and season.");
            Check(Clock(mini, 0).Name.Contains("09:30:00"), "Other locations must advance during Finnish repeated time.");
            using (Bitmap frame = mini.RenderSnapshot())
                CheckAlpha(frame, SystemInformation.HighContrast ? (byte)255 : (byte)220, "Combined form snapshot");
            CheckAccessibleLayout(mini);

            // Physical renderer output is independent of this machine's DPI/work-area minimum size.
            using (WidgetRenderer renderer = new WidgetRenderer())
                foreach (int width in new int[] { 416, 520, 780, 1040 })
                {
                    int height = (int)Math.Round(width * 624.0 / 520);
                    Bitmap frame = renderer.Render(new Size(width, height), true, false, 220, mini.Calendar, At(instant), -1, false);
                    Check(frame.Size == new Size(width, height), "Rendering must retain the requested physical output size.");
                    CheckAlpha(frame, 220, "Physical size " + width);
                    Check(renderer.CellBounds(41).Bottom * renderer.Scale < height, "The sixth calendar week must fit at every tested scale.");
                }

            DateTime month = mini.Calendar.DisplayMonth;
            mini.AccessibilityObject.GetChild(3).DoDefaultAction();
            Check(mini.Calendar.DisplayMonth == month.AddMonths(-1), "The previous-month accessible action must work.");
            mini.AccessibilityObject.GetChild(5).DoDefaultAction();
            Check(mini.Calendar.DisplayMonth == month, "The next-month accessible action must work.");
            DateTime firstDay = mini.Calendar.Days[0];
            mini.AccessibilityObject.GetChild(6).DoDefaultAction();
            Check(mini.Calendar.SelectedDate == firstDay, "The accessible default action must select the actual cell date.");
            Rectangle firstCellBounds = mini.AccessibilityObject.GetChild(6).Bounds;
            Point firstCellCenter = new Point(firstCellBounds.Left + firstCellBounds.Width / 2, firstCellBounds.Top + firstCellBounds.Height / 2);
            Check(mini.AccessibilityObject.HitTest(firstCellCenter.X, firstCellCenter.Y).Role == AccessibleRole.Cell,
                "Calendar hit testing must resolve to the date cell.");
            int calendarExpansions = 0;
            EventHandler calendarGuard = delegate { calendarExpansions++; };
            mini.ExpandRequested += calendarGuard;
            Point localCell = mini.PointToClient(firstCellCenter);
            Invoke(mini, "OnMouseDoubleClick", new MouseEventArgs(MouseButtons.Left, 2, localCell.X, localCell.Y, 0));
            mini.ExpandRequested -= calendarGuard;
            Check(calendarExpansions == 0, "Double-clicking a calendar date must not open the full conversion window.");
            Check(Key(mini, Keys.Right) && mini.Calendar.SelectedDate == firstDay.AddDays(1), "Right arrow must move selection by one day.");
            Check(Key(mini, Keys.Down) && mini.Calendar.SelectedDate == firstDay.AddDays(8), "Down arrow must move selection by one week.");
            Check(Key(mini, Keys.Left) && mini.Calendar.SelectedDate == firstDay.AddDays(7), "Left arrow must move selection back one day.");
            Check(Key(mini, Keys.Up) && mini.Calendar.SelectedDate == firstDay, "Up arrow must move selection back one week.");
            Check(Key(mini, Keys.Home) && mini.Calendar.SelectedDate == mini.Calendar.Today, "Home must return to today.");
            month = mini.Calendar.DisplayMonth;
            Check(Key(mini, Keys.PageUp) && mini.Calendar.DisplayMonth == month.AddMonths(-1), "PageUp must browse the previous month.");
            Check(Key(mini, Keys.PageDown) && mini.Calendar.DisplayMonth == month, "PageDown must browse the next month.");
            mini.MoveCalendarMonth(2);
            Menu(mini, "MiniTodayMenu").PerformClick();
            Check(mini.Calendar.DisplayMonth == new DateTime(mini.Calendar.Today.Year, mini.Calendar.Today.Month, 1), "The menu must return to today's month.");
            ToolStripMenuItem pin = Menu(mini, "MiniPinMenu");
            pin.PerformClick();
            Check(mini.TopMost && pin.Checked, "The menu must enable and indicate always on top.");
            Check(Key(mini, Keys.Control | Keys.T) && !mini.TopMost && !pin.Checked, "Ctrl+T must release pinning and synchronize the menu.");
            Menu(mini, "MiniLightMenu").PerformClick();
            Check(mini.IsLightTheme && mini.BackgroundAlpha == 242, "The light command must select a readable translucent background.");
            Menu(mini, "MiniSolidMenu").PerformClick();
            Check(mini.IsLightTheme && mini.BackgroundAlpha == 255, "The solid command must preserve the current palette.");
            using (Bitmap frame = mini.RenderSnapshot()) CheckAlpha(frame, 255, "Solid form snapshot");
            Menu(mini, "MiniMoreTransparentMenu").PerformClick();
            Check(mini.BackgroundAlpha == 195, "More-transparent must change only the background alpha.");
            Menu(mini, "MiniDarkMenu").PerformClick();
            Check(!mini.IsLightTheme && mini.BackgroundAlpha == 220, "The dark command must restore its default alpha.");
            Menu(mini, "MiniCalendarMenu").PerformClick();
            Check(!mini.CalendarVisible && mini.AccessibilityObject.GetChildCount() == 3, "Hiding the calendar must leave exactly three readable clocks.");
            Check(Math.Abs(mini.Height - mini.Width * 260.0 / 520) <= 1, "Clock-only mode must reclaim calendar height.");
            using (Bitmap frame = mini.RenderSnapshot()) CheckAlpha(frame, SystemInformation.HighContrast ? (byte)255 : (byte)220, "Clock-only snapshot");
            mini.SetCalendarVisible(true);
            Check(mini.CalendarVisible && mini.AccessibilityObject.GetChildCount() == 48, "Restoring the calendar must restore accessible dates.");
            int[] widths = new int[3]; int sizeIndex = 0;
            foreach (string command in new string[] { "MiniSize80", "MiniSize100", "MiniSize120" })
            {
                Menu(mini, command).PerformClick(); widths[sizeIndex++] = mini.Width;
                Check(Math.Abs(mini.Height - mini.Width * 624.0 / 520) <= 1, "Size commands must retain the combined aspect ratio.");
            }
            Check(widths[0] <= widths[1] && widths[1] <= widths[2], "Size commands must grow monotonically within work-area limits.");
            mini.Size = mini.MinimumSize;
            using (Bitmap ignored = mini.RenderSnapshot()) { }
            CheckAccessibleLayout(mini);
            Menu(mini, "MiniMinimizeMenu").PerformClick(); Pump();
            Check(mini.WindowState == FormWindowState.Minimized && !mini.ClockActive, "Minimizing must stop the widget timer.");
            mini.WindowState = FormWindowState.Normal; Pump();
            Check(mini.ClockActive, "Restoring must restart the widget clock.");
            int expanded = 0;
            mini.ExpandRequested += delegate { expanded++; mini.Hide(); };
            Invoke(mini, "OnMouseDoubleClick", new MouseEventArgs(MouseButtons.Left, 2, 50, 40, 0));
            Check(expanded == 1 && !mini.Visible && !mini.ClockActive, "Double-clicking a clock must return and stop its hidden timer.");
            mini.Show(); Pump();
            Check(Key(mini, Keys.Escape) && expanded == 2, "Escape must return to the full window.");
            mini.Show(); Pump();
            Check(Key(mini, Keys.Control | Keys.M) && expanded == 3, "Ctrl+M must return from compact mode.");
            mini.Show(); Pump();
            Menu(mini, "MiniExpandMenu").PerformClick();
            Check(expanded == 4 && !mini.Visible, "The menu must return to the full window.");
            mini.Show(); Pump(); mini.Close(); Pump();
            Check(expanded == 5 && !mini.IsDisposed && !mini.Visible && !mini.ClockActive, "Closing compact mode must request return without destroying the app.");
            int exited = 0;
            mini.ExitRequested += delegate { exited++; mini.Hide(); };
            mini.Show(); Pump(); Menu(mini, "MiniExitMenu").PerformClick();
            Check(exited == 1 && expanded == 5, "Explicit exit must request app exit rather than expansion.");
        }
    }
    private static MiniClockForm EnterTestMini(MainForm main)
    {
        main.UseWidgetPreferences = false;
        Invoke(main, "EnterMiniMode"); Pump();
        MiniClockForm mini = Field<MiniClockForm>(main, "_miniWindow");
        return mini;
    }
    private static void CheckMainLifecycle()
    {
        using (MainForm main = new MainForm(false))
        {
            main.Opacity = 0; main.ShowInTaskbar = false; main.Show(); Pump();
            Check(Field<Timer>(main, "_clockTimer").Enabled, "A visible full window must refresh clocks.");
            main.WindowState = FormWindowState.Minimized; Pump();
            Check(!Field<Timer>(main, "_clockTimer").Enabled, "The minimized full window must stop its UI clock.");
            main.WindowState = FormWindowState.Normal; Pump();
            Check(Field<Timer>(main, "_clockTimer").Enabled, "Restoring the full window must resume its UI clock.");
            Set(main, "_suppressRefresh", true);
            Set(main, "_sourceZone", ZoneCatalog.Finland);
            Field<ComboBox>(main, "_sourceCombo").SelectedItem = ZoneCatalog.Finland;
            Field<DateTimePicker>(main, "_datePicker").Value = new DateTime(2028, 2, 29);
            Field<NumericUpDown>(main, "_hourBox").Value = 13;
            Field<NumericUpDown>(main, "_minuteBox").Value = 47;
            Set(main, "_suppressRefresh", false);
            Field<Button>(main, "_intervalNavButton").PerformClick();
            object previousPage = Field<object>(main, "_workspacePage");
            MiniClockForm mini = EnterTestMini(main);
            Check(Field<bool>(main, "_miniMode") && !main.Visible && mini.Visible, "Entering compact mode must replace the full window with the widget.");
            Check(!Field<Timer>(main, "_clockTimer").Enabled && mini.ClockActive, "Compact mode must refresh only the visible window.");
            Check(VisibleMiniCount() == 1, "Compact mode must leave exactly one visible widget.");
            Invoke(main, "EnterMiniMode"); Pump();
            Check(object.ReferenceEquals(mini, Field<MiniClockForm>(main, "_miniWindow")) && VisibleMiniCount() == 1, "Re-entering must not create duplicate windows.");
            mini.SetPinned(true);
            Check(!main.TopMost, "Pinning the widget must not pin the full application.");
            Invoke(main, "ExitMiniMode"); Pump();
            Check(!Field<bool>(main, "_miniMode") && main.Visible && !mini.Visible, "Returning must restore the full window and hide the widget.");
            Check(Field<Timer>(main, "_clockTimer").Enabled && !mini.ClockActive, "Returning must resume only the full window's timer.");
            Check(object.ReferenceEquals(Field<ZoneDefinition>(main, "_sourceZone"), ZoneCatalog.Finland) && Field<DateTimePicker>(main, "_datePicker").Value.Date == new DateTime(2028, 2, 29) && Field<NumericUpDown>(main, "_hourBox").Value == 13 && Field<NumericUpDown>(main, "_minuteBox").Value == 47, "Mode switches must preserve the conversion source and datetime.");
            Check(previousPage.Equals(Field<object>(main, "_workspacePage")), "Mode switches must preserve the selected workspace page.");
            mini = EnterTestMini(main);
            mini.Close(); Pump();
            Check(main.Visible && !Field<bool>(main, "_miniMode"), "Closing the widget must restore the existing full window.");
            mini = EnterTestMini(main);
            main.Close(); Pump();
            Check(main.IsDisposed && mini.IsDisposed && VisibleMiniCount() == 0, "Closing the main application must dispose the widget without reopening it.");
        }
        using (MainForm main = new MainForm(false))
        {
            main.Opacity = 0; main.ShowInTaskbar = false; main.Show(); Pump();
            MiniClockForm mini = EnterTestMini(main);
            main.Dispose(); Pump();
            Check(mini.IsDisposed && VisibleMiniCount() == 0, "Disposing the application must release the widget and timer.");
        }
        using (MainForm main = new MainForm(false))
        {
            main.Opacity = 0; main.ShowInTaskbar = false; main.Show(); Pump();
            MiniClockForm mini = EnterTestMini(main);
            Menu(mini, "MiniExitMenu").PerformClick(); Pump();
            Check(main.IsDisposed && mini.IsDisposed && VisibleMiniCount() == 0, "Exit from the widget menu must close the whole app without restoring the full window.");
        }
    }
    [STAThread]
    private static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        if (args.Length == 0 || args[0] != "--lifecycle-only") CheckClockView();
        if (args.Length == 0 || args[0] != "--mini-only") CheckMainLifecycle();
        Console.WriteLine("PASS: " + assertions + " transparent widget / calendar / lifecycle assertions.");
    }
}
