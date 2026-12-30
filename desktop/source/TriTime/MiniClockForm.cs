using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Media;
using System.Windows.Forms;

namespace TriTime
{
    /// <summary>One layered clock/calendar card. The clock core remains shared with the full app.</summary>
    public sealed class MiniClockForm : Form
    {
        internal const int DefaultWidthPercent=80;
        private const int DefaultWidth=WidgetRenderer.LogicalWidth*DefaultWidthPercent/100;
        private readonly Timer _clockTimer;
        private readonly WidgetSurface _surface=new WidgetSurface();
        private readonly WidgetRenderer _renderer=new WidgetRenderer();
        private readonly ContextMenuStrip _actions;
        private readonly ToolStripMenuItem _pinMenu,_calendarMenu,_lightMenu,_darkMenu,_startupMenu;
        private readonly bool _usePreferences;
        private readonly float _uiScale;
        private readonly string _settingsPath;
        private ZoneMoment[] _moments=new ZoneMoment[3];
        private long _lastClockSecond=-1;
        private bool _allowClose,_dragging,_dragMoved,_ready,_resizing,_keyboardFocus,_userPosition;
        private Point _dragStart,_windowStart;
        private int _hover=-1;
        private int _focusPart;
        private Icon _applicationIcon;
        private AccessibleObject[] _accessibleChildren;
        private readonly NotifyIcon _tray;
        private readonly string _isolatedFocusFile;
        private readonly WorkspaceCardView _workspaceView=new WorkspaceCardView();
        private readonly ToolTip _agendaTip=new ToolTip();
        private int _agendaTooltipRow=-1;
        // Keep the requested size independent of the temporary work-area cap.
        // The manifest is system-DPI aware, so use the same WinForms coordinate
        // space as Screen.WorkingArea. Windows handles per-monitor presentation.
        private int _preferredWidth;
        internal int PreferredLogicalWidth {get{return (int)Math.Round(_preferredWidth/_uiScale);}}
        private bool _nativeMoving,_manualSizing;
        private Rectangle _lastArea;
        private bool _agendaExpanded;
        private long _plannerCacheRevision=-1;
        private DateTime _plannerCacheDate,_plannerCacheToday,_markerCacheMonth;
        private string _workspaceRuntimeWarning="";
        private FocusStatus _lastFocusStatus;
        private bool _soundEnabled=true;
        internal FocusTimerEngine FocusTimer {get;private set;}
        internal PlannerStore Planner {get;private set;}
        internal bool WorkspaceVisible {get;private set;}
        internal int CardLogicalHeight {get{return (CalendarVisible?WidgetRenderer.CalendarHeight:WidgetRenderer.ClockHeight)+(WorkspaceVisible?WidgetRenderer.WorkspaceHeightForRows(_workspaceView.Rows.Length):0);}}
        internal bool AgendaExpanded {get{return _agendaExpanded;}}
        internal int AgendaLimit {get{return _agendaExpanded?5:2;}}
        internal WidgetCalendar Calendar {get;private set;}
        internal bool CalendarVisible {get;private set;}
        internal bool IsLightTheme {get;private set;}
        internal byte BackgroundAlpha {get;private set;}
        internal bool ClockActive {get{return _clockTimer!=null && _clockTimer.Enabled;}}
        internal int RenderCount {get;private set;}
        internal bool HasUserPosition {get{return _userPosition;}}
        public event EventHandler ExpandRequested;
        public event EventHandler ExitRequested;
        public event EventHandler RevealRequested;
        public event EventHandler AgendaRequested;

        public MiniClockForm():this(true){}
        internal MiniClockForm(bool usePreferences)
        {
            _usePreferences=usePreferences;_uiScale=ReadUiScale();
            _preferredWidth=S(DefaultWidth);
            _settingsPath=Path.Combine(RuntimeProfile.DataRoot,"widget-preview.settings");
            string workspace=Path.Combine(RuntimeProfile.DataRoot,"workspace");
            if(!usePreferences)_isolatedFocusFile=Path.Combine(Path.GetTempPath(),"TriTime-widget-test-"+Guid.NewGuid().ToString("N")+".state");
            Planner=new PlannerStore(usePreferences?workspace:null);
            FocusTimer=new FocusTimerEngine(usePreferences?Path.Combine(workspace,"focus.state"):_isolatedFocusFile);
            _lastFocusStatus=FocusTimer.Status;WorkspaceVisible=true;
            Calendar=new WidgetCalendar(TimeMath.At(ZoneCatalog.China,DateTimeOffset.UtcNow).Local.Date);
            CalendarVisible=true;IsLightTheme=false;BackgroundAlpha=220;
            AutoScaleMode=AutoScaleMode.None;FormBorderStyle=FormBorderStyle.None;
            Text=AppIdentity.WidgetTitle;Name="ShixuWidget";
            AccessibleName=AppIdentity.Name+" 三地时钟、月历与专注工作台";
            AccessibleDescription="三地时钟与北京时间月历，番茄钟和所选日期的日程。拖动空白移动，双击时钟或Esc返回；Ctrl+P开始暂停专注，Ctrl+E编辑，右键设置。";
            ShowInTaskbar=true;MaximizeBox=false;MinimizeBox=true;KeyPreview=true;
            StartPosition=FormStartPosition.Manual;
            ClientSize=new Size(S(DefaultWidth),(int)Math.Round(S(DefaultWidth)*CardLogicalHeight/520.0));MinimumSize=new Size(S(DefaultWidth),S(208));
            SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint,true);
            SetStyle(ControlStyles.OptimizedDoubleBuffer,false);
            try{_applicationIcon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);if(_applicationIcon!=null)Icon=_applicationIcon;}
            catch(ArgumentException){}catch(IOException){}
            _actions=new ContextMenuStrip();_actions.Name="MiniActionsMenu";_actions.ShowImageMargin=false;_actions.ShowCheckMargin=true;
            AddAction(_actions.Items,"MiniExpandMenu","打开完整界面",delegate{RequestExpand();}).ShortcutKeyDisplayString="Esc / 双击时钟";
            _calendarMenu=AddAction(_actions.Items,"MiniCalendarMenu","显示月历",delegate{SetCalendarVisible(!CalendarVisible);});
            ToolStripMenuItem today=AddAction(_actions.Items,"MiniTodayMenu","回到今天",delegate{GoToToday();});today.ShortcutKeyDisplayString="Home";
            ToolStripMenuItem work=AddAction(_actions.Items,"MiniWorkspaceMenu","显示番茄钟与日程",delegate{SetWorkspaceVisible(!WorkspaceVisible);});
            ToolStripMenuItem agendaExpand=AddAction(_actions.Items,"MiniAgendaExpandMenu","展开日程（最多5条）",delegate{SetAgendaExpanded(!_agendaExpanded);});
            agendaExpand.ShortcutKeyDisplayString="Ctrl+Shift+A";
            AddAction(_actions.Items,"MiniEditorMenu","工作台设置与日程…",delegate{OpenWorkspaceEditor(false);}).ShortcutKeyDisplayString="Ctrl+E";
            AddAction(_actions.Items,"MiniFocusMenu","开始 / 暂停专注",delegate{ToggleFocus();}).ShortcutKeyDisplayString="Ctrl+P";
            ToolStripMenuItem skip=AddAction(_actions.Items,"MiniSkipFocusMenu","跳过当前阶段",delegate{RunWorkspaceAction(delegate{FocusTimer.Skip();OnFocusChanged();});});
            ToolStripMenuItem sound=AddAction(_actions.Items,"MiniFocusSoundMenu","完成提示音",delegate{_soundEnabled=!_soundEnabled;SavePreferences();});
            ToolStripMenuItem theme=new ToolStripMenuItem("外观");theme.Name="MiniThemeMenu";
            _darkMenu=AddAction(theme.DropDownItems,"MiniDarkMenu","深色 · 轻半透明",delegate{SetAppearance(false,220);});
            _lightMenu=AddAction(theme.DropDownItems,"MiniLightMenu","浅色 · 轻半透明",delegate{SetAppearance(true,242);});
            _darkMenu.ShortcutKeyDisplayString="Ctrl+Shift+D";
            _lightMenu.ShortcutKeyDisplayString="Ctrl+Shift+L";
            AddAction(theme.DropDownItems,"MiniSolidMenu","实色（当前配色）",delegate{SetAppearance(IsLightTheme,255);});
            AddAction(theme.DropDownItems,"MiniMoreTransparentMenu","更通透（当前配色）",delegate{SetAppearance(IsLightTheme,195);});
            _actions.Items.Add(theme);
            ToolStripMenuItem sizes=new ToolStripMenuItem("大小");sizes.Name="MiniSizeMenu";
            foreach(int percent in new[]{80,100,120})
            {
                int value=percent;
                AddAction(sizes.DropDownItems,"MiniSize"+percent,percent+"%",delegate{PreferWidth(S(WidgetRenderer.LogicalWidth*value/100));});
            }
            _actions.Items.Add(sizes);
            AddAction(_actions.Items,"MiniEditCitiesMenu","编辑城市…",delegate{EditCities();}).ShortcutKeyDisplayString="Ctrl+Shift+Z";
            _pinMenu=AddAction(_actions.Items,"MiniPinMenu","始终置顶",delegate{SetPinned(!TopMost);});_pinMenu.ShortcutKeyDisplayString="Ctrl+T";
            _startupMenu=AddAction(_actions.Items,"MiniStartupMenu","开机自启动",delegate
            {
                if(!_usePreferences)return;
                try{StartupRegistration.SetEnabled(!_startupMenu.Checked);RefreshStartupMenu();}
                catch(Exception error){RefreshStartupMenu();MessageBox.Show(this,"无法更改开机自启动：\r\n"+error.Message,AppIdentity.Name,MessageBoxButtons.OK,MessageBoxIcon.Warning);}
            });
            _startupMenu.Enabled=_usePreferences;
            AddAction(_actions.Items,"MiniMinimizeMenu","最小化到任务栏",delegate{WindowState=FormWindowState.Minimized;});
            _actions.Items.Add(new ToolStripSeparator());
            AddAction(_actions.Items,"MiniExitMenu","退出 "+AppIdentity.Name,delegate{RequestExit();}).ShortcutKeyDisplayString="Ctrl+Shift+Q";
            _actions.Opening+=delegate
            {
                _pinMenu.Checked=TopMost;_calendarMenu.Checked=CalendarVisible;today.Enabled=CalendarVisible;
                foreach(int pct in new[]{80,100,120})
                {
                    var size=(ToolStripMenuItem)sizes.DropDownItems["MiniSize"+pct];
                    size.Checked=Math.Abs(_preferredWidth-S(WidgetRenderer.LogicalWidth*pct/100))<=1;
                    size.Text=pct==DefaultWidthPercent?"80%（默认）":pct+"%";
                }
                RefreshStartupMenu();
                work.Checked=WorkspaceVisible;sound.Checked=_soundEnabled;skip.Enabled=FocusTimer.Status==FocusStatus.Running || FocusTimer.Status==FocusStatus.Paused;
                BuildWorkspaceView();agendaExpand.Enabled=WorkspaceVisible && _workspaceView.CanToggleAgenda;agendaExpand.Checked=_agendaExpanded;
                agendaExpand.Text=_agendaExpanded?"收起日程（默认2条）":"展开日程（最多5条）";
                _darkMenu.Checked=!IsLightTheme && BackgroundAlpha==220;_lightMenu.Checked=IsLightTheme && BackgroundAlpha==242;
            };
            ContextMenuStrip=_actions;
            if(_usePreferences && _applicationIcon!=null)
            {
                _tray=new NotifyIcon();_tray.Icon=_applicationIcon;_tray.Text=AppIdentity.Name;_tray.ContextMenuStrip=_actions;
                _tray.DoubleClick+=delegate{EventHandler handler=RevealRequested;if(handler!=null)handler(this,EventArgs.Empty);else{Show();WindowState=FormWindowState.Normal;Activate();}};
            }
            if(_usePreferences)LoadPreferences();
            _clockTimer=new Timer();_clockTimer.Interval=250;
            _clockTimer.Tick+=delegate{WorkspaceTick();};
            _ready=true;
            ZoneCatalog.Changed+=CitiesChanged;
            RefreshClocks(DateTimeOffset.UtcNow);
        }
        private static ToolStripMenuItem AddAction(ToolStripItemCollection items,string name,string text,EventHandler action)
        {
            ToolStripMenuItem item=new ToolStripMenuItem(text);item.Name=name;item.Click+=action;items.Add(item);return item;
        }
        private void EditCities()
        {
            using(var dialog=new ClockCityDialog(0,_usePreferences?RuntimeProfile.DataRoot:null))
            {
                if(Visible)dialog.ShowDialog(this);else dialog.ShowDialog();
            }
        }
        private void CitiesChanged(object sender,EventArgs args)
        {
            if(IsDisposed || Disposing)return;
            _lastClockSecond=-1;
            RefreshClocks(DateTimeOffset.UtcNow);
            if(IsHandleCreated)AccessibilityNotifyClients(AccessibleEvents.NameChange,-1);
        }
        private void RefreshStartupMenu()
        {
            try{_startupMenu.Checked=_usePreferences && StartupRegistration.IsEnabled;_startupMenu.ToolTipText=_usePreferences?StartupRegistration.StatusText:"测试窗口不更改启动项。";}
            catch(Exception error){_startupMenu.Checked=false;_startupMenu.ToolTipText="无法读取开机自启动状态："+error.Message;}
        }
        protected override CreateParams CreateParams
        {
            get{CreateParams parameters=base.CreateParams;parameters.ExStyle|=0x80000;return parameters;}
        }
        public void SetPinned(bool pinned){TopMost=pinned;if(_pinMenu!=null)_pinMenu.Checked=pinned;SavePreferences();}
        internal void SetAgendaExpanded(bool expanded)
        {
            BuildWorkspaceView();
            if(_agendaExpanded==expanded || (expanded && _workspaceView.TotalRows<=2))return;
            _agendaExpanded=expanded;_plannerCacheRevision=-1;_accessibleChildren=null;_hover=-1;
            BuildWorkspaceView();RefitCard();RefreshSurface();AccessibilityNotifyClients(AccessibleEvents.Reorder,-1);
        }
        internal void RefreshWorkspace()
        {
            _plannerCacheRevision=-1;_lastClockSecond=-1;
            RefreshClocks(DateTimeOffset.UtcNow);
            if(IsHandleCreated)AccessibilityNotifyClients(AccessibleEvents.Reorder,-1);
        }
        private void RequestAgenda()
        {
            EventHandler handler=AgendaRequested;
            if(handler!=null)handler(this,EventArgs.Empty);else OpenWorkspaceEditor(true);
        }
        private void RequestAgendaRow(int row)
        {
            BuildWorkspaceView();
            if(row>=0 && row<_workspaceView.Rows.Length && _workspaceView.Upcoming)
                Calendar.SelectDate(_workspaceView.Rows[row].Date);
            RequestAgenda();
        }
        internal void SetWorkspaceVisible(bool visible)
        {
            if(WorkspaceVisible==visible)return;WorkspaceVisible=visible;_hover=-1;_accessibleChildren=null;
            _focusPart=0;_keyboardFocus=false;
            RefitCard();RefreshSurface();SavePreferences();AccessibilityNotifyClients(AccessibleEvents.Reorder,-1);
        }
        private void RunWorkspaceAction(Action action)
        {
            int before=RenderCount;
            string previousWarning=_workspaceRuntimeWarning;
            try{action();_workspaceRuntimeWarning="";}
            catch(Exception error)
            {
                if(!(error is IOException || error is UnauthorizedAccessException || error is InvalidOperationException || error is ArgumentException))throw;
                _workspaceRuntimeWarning=error.Message;
                if(_usePreferences)MessageBox.Show(this,error.Message,AppIdentity.MainTitle,MessageBoxButtons.OK,MessageBoxIcon.Warning);
            }
            if(RenderCount==before || previousWarning!=_workspaceRuntimeWarning)RefreshSurface();
        }
        internal void ToggleFocus()
        {
            RunWorkspaceAction(delegate{if(FocusTimer.Status==FocusStatus.Running)FocusTimer.Pause();else FocusTimer.Start();OnFocusChanged();});
        }
        internal void ResetFocus()
        {
            ResetFocus(this);
        }
        internal void ResetFocus(IWin32Window owner)
        {
            if(_usePreferences && (FocusTimer.Status==FocusStatus.Running || FocusTimer.Status==FocusStatus.Paused)
                && MessageBox.Show(owner??this,"重置当前番茄钟，回到第一段？",AppIdentity.Name,MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
            RunWorkspaceAction(delegate{FocusTimer.Reset();OnFocusChanged();});
        }
        internal void SuspendFocus(){FocusTimer.Suspend();OnFocusChanged();}
        private void OnFocusChanged()
        {
            _lastFocusStatus=FocusTimer.Status;UpdateClockActivity();UpdateTray();
            if(IsHandleCreated)AccessibilityNotifyClients(AccessibleEvents.Reorder,-1);
        }
        internal void WorkspaceTick()
        {
            bool boundary=FocusTimer.Tick();
            if(boundary && IsHandleCreated)AccessibilityNotifyClients(AccessibleEvents.Reorder,-1);
            if(boundary && _usePreferences)
            {
                if(_soundEnabled)SystemSounds.Asterisk.Play();
                if(_tray!=null)
                {
                    _tray.Visible=true;
                    _tray.ShowBalloonTip(5000,AppIdentity.Name+" · "+(FocusTimer.Status==FocusStatus.Completed?"本轮完成":"阶段完成"),
                        FocusTimer.Status==FocusStatus.Completed?"本轮专注计划已完成。":"已进入"+FocusTimer.CurrentLabel+"阶段。",ToolTipIcon.Info);
                }
            }
            if(_lastFocusStatus!=FocusTimer.Status){_lastFocusStatus=FocusTimer.Status;UpdateClockActivity();}
            UpdateTray();
            if(Visible && WindowState!=FormWindowState.Minimized)RefreshClocks(DateTimeOffset.UtcNow);
        }
        private void UpdateTray()
        {
            if(_tray==null)return;
            bool visible=FocusTimer.Status!=FocusStatus.Idle;
            if(_tray.Visible!=visible)_tray.Visible=visible;
            // The card owns the live countdown; avoid modifying the Windows tray icon
            // every second just to change a tooltip that is usually not open.
            string label=AppIdentity.Name+" · "+(FocusTimer.Status==FocusStatus.Completed?"本轮完成":FocusTimer.Status==FocusStatus.Paused?"已暂停 "+FormatRemaining(FocusTimer.Remaining):FocusTimer.CurrentLabel+"计时中");
            if(_tray.Text!=label)_tray.Text=label.Length>63?label.Substring(0,63):label;
        }
        private static string FormatRemaining(TimeSpan remaining)
        {
            int seconds=Math.Max(0,(int)Math.Ceiling(remaining.TotalSeconds));
            return (seconds/60).ToString("00",CultureInfo.InvariantCulture)+":"+(seconds%60).ToString("00",CultureInfo.InvariantCulture);
        }
        internal void OpenWorkspaceEditor(bool plannerTab)
        {
            OpenWorkspaceEditor(plannerTab,this);
        }
        internal void OpenWorkspaceEditor(bool plannerTab,IWin32Window owner)
        {
            using(WorkspaceEditorForm editor=new WorkspaceEditorForm(Planner,FocusTimer,RuntimeProfile.RainmeterSkinsRoot))
            {
                editor.InitialDate=Calendar.SelectedDate;if(plannerTab)editor.SelectPlannerTab();
                editor.ShowDialog(owner);
                if(editor.DataChanged)_plannerCacheRevision=-1;
            }
            OnFocusChanged();_accessibleChildren=null;AccessibilityNotifyClients(AccessibleEvents.Reorder,-1);
        }
        internal void ActOnAgenda(int row)
        {
            BuildWorkspaceView();if(row<0 || row>=_workspaceView.Rows.Length)return;
            PlannerAgendaItem item=_workspaceView.Rows[row];
            RunWorkspaceAction(delegate
            {
                if(!item.IsCourse){Planner.ToggleCompleted(item.Id);_plannerCacheRevision=-1;}
                else if(string.IsNullOrWhiteSpace(item.Folder))RequestAgenda();
                else if(Directory.Exists(item.Folder))Process.Start(new ProcessStartInfo(item.Folder){UseShellExecute=true});
                else throw new IOException("这门课程的文件夹不存在，请在课程设置中修正路径。");
            });
        }
        private WorkspaceCardView BuildWorkspaceView()
        {
            bool changed=_plannerCacheRevision!=Planner.Revision;
            if(changed || _plannerCacheDate!=Calendar.SelectedDate || _plannerCacheToday!=Calendar.Today)
            {
                IList<PlannerAgendaItem> agenda=Planner.AgendaForDate(Calendar.SelectedDate);
                _workspaceView.Upcoming=false;
                if(agenda.Count==0 && Calendar.SelectedDate==Calendar.Today)
                {
                    List<PlannerAgendaItem> upcoming=new List<PlannerAgendaItem>();
                    foreach(PlannerEvent item in Planner.UpcomingEvents(Calendar.Today,int.MaxValue))
                        upcoming.Add(new PlannerAgendaItem{Id=item.Id,Title=item.Title,Date=item.Date,IsHighPriority=item.IsHighPriority,Completed=item.Completed,Folder="",Detail="还有 "+(item.Date-Calendar.Today).Days+" 天"});
                    if(upcoming.Count>0){agenda=upcoming;_workspaceView.Upcoming=true;}
                }
                int count=Math.Min(AgendaLimit,agenda.Count);_workspaceView.Rows=new PlannerAgendaItem[count];
                for(int i=0;i<count;i++)_workspaceView.Rows[i]=agenda[i];
                _workspaceView.TotalRows=agenda.Count;_workspaceView.AgendaExpanded=_agendaExpanded;
                _workspaceView.AgendaHeading=_workspaceView.Upcoming?"近期重要事项":Calendar.SelectedDate.ToString("M月d日",CultureInfo.InvariantCulture)+" · 当日安排";
                _workspaceView.AgendaFooter=agenda.Count>count?"共 "+agenda.Count+" 项 · 还有 "+(agenda.Count-count)+" 项":agenda.Count==0?"暂无安排 · 月历选日或打开工作台添加":"日程按北京时间 · 点全部查看";
                _plannerCacheDate=Calendar.SelectedDate;_plannerCacheToday=Calendar.Today;_accessibleChildren=null;
            }
            if(changed || _markerCacheMonth!=Calendar.DisplayMonth)
            {
                _workspaceView.MarkedDays.Clear();
                foreach(DateTime day in Planner.MarkedDays(Calendar.StartDate,42))_workspaceView.MarkedDays.Add(day);
                _markerCacheMonth=Calendar.DisplayMonth;
            }
            _plannerCacheRevision=Planner.Revision;
            _workspaceView.PlanName=FocusTimer.PlanName;_workspaceView.Countdown=FormatRemaining(FocusTimer.Remaining);
            _workspaceView.IsBreak=FocusTimer.CurrentLabel=="休息";_workspaceView.Progress=FocusTimer.Progress;
            _workspaceView.PrimaryAction=FocusTimer.Status==FocusStatus.Running?"暂停":FocusTimer.Status==FocusStatus.Paused?"继续":FocusTimer.Status==FocusStatus.Completed?"再来一轮":"开始";
            _workspaceView.StageSummary=FocusTimer.Status==FocusStatus.Completed?"本轮已完成":FocusTimer.CurrentLabel+" · 第 "+(FocusTimer.StageIndex+1)+" / "+FocusTimer.StageCount+" 段 · 下一段 "+FocusTimer.NextLabel;
            _workspaceView.Warning=(_workspaceRuntimeWarning+" "+Planner.Warning+" "+FocusTimer.Warning).Trim();
            _workspaceView.StaticKey=Planner.Revision+"|"+Calendar.DisplayMonth.Ticks+"|"+Calendar.SelectedDate.Ticks+"|"+FocusTimer.PlanName+"|"+FocusTimer.Sequence+"|"+FocusTimer.Status+"|"+FocusTimer.StageIndex+"|"+_workspaceView.Warning+"|"+_agendaExpanded+"|"+_workspaceView.Rows.Length;
            return _workspaceView;
        }
        internal void SetCalendarVisible(bool visible)
        {
            if(CalendarVisible==visible)return;CalendarVisible=visible;_hover=-1;_accessibleChildren=null;
            RefitCard();RefreshSurface();SavePreferences();
            AccessibilityNotifyClients(AccessibleEvents.Reorder,-1);
        }
        internal void SetAppearance(bool light,byte alpha)
        {
            IsLightTheme=light;BackgroundAlpha=(byte)Math.Max(160,(int)alpha);
            RefreshSurface();SavePreferences();
        }
        internal void MoveCalendarMonth(int delta){Calendar.MoveMonth(delta);RefreshSurface();AccessibilityNotifyClients(AccessibleEvents.Reorder,-1);}
        internal void GoToToday(){Calendar.GoToToday();RefreshSurface();AccessibilityNotifyClients(AccessibleEvents.Reorder,-1);}
        internal void RefreshClocks(DateTimeOffset instant)
        {
            long second=instant.UtcDateTime.Ticks/TimeSpan.TicksPerSecond;
            if(second==_lastClockSecond)return;_lastClockSecond=second;
            for(int i=0;i<3;i++)_moments[i]=TimeMath.At(ZoneCatalog.All[i],instant);
            Calendar.SetToday(TimeMath.TodayIn(ZoneCatalog.China,instant));
            RefreshSurface();
        }
        internal Bitmap RenderSnapshot()
        {
            SynchronizeCardHeight();
            Bitmap image=RenderFrame();return (Bitmap)image.Clone();
        }
        private void SynchronizeCardHeight()
        {
            if(WorkspaceVisible)BuildWorkspaceView();
            if(!_ready || _resizing || WindowState!=FormWindowState.Normal)return;
            int height=(int)Math.Round(Width*CardLogicalHeight/520.0);
            if(ClientSize.Height!=height)RefitCard();
        }
        private int PaintHover()
        {
            if(!_keyboardFocus || _focusPart<=0)return _hover;
            if(_focusPart==12)return 203;
            return _focusPart<4?99+_focusPart:_focusPart<=6?196+_focusPart:203+_focusPart;
        }
        private Bitmap RenderFrame()
        {
            bool contrast=SystemInformation.HighContrast;
            return _renderer.Render(ClientSize,CalendarVisible,contrast?SystemColors.Window.GetBrightness()>.5f:IsLightTheme,
                contrast?(byte)255:BackgroundAlpha,Calendar,_moments,
                PaintHover(),
                _keyboardFocus,WorkspaceVisible?BuildWorkspaceView():null);
        }
        private void RefreshSurface()
        {
            if(!_ready || IsDisposed || Disposing || ClientSize.Width<1 || ClientSize.Height<1)return;
            SynchronizeCardHeight();
            // The dashboard also owns this instance while its card is hidden. Keep
            // models/layout current without allocating or redrawing an unseen bitmap.
            if(!IsHandleCreated || !Visible || WindowState==FormWindowState.Minimized)return;
            Bitmap frame=RenderFrame();
            _surface.Present(Handle,frame,Location);RenderCount++;
        }
        protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);if(_ready)RefreshSurface();}
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            RefitCard();
            if(!_userPosition)
            {
                Rectangle area=Screen.FromControl(this).WorkingArea;
                Location=new Point(Math.Max(area.Left,area.Right-Width-S(28)),area.Top+S(28));_userPosition=true;
            }
            RefitCard();UpdateClockActivity();
        }
        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if(Visible && _ready)RefitCard();
            UpdateClockActivity();
            if(!Visible)SavePreferences();
        }
        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);if(!_ready || _resizing || IsDisposed || Disposing)return;
            if(WindowState==FormWindowState.Normal)
            {
                if(_manualSizing)_preferredWidth=Math.Max(S(DefaultWidth),Math.Min(S(1040),Width));
                RefitCard();
            }
            UpdateClockActivity();
        }
        protected override void OnLocationChanged(EventArgs e)
        {
            base.OnLocationChanged(e);
            if(!_ready || _resizing || _dragging || _nativeMoving || IsDisposed || Disposing || !Visible || WindowState!=FormWindowState.Normal)return;
            Rectangle area=Screen.FromRectangle(Bounds).WorkingArea;
            if(area!=_lastArea){FitWorkArea(area,false);RefreshSurface();}
        }
        private void PreferWidth(int width)
        {
            _preferredWidth=width;RefitCard();RefreshSurface();SavePreferences();
        }
        private void RefitCard(){FitWorkArea(Screen.FromRectangle(Bounds).WorkingArea,false);}
        internal static Rectangle CardBounds(Rectangle area, Point origin, int requested, int minimumWidth, int logicalHeight, int snap, out Size minimum)
        {
            int maxWidth=Math.Max(1,Math.Min(area.Width,(int)(Math.Max(1,area.Height-16)*(double)WidgetRenderer.LogicalWidth/logicalHeight)));
            int minWidth=Math.Min(minimumWidth,maxWidth);
            int width=Math.Max(minWidth,Math.Min(requested,maxWidth));
            int height=Math.Max(1,(int)Math.Round(width*logicalHeight/(double)WidgetRenderer.LogicalWidth));
            minimum=new Size(minWidth,Math.Max(1,(int)Math.Round(minWidth*logicalHeight/(double)WidgetRenderer.LogicalWidth)));
            int x=FitAxis(origin.X,area.Left,area.Right-width,snap);
            int y=FitAxis(origin.Y,area.Top,area.Bottom-height,snap);
            return new Rectangle(x,y,width,height);
        }
        private static int FitAxis(int pos,int start,int end,int snap)
        {
            pos=Math.Max(start,Math.Min(pos,end));
            if(Math.Min(pos-start,end-pos)>=snap)return pos;
            return pos-start<end-pos?start:end;
        }
        internal void FitWorkArea(Rectangle area,bool snap)
        {
            if(_resizing || WindowState!=FormWindowState.Normal || area.Width<=0 || area.Height<=0)return;
            Size minimum;
            Rectangle target=CardBounds(area,Location,_preferredWidth,S(DefaultWidth),CardLogicalHeight,snap?S(16):0,out minimum);
            _resizing=true;
            try
            {
                _lastArea=area;
                if(MinimumSize!=minimum)MinimumSize=minimum;
                if(Bounds!=target)Bounds=target;
            }
            finally{_resizing=false;}
        }
        private void UpdateClockActivity()
        {
            if(!_ready || _clockTimer==null)return;
            bool visible=Visible && WindowState!=FormWindowState.Minimized;
            _clockTimer.Interval=visible?250:1000;
            _clockTimer.Enabled=visible || FocusTimer.Status==FocusStatus.Running;
            if(visible){_lastClockSecond=-1;RefreshClocks(DateTimeOffset.UtcNow);}
            else BuildWorkspaceView();
        }
        // DWM retains the pixels submitted through UpdateLayeredWindow. Standard
        // WinForms WM_PAINT/double buffering must not resubmit a second full frame.
        protected override void OnPaint(PaintEventArgs e){}
        protected override void OnPaintBackground(PaintEventArgs e){}
        private int Hit(Point point)
        {
            PointF p=_renderer.LogicalPoint(point);
            if(WorkspaceVisible)
            {
                if(_renderer.FocusStartBounds(CalendarVisible).Contains(p))return 200;
                if(_renderer.FocusResetBounds(CalendarVisible).Contains(p))return 201;
                if(_renderer.PlannerEditBounds(CalendarVisible).Contains(p))return 202;
                BuildWorkspaceView();
                if(_workspaceView.CanToggleAgenda && _renderer.AgendaToggleBounds(CalendarVisible,_workspaceView.Rows.Length).Contains(p))return 203;
                if(_renderer.AgendaFooterBounds(CalendarVisible,_workspaceView.Rows.Length).Contains(p))return 204;
                for(int i=0;i<_workspaceView.Rows.Length;i++)
                {
                    if(_renderer.AgendaActionBounds(CalendarVisible,i).Contains(p))return 210+i;
                    if(_renderer.AgendaRowBounds(CalendarVisible,i).Contains(p))return 220+i;
                }
            }
            if(!CalendarVisible)return -1;
            if(_renderer.PreviousMonth.Contains(p))return 100;
            if(_renderer.TodayButton.Contains(p))return 101;
            if(_renderer.NextMonth.Contains(p))return 102;
            for(int i=0;i<42;i++)if(_renderer.CellBounds(i).Contains(p))return i;
            return -1;
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if(e.Button==MouseButtons.Left && _keyboardFocus){_keyboardFocus=false;RefreshSurface();}
            if(e.Button!=MouseButtons.Left || Hit(e.Location)>=0)return;
            _dragging=true;_dragMoved=false;_dragStart=Cursor.Position;_windowStart=Location;Capture=true;
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if(!_ready)return;
            if(_dragging)
            {
                Point now=Cursor.Position;int x=now.X-_dragStart.X,y=now.Y-_dragStart.Y;
                if(!_dragMoved && Math.Abs(x)<SystemInformation.DragSize.Width/2 && Math.Abs(y)<SystemInformation.DragSize.Height/2)return;
                _dragMoved=true;Location=new Point(_windowStart.X+x,_windowStart.Y+y);
                return;
            }
            int hit=Hit(e.Location);
            int tooltipRow=hit>=210 && hit<=214?hit-210:hit>=220 && hit<=224?hit-220:-1;
            if(tooltipRow!=_agendaTooltipRow)
            {
                _agendaTooltipRow=tooltipRow;
                string tip="";
                if(tooltipRow>=0 && tooltipRow<_workspaceView.Rows.Length)
                {
                    PlannerAgendaItem item=_workspaceView.Rows[tooltipRow];tip=item.Title+"\n"+WidgetRenderer.AgendaDetail(item);
                }
                _agendaTip.SetToolTip(this,tip);
            }
            Cursor=hit>=0?Cursors.Hand:Cursors.Default;
            if(hit!=_hover){_hover=hit;RefreshSurface();}
        }
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);if(!_ready)return;_agendaTooltipRow=-1;_agendaTip.SetToolTip(this,"");if(_hover!=-1){_hover=-1;RefreshSurface();}}
        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if(Capture || !_dragging)return;
            _dragging=false;
            if(_ready && _dragMoved && !Disposing && !IsDisposed){RefitCard();RefreshSurface();}
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            bool moved=_dragMoved;
            if(e.Button==MouseButtons.Left && _dragging)
            {
                _dragging=false;Capture=false;
                if(moved)
                {
                    _userPosition=true;
                    FitWorkArea(Screen.FromPoint(Cursor.Position).WorkingArea,true);
                    RefreshSurface();SavePreferences();
                }
            }
            base.OnMouseUp(e);
            if(e.Button!=MouseButtons.Left || moved){_dragMoved=false;return;}
            int hit=Hit(e.Location);
            if(hit==100)MoveCalendarMonth(-1);else if(hit==101)GoToToday();else if(hit==102)MoveCalendarMonth(1);
            else if(hit==200)ToggleFocus();else if(hit==201)ResetFocus();else if(hit==203){_focusPart=12;_keyboardFocus=true;SetAgendaExpanded(!_agendaExpanded);}
            else if(hit==202 || hit==204)RequestAgenda();
            else if(hit>=220 && hit<=224)RequestAgendaRow(hit-220);
            else if(hit>=210 && hit<=214)ActOnAgenda(hit-210);
            else if(hit>=0 && hit<42){Calendar.SelectDate(Calendar.Days[hit]);_focusPart=0;_keyboardFocus=true;RefreshSurface();AccessibilityNotifyClients(AccessibleEvents.Focus,6+hit);}
        }
        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            PointF p=_renderer.LogicalPoint(e.Location);
            if(e.Button==MouseButtons.Left && p.Y<240)RequestExpand();
        }
        protected override void OnDoubleClick(EventArgs e)
        {
            base.OnDoubleClick(e);
            // Mouse double-click handling is scoped to the clock area above. Keyboard and
            // automation clients use the explicit expand action, not a calendar double-click.
        }
        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            if(_keyboardFocus){_keyboardFocus=false;RefreshSurface();}
        }
        private void MoveKeyboardMonth(int delta)
        {
            int day=Calendar.SelectedDate.Day;Calendar.MoveMonth(delta);
            DateTime month=Calendar.DisplayMonth;
            Calendar.SelectDate(new DateTime(month.Year,month.Month,Math.Min(day,DateTime.DaysInMonth(month.Year,month.Month))));
            _focusPart=0;_keyboardFocus=true;RefreshSurface();
        }
        protected override bool ProcessCmdKey(ref Message message,Keys keyData)
        {
            if(keyData==(Keys.Control|Keys.Shift|Keys.Z)){EditCities();return true;}
            if(keyData==Keys.Escape || keyData==(Keys.Control|Keys.M)){RequestExpand();return true;}
            if(keyData==(Keys.Control|Keys.T)){SetPinned(!TopMost);return true;}
            if(keyData==(Keys.Control|Keys.Shift|Keys.D)){SetAppearance(false,220);return true;}
            if(keyData==(Keys.Control|Keys.Shift|Keys.L)){SetAppearance(true,242);return true;}
            if(keyData==(Keys.Control|Keys.Shift|Keys.Q)){RequestExit();return true;}
            if(keyData==(Keys.Control|Keys.D0)){PreferWidth(S(DefaultWidth));return true;}
            if(keyData==(Keys.Control|Keys.Shift|Keys.A)){SetAgendaExpanded(!_agendaExpanded);return true;}
            if(keyData==(Keys.Control|Keys.P)){ToggleFocus();return true;}
            if(keyData==(Keys.Control|Keys.E)){OpenWorkspaceEditor(true);return true;}
            if(keyData==Keys.Space && WorkspaceVisible && !_actions.Visible && (!_keyboardFocus || _focusPart==0 || _focusPart==4)){ToggleFocus();return true;}
            if(keyData==Keys.Apps || keyData==(Keys.Shift|Keys.F10) || keyData==(Keys.Alt|Keys.Space))
            {_actions.Show(this,new Point(Math.Min(24,Width-1),Math.Min(20,Height-1)));return true;}
            if((keyData==Keys.Tab || keyData==(Keys.Shift|Keys.Tab)) && (CalendarVisible || WorkspaceVisible))
            {
                List<int> parts=new List<int>();if(CalendarVisible)parts.AddRange(new[]{0,1,2,3});
                if(WorkspaceVisible){parts.AddRange(new[]{4,5,6});BuildWorkspaceView();for(int i=0;i<_workspaceView.Rows.Length;i++)parts.Add(7+i);if(_workspaceView.CanToggleAgenda)parts.Add(12);}
                int index=parts.IndexOf(_focusPart),step=keyData==Keys.Tab?1:-1;
                _focusPart=parts[(index+step+parts.Count)%parts.Count];_keyboardFocus=true;RefreshSurface();return true;
            }
            if((keyData==Keys.Enter || keyData==Keys.Space) && _keyboardFocus && WorkspaceVisible && _focusPart>=4)
            {
                if(_focusPart==4)ToggleFocus();else if(_focusPart==5)ResetFocus();else if(_focusPart==6)RequestAgenda();else if(_focusPart==12)SetAgendaExpanded(!_agendaExpanded);else ActOnAgenda(_focusPart-7);
                return true;
            }
            if(CalendarVisible)
            {
                int move=keyData==Keys.Left?-1:keyData==Keys.Right?1:keyData==Keys.Up?-7:keyData==Keys.Down?7:0;
                if(move!=0)
                {
                    if(Calendar.SelectedDate.Year!=Calendar.DisplayMonth.Year || Calendar.SelectedDate.Month!=Calendar.DisplayMonth.Month)
                    {
                        DateTime month=Calendar.DisplayMonth;
                        Calendar.SelectDate(new DateTime(month.Year,month.Month,Math.Min(Calendar.SelectedDate.Day,DateTime.DaysInMonth(month.Year,month.Month))));
                    }
                    Calendar.MoveSelection(move);_focusPart=0;_keyboardFocus=true;RefreshSurface();return true;
                }
                if(keyData==Keys.PageUp){MoveKeyboardMonth(-1);return true;}
                if(keyData==Keys.PageDown){MoveKeyboardMonth(1);return true;}
                if(keyData==Keys.Home){GoToToday();_focusPart=0;_keyboardFocus=true;RefreshSurface();return true;}
                if((keyData==Keys.Enter || keyData==Keys.Space) && _keyboardFocus)
                {
                    if(_focusPart==1)MoveKeyboardMonth(-1);else if(_focusPart==2)GoToToday();else if(_focusPart==3)MoveKeyboardMonth(1);
                    RefreshSurface();return true;
                }
            }
            return base.ProcessCmdKey(ref message,keyData);
        }
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if(e.CloseReason==CloseReason.UserClosing && !_allowClose){e.Cancel=true;RequestExpand();}
            else SavePreferences();base.OnFormClosing(e);
        }
        private void RequestExpand()
        {
            _dragging=false;Capture=false;SavePreferences();
            EventHandler handler=ExpandRequested;if(handler!=null)handler(this,EventArgs.Empty);else Hide();
        }
        private void RequestExit()
        {
            _allowClose=true;SavePreferences();EventHandler handler=ExitRequested;
            if(handler!=null)handler(this,EventArgs.Empty);else Close();
        }
        private static float ReadUiScale()
        {
            try{using(Graphics g=Graphics.FromHwnd(IntPtr.Zero))return Math.Max(1f,Math.Min(3f,g.DpiX/96f));}catch{return 1f;}
        }
        private int S(int value){return (int)Math.Round(value*_uiScale);}
        private void LoadPreferences()
        {
            try
            {
                if(!File.Exists(_settingsPath))return;
                ApplyPreferences(File.ReadAllLines(_settingsPath));
            }
            catch(IOException){}catch(UnauthorizedAccessException){}
        }
        internal void ApplyPreferences(string[] lines)
        {
            int width=S(DefaultWidth),logicalWidth=0,x=Left,y=Top;
            foreach(string line in lines)
            {
                string[] pair=line.Split(new[]{'='},2);int value;
                if(pair.Length!=2 || !int.TryParse(pair[1],NumberStyles.Integer,CultureInfo.InvariantCulture,out value))continue;
                switch(pair[0])
                {
                    case "light":IsLightTheme=value==1;break;
                    case "alpha":BackgroundAlpha=(byte)Math.Max(160,Math.Min(255,value));break;
                    case "calendar":CalendarVisible=value!=0;break;
                    case "workspace":WorkspaceVisible=value!=0;break;
                    case "sound":_soundEnabled=value!=0;break;
                    case "width":width=Math.Max(S(DefaultWidth),Math.Min(S(1040),value));break;
                    case "logicalWidth":if(value>=DefaultWidth && value<=1040)logicalWidth=value;break;
                    case "x":x=Math.Max(-32000,Math.Min(32000,value));break;
                    case "y":y=Math.Max(-32000,Math.Min(32000,value));break;
                    case "pinned":TopMost=value==1;break;
                }
            }
            Location=new Point(x,y);_userPosition=true;
            _preferredWidth=logicalWidth>0?S(logicalWidth):width;RefitCard();
        }
        internal string PreferenceText()
        {
            return "light="+(IsLightTheme?1:0)+"\nalpha="+BackgroundAlpha+"\ncalendar="+(CalendarVisible?1:0)+"\nworkspace="+(WorkspaceVisible?1:0)+"\nsound="+(_soundEnabled?1:0)+"\nwidth="+Width+"\nlogicalWidth="+PreferredLogicalWidth+"\nx="+Left+"\ny="+Top+"\npinned="+(TopMost?1:0)+"\n";
        }
        private void SavePreferences()
        {
            if(!_usePreferences || !_ready || WindowState!=FormWindowState.Normal)return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_settingsPath));
                File.WriteAllText(_settingsPath+".tmp",PreferenceText());
                if(File.Exists(_settingsPath))File.Replace(_settingsPath+".tmp",_settingsPath,null);else File.Move(_settingsPath+".tmp",_settingsPath);
            }
            catch(IOException){}catch(UnauthorizedAccessException){}
        }

        [StructLayout(LayoutKind.Sequential)] private struct NativeRect{internal int Left,Top,Right,Bottom;}
        protected override void WndProc(ref Message message)
        {
            if(message.Msg==0x0218 && _ready)
            {
                int power=message.WParam.ToInt32();
                if(power==4 || power==6 || power==7 || power==18)SuspendFocus();
            }
            if(message.Msg==0x0084 && WindowState==FormWindowState.Normal)
            {
                base.WndProc(ref message);
                if(message.Result==new IntPtr(1))
                {
                    long packed=message.LParam.ToInt64();Point p=PointToClient(new Point((short)(packed&65535),(short)((packed>>16)&65535)));
                    int edge=Math.Max(4,S(5));bool left=p.X<edge,right=p.X>=Width-edge,top=p.Y<edge,bottom=p.Y>=Height-edge;
                    message.Result=new IntPtr(top?(left?13:right?14:12):bottom?(left?16:right?17:15):left?10:right?11:1);
                }
                return;
            }
            if(message.Msg==0x0231){_nativeMoving=true;_manualSizing=false;}
            if(message.Msg==0x0214)
            {
                _manualSizing=true;
                NativeRect r=(NativeRect)Marshal.PtrToStructure(message.LParam,typeof(NativeRect));int edge=message.WParam.ToInt32();
                double ratio=CardLogicalHeight/520.0;
                if(edge==3 || edge==6)r.Right=r.Left+(int)Math.Round((r.Bottom-r.Top)/ratio);
                else {int h=(int)Math.Round((r.Right-r.Left)*ratio);if(edge==4 || edge==5)r.Top=r.Bottom-h;else r.Bottom=r.Top+h;}
                Marshal.StructureToPtr(r,message.LParam,false);message.Result=new IntPtr(1);return;
            }
            if(message.Msg==0x0232 && _ready)
            {
                _nativeMoving=_manualSizing=false;_userPosition=true;
                FitWorkArea(Screen.FromRectangle(Bounds).WorkingArea,true);RefreshSurface();SavePreferences();
            }
            base.WndProc(ref message);
            if(_ready && !_resizing && !IsDisposed && (message.Msg==0x007E || (message.Msg==0x001A && message.WParam==new IntPtr(0x002F))))
            {
                RefitCard();RefreshSurface();
            }
        }
        protected override AccessibleObject CreateAccessibilityInstance(){return new WidgetAccessibleObject(this);}
        private int BaseChildCount {get{return CalendarVisible?48:3;}}
        private int AccessibleChildCount
        {
            get{if(!WorkspaceVisible)return BaseChildCount;BuildWorkspaceView();return BaseChildCount+4+_workspaceView.Rows.Length*2+(_workspaceView.CanToggleAgenda?1:0);}
        }
        private AccessibleObject Child(int index)
        {
            int count=AccessibleChildCount;
            if(index<0 || index>=count)return null;
            if(_accessibleChildren==null || _accessibleChildren.Length!=count)
            {
                _accessibleChildren=new AccessibleObject[count];
                for(int i=0;i<count;i++)_accessibleChildren[i]=new WidgetChildAccessibleObject(this,i);
            }
            return _accessibleChildren[index];
        }
        private sealed class WidgetAccessibleObject:ControlAccessibleObject
        {
            private readonly MiniClockForm _owner;
            internal WidgetAccessibleObject(MiniClockForm owner):base(owner){_owner=owner;}
            public override AccessibleRole Role{get{return AccessibleRole.Pane;}}
            public override int GetChildCount(){return _owner.AccessibleChildCount;}
            public override AccessibleObject GetChild(int index){return _owner.Child(index);}
            public override AccessibleObject GetFocused()
            {
                if(!_owner.ContainsFocus)return null;
                if(_owner.WorkspaceVisible && _owner._focusPart>=4)
                {
                    _owner.BuildWorkspaceView();
                    int index=_owner._focusPart==12?4+_owner._workspaceView.Rows.Length*2:_owner._focusPart<=6?_owner._focusPart-3:5+(_owner._focusPart-7)*2;
                    return _owner.Child(_owner.BaseChildCount+index)??this;
                }
                if(!_owner.CalendarVisible)return this;
                if(_owner._focusPart>0)return _owner.Child(2+_owner._focusPart);
                DateTime[] days=_owner.Calendar.Days;
                for(int i=0;i<days.Length;i++)if(days[i]==_owner.Calendar.SelectedDate)return _owner.Child(i+6);
                return this;
            }
            public override AccessibleObject HitTest(int x,int y)
            {
                for(int i=0;i<GetChildCount();i++){AccessibleObject c=GetChild(i);if(c.Bounds.Contains(x,y))return c;}
                return Bounds.Contains(x,y)?this:null;
            }
        }
        private sealed class WidgetChildAccessibleObject:AccessibleObject
        {
            private readonly MiniClockForm _owner;private readonly int _index;
            internal WidgetChildAccessibleObject(MiniClockForm owner,int index){_owner=owner;_index=index;}
            public override AccessibleObject Parent{get{return _owner.AccessibilityObject;}}
            public override string Name
            {
                get
                {
                    if(_index>=_owner.BaseChildCount)return _owner.WorkspaceChildName(_index-_owner.BaseChildCount);
                    if(_index<3)return WidgetRenderer.AccessibleClock(_index,_owner._moments[_index]);
                    if(_index<6)return _index==3?"上个月":_index==4?"回到今天":"下个月";
                    DateTime date=_owner.Calendar.Days[_index-6];
                    return date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)+" "+TimeMath.WeekdayName(date.DayOfWeek)+(date==_owner.Calendar.Today?" 今天":"");
                }
                set{}
            }
            public override string Value{get{return _index>=_owner.BaseChildCount?Name:_index<3?Name:(_index>=6?_owner.Calendar.Days[_index-6].ToString("yyyy-MM-dd",CultureInfo.InvariantCulture):"");}set{}}
            public override AccessibleRole Role{get{return _index>=_owner.BaseChildCount?_owner.WorkspaceChildRole(_index-_owner.BaseChildCount):_index<3?AccessibleRole.StaticText:_index<6?AccessibleRole.PushButton:AccessibleRole.Cell;}}
            public override string DefaultAction{get{return _index>=_owner.BaseChildCount?"执行":_index<3?"打开完整界面":_index<6?"按下":"选择日期";}}
            public override AccessibleStates State
            {
                get
                {
                    if(_index>=_owner.AccessibleChildCount)return AccessibleStates.Invisible|AccessibleStates.Unavailable;
                    if(_index>=_owner.BaseChildCount)return AccessibleStates.Focusable|AccessibleStates.ReadOnly|(_owner.ContainsFocus && _owner._keyboardFocus && _owner.AccessibilityObject.GetFocused()==this?AccessibleStates.Focused:AccessibleStates.None);
                    if(_index<3)return AccessibleStates.ReadOnly;
                    AccessibleStates state=AccessibleStates.Focusable|AccessibleStates.ReadOnly;
                    if(_index>=6 && _owner.Calendar.Days[_index-6]==_owner.Calendar.SelectedDate)
                        state|=AccessibleStates.Selected|(_owner._keyboardFocus && _owner._focusPart==0 && _owner.ContainsFocus?AccessibleStates.Focused:AccessibleStates.None);
                    if(_index>=3 && _index<6 && _owner._keyboardFocus && _owner.ContainsFocus && _owner._focusPart==_index-2)
                        state|=AccessibleStates.Focused;
                    return state;
                }
            }
            public override Rectangle Bounds
            {
                get
                {
                    if(!_owner.IsHandleCreated || !_owner.Visible || _index>=_owner.AccessibleChildCount)return Rectangle.Empty;
                    if(_index>=_owner.BaseChildCount)return _owner.WorkspaceChildBounds(_index-_owner.BaseChildCount);
                    if(_index>=3 && !_owner.CalendarVisible)return Rectangle.Empty;
                    RectangleF r=_index<3?_owner._renderer.ClockBounds(_index):_index==3?_owner._renderer.PreviousMonth:_index==4?_owner._renderer.TodayButton:_index==5?_owner._renderer.NextMonth:_owner._renderer.CellBounds(_index-6);
                    return _owner.ScreenBounds(r);
                }
            }
            public override void DoDefaultAction()
            {
                if(_owner.InvokeRequired){_owner.BeginInvoke(new MethodInvoker(DoDefaultAction));return;}
                if(_index>=_owner.BaseChildCount){_owner.WorkspaceChildAction(_index-_owner.BaseChildCount);return;}
                if(_index<3)_owner.RequestExpand();else if(_index==3)_owner.MoveCalendarMonth(-1);else if(_index==4)_owner.GoToToday();else if(_index==5)_owner.MoveCalendarMonth(1);
                else {_owner.Calendar.SelectDate(_owner.Calendar.Days[_index-6]);_owner._keyboardFocus=true;_owner.RefreshSurface();}
            }
        }
        private string WorkspaceChildName(int index)
        {
            WorkspaceCardView view=BuildWorkspaceView();
            if(index==0)return "番茄钟："+view.PlanName+"，"+(FocusTimer.Status==FocusStatus.Running?"计时中":FocusTimer.Status==FocusStatus.Paused?"已暂停":FocusTimer.Status==FocusStatus.Completed?"已完成":"未开始")+"，"+view.StageSummary+"，剩余 "+view.Countdown;
            if(index==1)return view.PrimaryAction+"专注计时";if(index==2)return "重置专注计时";if(index==3)return "查看与编辑全部日程";
            if(view.CanToggleAgenda && index==4+view.Rows.Length*2)return view.AgendaToggleText;
            int row=(index-4)/2;if(row>=view.Rows.Length)return "";
            PlannerAgendaItem item=view.Rows[row];
            return index%2==0?item.Title+"，"+WidgetRenderer.AgendaDetail(item)+(string.IsNullOrWhiteSpace(item.Detail)?"":"，"+item.Detail):(item.IsCourse?(string.IsNullOrEmpty(item.Folder)?"查看日程：":"打开课程文件夹："):item.Completed?"撤回完成：":"标记完成：")+item.Title;
        }
        private AccessibleRole WorkspaceChildRole(int index)
        {
            BuildWorkspaceView();
            if(_workspaceView.CanToggleAgenda && index==4+_workspaceView.Rows.Length*2)return AccessibleRole.PushButton;
            return index==0 || index>=4 && index%2==0?AccessibleRole.StaticText:AccessibleRole.PushButton;
        }
        private Rectangle WorkspaceChildBounds(int index)
        {
            BuildWorkspaceView();
            RectangleF r=_workspaceView.CanToggleAgenda && index==4+_workspaceView.Rows.Length*2?_renderer.AgendaToggleBounds(CalendarVisible,_workspaceView.Rows.Length):index==0?_renderer.FocusInfoBounds(CalendarVisible):index==1?_renderer.FocusStartBounds(CalendarVisible):index==2?_renderer.FocusResetBounds(CalendarVisible):index==3?_renderer.PlannerEditBounds(CalendarVisible):index%2==0?_renderer.AgendaRowBounds(CalendarVisible,(index-4)/2):_renderer.AgendaActionBounds(CalendarVisible,(index-4)/2);
            return ScreenBounds(r);
        }
        private Rectangle ScreenBounds(RectangleF logical)
        {
            // Shared edges must round to one pixel coordinate. Rounding Y and
            // height independently can overlap adjacent rows at fractional zoom.
            float scale=_renderer.Scale;
            return RectangleToScreen(Rectangle.FromLTRB((int)Math.Round(logical.Left*scale),(int)Math.Round(logical.Top*scale),
                (int)Math.Round(logical.Right*scale),(int)Math.Round(logical.Bottom*scale)));
        }
        private void WorkspaceChildAction(int index)
        {
            BuildWorkspaceView();
            if(_workspaceView.CanToggleAgenda && index==4+_workspaceView.Rows.Length*2)SetAgendaExpanded(!_agendaExpanded);
            else if(index==1)ToggleFocus();else if(index==2)ResetFocus();else if(index==3)RequestAgenda();else if(index>=4 && index%2==0)RequestAgendaRow((index-4)/2);else if(index>=5)ActOnAgenda((index-4)/2);
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing)
            {
                _ready=false;
                ZoneCatalog.Changed-=CitiesChanged;
                if(_clockTimer!=null)_clockTimer.Dispose();
                if(_usePreferences)
                {
                    try{FocusTimer.Pause();FocusTimer.Save();}catch(IOException){}catch(UnauthorizedAccessException){}
                }
                if(_tray!=null){_tray.Visible=false;_tray.Dispose();}
                if(_actions!=null)_actions.Dispose();
                _agendaTip.Dispose();
                _surface.Dispose();_renderer.Dispose();
                if(_applicationIcon!=null)_applicationIcon.Dispose();
                if(_isolatedFocusFile!=null && File.Exists(_isolatedFocusFile)){try{File.Delete(_isolatedFocusFile);}catch(IOException){}catch(UnauthorizedAccessException){}}
            }
            base.Dispose(disposing);
        }
    }
}
