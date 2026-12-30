using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace TriTime
{
    /// <summary>The primary local workspace. One MiniClockForm owns shared planner/focus state.</summary>
    public sealed class DashboardForm : Form
    {
        private readonly float _scale;
        private readonly Font _body,_muted,_heading,_dateFont,_clockFont,_focusFont;
        private readonly MiniClockForm _widget;
        private readonly Timer _uiTimer;
        private readonly Label _dateTitle,_dateHint,_daySummary,_notice,_focusTime,_focusSummary,_taskEmpty;
        private readonly Label[] _worldTimes=new Label[3],_worldMeta=new Label[3],_worldCities=new Label[3],_worldRegions=new Label[3];
        private readonly SoftButton _focusAction;
        private readonly MonthCalendar _month;
        private readonly FlowLayoutPanel _tasks;
        private readonly Panel _timelineScroll;
        private readonly DayTimelineControl _timeline;
        private readonly Panel _workspacePage,_converterHost;
        private readonly SoftButton _workspaceTab,_converterTab;
        private readonly CheckBox _startupToggle;
        private readonly ToolTip _startupTip=new ToolTip();
        private readonly bool _allowStartupChanges;
        private bool _syncingStartup;
        private MainForm _converter;
        private ZoneDefinition _localZone;
        private DateTime _selectedDate,_lastToday;
        private long _revision=-1;
        private bool _syncingCalendar,_closing,_disposed,_converterPageActive,_layingOutConverter;
        private IList<PlannerAgendaItem> _agenda=new List<PlannerAgendaItem>();
        internal MiniClockForm Widget {get{return _widget;}}
        internal DateTime SelectedDate {get{return _selectedDate;}}
        internal DayTimelineControl Timeline {get{return _timeline;}}
        internal IList<PlannerAgendaItem> SelectedAgenda {get{return _agenda;}}
        internal bool UiClockActive {get{return _uiTimer!=null && _uiTimer.Enabled;}}
        internal bool ConverterPageActive {get{return _converterPageActive;}}
        internal MainForm EmbeddedConverter {get{return _converter;}}
        internal int UntimedItemCount {get{return _agenda.Count(x=>!x.StartTime.HasValue);}}
        public DashboardForm():this(true){}
        internal DashboardForm(bool usePreferences)
        {
            _allowStartupChanges=usePreferences;
            using(Graphics graphics=Graphics.FromHwnd(IntPtr.Zero))_scale=Math.Max(1f,Math.Min(3f,graphics.DpiX/96f));
            _body=DesktopStyle.Ui(9.5f,FontStyle.Regular);_muted=DesktopStyle.Ui(8.5f,FontStyle.Regular);
            _heading=DesktopStyle.Ui(11f,FontStyle.Bold);_dateFont=DesktopStyle.Ui(23f,FontStyle.Bold);
            _clockFont=DesktopStyle.Numbers(21,true);_focusFont=DesktopStyle.Numbers(29,true);
            AutoScaleMode=AutoScaleMode.None;Font=_body;BackColor=DesktopStyle.Background;ForeColor=DesktopStyle.Ink;
            Name="ShixuDashboard";Text=AppIdentity.MainTitle;StartPosition=FormStartPosition.CenterScreen;
            AccessibleName="时序 每日工作台";AccessibleDescription="以北京时间查看月历、一日时间条、日期事项、专注计时与三地时间。";
            ClientSize=new Size(S(1180),S(796));MinimumSize=new Size(S(960),S(640));
            _widget=new MiniClockForm(usePreferences);
            _widget.ExpandRequested+=delegate{SelectDate(_widget.Calendar.SelectedDate);ShowDashboard();};
            _widget.RevealRequested+=delegate{EnterMiniMode();};
            _widget.ExitRequested+=delegate{Close();};
            _widget.AgendaRequested+=delegate{SelectDate(_widget.Calendar.SelectedDate);ShowDashboard();};
            _lastToday=BeijingNow().Date;_selectedDate=_lastToday;
            TableLayoutPanel root=new TableLayoutPanel();root.Dock=DockStyle.Fill;root.Padding=new Padding(S(22),S(16),S(22),S(15));root.ColumnCount=1;root.RowCount=4;
            root.RowStyles.Add(new RowStyle(SizeType.Absolute,S(64)));root.RowStyles.Add(new RowStyle(SizeType.Absolute,S(97)));
            root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,S(25)));Controls.Add(root);

            TableLayoutPanel header=new TableLayoutPanel();header.Dock=DockStyle.Fill;header.ColumnCount=2;header.RowCount=1;
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            FlowLayoutPanel identity=new FlowLayoutPanel();identity.FlowDirection=FlowDirection.LeftToRight;identity.WrapContents=false;identity.Dock=DockStyle.Fill;identity.Margin=Padding.Empty;
            Label brand=TextLabel(AppIdentity.Name,_heading);brand.ForeColor=DesktopStyle.Accent;brand.Size=new Size(S(62),S(43));brand.TextAlign=ContentAlignment.MiddleLeft;brand.Visible=false;identity.Controls.Add(brand);
            _dateTitle=TextLabel("",_dateFont);_dateTitle.Name="DashboardDateTitle";_dateTitle.Size=new Size(S(310),S(44));identity.Controls.Add(_dateTitle);
            _dateHint=TextLabel("",_muted);_dateHint.Size=new Size(S(205),S(43));_dateHint.TextAlign=ContentAlignment.MiddleLeft;identity.Controls.Add(_dateHint);
            header.Controls.Add(identity,0,0);
            FlowLayoutPanel commands=Buttons();commands.AutoSize=true;commands.WrapContents=false;
            commands.Controls.Add(Command("上一日","DashboardPreviousDay",delegate{SelectDate(_selectedDate.AddDays(-1));},false,63));
            commands.Controls.Add(Command("今天","DashboardToday",delegate{SelectDate(BeijingNow().Date);},false,57));
            commands.Controls.Add(Command("下一日","DashboardNextDay",delegate{SelectDate(_selectedDate.AddDays(1));},false,63));
            commands.Controls.Add(Command("编辑日程","DashboardEdit",delegate{EditWorkspace(true);},false,89));
            header.Controls.Add(commands,1,0);root.Controls.Add(header,0,0);

            TableLayoutPanel clocks=new TableLayoutPanel();clocks.Dock=DockStyle.Fill;clocks.ColumnCount=3;clocks.RowCount=1;clocks.RowStyles.Add(new RowStyle(SizeType.Percent,100));clocks.Margin=new Padding(0,0,0,S(12));
            for(int i=0;i<3;i++)
            {
                clocks.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100f/3));RoundedPanel card=Card();card.Dock=DockStyle.Fill;card.Padding=new Padding(S(14),S(9),S(12),S(7));card.Margin=new Padding(i==0?0:S(6),0,i==2?0:S(6),0);
                int slot=i;
                var inside=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=2,Margin=Padding.Empty};
                inside.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,54));
                inside.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,46));
                inside.RowStyles.Add(new RowStyle(SizeType.Absolute,S(23)));
                inside.RowStyles.Add(new RowStyle(SizeType.Percent,100));
                _worldCities[i]=TextLabel("",_heading);
                _worldCities[i].Name="DashboardCity"+i;
                _worldCities[i].Dock=DockStyle.Fill;
                _worldCities[i].ForeColor=Color.FromArgb(ZoneCatalog.Accent(i));
                _worldRegions[i]=TextLabel("",_muted);
                _worldRegions[i].Dock=DockStyle.Fill;
                _worldRegions[i].TextAlign=ContentAlignment.MiddleRight;
                _worldRegions[i].ForeColor=DesktopStyle.Muted;
                _worldTimes[i]=TextLabel("",_clockFont);
                _worldTimes[i].Name="DashboardClock"+i;
                _worldTimes[i].Dock=DockStyle.Fill;
                _worldMeta[i]=TextLabel("",_muted);
                _worldMeta[i].Dock=DockStyle.Fill;
                _worldMeta[i].TextAlign=ContentAlignment.MiddleRight;
                _worldMeta[i].ForeColor=DesktopStyle.Muted;
                inside.Controls.Add(_worldCities[i],0,0);
                inside.Controls.Add(_worldRegions[i],1,0);
                inside.Controls.Add(_worldTimes[i],0,1);
                inside.Controls.Add(_worldMeta[i],1,1);
                card.Controls.Add(inside);
                clocks.Controls.Add(card,i,0);
                foreach(Control target in new Control[]{card,inside,_worldCities[i],_worldTimes[i],_worldRegions[i],_worldMeta[i]})
                {
                    target.Cursor=Cursors.Hand;
                    target.Click+=delegate{EditCities(slot);};
                }
            }
            root.Controls.Add(clocks,0,1);

            TableLayoutPanel body=new TableLayoutPanel();body.Dock=DockStyle.Fill;body.ColumnCount=2;body.RowCount=1;body.Margin=Padding.Empty;
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,S(310)));root.Controls.Add(body,0,2);
            RoundedPanel timelineCard=Card();timelineCard.Dock=DockStyle.Fill;timelineCard.Margin=new Padding(0,0,S(12),0);timelineCard.Padding=new Padding(S(14));body.Controls.Add(timelineCard,0,0);
            TableLayoutPanel timelineLayout=new TableLayoutPanel();timelineLayout.Dock=DockStyle.Fill;timelineLayout.ColumnCount=1;timelineLayout.RowCount=3;
            timelineLayout.RowStyles.Add(new RowStyle(SizeType.Absolute,S(36)));timelineLayout.RowStyles.Add(new RowStyle(SizeType.Absolute,S(24)));timelineLayout.RowStyles.Add(new RowStyle(SizeType.Percent,100));timelineCard.Controls.Add(timelineLayout);
            TableLayoutPanel timelineHeader=new TableLayoutPanel();timelineHeader.Dock=DockStyle.Fill;timelineHeader.Margin=Padding.Empty;timelineHeader.ColumnCount=2;timelineHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));timelineHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            Label timelineTitle=TextLabel("一日时间条",_heading);timelineTitle.Dock=DockStyle.Fill;timelineHeader.Controls.Add(timelineTitle,0,0);
            timelineHeader.Controls.Add(Command("定位时段","DashboardLocateTime",delegate{LocateTimeline();},false,88),1,0);timelineLayout.Controls.Add(timelineHeader,0,0);
            _daySummary=TextLabel("",_muted);_daySummary.ForeColor=DesktopStyle.Muted;_daySummary.Dock=DockStyle.Fill;timelineLayout.Controls.Add(_daySummary,0,1);
            _timelineScroll=new Panel();_timelineScroll.Name="DashboardTimelineScroll";_timelineScroll.AutoScroll=true;_timelineScroll.Dock=DockStyle.Fill;_timelineScroll.BackColor=Color.White;
            _timeline=new DayTimelineControl(_scale);_timeline.ItemActivated+=delegate(object sender,TimelineItemEventArgs e){EditAgendaItem(e.Item.Id);};_timelineScroll.Controls.Add(_timeline);
            _timelineScroll.Scroll+=delegate{if(_timeline.ItemCount==0)_timeline.Invalidate();};
            _timelineScroll.ClientSizeChanged+=delegate{
                FitTimeline();
                if(_timelineScroll.IsHandleCreated && _timelineScroll.HorizontalScroll.Visible)
                    _timelineScroll.BeginInvoke(new MethodInvoker(delegate{
                        if(!_closing && !_timelineScroll.IsDisposed){FitTimeline();_timelineScroll.PerformLayout();}
                    }));
            };timelineLayout.Controls.Add(_timelineScroll,0,2);

            Panel rightScroll=new Panel();rightScroll.Name="DashboardRightScroll";rightScroll.Dock=DockStyle.Fill;rightScroll.AutoScroll=true;rightScroll.Margin=Padding.Empty;body.Controls.Add(rightScroll,1,0);
            TableLayoutPanel right=new TableLayoutPanel();right.Dock=DockStyle.Top;right.AutoSize=true;right.AutoSizeMode=AutoSizeMode.GrowAndShrink;right.ColumnCount=1;right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));right.RowCount=3;right.Margin=Padding.Empty;
            right.RowStyles.Add(new RowStyle(SizeType.Absolute,S(196)));right.RowStyles.Add(new RowStyle(SizeType.Absolute,S(170)));right.RowStyles.Add(new RowStyle(SizeType.Absolute,S(141)));rightScroll.Controls.Add(right);
            RoundedPanel calendarCard=Card();calendarCard.Dock=DockStyle.Fill;calendarCard.Margin=new Padding(0,0,0,S(10));calendarCard.Padding=new Padding(S(12),S(8),S(12),S(6));
            Label calendarTitle=TextLabel("月历 · 北京时间",_heading);calendarTitle.Dock=DockStyle.Top;calendarTitle.Height=S(24);calendarCard.Controls.Add(calendarTitle);
            _month=new MonthCalendar();_month.Name="DashboardMonthCalendar";_month.MaxSelectionCount=1;_month.FirstDayOfWeek=Day.Monday;_month.ShowToday=false;
            _month.MinDate=new DateTime(1900,1,1);_month.MaxDate=new DateTime(2100,12,31);_month.TodayDate=_lastToday;_month.SetDate(_selectedDate);
            _month.Location=new Point(S(12),S(34));_month.DateChanged+=delegate(object sender,DateRangeEventArgs args){if(!_syncingCalendar)SelectDate(args.Start);};
            calendarCard.Controls.Add(_month);_month.BringToFront();right.Controls.Add(calendarCard,0,0);
            right.RowStyles[0].Height=Math.Max(_month.Height,_month.SingleMonthSize.Height)+S(58);
            Action fitMonth=delegate{
                _month.Left=Math.Max(S(8),(calendarCard.ClientSize.Width-_month.Width)/2);
                int height=Math.Max(_month.Height,_month.SingleMonthSize.Height)+S(58);
                if(Math.Abs(right.RowStyles[0].Height-height)>1)right.RowStyles[0].Height=height;
            };
            calendarCard.SizeChanged+=delegate{fitMonth();};
            _month.SizeChanged+=delegate{fitMonth();};
            _month.HandleCreated+=delegate{fitMonth();};

            RoundedPanel focusCard=Card();focusCard.Dock=DockStyle.Fill;focusCard.Margin=new Padding(0,0,0,S(10));focusCard.Padding=new Padding(S(13),S(9),S(13),S(9));right.Controls.Add(focusCard,0,1);
            TableLayoutPanel focusLayout=new TableLayoutPanel();focusLayout.Dock=DockStyle.Fill;focusLayout.ColumnCount=1;focusLayout.RowCount=4;
            focusLayout.RowStyles.Add(new RowStyle(SizeType.Absolute,S(23)));focusLayout.RowStyles.Add(new RowStyle(SizeType.Absolute,S(49)));focusLayout.RowStyles.Add(new RowStyle(SizeType.Absolute,S(30)));focusLayout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            Label focusTitle=TextLabel("番茄专注",_heading);focusTitle.Dock=DockStyle.Fill;focusLayout.Controls.Add(focusTitle,0,0);
            _focusTime=TextLabel("",_focusFont);_focusTime.Name="DashboardFocusTime";_focusTime.Dock=DockStyle.Fill;focusLayout.Controls.Add(_focusTime,0,1);
            _focusSummary=TextLabel("",_muted);_focusSummary.Name="DashboardFocusSummary";_focusSummary.ForeColor=DesktopStyle.Muted;_focusSummary.Dock=DockStyle.Fill;focusLayout.Controls.Add(_focusSummary,0,2);
            FlowLayoutPanel focusButtons=Buttons();focusButtons.WrapContents=false;
            _focusAction=Command("开始","DashboardFocusToggle",delegate{_widget.ToggleFocus();RefreshNow(DateTimeOffset.UtcNow);},true,69);
            focusButtons.Controls.Add(_focusAction);focusButtons.Controls.Add(Command("重置","DashboardFocusReset",delegate{_widget.ResetFocus(this);RefreshNow(DateTimeOffset.UtcNow);},false,58));
            focusButtons.Controls.Add(Command("计划设置","DashboardFocusSettings",delegate{EditWorkspace(false);},false,88));focusLayout.Controls.Add(focusButtons,0,3);focusCard.Controls.Add(focusLayout);

            RoundedPanel taskCard=Card();taskCard.Dock=DockStyle.Fill;taskCard.Margin=Padding.Empty;taskCard.Padding=new Padding(S(12),S(9),S(12),S(8));right.Controls.Add(taskCard,0,2);
            TableLayoutPanel taskLayout=new TableLayoutPanel();taskLayout.Dock=DockStyle.Fill;taskLayout.ColumnCount=1;taskLayout.RowCount=2;taskLayout.RowStyles.Add(new RowStyle(SizeType.Absolute,S(36)));taskLayout.RowStyles.Add(new RowStyle(SizeType.Percent,100));taskCard.Controls.Add(taskLayout);
            TableLayoutPanel taskHeader=new TableLayoutPanel();taskHeader.Dock=DockStyle.Fill;taskHeader.Margin=Padding.Empty;taskHeader.ColumnCount=2;taskHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));taskHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            Label tasksTitle=TextLabel("待办与备忘",_heading);tasksTitle.Dock=DockStyle.Fill;taskHeader.Controls.Add(tasksTitle,0,0);taskHeader.Controls.Add(Command("添加","DashboardAddTask",delegate{EditAgendaItem(null);},false,53),1,0);taskLayout.Controls.Add(taskHeader,0,0);
            _tasks=new FlowLayoutPanel();_tasks.Name="DashboardUntimedList";_tasks.Dock=DockStyle.Fill;_tasks.FlowDirection=FlowDirection.TopDown;_tasks.WrapContents=false;_tasks.AutoScroll=true;_tasks.BackColor=Color.White;
            _tasks.SizeChanged+=delegate{foreach(Control row in _tasks.Controls)row.Width=Math.Max(S(130),_tasks.ClientSize.Width-SystemInformation.VerticalScrollBarWidth-S(4));};
            _taskEmpty=TextLabel("还没有待办，点击「添加」记录一件事。",_muted);_taskEmpty.AutoSize=false;_taskEmpty.Height=S(61);_taskEmpty.ForeColor=DesktopStyle.Muted;
            taskLayout.Controls.Add(_tasks,0,1);
            _notice=TextLabel("",_muted);_notice.Name="DashboardStatus";_notice.Dock=DockStyle.Fill;_notice.ForeColor=DesktopStyle.Muted;root.Controls.Add(_notice,0,3);
            // The application owns one top-level window. The legacy conversion form
            // is hosted as a child page, preserving all conversion controls/state.
            Controls.Remove(root);root.Padding=new Padding(S(22),S(6),S(22),S(15));
            TableLayoutPanel shell=new TableLayoutPanel();shell.Dock=DockStyle.Fill;shell.ColumnCount=1;shell.RowCount=2;shell.Margin=Padding.Empty;
            shell.RowStyles.Add(new RowStyle(SizeType.Absolute,S(52)));shell.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            TableLayoutPanel navigation=new TableLayoutPanel();navigation.Name="DashboardNavigation";navigation.Dock=DockStyle.Fill;navigation.Padding=new Padding(S(22),S(8),S(22),S(2));navigation.ColumnCount=3;
            navigation.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,S(92)));navigation.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));navigation.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            Label permanentBrand=TextLabel(AppIdentity.Name,_heading);permanentBrand.Name="DashboardBrand";permanentBrand.ForeColor=DesktopStyle.Accent;permanentBrand.Dock=DockStyle.Fill;navigation.Controls.Add(permanentBrand,0,0);
            FlowLayoutPanel pages=Buttons();pages.WrapContents=false;
            _workspaceTab=Command("工作台","DashboardWorkspaceTab",delegate{SelectWorkspacePage();},true,90);
            _converterTab=Command("时区换算","DashboardConverter",delegate{OpenConverter();},false,100);
            pages.Controls.Add(_workspaceTab);pages.Controls.Add(_converterTab);navigation.Controls.Add(pages,1,0);
            FlowLayoutPanel utilities=Buttons();utilities.WrapContents=false;
            _startupToggle=new CheckBox();_startupToggle.Name="DashboardStartupToggle";_startupToggle.Text="开机自启动";
            _startupToggle.AutoSize=true;_startupToggle.Font=_body;_startupToggle.ForeColor=DesktopStyle.Accent;
            _startupToggle.Margin=new Padding(S(5),S(9),S(12),0);_startupToggle.Enabled=_allowStartupChanges;
            _startupToggle.AccessibleName="开机自启动";_startupToggle.AccessibleDescription="登录 Windows 后自动显示本版本的桌面组件。";
            _startupToggle.CheckedChanged+=delegate
            {
                if(_syncingStartup || !_allowStartupChanges)return;
                try{StartupRegistration.SetEnabled(_startupToggle.Checked);RefreshStartupToggle();}
                catch(Exception error){RefreshStartupToggle();MessageBox.Show(this,"无法更改开机自启动：\r\n"+error.Message,AppIdentity.Name,MessageBoxButtons.OK,MessageBoxIcon.Warning);}
            };
            utilities.Controls.Add(Command("编辑城市","DashboardEditCities",delegate{EditCities(0);},false,92));
            utilities.Controls.Add(_startupToggle);utilities.Controls.Add(Command("小组件","DashboardWidget",delegate{EnterMiniMode();},true,80));
            navigation.Controls.Add(utilities,2,0);shell.Controls.Add(navigation,0,0);
            Panel pageHost=new Panel();pageHost.Name="DashboardPageHost";pageHost.Dock=DockStyle.Fill;pageHost.Margin=Padding.Empty;
            _workspacePage=new Panel();_workspacePage.Name="DashboardWorkspacePage";_workspacePage.Dock=DockStyle.Fill;_workspacePage.Controls.Add(root);
            _converterHost=new Panel();_converterHost.Name="DashboardConverterPage";_converterHost.Dock=DockStyle.Fill;_converterHost.AutoScroll=true;_converterHost.Visible=false;_converterHost.Padding=new Padding(S(10),0,S(10),S(4));
            _converterHost.SizeChanged+=delegate{LayoutEmbeddedConverter();};pageHost.Controls.Add(_converterHost);pageHost.Controls.Add(_workspacePage);shell.Controls.Add(pageHost,0,1);Controls.Add(shell);
            _uiTimer=new Timer();_uiTimer.Interval=1000;_uiTimer.Tick+=delegate{RefreshNow(DateTimeOffset.UtcNow);};
            ZoneCatalog.Changed+=CitiesChanged;
            CitiesChanged(null,EventArgs.Empty);
            RefreshStartupToggle();
        }
        private void EditCities(int index)
        {
            using(var dialog=new ClockCityDialog(index,_allowStartupChanges?RuntimeProfile.DataRoot:null))dialog.ShowDialog(this);
        }
        private void CitiesChanged(object sender,EventArgs args)
        {
            DateTimeOffset now=DateTimeOffset.UtcNow;
            RefreshCityLabels(ZoneCatalog.LocalSelection(now));
            RefreshNow(now);
        }
        private void RefreshCityLabels(ZoneDefinition localZone)
        {
            _localZone=localZone;
            for(int i=0;i<3;i++)
            {
                ZoneDefinition place=ZoneCatalog.All[i];
                _worldCities[i].Text=place.PlaceName;
                _worldCities[i].AccessibleName="编辑城市 "+(i+1)+"，"+place.FullName;
                string region=place.Region==place.PlaceName?"":place.Region;
                bool local=place==_localZone;
                _worldRegions[i].Text=region+(local?(region.Length==0?"本机":"  ·  本机"):"");
                string tip=place.FullName+"  ·  "+place.IanaId+"\n点击更换城市";
                _startupTip.SetToolTip(_worldCities[i],tip);
                _startupTip.SetToolTip(_worldTimes[i],tip);
            }
        }
        private void RefreshStartupToggle()
        {
            if(_startupToggle==null || _disposed)return;
            _syncingStartup=true;
            try
            {
                _startupToggle.Checked=_allowStartupChanges && StartupRegistration.IsEnabled;
                string description=_allowStartupChanges?StartupRegistration.StatusText:"测试窗口不更改启动项。";
                _startupTip.SetToolTip(_startupToggle,description+"\r\n登录 Windows 后直接显示桌面组件；移动 EXE 后请在新位置重新开启。");
            }
            catch(Exception error){_startupToggle.Checked=false;_startupTip.SetToolTip(_startupToggle,"无法读取开机自启动状态："+error.Message);}
            finally{_syncingStartup=false;}
        }
        private int S(float value){return (int)Math.Round(value*_scale);}
        private static DateTime BeijingNow(){return TimeMath.At(ZoneCatalog.China,DateTimeOffset.UtcNow).Wall;}
        private Label TextLabel(string text,Font font)
        {
            Label label=new Label();label.Text=text;label.Font=font;label.UseMnemonic=false;label.AutoSize=false;label.AutoEllipsis=true;label.ForeColor=DesktopStyle.Ink;label.BackColor=Color.Transparent;label.Margin=Padding.Empty;label.TextAlign=ContentAlignment.MiddleLeft;return label;
        }
        private RoundedPanel Card(){return new RoundedPanel{BackColor=Color.White,BorderColor=DesktopStyle.Border,CornerRadius=11};}
        private FlowLayoutPanel Buttons(){return new FlowLayoutPanel{AutoSize=true,Margin=Padding.Empty,Padding=Padding.Empty,FlowDirection=FlowDirection.LeftToRight};}
        private SoftButton Command(string text,string name,EventHandler action,bool primary,int width)
        {
            SoftButton button=new SoftButton();button.Text=text;button.Name=name;button.Font=_body;button.Size=new Size(S(width),S(31));button.Margin=new Padding(S(3),S(2),S(3),S(2));
            button.BackColor=primary?DesktopStyle.Accent:Color.White;button.ForeColor=primary?Color.White:DesktopStyle.Accent;
            button.FlatAppearance.BorderSize=primary?0:1;button.FlatAppearance.BorderColor=DesktopStyle.Border;button.Click+=action;button.UseMnemonic=false;return button;
        }
        internal void SelectDate(DateTime date)
        {
            date=date.Date;if(date<new DateTime(1900,1,1))date=new DateTime(1900,1,1);if(date>new DateTime(2100,12,31))date=new DateTime(2100,12,31);
            _selectedDate=date;_widget.Calendar.SelectDate(date);
            _syncingCalendar=true;try{if(_month.SelectionStart.Date!=date)_month.SetDate(date);}finally{_syncingCalendar=false;}
            RefreshAgenda();RefreshNow(DateTimeOffset.UtcNow);LocateTimeline();
        }
        internal void RefreshNow(DateTimeOffset instant)
        {
            if(_closing || IsDisposed)return;
            var local=ZoneCatalog.LocalSelection(instant);
            if(local!=_localZone)RefreshCityLabels(local);
            DateTime now=TimeMath.At(ZoneCatalog.China,instant).Wall;
            if(now.Date!=_lastToday)
            {
                DateTime previous=_lastToday;_lastToday=now.Date;_month.TodayDate=now.Date;
                if(_selectedDate==previous)
                {
                    _selectedDate=now.Date;_widget.Calendar.SelectDate(_selectedDate);
                    _syncingCalendar=true;try{_month.SetDate(_selectedDate);}finally{_syncingCalendar=false;}
                    RefreshAgenda();LocateTimeline();
                }
            }
            if(_revision!=_widget.Planner.Revision)RefreshAgenda();
            _dateTitle.Text=_selectedDate.ToString("M月d日",CultureInfo.InvariantCulture)+" "+TimeMath.WeekdayName(_selectedDate.DayOfWeek);
            for(int i=0;i<3;i++)
            {
                ZoneMoment moment=TimeMath.At(ZoneCatalog.All[i],instant);string time=moment.Wall.ToString("HH:mm:ss",CultureInfo.InvariantCulture);
                if(_worldTimes[i].Text!=time)_worldTimes[i].Text=time;
                int days=(moment.Wall.Date-now.Date).Days;
                string meta=moment.Wall.ToString("M月d日",CultureInfo.InvariantCulture)+" "+(days==-1?"昨天":days==1?"明天":TimeMath.WeekdayName(moment.Wall.DayOfWeek))+"\n"+TimeMath.FormatOffset(moment.Offset);
                if(_worldMeta[i].Text!=meta)_worldMeta[i].Text=meta;
            }
            FocusTimerEngine focus=_widget.FocusTimer;int seconds=Math.Max(0,(int)Math.Ceiling(focus.Remaining.TotalSeconds));
            _focusTime.Text=(seconds/60).ToString("00")+":"+(seconds%60).ToString("00");
            _focusSummary.Text=(focus.Status==FocusStatus.Completed?"本轮已完成":focus.CurrentLabel+" · 第 "+(focus.StageIndex+1)+"/"+focus.StageCount+" 段")+(focus.Status==FocusStatus.Running?" · 计时中":focus.Status==FocusStatus.Paused?" · 已暂停":"");
            _focusAction.Text=focus.Status==FocusStatus.Running?"暂停":focus.Status==FocusStatus.Paused?"继续":focus.Status==FocusStatus.Completed?"再来一轮":"开始";
            _timeline.UpdateNow(now);
            string warning=(ZoneCatalog.LoadWarning+" "+_widget.Planner.Warning+" "+focus.Warning).Trim();
            _notice.Text=warning.Length==0?(_allowStartupChanges?"所有安排按北京时间显示 · 数据仅保存在本机":"临时预览 · 日程按北京时间显示 · 退出后不保留本次修改"):warning;
            _notice.ForeColor=warning.Length==0?DesktopStyle.Muted:Color.FromArgb(153,92,33);
        }
        private void RefreshAgenda()
        {
            _agenda=_widget.Planner.AgendaForDate(_selectedDate);_revision=_widget.Planner.Revision;
            DateTime now=BeijingNow();_timeline.SetAgenda(_selectedDate,_agenda,now);
            _daySummary.Text="00:00—24:00 · 北京时间 · "+_agenda.Count(x=>x.StartTime.HasValue)+" 个时段，"+_agenda.Count(x=>!x.StartTime.HasValue)+" 条日期事项";
            var rules=_widget.Planner.Courses;
            string week="";PlannerCourse current=rules.Where(x=>x.SemesterStart<=_selectedDate).OrderByDescending(x=>x.SemesterStart).FirstOrDefault();
            if(current!=null){int value=(_selectedDate-current.SemesterStart).Days/7+1;int max=rules.Where(x=>x.SemesterStart==current.SemesterStart).Max(x=>x.LastWeek);if(value>=1 && value<=max)week=" · 第"+value+"周";}
            _dateHint.Text=_selectedDate.Year+"年 · 北京时间"+week;
            _tasks.SuspendLayout();
            try
            {
                foreach(Control old in _tasks.Controls.Cast<Control>().ToArray()){_tasks.Controls.Remove(old);if(!object.ReferenceEquals(old,_taskEmpty))old.Dispose();}
                foreach(PlannerAgendaItem item in _agenda.Where(x=>!x.StartTime.HasValue))
                {
                    PlannerAgendaItem captured=item;CheckBox task=new CheckBox();task.Name="DashboardTask_"+item.Id;task.UseMnemonic=false;task.AutoSize=false;task.Height=S(42);
                    task.Width=Math.Max(S(150),_tasks.ClientSize.Width-SystemInformation.VerticalScrollBarWidth-S(4));task.Font=_body;task.Text=item.Title+(item.IsHighPriority?" · 重要":"");task.Checked=item.Completed;task.ForeColor=item.Completed?DesktopStyle.Muted:DesktopStyle.Ink;
                    task.AccessibleName=(item.Completed?"撤回完成：":"标记完成：")+item.Title;task.CheckedChanged+=delegate
                    {
                        try{_widget.Planner.ToggleCompleted(captured.Id);_widget.RefreshWorkspace();RefreshAgenda();}
                        catch(Exception error){MessageBox.Show(this,error.Message,AppIdentity.Name,MessageBoxButtons.OK,MessageBoxIcon.Warning);RefreshAgenda();}
                    };
                    _tasks.Controls.Add(task);
                }
                if(_tasks.Controls.Count==0){_taskEmpty.Width=Math.Max(S(150),_tasks.ClientSize.Width-S(12));_tasks.Controls.Add(_taskEmpty);}
            }
            finally{_tasks.ResumeLayout();}
            DateTime first=new DateTime(_selectedDate.Year,_selectedDate.Month,1).AddDays(-7);
            var bold=_widget.Planner.MarkedDays(first,49);
            _month.BoldedDates=bold.ToArray();_month.UpdateBoldedDates();
        }
        private void FitTimeline()
        {
            if(_timelineScroll==null || _timeline==null || _timelineScroll.ClientSize.Width<=0)return;
            int width=Math.Max(S(120),_timelineScroll.ClientSize.Width-S(2));
            if(_timeline.Width!=width)
            {
                _timeline.Width=width;
                _timelineScroll.PerformLayout();
            }
        }
        private void LocateTimeline()
        {
            if(_timeline==null || _timelineScroll==null)return;
            DateTime now=BeijingNow();int nowMinute=now.Hour*60+now.Minute;
            bool ongoing=now.Date==_selectedDate && _agenda.Any(x=>x.StartTime.HasValue && x.EndTime.HasValue && x.StartTime.Value.TotalMinutes<=nowMinute && x.EndTime.Value.TotalMinutes>nowMinute);
            int minute=ongoing?Math.Max(0,nowMinute-120):_timeline.ItemCount>0?Math.Max(0,_timeline.FirstMinute-45):now.Date==_selectedDate?Math.Max(0,nowMinute-120):8*60;
            _timelineScroll.AutoScrollPosition=new Point(0,_timeline.ScrollPositionForMinute(minute));
        }
        internal void EditWorkspace(bool plannerTab)
        {
            _widget.Calendar.SelectDate(_selectedDate);_widget.OpenWorkspaceEditor(plannerTab,this);_revision=-1;RefreshNow(DateTimeOffset.UtcNow);
        }
        private void EditAgendaItem(string courseId)
        {
            _widget.Calendar.SelectDate(_selectedDate);
            using(WorkspaceEditorForm editor=new WorkspaceEditorForm(_widget.Planner,_widget.FocusTimer,RuntimeProfile.RainmeterSkinsRoot))
            {editor.InitialDate=_selectedDate;if(courseId==null)editor.BeginTask();else editor.SelectCourse(courseId);editor.ShowDialog(this);}
            _widget.RefreshWorkspace();_revision=-1;RefreshNow(DateTimeOffset.UtcNow);
        }
        internal void EnterMiniMode()
        {
            if(_closing || IsDisposed)return;if(_converter!=null && !_converter.IsDisposed)_converter.Hide();
            _widget.Calendar.SelectDate(_selectedDate);_widget.RefreshWorkspace();
            if(_widget.WindowState==FormWindowState.Minimized)_widget.WindowState=FormWindowState.Normal;
            _widget.Show();Hide();_widget.Activate();
        }
        internal void ShowDashboard()
        {
            if(_closing || IsDisposed)return;_widget.Hide();if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;
            SelectWorkspacePage();Show();RefreshNow(DateTimeOffset.UtcNow);Activate();
        }
        internal void SelectWorkspacePage()
        {
            _converterPageActive=false;if(_converter!=null && !_converter.IsDisposed)_converter.Hide();
            _converterHost.Visible=false;_workspacePage.Visible=true;_workspacePage.BringToFront();UpdatePageNavigation();UpdateUiActivity();RefreshNow(DateTimeOffset.UtcNow);
        }
        private void UpdatePageNavigation()
        {
            foreach(SoftButton button in new[]{_workspaceTab,_converterTab})
            {
                bool selected=object.ReferenceEquals(button,_converterPageActive?_converterTab:_workspaceTab);
                button.BackColor=selected?DesktopStyle.Accent:Color.White;button.ForeColor=selected?Color.White:DesktopStyle.Accent;button.FlatAppearance.BorderSize=selected?0:1;
            }
        }
        internal void OpenConverter()
        {
            if(_converter==null || _converter.IsDisposed)
            {
                _converter=new MainForm(_allowStartupChanges);_converter.UseWidgetPreferences=false;_converter.ExternalWidgetRequest=delegate{EnterMiniMode();};
                _converter.Text=AppIdentity.ConverterTitle;_converter.TopLevel=false;_converter.FormBorderStyle=FormBorderStyle.None;_converter.ShowInTaskbar=false;
                _converter.MinimumSize=Size.Empty;_converter.StartPosition=FormStartPosition.Manual;_converter.Dock=DockStyle.None;_converterHost.Controls.Add(_converter);_converter.UseEmbeddedLayout();
            }
            _converterPageActive=true;_workspacePage.Visible=false;_converterHost.Visible=true;_converterHost.BringToFront();LayoutEmbeddedConverter();
            _converter.Show();UpdatePageNavigation();UpdateUiActivity();_converter.Focus();
        }
        private void LayoutEmbeddedConverter()
        {
            if(_converter==null || _converter.IsDisposed || _layingOutConverter)return;_layingOutConverter=true;
            try
            {
                int width=Math.Max(S(910),_converterHost.ClientSize.Width-_converterHost.Padding.Horizontal);
                int height=Math.Max(S(240),_converterHost.ClientSize.Height-_converterHost.Padding.Vertical);
                _converterHost.AutoScrollMinSize=new Size(S(910)+_converterHost.Padding.Horizontal,0);
                _converter.Bounds=new Rectangle(_converterHost.Padding.Left+_converterHost.AutoScrollPosition.X,_converterHost.Padding.Top+_converterHost.AutoScrollPosition.Y,width,height);
            }
            finally{_layingOutConverter=false;}
        }
        protected override bool ProcessCmdKey(ref Message message,Keys keyData)
        {
            if(keyData==(Keys.Control|Keys.M)){EnterMiniMode();return true;}
            if(keyData==(Keys.Control|Keys.Shift|Keys.Z)){EditCities(0);return true;}
            if(keyData==(Keys.Control|Keys.E)){EditWorkspace(true);return true;}
            if(keyData==(Keys.Control|Keys.N)){EditAgendaItem(null);return true;}
            if(keyData==(Keys.Control|Keys.P)){_widget.ToggleFocus();RefreshNow(DateTimeOffset.UtcNow);return true;}
            if(keyData==(Keys.Alt|Keys.Left)){SelectDate(_selectedDate.AddDays(-1));return true;}
            if(keyData==(Keys.Alt|Keys.Right)){SelectDate(_selectedDate.AddDays(1));return true;}
            return base.ProcessCmdKey(ref message,keyData);
        }
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);DesktopStyle.ApplyWindowCorners(this);Rectangle area=Screen.FromControl(this).WorkingArea;
            MinimumSize=new Size(Math.Min(S(960),area.Width),Math.Min(S(640),area.Height));
            Size=new Size(Math.Min(Width,area.Width-S(16)),Math.Min(Height,area.Height-S(16)));
            Location=new Point(Math.Max(area.Left,Math.Min(Left,area.Right-Width)),Math.Max(area.Top,Math.Min(Top,area.Bottom-Height)));
            FitTimeline();LocateTimeline();UpdateUiActivity();
        }
        protected override void OnVisibleChanged(EventArgs e){base.OnVisibleChanged(e);UpdateUiActivity();}
        protected override void OnActivated(EventArgs e){base.OnActivated(e);RefreshStartupToggle();}
        protected override void OnSizeChanged(EventArgs e){base.OnSizeChanged(e);if(_dateHint!=null)_dateHint.Visible=ClientSize.Width>=S(1110);UpdateUiActivity();}
        private void UpdateUiActivity()
        {
            bool visible=!_closing && Visible && WindowState!=FormWindowState.Minimized;
            if(_uiTimer!=null)_uiTimer.Enabled=visible && !_converterPageActive;
            if(_converter!=null && !_converter.IsDisposed)_converter.SetHostUiActivity(visible && _converterPageActive);
        }
        protected override void OnFormClosing(FormClosingEventArgs e){_closing=true;if(_uiTimer!=null)_uiTimer.Stop();base.OnFormClosing(e);}
        protected override void WndProc(ref Message message)
        {
            if(message.Msg==0x001E)TimeZoneInfo.ClearCachedData(); // WM_TIMECHANGE, including system zone changes.
            if(message.Msg==0x0218 && _widget!=null){int power=message.WParam.ToInt32();if(power==4||power==6||power==7||power==18){_widget.SuspendFocus();if(Visible)RefreshNow(DateTimeOffset.UtcNow);}}
            base.WndProc(ref message);
        }
        protected override void Dispose(bool disposing)
        {
            bool release=disposing && !_disposed;
            if(release)
            {
                ZoneCatalog.Changed-=CitiesChanged;
                _disposed=true;_closing=true;if(_uiTimer!=null)_uiTimer.Dispose();
                if(_converter!=null)_converter.Dispose();if(_widget!=null)_widget.Dispose();
                if(_taskEmpty!=null)_taskEmpty.Dispose();
                _startupTip.Dispose();
            }
            base.Dispose(disposing);
            if(release)foreach(Font font in new[]{_body,_muted,_heading,_dateFont,_clockFont,_focusFont})if(font!=null)font.Dispose();
        }
    }
}
