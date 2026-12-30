using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace TriTime
{
    /// <summary>Local native editors. No browser, local server or external service is involved.</summary>
    internal sealed class WorkspaceEditorForm : Form
    {
        private readonly PlannerStore _store;
        private readonly FocusTimerEngine _focus;
        private readonly string _skinsRoot;
        private readonly Font _uiFont, _headingFont;
        private readonly float _scale;
        private readonly TabControl _tabs;
        private readonly DataGridView _events, _courses;
        private readonly TextBox _planName, _sequence;
        private readonly NumericUpDown _totalMinutes, _workMinutes, _breakMinutes;
        private readonly CheckBox _advancedSequence;
        private readonly Label _sequencePreview, _status;
        private readonly Label _backupInfo;
        private readonly Button _restore;
        private bool _loading, _eventsDirty, _coursesDirty, _planDirty, _builderDirty;
        private static readonly string[] DayNames = { "周一", "周二", "周三", "周四", "周五", "周六", "周日" };
        private static readonly string[] Patterns = { "全部", "单周", "双周" };
        internal bool DataChanged { get; private set; }
        internal DateTime InitialDate { get; set; }

        internal WorkspaceEditorForm(PlannerStore store, FocusTimerEngine focus, string rainmeterSkinsRoot)
        {
            if (store == null) throw new ArgumentNullException("store");
            if (focus == null) throw new ArgumentNullException("focus");
            _store = store; _focus = focus; _skinsRoot = rainmeterSkinsRoot; InitialDate = BeijingToday();
            using (Graphics graphics = Graphics.FromHwnd(IntPtr.Zero)) _scale = Math.Max(1f, graphics.DpiX / 96f);
            _uiFont = DesktopStyle.Ui(9.5f, FontStyle.Regular);
            _headingFont = DesktopStyle.Ui(11f, FontStyle.Bold);
            Font = _uiFont; Text = AppIdentity.Name + " · 专注与日程"; Name = "WorkspaceEditor";
            BackColor = DesktopStyle.Background; ForeColor = DesktopStyle.Ink;
            AutoScaleMode = AutoScaleMode.None; StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = true; MinimizeBox = false; ShowInTaskbar = false;
            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            int availableWidth = Math.Max(320, area.Width - S(40)), availableHeight = Math.Max(280, area.Height - S(70));
            ClientSize = new Size(Math.Min(S(1000), availableWidth), Math.Min(S(660), availableHeight));
            MinimumSize = new Size(Math.Min(S(680), availableWidth), Math.Min(S(390), availableHeight));

            TableLayoutPanel layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill; layout.Padding = new Padding(S(14)); layout.ColumnCount = 1; layout.RowCount = 3;
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Controls.Add(layout);
            _tabs = new TabControl(); _tabs.Dock = DockStyle.Fill; _tabs.Name = "WorkspaceTabs";
            layout.Controls.Add(_tabs, 0, 0);

            TabPage plan = NewTab("番茄计划"); plan.AutoScroll = true;
            TableLayoutPanel planLayout = new TableLayoutPanel();
            planLayout.Dock = DockStyle.Top; planLayout.AutoSize = true; planLayout.ColumnCount = 2; planLayout.Padding = new Padding(S(14));
            planLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); planLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            plan.Controls.Add(planLayout);
            _planName = new TextBox(); _planName.Name = "FocusNameBox"; _planName.Dock = DockStyle.Fill; _planName.MaxLength = 120;
            _sequence = new TextBox(); _sequence.Name = "FocusSequenceBox"; _sequence.Dock = DockStyle.Fill; _sequence.MaxLength = 2000;
            _sequence.ReadOnly = true; _sequence.TabStop = false;
            _totalMinutes = MinutesBox("FocusTotalMinutes", 1, 1440, 60);
            _workMinutes = MinutesBox("FocusWorkMinutes", 1, 180, 25);
            _breakMinutes = MinutesBox("FocusBreakMinutes", 0, 180, 5);
            AddField(planLayout, 0, "计划名称", _planName);
            AddField(planLayout, 1, "总计划（分钟）", _totalMinutes);
            AddField(planLayout, 2, "每段专注（分钟）", _workMinutes);
            AddField(planLayout, 3, "每次休息（分钟）", _breakMinutes);
            FlowLayoutPanel builderActions = Actions();
            builderActions.Controls.Add(Button("生成分段", "GenerateFocusPlanButton", delegate { GenerateBuilderSequence(true); }, false));
            _advancedSequence = new CheckBox(); _advancedSequence.Text = "高级自定义分段"; _advancedSequence.Name = "AdvancedSequenceCheckBox";
            _advancedSequence.AutoSize = true; _advancedSequence.Margin = new Padding(S(12), S(10), S(4), S(4));
            _advancedSequence.CheckedChanged += delegate { _sequence.ReadOnly = !_advancedSequence.Checked; _sequence.TabStop = _advancedSequence.Checked; };
            builderActions.Controls.Add(_advancedSequence); planLayout.Controls.Add(builderActions, 0, 4); planLayout.SetColumnSpan(builderActions, 2);
            AddField(planLayout, 5, "分段预览", _sequence);
            Label help = Note("总计划包含专注和休息。选择分钟数后点“生成分段”，也可直接点保存自动生成；休息填 0 表示不插入休息。\n最多24小时、100段，每段最多180分钟；最后一段会按剩余时间缩短。保存会从第一段重新开始，进行中的计划会先询问。", S(80));
            planLayout.Controls.Add(help, 0, 6); planLayout.SetColumnSpan(help, 2);
            _sequencePreview = Note("", S(84)); _sequencePreview.Name = "FocusPlanPreview";
            planLayout.Controls.Add(_sequencePreview, 0, 7); planLayout.SetColumnSpan(_sequencePreview, 2);
            FlowLayoutPanel planActions = Actions();
            Button savePlan = Button("保存计划", "SaveFocusPlanButton", delegate { SavePlan(); }, true);
            planActions.Controls.Add(savePlan);
            planActions.Controls.Add(Button("读取 Rainmeter 计划", "ReadRainmeterFocusButton", delegate { ReadLegacyPlan(); }, false));
            planLayout.Controls.Add(planActions, 0, 8); planLayout.SetColumnSpan(planActions, 2);
            _planName.TextChanged += delegate { if (!_loading) _planDirty = true; };
            _sequence.TextChanged += delegate { if (!_loading) { _planDirty = true; SyncBuilderFromSequence(); } UpdatePlanPreview(); };
            EventHandler builderChanged = delegate { if (!_loading) { _builderDirty = true; _planDirty = true; UpdatePlanPreview(); } };
            _totalMinutes.ValueChanged += builderChanged; _workMinutes.ValueChanged += builderChanged; _breakMinutes.ValueChanged += builderChanged;

            TabPage eventsPage = NewTab("重要事项");
            _events = NewEventsGrid(false); _events.Name = "WorkspaceEventsGrid";
            TableLayoutPanel eventsLayout = GridLayout(eventsPage, _events,
                "双击单元格即可编辑。日期用 yyyy-MM-dd；事项按北京时间的日历日期保存。");
            FlowLayoutPanel eventActions = Actions();
            eventActions.Controls.Add(Button("添加事项", "AddEventButton", delegate { AddEventRow(_events, new PlannerEvent { Date = InitialDate.Date }); _eventsDirty = true; FocusLastRow(_events, "Title"); }, false));
            eventActions.Controls.Add(Button("删除所选", "DeleteEventButton", delegate { DeleteRows(_events, true); }, false));
            eventActions.Controls.Add(Button("保存事项", "SaveEventsButton", delegate { SaveEvents(); }, true));
            eventsLayout.Controls.Add(eventActions, 0, 2);

            TabPage coursesPage = NewTab("课程安排");
            _courses = NewCoursesGrid(false); _courses.Name = "WorkspaceCoursesGrid";
            TableLayoutPanel coursesLayout = GridLayout(coursesPage, _courses,
                "学期起始日请填第一周的周一。时间用 HH:mm，结束可填 24:00；周次 1—60。较窄窗口可横向滚动。");
            FlowLayoutPanel courseActions = Actions();
            courseActions.Controls.Add(Button("添加课程", "AddCourseButton", delegate {
                DateTime today = InitialDate.Date;
                AddCourseRow(_courses, new PlannerCourse { Day = today.DayOfWeek, StartTime = TimeSpan.FromHours(8), EndTime = TimeSpan.FromHours(9), SemesterStart = today.AddDays(-(((int)today.DayOfWeek + 6) % 7)), FirstWeek = 1, LastWeek = 18 });
                _coursesDirty = true; FocusLastRow(_courses, "Title");
            }, false));
            courseActions.Controls.Add(Button("删除所选", "DeleteCourseButton", delegate { DeleteRows(_courses, false); }, false));
            courseActions.Controls.Add(Button("选择文件夹", "ChooseCourseFolderButton", delegate { ChooseCourseFolder(); }, false));
            courseActions.Controls.Add(Button("保存课程", "SaveCoursesButton", delegate { SaveCourses(); }, true));
            coursesLayout.Controls.Add(courseActions, 0, 2);
            WatchGrid(_events, true); WatchGrid(_courses, false);

            _status = Note("修改只保存在本机。", S(40)); _status.Name = "WorkspaceStatus"; _status.AutoSize = true;
            layout.Controls.Add(_status, 0, 1);
            FlowLayoutPanel bottom = Actions(); bottom.FlowDirection = FlowDirection.RightToLeft;
            Button close = Button("关闭", "CloseWorkspaceButton", delegate { Close(); }, false);
            bottom.Controls.Add(close);
            bottom.Controls.Add(Button("备份与恢复", "OpenBackupButton", delegate{_tabs.SelectedIndex=3;}, false));
            layout.Controls.Add(bottom, 0, 2);

            TabPage backup=NewTab("备份与恢复");
            backup.AutoScroll=true;
            var box=new TableLayoutPanel { Dock=DockStyle.Top,AutoSize=true,ColumnCount=1,Padding=new Padding(S(14)) };
            box.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));backup.Controls.Add(box);
            _backupInfo=Note("",S(42));_backupInfo.Name="BackupSummary";_backupInfo.Font=_headingFont;
            _backupInfo.ForeColor=DesktopStyle.Ink;box.Controls.Add(_backupInfo);
            box.Controls.Add(Note("与手机版交换 XML 日程。包括已保存的课程、事项和备注，省略关联文件夹与专注进度。\n合并前会预览，重复项与冲突项保留本机记录。请妥善保管导出的文件。",S(62)));
            FlowLayoutPanel exchange=Actions();
            exchange.Controls.Add(Button("导出日程 XML…","ExportXmlButton",delegate{Transfer(false,true);},true));
            exchange.Controls.Add(Button("导入日程 XML…","ImportXmlButton",delegate{Transfer(false,false);},false));
            box.Controls.Add(exchange);
            box.Controls.Add(Note("在本机恢复上一版",S(32)));
            box.Controls.Add(Note("每次替换日程时保留前一次保存的内容。恢复会替换全部事项与课程，请先核对。",S(43)));
            var restoreActions=Actions();
            _restore=Button("预览上一版…","RestorePlannerButton",delegate{Transfer(true,false);},false);
            restoreActions.Controls.Add(_restore);
            restoreActions.Controls.Add(Button("从 Rainmeter 导入…","ImportRainmeterButton",delegate{ImportPreview();},false));
            box.Controls.Add(restoreActions);
            _tabs.SelectedIndexChanged+=delegate{if(_tabs.SelectedIndex==3)UpdateBackupInfo();};
            UpdateBackupInfo();
            CancelButton = close;
            LoadData();
            _loading = true; _planName.Text = _focus.PlanName; _sequence.Text = _focus.Sequence; _loading = false; SyncBuilderFromSequence(); UpdatePlanPreview();
            if (!string.IsNullOrEmpty(_store.Warning) || !string.IsNullOrEmpty(_focus.Warning))
                SetStatus((_store.Warning + " " + _focus.Warning).Trim(), true);
        }

        private void UpdateBackupInfo()
        {
            _restore.Enabled=_store.HasPrevious;
            _backupInfo.Text=(_store.Warning.Length>0?"本机日程读取受限":"已保存  "+_store.Events.Count+" 条事项  ·  "+_store.Courses.Count+" 条课程")+
                (_restore.Enabled?"    ·    可恢复上一版":"    ·    暂无上一版");
        }
        private bool ReadyForTransfer()
        {
            return _events.EndEdit() && _courses.EndEdit() && !_eventsDirty && !_coursesDirty;
        }
        private void Transfer(bool restore,bool export)
        {
            try
            {
                if(!ReadyForTransfer()){SetStatus("请先在事项和课程页保存修改，再进行备份或恢复。",true);return;}
                const string filter="时序日程 XML (*.xml)|*.xml";
                if(export)
                {
                    using(var save=new SaveFileDialog{Title="导出到新文件",Filter=filter,DefaultExt="xml",RestoreDirectory=true,
                        FileName="Shixu-"+DateTime.Now.ToString("yyyyMMdd-HHmmss",CultureInfo.InvariantCulture)+".xml"})
                    {
                        if(save.ShowDialog(this)!=DialogResult.OK)return;
                        if(File.Exists(save.FileName)){SetStatus("请使用新文件名，已有文件已保留。",true);return;}
                        _store.ExportXml(save.FileName);
                        SetStatus("日程已导出，文件不包含课程文件夹路径。",false);
                    }
                    return;
                }
                PlannerStore.Preview preview;
                if(restore)preview=_store.PreviewPrevious();
                else using(var open=new OpenFileDialog{Title="选择时序日程",Filter=filter,RestoreDirectory=true})
                {
                    if(open.ShowDialog(this)!=DialogResult.OK)return;
                    preview=_store.PreviewFile(open.FileName);
                }
                using(Form dialog=TransferPreview(preview))
                    if(dialog.ShowDialog(this)==DialogResult.OK)
                    {
                        DataChanged=true;LoadData();UpdateBackupInfo();
                        SetStatus(restore?"已恢复上一版日程。":"已合并 "+preview.Count+" 条记录，本机原有记录已保留。",false);
                    }
            }
            catch(Exception error){ShowError(this,error.Message);}
        }
        private Form TransferPreview(PlannerStore.Preview preview)
        {
            var dialog=new Form{Text=preview.Restore?"核对上一版日程":"核对 XML 日程",Name="PlannerTransferPreview",
                Font=_uiFont,BackColor=DesktopStyle.Background,StartPosition=FormStartPosition.CenterParent,
                ShowInTaskbar=false,MinimizeBox=false,AutoScaleMode=AutoScaleMode.None};
            Rectangle area=Screen.FromControl(this).WorkingArea;
            dialog.Size=new Size(Math.Min(area.Width-S(16),S(940)),Math.Min(area.Height-S(16),S(570)));
            dialog.MinimumSize=new Size(Math.Min(dialog.Width,S(540)),Math.Min(dialog.Height,S(395)));
            var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Padding=new Padding(S(14))};
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute,S(90)));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            string message=preview.Restore?"确认后将替换全部课程和事项。\n请核对下方备份内容。":
                "新增 "+preview.Count+" 条   ·   重复 "+preview.Duplicate+" 条   ·   冲突 "+preview.Conflict+" 条\n冲突保留本机记录。已忽略 "+preview.IgnoredFolders+" 个外部文件夹路径。";
            layout.Controls.Add(Note(message,S(74)),0,0);
            var tabs=new TabControl{Dock=DockStyle.Fill};
            var events=NewEventsGrid(true);var courses=NewCoursesGrid(true);
            foreach(var item in preview.Events)AddEventRow(events,item);
            foreach(var item in preview.Courses)AddCourseRow(courses,item);
            var eventsTab=new TabPage("事项（"+preview.Events.Count+"）");eventsTab.Controls.Add(events);
            var coursesTab=new TabPage("课程（"+preview.Courses.Count+"）");coursesTab.Controls.Add(courses);
            tabs.TabPages.Add(eventsTab);tabs.TabPages.Add(coursesTab);
            if(preview.Events.Count==0)tabs.SelectedIndex=1;
            layout.Controls.Add(tabs,0,1);
            var actions=Actions();actions.FlowDirection=FlowDirection.RightToLeft;
            Button cancel=Button("取消","CancelTransfer",delegate{dialog.DialogResult=DialogResult.Cancel;},false);
            Button confirm=Button(preview.Restore?"恢复并替换":"确认合并","ConfirmTransfer",delegate{
                try{_store.ConfirmTransfer(preview);dialog.DialogResult=DialogResult.OK;}
                catch(Exception e){ShowError(dialog,e.Message);}
            },true);
            confirm.Enabled=preview.Restore || preview.Count!=0;
            actions.Controls.Add(cancel);actions.Controls.Add(confirm);dialog.CancelButton=cancel;
            layout.Controls.Add(actions,0,2);dialog.Controls.Add(layout);
            dialog.Shown+=delegate{DesktopStyle.ApplyWindowCorners(dialog);};
            return dialog;
        }
        internal void SelectPlannerTab()
        {
            _tabs.SelectedIndex = 1;
            foreach (DataGridViewRow row in _events.Rows) {
                DateTime date;
                if (!TryCalendarDate(Cell(row, "Date"), out date) || date != InitialDate.Date) continue;
                _events.ClearSelection(); row.Selected = true; _events.CurrentCell = row.Cells["Title"];
                if (_events.IsHandleCreated && _events.Visible && row.Visible && _events.DisplayedRowCount(false) > 0)
                    _events.FirstDisplayedScrollingRowIndex = row.Index;
                break;
            }
        }
        internal void SelectCoursesTab() { _tabs.SelectedIndex = 2; }
        internal void SelectCourse(string id)
        {
            SelectCoursesTab();
            foreach(DataGridViewRow row in _courses.Rows)
            {
                var course=row.Tag as PlannerCourse;
                if(course==null || course.Id!=id)continue;
                _courses.ClearSelection();row.Selected=true;
                _courses.CurrentCell=row.Cells["Title"];
                if(_courses.IsHandleCreated && _courses.Visible)_courses.FirstDisplayedScrollingRowIndex=row.Index;
                return;
            }
        }
        internal void BeginTask()
        {
            SelectPlannerTab();
            AddEventRow(_events,new PlannerEvent{Date=InitialDate.Date});
            _eventsDirty=true;
            Shown+=delegate{FocusLastRow(_events,"Title");};
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys keyData)
        {
            if(keyData==(Keys.Control|Keys.S))
            {
                if(_tabs.SelectedIndex==0)SavePlan();
                else if(_tabs.SelectedIndex==1)SaveEvents();
                else if(_tabs.SelectedIndex==2)SaveCourses();
                else Transfer(false,true);
                return true;
            }
            return base.ProcessCmdKey(ref msg,keyData);
        }
        private int S(int value) { return (int)Math.Round(value * _scale); }
        private TabPage NewTab(string title)
        {
            TabPage page = new TabPage(title); page.BackColor = DesktopStyle.Surface; page.Padding = new Padding(S(8));
            _tabs.TabPages.Add(page); return page;
        }
        private Label Note(string text, int height)
        {
            Label label = new Label(); label.Text = text; label.Dock = DockStyle.Fill; label.Height = height;
            label.AutoSize = false; label.Margin = new Padding(S(4), S(8), S(4), S(8));
            label.ForeColor = DesktopStyle.Muted; label.TextAlign = ContentAlignment.MiddleLeft; return label;
        }
        private void AddField(TableLayoutPanel panel, int row, string title, Control input)
        {
            Label label = new Label(); label.Text = title; label.AutoSize = true; label.Anchor = AnchorStyles.Left;
            label.Font = _headingFont;
            label.Margin = new Padding(0, S(10), S(16), S(10));
            input.Margin = new Padding(0, S(6), 0, S(6));
            panel.Controls.Add(label, 0, row); panel.Controls.Add(input, 1, row);
        }
        private FlowLayoutPanel Actions()
        {
            FlowLayoutPanel panel = new FlowLayoutPanel(); panel.Dock = DockStyle.Fill; panel.AutoSize = true;
            panel.WrapContents = true; panel.Margin = new Padding(0, S(8), 0, 0); return panel;
        }
        private NumericUpDown MinutesBox(string name, int minimum, int maximum, int value)
        {
            NumericUpDown input = new NumericUpDown(); input.Name = name; input.Minimum = minimum; input.Maximum = maximum;
            input.Value = value; input.DecimalPlaces = 0; input.Width = S(150); input.Anchor = AnchorStyles.Left; return input;
        }
        private Button Button(string text, string name, EventHandler action, bool primary)
        {
            SoftButton button = new SoftButton(); button.Text = text; button.Name = name; button.AutoSize = true;
            button.MinimumSize = new Size(S(96), S(34)); button.Padding = new Padding(S(12), S(4), S(12), S(4));
            button.Margin = new Padding(S(4)); button.BackColor = primary ? DesktopStyle.Accent : DesktopStyle.Surface;
            button.ForeColor = primary ? Color.White : DesktopStyle.Accent; button.FlatAppearance.BorderColor = DesktopStyle.Border;
            button.Click += action; return button;
        }
        private TableLayoutPanel GridLayout(TabPage page, DataGridView grid, string hint)
        {
            TableLayoutPanel panel = new TableLayoutPanel(); panel.Dock = DockStyle.Fill; panel.ColumnCount = 1; panel.RowCount = 3;
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, S(52))); panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            panel.Controls.Add(Note(hint, S(48)), 0, 0); panel.Controls.Add(grid, 0, 1); page.Controls.Add(panel); return panel;
        }
        private DataGridView NewGrid(bool readOnly)
        {
            DataGridView grid = new DataGridView(); grid.Dock = DockStyle.Fill; grid.ReadOnly = readOnly;
            grid.AllowUserToAddRows = false; grid.AllowUserToDeleteRows = false; grid.AllowUserToOrderColumns = true;
            grid.AutoGenerateColumns = false; grid.BackgroundColor = DesktopStyle.Surface; grid.BorderStyle = BorderStyle.FixedSingle;
            grid.RowHeadersVisible = false; grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect; grid.MultiSelect = true;
            grid.EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2; grid.RowTemplate.Height = S(28);
            grid.ColumnHeadersHeight = S(34); grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            grid.EnableHeadersVisualStyles = false; grid.ColumnHeadersDefaultCellStyle.BackColor = DesktopStyle.Background;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = DesktopStyle.Ink; grid.GridColor = DesktopStyle.Border;
            grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(218, 238, 230); grid.DefaultCellStyle.SelectionForeColor = DesktopStyle.Ink;
            grid.DataError += delegate(object sender, DataGridViewDataErrorEventArgs e) {
                e.ThrowException = false; e.Cancel = true; SetStatus("该单元格的值无法接受，请检查下拉选项或输入格式。", true);
            };
            grid.CurrentCellDirtyStateChanged += delegate { if (grid.IsCurrentCellDirty && grid.CurrentCell is DataGridViewCheckBoxCell) grid.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            return grid;
        }
        private void TextColumn(DataGridView grid, string name, string title, int width, int maxLength, bool fill)
        {
            DataGridViewTextBoxColumn column = new DataGridViewTextBoxColumn(); column.Name = name; column.HeaderText = title;
            column.Width = S(width); column.MinimumWidth = S(Math.Min(width, 80)); column.MaxInputLength = maxLength;
            if (fill) column.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            grid.Columns.Add(column);
        }
        private void ComboColumn(DataGridView grid, string name, string title, int width, string[] options)
        {
            DataGridViewComboBoxColumn column = new DataGridViewComboBoxColumn(); column.Name = name; column.HeaderText = title;
            column.Width = S(width); column.Items.AddRange(options); column.FlatStyle = FlatStyle.Flat; grid.Columns.Add(column);
        }
        private DataGridView NewEventsGrid(bool readOnly)
        {
            DataGridView grid = NewGrid(readOnly);
            TextColumn(grid, "Date", "日期", 120, 30, false);
            TextColumn(grid, "RelativeDate", "距今", 110, 30, false); grid.Columns["RelativeDate"].ReadOnly = true;
            TextColumn(grid, "Title", "事项", 230, 300, false);
            ComboColumn(grid, "Priority", "优先级", 90, new[] { "普通", "重要" });
            DataGridViewCheckBoxColumn completed = new DataGridViewCheckBoxColumn(); completed.Name = "Completed"; completed.HeaderText = "完成"; completed.Width = S(65); grid.Columns.Add(completed);
            TextColumn(grid, "Notes", "备注", 200, 4000, true);
            grid.CellValueChanged += delegate(object sender, DataGridViewCellEventArgs e) {
                if (e.RowIndex >= 0 && e.RowIndex < grid.Rows.Count && e.ColumnIndex == grid.Columns["Date"].Index)
                    grid.Rows[e.RowIndex].Cells["RelativeDate"].Value = RelativeDate(Cell(grid.Rows[e.RowIndex], "Date"));
            };
            return grid;
        }
        private DataGridView NewCoursesGrid(bool readOnly)
        {
            DataGridView grid = NewGrid(readOnly);
            TextColumn(grid, "Title", "课程", 160, 300, false); ComboColumn(grid, "Day", "星期", 90, DayNames);
            TextColumn(grid, "StartTime", "开始", 90, 8, false); TextColumn(grid, "EndTime", "结束", 90, 8, false);
            TextColumn(grid, "SemesterStart", "第一周周一", 120, 30, false);
            TextColumn(grid, "FirstWeek", "起始周", 75, 3, false); TextColumn(grid, "LastWeek", "结束周", 75, 3, false);
            ComboColumn(grid, "WeekPattern", "单双周", 90, Patterns);
            TextColumn(grid, "Location", "地点", 140, 1000, false); TextColumn(grid, "Folder", "关联文件夹", 220, 4000, true); return grid;
        }
        private void WatchGrid(DataGridView grid, bool events)
        {
            grid.CellValueChanged += delegate { if (!_loading) { if (events) _eventsDirty = true; else _coursesDirty = true; } };
        }
        private static string FormatTime(TimeSpan time)
        {
            return ((int)time.TotalHours).ToString("00", CultureInfo.InvariantCulture) + ":" + time.Minutes.ToString("00", CultureInfo.InvariantCulture);
        }
        private static DateTime BeijingToday() { return TimeMath.At(ZoneCatalog.China, DateTimeOffset.UtcNow).Local.Date; }
        private void AddEventRow(DataGridView grid, PlannerEvent item)
        {
            string date = item.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            int index = grid.Rows.Add(date, RelativeDate(date), item.Title ?? "", item.IsHighPriority ? "重要" : "普通", item.Completed, item.Notes ?? "");
            grid.Rows[index].Tag = item;
        }
        private void AddCourseRow(DataGridView grid, PlannerCourse item)
        {
            int dayIndex = ((int)item.Day + 6) % 7;
            int index = grid.Rows.Add(item.Title ?? "", DayNames[dayIndex], FormatTime(item.StartTime), FormatTime(item.EndTime), item.SemesterStart.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), item.FirstWeek, item.LastWeek, Patterns[Math.Max(0, Math.Min(2, item.WeekPattern))], item.Location ?? "", item.Folder ?? "");
            grid.Rows[index].Tag = item;
        }
        private void LoadData()
        {
            _loading = true;
            try {
                _events.Rows.Clear(); _courses.Rows.Clear();
                foreach (PlannerEvent item in _store.Events) AddEventRow(_events, item);
                foreach (PlannerCourse item in _store.Courses) AddCourseRow(_courses, item);
                _eventsDirty = _coursesDirty = false;
            }
            finally { _loading = false; }
        }
        private void FocusLastRow(DataGridView grid, string column)
        {
            if (grid.Rows.Count == 0) return;
            grid.ClearSelection(); DataGridViewRow row = grid.Rows[grid.Rows.Count - 1]; row.Selected = true;
            grid.CurrentCell = row.Cells[column]; grid.BeginEdit(true);
        }
        private void DeleteRows(DataGridView grid, bool events)
        {
            if (grid.SelectedRows.Count == 0) { SetStatus("请先选择要删除的行。", true); return; }
            if (MessageBox.Show(this, "删除所选的 " + grid.SelectedRows.Count + " 行？点击保存后才会写入本地文件。", "删除所选", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            List<DataGridViewRow> rows = new List<DataGridViewRow>(); foreach (DataGridViewRow row in grid.SelectedRows) rows.Add(row);
            foreach (DataGridViewRow row in rows) grid.Rows.Remove(row);
            if (events) _eventsDirty = true; else _coursesDirty = true;
        }
        private static string Cell(DataGridViewRow row, string name) { return Convert.ToString(row.Cells[name].Value, CultureInfo.InvariantCulture).Trim(); }
        private static bool TryCalendarDate(string value, out DateTime result)
        {
            if (!DateTime.TryParseExact(value, new[] { "yyyy-MM-dd", "yyyy-M-d", "yyyy/M/d" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out result) || result.Year < 1900 || result.Year > 2100) return false;
            result = DateTime.SpecifyKind(result.Date, DateTimeKind.Unspecified); return true;
        }
        private static string RelativeDate(string value)
        {
            DateTime date; if (!TryCalendarDate(value, out date)) return "待校验";
            int days = (date - BeijingToday()).Days;
            return days == 0 ? "今天" : days > 0 ? "还有" + days.ToString(CultureInfo.InvariantCulture) + "天" : "已过" + (-days).ToString(CultureInfo.InvariantCulture) + "天";
        }
        private static DateTime ReadDate(string value, string description)
        {
            DateTime result;
            if (!TryCalendarDate(value, out result))
                throw new ArgumentException(description + "请填写 1900—2100 年的日期，例如 2026-10-29。");
            return DateTime.SpecifyKind(result.Date, DateTimeKind.Unspecified);
        }
        private static TimeSpan ReadTime(string value, string description, bool end)
        {
            string[] parts = value.Split(':'); int hour, minute;
            if (parts.Length != 2 || !int.TryParse(parts[0], out hour) || !int.TryParse(parts[1], out minute) || hour < 0 || hour > (end ? 24 : 23) || minute < 0 || minute > 59 || (hour == 24 && minute != 0))
                throw new ArgumentException(description + "请填写 HH:mm，例如 08:30" + (end ? "，结束可填 24:00。" : "。"));
            return TimeSpan.FromMinutes(hour * 60 + minute);
        }
        private static string Title(DataGridViewRow row, int number)
        {
            string title = Cell(row, "Title"); if (title.Length == 0 || title.Length > 300) throw new ArgumentException("第 " + number + " 行：名称必须填写，最多 300 个字。"); return title;
        }
        private IList<PlannerEvent> ReadEvents(DataGridView grid)
        {
            if (!grid.EndEdit()) throw new ArgumentException("请先完成事项单元格的编辑。");
            List<PlannerEvent> result = new List<PlannerEvent>();
            foreach (DataGridViewRow row in grid.Rows) {
                int number = row.Index + 1; PlannerEvent original = row.Tag as PlannerEvent;
                string notes = Cell(row, "Notes"); if (notes.Length > 4000) throw new ArgumentException("第 " + number + " 行：备注最多 4000 个字。");
                result.Add(new PlannerEvent { Id = original == null ? null : original.Id, Date = ReadDate(Cell(row, "Date"), "第 " + number + " 行日期："), Title = Title(row, number), IsHighPriority = Cell(row, "Priority") == "重要", Completed = row.Cells["Completed"].Value != null && Convert.ToBoolean(row.Cells["Completed"].Value, CultureInfo.InvariantCulture), Notes = notes });
            }
            return result;
        }
        private IList<PlannerCourse> ReadCourses(DataGridView grid)
        {
            if (!grid.EndEdit()) throw new ArgumentException("请先完成课程单元格的编辑。");
            List<PlannerCourse> result = new List<PlannerCourse>();
            foreach (DataGridViewRow row in grid.Rows) {
                int number = row.Index + 1; string prefix = "第 " + number + " 行："; PlannerCourse original = row.Tag as PlannerCourse;
                int day = Array.IndexOf(DayNames, Cell(row, "Day")), pattern = Array.IndexOf(Patterns, Cell(row, "WeekPattern")), first, last;
                if (day < 0 || pattern < 0) throw new ArgumentException(prefix + "请选择星期和单双周。");
                if (!int.TryParse(Cell(row, "FirstWeek"), out first) || !int.TryParse(Cell(row, "LastWeek"), out last) || first < 1 || last > 60 || first > last) throw new ArgumentException(prefix + "周次需为 1—60 的整数，且起始周不能晚于结束周。");
                DateTime semester = ReadDate(Cell(row, "SemesterStart"), prefix + "第一周周一：");
                if (semester.DayOfWeek != DayOfWeek.Monday && (original==null || string.IsNullOrEmpty(original.Id) || original.SemesterStart!=semester))
                    throw new ArgumentException(prefix + "学期起始日必须是第一周的周一。");
                TimeSpan start = ReadTime(Cell(row, "StartTime"), prefix + "开始时间：", false), end = ReadTime(Cell(row, "EndTime"), prefix + "结束时间：", true);
                if (end <= start) throw new ArgumentException(prefix + "结束时间必须晚于开始时间；跨夜课程请拆成两条。");
                result.Add(new PlannerCourse { Id = original == null ? null : original.Id, Title = Title(row, number), Day = (DayOfWeek)((day + 1) % 7), StartTime = start, EndTime = end, SemesterStart = semester, FirstWeek = first, LastWeek = last, WeekPattern = pattern, Location = Cell(row, "Location"), Folder = Cell(row, "Folder") });
            }
            return result;
        }
        private bool SaveEvents()
        {
            try { _store.ReplaceData(ReadEvents(_events), _store.Courses); DataChanged = true; _eventsDirty = false; ReloadEventsOnly(); SetStatus("事项已保存在本机。", false); return true; }
            catch (Exception error) { ShowError(this, "事项未保存，输入仍保留。\n" + error.Message); return false; }
        }
        private bool SaveCourses()
        {
            try { _store.ReplaceData(_store.Events, ReadCourses(_courses)); DataChanged = true; _coursesDirty = false; ReloadCoursesOnly(); SetStatus("课程已保存在本机。", false); return true; }
            catch (Exception error) { ShowError(this, "课程未保存，输入仍保留。\n" + error.Message); return false; }
        }
        private void ReloadEventsOnly()
        {
            _loading = true; try { _events.Rows.Clear(); foreach (PlannerEvent item in _store.Events) AddEventRow(_events, item); } finally { _loading = false; }
        }
        private void ReloadCoursesOnly()
        {
            _loading = true; try { _courses.Rows.Clear(); foreach (PlannerCourse item in _store.Courses) AddCourseRow(_courses, item); } finally { _loading = false; }
        }
        private bool SavePlan()
        {
            if (_builderDirty && !GenerateBuilderSequence(true)) return false;
            string error; string sequence = _sequence.Text.Trim(), name = _planName.Text.Trim();
            if (name.Length == 0) { ShowError(this, "请填写计划名称。"); return false; }
            if (!FocusTimerEngine.ValidateSequence(sequence, out error)) { ShowError(this, "分段序列有误：" + error); return false; }
            if (name == _focus.PlanName && sequence == _focus.Sequence && string.IsNullOrEmpty(_focus.Warning)) { _planDirty = false; SetStatus("计划未变化。", false); return true; }
            if ((_focus.Status == FocusStatus.Running || _focus.Status == FocusStatus.Paused) && MessageBox.Show(this, "当前还有正在进行的专注计划。保存新计划会清除本轮进度，回到第一段。继续吗？", "更换专注计划", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return false;
            try {
                _focus.Configure(name, sequence); _loading = true;
                try { _planName.Text = _focus.PlanName; _sequence.Text = _focus.Sequence; } finally { _loading = false; }
                _planDirty = false; DataChanged = true; UpdatePlanPreview(); SetStatus("计划已保存，可回到桌面卡片开始。", false); return true;
            }
            catch (Exception saveError) { ShowError(this, "计划未保存，输入仍保留。\n" + saveError.Message); return false; }
        }
        private void UpdatePlanPreview()
        {
            if (_sequencePreview == null) return;
            string error, sequence = _sequence.Text.Trim();
            if (_builderDirty && !TryBuildSequence((int)_totalMinutes.Value, (int)_workMinutes.Value, (int)_breakMinutes.Value, out sequence, out error)) {
                _sequencePreview.Text = "快捷设置提示：" + error + " 原分段仍保留。"; return;
            }
            if (!FocusTimerEngine.ValidateSequence(sequence, out error)) { _sequencePreview.Text = "分段提示：" + error; return; }
            int work = 0, rest = 0, count = 0;
            List<string> description = new List<string>();
            foreach (string segment in sequence.Split(',')) {
                string token = segment.Trim().ToUpperInvariant(); int minutes;
                if (token.Length > 1 && int.TryParse(token.Substring(1), out minutes)) {
                    if (token[0] == 'W') work += minutes; else rest += minutes;
                    if (count < 6) description.Add((token[0] == 'W' ? "专注" : "休息") + minutes + "分"); count++;
                }
            }
            _sequencePreview.Text = (_builderDirty ? "待生成，保存时自动应用：" : "当前计划：") + "共 " + count + " 段 · 总计 " + (work + rest) + " 分钟（专注" + work + "／休息" + rest + "）。\n" + string.Join(" → ", description.ToArray()) + (count > 6 ? " …" : "");
        }
        internal static bool TryBuildSequence(int total, int work, int rest, out string sequence, out string error)
        {
            sequence = null; error = null;
            if (total < 1 || total > 1440) { error = "总计划须为1—1440分钟（最多24小时）。"; return false; }
            if (work < 1 || work > 180 || rest < 0 || rest > 180) { error = "每段专注须为1—180分钟，休息须为0—180分钟。"; return false; }
            List<string> stages = new List<string>(); int remaining = total; bool isWork = true;
            while (remaining > 0) {
                if (!isWork && rest == 0) { isWork = true; continue; }
                if (stages.Count >= 100) { error = "当前设置会超过100段，请加长每段时间或缩短总计划。"; return false; }
                int minutes = Math.Min(remaining, isWork ? work : rest);
                stages.Add((isWork ? "W" : "B") + minutes.ToString(CultureInfo.InvariantCulture));
                remaining -= minutes; isWork = !isWork;
            }
            sequence = string.Join(",", stages.ToArray()); return true;
        }
        private void SyncBuilderFromSequence()
        {
            string error; if (!FocusTimerEngine.ValidateSequence(_sequence.Text.Trim(), out error)) return;
            int total = 0, work = 25, rest = 0; bool foundWork = false, foundRest = false;
            foreach (string segment in _sequence.Text.Split(',')) {
                string token = segment.Trim().ToUpperInvariant(); int minutes = int.Parse(token.Substring(1), CultureInfo.InvariantCulture); total += minutes;
                if (token[0] == 'W' && !foundWork) { work = minutes; foundWork = true; }
                if (token[0] == 'B' && !foundRest) { rest = minutes; foundRest = true; }
            }
            bool loading = _loading; _loading = true;
            try { _totalMinutes.Value = total; _workMinutes.Value = work; _breakMinutes.Value = rest; _builderDirty = false; }
            finally { _loading = loading; }
        }
        private bool GenerateBuilderSequence(bool showErrors)
        {
            string sequence, error;
            if (!TryBuildSequence((int)_totalMinutes.Value, (int)_workMinutes.Value, (int)_breakMinutes.Value, out sequence, out error)) {
                if (showErrors) ShowError(this, error + "\n原分段和已保存计划未改变。");
                UpdatePlanPreview(); return false;
            }
            bool loading = _loading; _loading = true;
            try { _sequence.Text = sequence; } finally { _loading = loading; }
            _builderDirty = false; _planDirty = true; UpdatePlanPreview(); return true;
        }
        private void ChooseCourseFolder()
        {
            if (_courses.CurrentRow == null) { SetStatus("请先选择一条课程。", true); return; }
            using (FolderBrowserDialog dialog = new FolderBrowserDialog()) {
                dialog.Description = "选择这条课程关联的文件夹"; dialog.ShowNewFolderButton = false;
                string old = Cell(_courses.CurrentRow, "Folder"); if (Directory.Exists(old)) dialog.SelectedPath = old;
                if (dialog.ShowDialog(this) == DialogResult.OK) { _courses.CurrentRow.Cells["Folder"].Value = dialog.SelectedPath; _coursesDirty = true; }
            }
        }
        private void ReadLegacyPlan()
        {
            try {
                string root = FindSkinsRoot(); if (root == null) return;
                string file = Path.Combine(root, "FocusTimer", "@Resources", "plan.inc");
                if (!File.Exists(file)) file = Path.Combine(root, "FocusTimer", "@Resources", "plan.ini");
                if (!File.Exists(file)) { ShowError(this, "未找到 FocusTimer 的 plan.inc 或 plan.ini。"); return; }
                string text; try { text = File.ReadAllText(file, new UTF8Encoding(false, true)); } catch (DecoderFallbackException) { text = File.ReadAllText(file, Encoding.GetEncoding(936)); }
                string name = null, sequence = null;
                foreach (string raw in text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)) {
                    string line = raw.Trim(); int equals = line.IndexOf('='); if (equals < 0) continue;
                    string key = line.Substring(0, equals).Trim(), value = line.Substring(equals + 1).Trim();
                    if (key.Equals("PlanName", StringComparison.OrdinalIgnoreCase)) name = value;
                    if (key.Equals("PlanSequence", StringComparison.OrdinalIgnoreCase)) sequence = value;
                }
                string error;
                if (string.IsNullOrEmpty(sequence) || !FocusTimerEngine.ValidateSequence(sequence, out error)) { ShowError(this, "旧计划中没有可用的 W25,B5 分段序列，请在本页重新填写。"); return; }
                if (_planDirty && MessageBox.Show(this, "用旧计划替换本页尚未保存的名称和序列？当前正在运行的计时不会在此时改变。", "读取旧计划", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
                _planName.Text = string.IsNullOrWhiteSpace(name) ? "Rainmeter 专注计划" : name; _sequence.Text = sequence;
                _planDirty = true; SetStatus("旧计划已载入输入框，请核对后点击“保存计划”。", false);
            }
            catch (Exception error) { ShowError(this, "读取旧计划失败：" + error.Message); }
        }
        private string FindSkinsRoot()
        {
            if (!string.IsNullOrWhiteSpace(_skinsRoot) && Directory.Exists(_skinsRoot)) return _skinsRoot;
            using (FolderBrowserDialog dialog = new FolderBrowserDialog()) {
                dialog.Description = "选择 Rainmeter 的 Skins 根目录"; dialog.ShowNewFolderButton = false;
                if (dialog.ShowDialog(this) == DialogResult.OK) return dialog.SelectedPath;
            }
            return null;
        }
        private static string EventKey(PlannerEvent item) { return item.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "|" + (item.Title ?? "").Trim() + "|" + item.IsHighPriority; }
        private static string CourseKey(PlannerCourse item) { return (item.Title ?? "").Trim() + "|" + item.Day + "|" + item.StartTime + "|" + item.EndTime + "|" + item.SemesterStart.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "|" + item.FirstWeek + "|" + item.LastWeek + "|" + item.WeekPattern; }
        private void ImportPreview()
        {
            try {
                string root = FindSkinsRoot(); if (root == null) return;
                IList<PlannerEvent> existingEvents = ReadEvents(_events); IList<PlannerCourse> existingCourses = ReadCourses(_courses);
                PlannerImportResult<PlannerEvent> eventResult = RainmeterImporter.ReadEvents(Path.Combine(root, "MajorEvents", "@Resources", "events.tsv"));
                PlannerImportResult<PlannerCourse> courseResult = RainmeterImporter.ReadCourses(Path.Combine(root, "schedule", "Schedule.ini"));
                List<string> warnings = new List<string>(); warnings.AddRange(eventResult.Warnings); warnings.AddRange(courseResult.Warnings);
                HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal), eventKeys = new HashSet<string>(StringComparer.Ordinal), courseKeys = new HashSet<string>(StringComparer.Ordinal);
                foreach (PlannerEvent item in existingEvents) { if (!string.IsNullOrEmpty(item.Id)) ids.Add(item.Id); eventKeys.Add(EventKey(item)); }
                foreach (PlannerCourse item in existingCourses) { if (!string.IsNullOrEmpty(item.Id)) ids.Add(item.Id); courseKeys.Add(CourseKey(item)); }
                List<PlannerEvent> newEvents = new List<PlannerEvent>(); List<PlannerCourse> newCourses = new List<PlannerCourse>(); int duplicates = 0;
                foreach (PlannerEvent item in eventResult.Items) {
                    if ((!string.IsNullOrEmpty(item.Id) && ids.Contains(item.Id)) || !eventKeys.Add(EventKey(item))) { duplicates++; continue; }
                    if (!string.IsNullOrEmpty(item.Id)) ids.Add(item.Id); newEvents.Add(item);
                }
                foreach (PlannerCourse item in courseResult.Items) {
                    if ((!string.IsNullOrEmpty(item.Id) && ids.Contains(item.Id)) || !courseKeys.Add(CourseKey(item))) { duplicates++; continue; }
                    if (!string.IsNullOrEmpty(item.Id)) ids.Add(item.Id); newCourses.Add(item);
                }
                if (newEvents.Count + newCourses.Count == 0) { MessageBox.Show(this, "没有新的可导入记录；已跳过 " + duplicates + " 条重复项。\n" + string.Join("\n", warnings.ToArray()), "Rainmeter 导入预览", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
                ShowImportPreview(existingEvents, existingCourses, newEvents, newCourses, warnings, duplicates);
            }
            catch (Exception error) { ShowError(this, "未导入任何数据。请检查当前表格及来源文件。\n" + error.Message); }
        }
        private void ShowImportPreview(IList<PlannerEvent> existingEvents, IList<PlannerCourse> existingCourses, IList<PlannerEvent> newEvents, IList<PlannerCourse> newCourses, IList<string> warnings, int duplicates)
        {
            using (Form preview = new Form()) {
                preview.Text = "Rainmeter · 核对后合并导入"; preview.Name = "RainmeterImportPreview"; preview.Font = _uiFont; preview.BackColor = DesktopStyle.Background;
                preview.StartPosition = FormStartPosition.CenterParent; preview.ShowInTaskbar = false; preview.MinimizeBox = false;
                Rectangle area = Screen.FromControl(this).WorkingArea; preview.ClientSize = new Size(Math.Min(Width, area.Width - S(30)), Math.Min(Height, area.Height - S(60)));
                TableLayoutPanel layout = new TableLayoutPanel(); layout.Dock = DockStyle.Fill; layout.Padding = new Padding(S(12)); layout.ColumnCount = 1; layout.RowCount = 3;
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); layout.RowStyles.Add(new RowStyle(SizeType.Absolute, S(126))); layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); layout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); preview.Controls.Add(layout);
                TextBox summary = new TextBox(); summary.Multiline = true; summary.ReadOnly = true; summary.ScrollBars = ScrollBars.Vertical; summary.Dock = DockStyle.Fill; summary.BackColor = DesktopStyle.Surface;
                summary.Text = "将新增 " + newEvents.Count + " 条事项、" + newCourses.Count + " 条课程，已跳过 " + duplicates + " 条重复项。\r\n请先核对下表，可直接编辑。课程的学期第一周、周次和单双周尤其需要确认。\r\n" + ((_eventsDirty || _coursesDirty) ? "当前编辑器尚未保存的事项/课程修改也将一并保存。\r\n" : "") + string.Join("\r\n", new List<string>(warnings).ToArray()); layout.Controls.Add(summary, 0, 0);
                TabControl tabs = new TabControl(); tabs.Dock = DockStyle.Fill; layout.Controls.Add(tabs, 0, 1);
                DataGridView eventGrid = NewEventsGrid(false), courseGrid = NewCoursesGrid(false);
                foreach (PlannerEvent item in newEvents) AddEventRow(eventGrid, item); foreach (PlannerCourse item in newCourses) AddCourseRow(courseGrid, item);
                TabPage eventsTab = new TabPage("事项候选（" + newEvents.Count + "）"); eventsTab.Controls.Add(eventGrid); tabs.TabPages.Add(eventsTab);
                TabPage courseTab = new TabPage("课程候选（" + newCourses.Count + "）"); courseTab.Controls.Add(courseGrid); tabs.TabPages.Add(courseTab);
                FlowLayoutPanel actions = Actions(); actions.FlowDirection = FlowDirection.RightToLeft; layout.Controls.Add(actions, 0, 2);
                Button cancel = Button("取消", "CancelImportButton", delegate { preview.Close(); }, false); actions.Controls.Add(cancel); preview.CancelButton = cancel;
                Button confirm = null;
                confirm = Button("确认合并导入", "ConfirmImportButton", delegate {
                    confirm.Enabled = false;
                    try {
                        List<PlannerEvent> mergedEvents = new List<PlannerEvent>(existingEvents); mergedEvents.AddRange(ReadEvents(eventGrid));
                        List<PlannerCourse> mergedCourses = new List<PlannerCourse>(existingCourses); mergedCourses.AddRange(ReadCourses(courseGrid));
                        _store.ReplaceData(mergedEvents, mergedCourses); DataChanged = true; LoadData();
                        UpdateBackupInfo(); SetStatus("已合并导入，原 Rainmeter 文件未修改。", false); preview.DialogResult = DialogResult.OK; preview.Close();
                    }
                    catch (Exception error) { ShowError(preview, "合并未保存，请修正后重试；输入仍保留。\n" + error.Message); }
                    finally { if (!confirm.IsDisposed) confirm.Enabled = true; }
                }, true);
                actions.Controls.Add(confirm); preview.ShowDialog(this);
            }
        }
        private void SetStatus(string text, bool error)
        {
            if (_status == null) return; _status.Text = text; _status.ForeColor = error ? Color.FromArgb(153, 66, 32) : DesktopStyle.Muted;
        }
        private void ShowError(IWin32Window owner, string text) { SetStatus(text.Replace("\n", " "), true); MessageBox.Show(owner, text, "请检查", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e); DesktopStyle.ApplyWindowCorners(this);
            Rectangle area = Screen.FromControl(this).WorkingArea;
            if (Width > area.Width || Height > area.Height) Size = new Size(Math.Min(Width, area.Width), Math.Min(Height, area.Height));
            Location = new Point(Math.Max(area.Left, Math.Min(Left, area.Right - Width)), Math.Max(area.Top, Math.Min(Top, area.Bottom - Height)));
        }
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _events.EndEdit(); _courses.EndEdit();
            if ((_eventsDirty || _coursesDirty || _planDirty) && e.CloseReason == CloseReason.UserClosing && MessageBox.Show(this, "还有未保存的更改。放弃这些更改并关闭？", "尚未保存", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) e.Cancel = true;
            base.OnFormClosing(e);
        }
        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing); if (disposing) { _uiFont.Dispose(); _headingFont.Dispose(); }
        }
    }
}
