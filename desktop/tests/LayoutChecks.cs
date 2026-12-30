using System;
using System.Reflection;
using System.Windows.Forms;
using TriTime;

internal static class LayoutChecks
{
    private static int assertions;
    private static T Field<T>(MainForm form, string name)
    {
        return (T)typeof(MainForm).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(form);
    }
    private static void Check(bool value, string description)
    {
        assertions++;
        if (!value) throw new Exception(description);
    }
    private static void Layout(Control control)
    {
        control.PerformLayout();
        foreach (Control child in control.Controls) Layout(child);
    }
    [STAThread]
    private static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        using (MainForm form = new MainForm(false))
        {
            Layout(form);
            TrackBar slider = Field<TrackBar>(form, "_slider");
            Check(slider.Maximum == 1440, "The last timeline minute must be 24:00.");
            MethodInfo setMode = typeof(MainForm).GetMethod("SetSliderMode", BindingFlags.NonPublic | BindingFlags.Instance);
            setMode.Invoke(form, new object[] { true });
            slider.Value = 1440;
            Label caption = Field<Label>(form, "_sliderTimeLabel");
            Check(caption.Text == "24:00", "Timeline end must display 24:00.");
            ZoneDefinition source = Field<ZoneDefinition>(form, "_sourceZone");
            DateTime tomorrow = TimeMath.TodayIn(source, DateTimeOffset.UtcNow).AddDays(1);
            Label dateCaption = Field<Label>(form, "_sliderDateLabel");
            Check(dateCaption.Text.Contains(TimeMath.FormatDate(tomorrow)), "Timeline end must explicitly identify the next date.");
            setMode.Invoke(form, new object[] { false });
            DateTimePicker picker = Field<DateTimePicker>(form, "_datePicker");
            NumericUpDown hour = Field<NumericUpDown>(form, "_hourBox");
            NumericUpDown minute = Field<NumericUpDown>(form, "_minuteBox");
            Check(picker.Value.Date == tomorrow.Date && hour.Value == 0 && minute.Value == 0, "Switching 24:00 to date mode must preserve next midnight.");
            form.ClientSize = new System.Drawing.Size(980, 620);
            Layout(form);
            TableLayoutPanel result = Field<TableLayoutPanel>(form, "_resultGrid");
            int[] rows = result.GetRowHeights();
            Check(rows.Length == 4 && rows[1] > 20 && rows[2] > 20 && rows[3] > 20, "Short windows must retain readable result rows via scrolling.");
            Check(Field<Panel>(form, "_rootScroll").AutoScroll, "Short windows must be scrollable.");
            Check(Field<ComboBox>(form, "_sourceCombo").Items.Count == 3, "All original source zones must be available.");
            Check(Field<TableLayoutPanel>(form, "_commonTable").RowCount == 12, "All eleven original reference rows must remain.");
            MethodInfo chooseOccurrence = typeof(MainForm).GetMethod("UseSecondOccurrenceForInstant", BindingFlags.NonPublic | BindingFlags.Static);
            DateTimeOffset firstFinland = new DateTimeOffset(2026, 10, 25, 0, 30, 0, TimeSpan.Zero);
            DateTimeOffset secondFinland = firstFinland.AddHours(1);
            Check(!(bool)chooseOccurrence.Invoke(null, new object[] { ZoneCatalog.Finland, firstFinland }), "Now in the first Finnish repeated hour must use the first occurrence.");
            Check((bool)chooseOccurrence.Invoke(null, new object[] { ZoneCatalog.Finland, secondFinland }), "Now in the second Finnish repeated hour must use the second occurrence.");
            Check((bool)chooseOccurrence.Invoke(null, new object[] { ZoneCatalog.Western, new DateTimeOffset(2026, 11, 1, 9, 30, 0, TimeSpan.Zero) }), "Now in the second Western repeated hour must use the second occurrence.");
            Check(!(bool)chooseOccurrence.Invoke(null, new object[] { ZoneCatalog.China, secondFinland }), "An ordinary Chinese current time must not use a repeated occurrence.");
            typeof(MainForm).GetField("_sourceZone", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(form, ZoneCatalog.Finland);
            typeof(MainForm).GetMethod("SeedInputs", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(form, new object[] { secondFinland });
            Check(Field<bool>(form, "_useSecondOccurrence"), "Startup must preserve the real current instant during the second Finnish repeated hour.");
            typeof(MainForm).GetMethod("RefreshConversion", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(form, null);
            Check(Field<Label>(form, "_utcLabel").Text.Contains("2026-10-25 01:30"), "A second-occurrence startup must not move the current instant one hour earlier.");
            typeof(MainForm).GetField("_intervalSourceZone", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(form, ZoneCatalog.Finland);
            typeof(MainForm).GetMethod("SeedIntervalInputs", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(form, new object[] { secondFinland });
            Check(Field<bool>(form, "_intervalUseSecondOccurrence"), "Interval startup must preserve the second repeated current hour.");
        }
        Console.WriteLine("PASS: " + assertions + " desktop interaction/layout assertions.");
    }
}
