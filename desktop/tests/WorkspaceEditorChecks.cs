using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using TriTime;

internal static class WorkspaceEditorChecks
{
    private static int assertions;
    private static readonly BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
    private static void Check(bool condition, string description)
    {
        if (!condition) throw new Exception("FAIL: " + description);
        assertions++;
    }
    private static T Field<T>(object owner, string name)
    {
        return (T)owner.GetType().GetField(name, Flags).GetValue(owner);
    }
    private static object Invoke(object owner, string name, params object[] arguments)
    {
        return owner.GetType().GetMethod(name, Flags).Invoke(owner, arguments);
    }

    [STAThread]
    private static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        string testRoot = args.Length > 0 ? args[0] : Path.Combine(Path.GetTempPath(), "TriTime-editor-check-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(testRoot);
        PlannerStore store = new PlannerStore(null);
        DateTime beijingToday = TimeMath.At(ZoneCatalog.China, DateTimeOffset.UtcNow).Local.Date;
        store.ReplaceData(new List<PlannerEvent> {
            new PlannerEvent { Date = beijingToday, Title = "测试事项", Notes = "测试备注", IsHighPriority = true, Completed = true }
        }, new List<PlannerCourse> {
            new PlannerCourse { Title = "测试课程", Day = DayOfWeek.Monday, StartTime = TimeSpan.FromHours(23), EndTime = TimeSpan.FromHours(24), SemesterStart = new DateTime(2026, 3, 2), FirstWeek = 1, LastWeek = 18, WeekPattern = 1, Location = "测试地点", Folder = "" }
        });
        FocusTimerEngine focus = new FocusTimerEngine(Path.Combine(testRoot, "focus.state"));
        const string importedSequence = "W25,B5,W25,B5,W15";
        focus.Configure("测试导入计划", importedSequence);
        // Deliberately never Show(): no real desktop window, skin or user state is touched.
        using (WorkspaceEditorForm editor = new WorkspaceEditorForm(store, focus, null))
        {
            Check(!editor.DataChanged, "Opening the editor must not mark data changed.");
            Check(Field<TabControl>(editor, "_tabs").TabPages.Count == 4, "Backup and restore must be reachable from the editor.");
            Check(editor.Controls.Find("ImportXmlButton",true).Length==1 && editor.Controls.Find("ExportXmlButton",true).Length==1,"Both XML transfer actions are available.");
            Check(!editor.Controls.Find("RestorePlannerButton",true)[0].Enabled,"Restore is unavailable until the first real replacement.");
            Check((bool)Invoke(editor,"ReadyForTransfer"),"Clean grids can transfer.");
            DataGridView events = Field<DataGridView>(editor, "_events"), courses = Field<DataGridView>(editor, "_courses");
            Check(events.Rows.Count == 1 && courses.Rows.Count == 1, "Stored rows must load.");
            Check(!events.ReadOnly && !courses.ReadOnly, "Both tables must be editable.");
            TextBox sequenceBox = Field<TextBox>(editor, "_sequence");
            NumericUpDown total = Field<NumericUpDown>(editor, "_totalMinutes"), work = Field<NumericUpDown>(editor, "_workMinutes"), rest = Field<NumericUpDown>(editor, "_breakMinutes");
            CheckBox advanced = Field<CheckBox>(editor, "_advancedSequence");
            Check(sequenceBox.Text == importedSequence && focus.Sequence == importedSequence, "Opening an imported 75-minute plan must not rewrite its sequence.");
            Check(total.Value == 75 && work.Value == 25 && rest.Value == 5, "Quick settings must infer total and the first focus/rest durations.");
            Check(sequenceBox.ReadOnly && !advanced.Checked, "Technical sequence editing must be opt-in.");
            advanced.Checked = true; Check(!sequenceBox.ReadOnly, "Advanced mode must enable custom sequence editing.");
            advanced.Checked = false; Check(sequenceBox.ReadOnly, "Disabling advanced mode must restore the read-only preview.");
            string built, buildError;
            Check(WorkspaceEditorForm.TryBuildSequence(75, 25, 5, out built, out buildError) && built == importedSequence, "75/25/5 must reproduce the original five stages.");
            Check(WorkspaceEditorForm.TryBuildSequence(26, 25, 5, out built, out buildError) && built == "W25,B1", "A final rest stage must use only the remaining minute.");
            Check(WorkspaceEditorForm.TryBuildSequence(10, 25, 5, out built, out buildError) && built == "W10", "A plan shorter than its target focus stage must have a short final stage.");
            Check(WorkspaceEditorForm.TryBuildSequence(55, 25, 0, out built, out buildError) && built == "W25,W25,W5", "Zero rest must omit rest stages without generating zero-duration tokens.");
            Check(!WorkspaceEditorForm.TryBuildSequence(1441, 25, 5, out built, out buildError) && built == null, "The builder must reject plans longer than 24 hours.");
            Check(!WorkspaceEditorForm.TryBuildSequence(101, 1, 0, out built, out buildError) && built == null, "The builder must reject more than 100 stages.");
            Check(!WorkspaceEditorForm.TryBuildSequence(60, 0, 5, out built, out buildError), "The builder must reject zero focus durations.");
            total.Value = 101; work.Value = 1; rest.Value = 0;
            Check(!(bool)Invoke(editor, "GenerateBuilderSequence", false) && sequenceBox.Text == importedSequence && focus.Sequence == importedSequence && Field<Label>(editor, "_sequencePreview").Text.Contains("100"),
                "A failed generation must preserve both prior input and the saved plan with a clear inline hint.");
            total.Value = 75; work.Value = 25; rest.Value = 5;
            Control generate = editor.Controls.Find("GenerateFocusPlanButton", true)[0];
            typeof(Control).GetMethod("OnClick", Flags).Invoke(generate, new object[] { EventArgs.Empty });
            Check(sequenceBox.Text == importedSequence, "The friendly generate button must apply a valid candidate.");
            total.Value = 35; work.Value = 15; rest.Value = 5;
            Check(sequenceBox.Text == importedSequence, "Changing quick numbers alone must not silently rewrite the current preview.");
            Field<TextBox>(editor, "_planName").Text = "快捷设置测试";
            Check((bool)Invoke(editor, "SavePlan") && focus.Sequence == "W15,B5,W15", "Saving changed quick settings must generate and save their candidate instead of the old sequence.");
            Check(events.Columns["RelativeDate"].ReadOnly && Convert.ToString(events.Rows[0].Cells["RelativeDate"].Value) == "今天", "Relative dates must be read-only and use the Beijing date.");
            events.Rows[0].Cells["Date"].Value = beijingToday.AddDays(3).ToString("yyyy-MM-dd");
            Check(Convert.ToString(events.Rows[0].Cells["RelativeDate"].Value) == "还有3天", "Editing a valid event date must refresh the relative-day label.");
            events.Rows[0].Cells["Date"].Value = "bad-date";
            Check(Convert.ToString(events.Rows[0].Cells["RelativeDate"].Value) == "待校验", "Invalid event dates must remain visibly pending validation.");
            events.Rows[0].Cells["Date"].Value = beijingToday.ToString("yyyy-MM-dd");
            editor.InitialDate = beijingToday; editor.SelectPlannerTab();
            Check(events.CurrentRow == events.Rows[0] && events.Rows[0].Selected, "Calendar entry must select the first matching event without hiding other dates.");
            editor.InitialDate = new DateTime(2028, 2, 29);
            editor.SelectPlannerTab();
            Check(Field<TabControl>(editor, "_tabs").SelectedIndex == 1, "Opening from the calendar must select the planner tab.");
            Control addEvent = editor.Controls.Find("AddEventButton", true)[0];
            typeof(Control).GetMethod("OnClick", Flags).Invoke(addEvent, new object[] { EventArgs.Empty });
            Check(!(bool)Invoke(editor,"ReadyForTransfer"),"Pending rows cannot be silently discarded by a transfer.");
            Check(Convert.ToString(events.Rows[1].Cells["Date"].Value) == "2028-02-29", "New events must use the calendar-selected initial date.");
            events.Rows.RemoveAt(1);

            IList<PlannerEvent> eventRows = (IList<PlannerEvent>)Invoke(editor, "ReadEvents", events);
            Check(eventRows[0].IsHighPriority && eventRows[0].Completed && eventRows[0].Notes == "测试备注", "Event fields must round trip.");
            Check(eventRows[0].Id == store.Events[0].Id, "Event IDs must survive editing.");
            IList<PlannerCourse> courseRows = (IList<PlannerCourse>)Invoke(editor, "ReadCourses", courses);
            Check(courseRows[0].EndTime == TimeSpan.FromHours(24), "An end time of 24:00 must round trip.");
            Check(courseRows[0].WeekPattern == 1 && courseRows[0].Day == DayOfWeek.Monday, "Course options must round trip.");
            courses.Rows[0].Cells["LastWeek"].Value = 0;
            bool rejected = false;
            try { Invoke(editor, "ReadCourses", courses); }
            catch (TargetInvocationException error) { rejected = error.InnerException is ArgumentException; }
            Check(rejected, "Invalid course weeks must be rejected.");
            Check(Convert.ToString(courses.Rows[0].Cells["LastWeek"].Value) == "0", "Invalid input must remain available for correction.");
            courses.Rows[0].Cells["LastWeek"].Value = 18;
            Check((bool)Invoke(editor, "SaveEvents"), "Valid events must save.");
            Check(editor.DataChanged && store.Courses.Count == 1, "Saving events must preserve courses.");
            Check((bool)Invoke(editor, "SaveCourses"), "Valid courses must save.");
            Check(store.Events.Count == 1 && store.Courses.Count == 1, "Saving courses must preserve events.");
            Field<TextBox>(editor, "_planName").Text = "测试计划";
            advanced.Checked = true;
            Field<TextBox>(editor, "_sequence").Text = "w15,b5";
            Check((bool)Invoke(editor, "SavePlan"), "A valid plan must save.");
            Check(focus.PlanName == "测试计划" && focus.Sequence == "W15,B5", "Saved plan text must be canonical.");
            Check(Field<TextBox>(editor, "_sequence").Text == focus.Sequence, "The editor must display the canonical saved sequence.");
            editor.InitialDate=new DateTime(2028,2,29);
            editor.BeginTask();
            Check(events.Rows.Count==2 && (string)events.Rows[1].Cells["Date"].Value=="2028-02-29","Add opens a dated blank task in one step.");
            typeof(Control).GetMethod("OnClick",Flags).Invoke(editor.Controls.Find("AddCourseButton",true)[0],new object[]{EventArgs.Empty});
            Check((string)courses.Rows[1].Cells["Day"].Value=="周二" && (string)courses.Rows[1].Cells["SemesterStart"].Value=="2028-02-28","New courses follow the selected day and its Monday.");
            editor.SelectCourse(store.Courses[0].Id);
            Check(courses.CurrentCell.RowIndex==0 && Field<TabControl>(editor,"_tabs").SelectedIndex==2,"Timeline selects the exact rule instead of the last row.");
            courses.Rows.RemoveAt(1);
            var oldRule=(PlannerCourse)courses.Rows[0].Tag;
            oldRule.SemesterStart=new DateTime(2026,3,3);
            courses.Rows[0].Cells["SemesterStart"].Value="2026-03-03";
            courses.Rows[0].Cells["Title"].Value="旧学期";
            var legacy=(IList<PlannerCourse>)Invoke(editor,"ReadCourses",courses);
            Check(legacy[0].SemesterStart==oldRule.SemesterStart,"Editing other fields preserves a legacy semester anchor.");
            courses.Rows[0].Cells["SemesterStart"].Value="2026-03-04";
            bool invalidChange=false;
            try{Invoke(editor,"ReadCourses",courses);}catch(TargetInvocationException e){invalidChange=e.InnerException is ArgumentException;}
            Check(invalidChange,"New non-Monday anchors remain invalid.");
        }
        Console.WriteLine("PASS: " + assertions + " headless workspace editor assertions.");
    }
}
