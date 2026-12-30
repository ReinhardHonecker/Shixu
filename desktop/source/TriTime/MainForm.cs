using System;
using System.Drawing;
using System.Linq;
using System.IO;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace TriTime
{
	public sealed class MainForm : Form
	{
		private enum WorkspacePage
		{
			Single,
			Interval,
			Common
		}

		private sealed class ClockNumber : NumericUpDown
		{
			protected override void UpdateEditText()
			{
				Text = base.Value.ToString("00", CultureInfo.InvariantCulture);
			}
		}

		private class SurfacePanel : RoundedPanel
		{
			private Color _accentColor = Color.Transparent;

			private bool _drawAccent;

			public Color AccentColor
			{
				get
				{
					return _accentColor;
				}
				set
				{
					_accentColor = value;
					Invalidate();
				}
			}

			public bool DrawAccent
			{
				get
				{
					return _drawAccent;
				}
				set
				{
					_drawAccent = value;
					Invalidate();
				}
			}

			public SurfacePanel()
			{
				DoubleBuffered = true;
				base.ResizeRedraw = true;
				BackColor = Surface;
				CornerRadius = 10;
			}

			protected override void OnPaint(PaintEventArgs e)
			{
				base.OnPaint(e);
				if (_drawAccent)
				{
					using (SolidBrush brush = new SolidBrush(_accentColor))
					{
						float scale = e.Graphics.DpiX / 96f;
						e.Graphics.FillRectangle(brush, scale, 12 * scale, 3 * scale, Math.Max(0, base.Height - 24 * scale));
					}
				}
			}
		}

		private sealed class LiveCard : SurfacePanel
		{
			private readonly Label _nameLabel, _badge;
			private readonly Label _timeLabel;

			private readonly Label _dateLabel;

			private readonly Label _metaLabel;

			public ZoneDefinition Zone { get; private set; }

			public LiveCard(ZoneDefinition zone, int slot, bool isLocal, Font nameFont, Font clockFont, Font metaFont, Font badgeFont)
			{
				Zone = zone;
				Dock = DockStyle.Fill;
				base.Margin = new Padding(0);
				base.Padding = new Padding(5, 1, 1, 1);
				Color cardBack = BlendWithWhite(Color.FromArgb(ZoneCatalog.Accent(slot)), 0.97);
				BackColor = cardBack;
				base.AccentColor = Color.FromArgb(ZoneCatalog.Accent(slot));
				base.BorderColor = (isLocal ? Color.FromArgb(160, 199, 188) : Line);
				base.DrawAccent = true;
				TableLayoutPanel tableLayoutPanel = new TableLayoutPanel
				{
					Dock = DockStyle.Fill,
					BackColor = Surface,
					Margin = new Padding(0),
					Padding = new Padding(20, 14, 18, 14),
					ColumnCount = 1,
					RowCount = 4,
					ColumnStyles =
					{
						new ColumnStyle(SizeType.Percent, 100f)
					},
					RowStyles =
					{
						new RowStyle(SizeType.Absolute, 26f),
						new RowStyle(SizeType.Percent, 100f),
						new RowStyle(SizeType.Absolute, 22f),
						new RowStyle(SizeType.Absolute, 22f)
					}
				};
				TableLayoutPanel tableLayoutPanel2 = new TableLayoutPanel
				{
					Dock = DockStyle.Fill,
					BackColor = Surface,
					Margin = new Padding(0),
					ColumnCount = 2,
					RowCount = 1,
					RowStyles =
					{
						new RowStyle(SizeType.Percent, 100f)
					},
					ColumnStyles =
					{
						new ColumnStyle(SizeType.Percent, 100f),
						new ColumnStyle(SizeType.AutoSize)
					}
				};
				Label control = new Label
				{
					Text = zone.FullName,
					Font = nameFont,
					ForeColor = Color.FromArgb(ZoneCatalog.Accent(slot)),
					BackColor = Surface,
					AutoSize = false,
					AutoEllipsis = true,
					Dock = DockStyle.Fill,
					Margin = new Padding(0),
					TextAlign = ContentAlignment.MiddleLeft,
					Padding = new Padding(0)
				};
				Label control2 = new Label
				{
					Text = "本地",
					Font = badgeFont,
					BackColor = LocalGreenBack,
					ForeColor = LocalGreen,
					AutoSize = true,
					Padding = new Padding(8, 2, 8, 2),
					Margin = new Padding(8, 2, 0, 0),
					TextAlign = ContentAlignment.MiddleCenter,
					Anchor = (AnchorStyles.Top | AnchorStyles.Right),
					Visible = isLocal
				};
				_nameLabel=control;
				_badge=control2;
				tableLayoutPanel2.Controls.Add(control, 0, 0);
				tableLayoutPanel2.Controls.Add(control2, 1, 0);
				_timeLabel = new Label();
				_timeLabel.Text = "--:--:--";
				_timeLabel.Font = clockFont;
				_timeLabel.ForeColor = Ink;
				_timeLabel.BackColor = Surface;
				_timeLabel.AutoSize = false;
				_timeLabel.Dock = DockStyle.Fill;
				_timeLabel.Margin = new Padding(0);
				_timeLabel.TextAlign = ContentAlignment.MiddleLeft;
				_timeLabel.Padding = new Padding(0);
				_dateLabel = new Label();
				_dateLabel.Text = "—";
				_dateLabel.Font = metaFont;
				_dateLabel.ForeColor = Ink;
				_dateLabel.BackColor = Surface;
				_dateLabel.AutoSize = false;
				_dateLabel.AutoEllipsis = true;
				_dateLabel.Dock = DockStyle.Fill;
				_dateLabel.Margin = new Padding(0);
				_dateLabel.TextAlign = ContentAlignment.MiddleLeft;
				_dateLabel.Padding = new Padding(0);
				_metaLabel = new Label();
				_metaLabel.Text = "—";
				_metaLabel.Font = metaFont;
				_metaLabel.ForeColor = Muted;
				_metaLabel.BackColor = Surface;
				_metaLabel.AutoSize = false;
				_metaLabel.AutoEllipsis = true;
				_metaLabel.Dock = DockStyle.Fill;
				_metaLabel.Margin = new Padding(0);
				_metaLabel.TextAlign = ContentAlignment.MiddleLeft;
				_metaLabel.Padding = new Padding(0);
				tableLayoutPanel.Controls.Add(tableLayoutPanel2, 0, 0);
				tableLayoutPanel.Controls.Add(_timeLabel, 0, 1);
				tableLayoutPanel.Controls.Add(_dateLabel, 0, 2);
				tableLayoutPanel.Controls.Add(_metaLabel, 0, 3);
				tableLayoutPanel.BackColor = cardBack;
				tableLayoutPanel2.BackColor = cardBack;
				control.BackColor = cardBack;
				_timeLabel.BackColor = cardBack;
				_dateLabel.BackColor = cardBack;
				_metaLabel.BackColor = cardBack;
				base.Controls.Add(tableLayoutPanel);
			}

			public void BindCity(ZoneDefinition zone, bool local)
			{
				Zone=zone;
				_nameLabel.Text=zone.FullName;
				_nameLabel.AccessibleName=zone.FullName;
				_badge.Visible=local;
				BorderColor=local?Color.FromArgb(160,199,188):Line;
			}

			public void UpdateMoment(ZoneMoment moment)
			{
				string text = TimeMath.FormatTimeWithSeconds(moment.Wall);
				string text2 = TimeMath.FormatDateWithWeekday(moment.Wall.Date);
				string text3 = TimeMath.FormatOffset(moment.Offset) + " · " + moment.DaylightLabel;
				if (_timeLabel.Text != text)
				{
					_timeLabel.Text = text;
				}
				if (_dateLabel.Text != text2)
				{
					_dateLabel.Text = text2;
				}
				if (_metaLabel.Text != text3)
				{
					_metaLabel.Text = text3;
				}
			}
		}

		private sealed class CommonReferenceTime
		{
			public ZoneDefinition Zone { get; private set; }

			public int Hour { get; private set; }

			public int Minute { get; private set; }

			public CommonReferenceTime(ZoneDefinition zone, int hour, int minute)
			{
				Zone = zone;
				Hour = hour;
				Minute = minute;
			}
		}

		private static readonly Color PageBack = Color.FromArgb(245, 247, 245);

		private static readonly Color Surface = Color.White;

		private static readonly Color Ink = Color.FromArgb(27, 48, 48);

		private static readonly Color Muted = Color.FromArgb(91, 112, 112);

		private static readonly Color Line = Color.FromArgb(226, 233, 230);

		private static readonly Color Accent = Color.FromArgb(18, 103, 99);

		private static readonly Color HeaderCellBack = Color.FromArgb(242, 246, 244);

		private static readonly Color RowAlt = Color.FromArgb(250, 252, 250);

		private static readonly Color LocalGreen = Color.FromArgb(18, 103, 99);

		private static readonly Color LocalGreenBack = Color.FromArgb(225, 241, 235);

		private static readonly Color InfoBack = Color.FromArgb(237, 247, 243);

		private static readonly Color InfoBorder = Color.FromArgb(214, 233, 225);

		private static readonly Color InfoText = Color.FromArgb(34, 102, 87);

		private static readonly Color WarnBack = Color.FromArgb(255, 251, 235);

		private static readonly Color WarnBorder = Color.FromArgb(253, 216, 143);

		private static readonly Color WarnText = Color.FromArgb(146, 64, 14);

		private static readonly Color NavSelectedBack = Color.FromArgb(230, 242, 236);

		private Button _copyButton;

		private Button _miniModeButton;

		private MiniClockForm _miniWindow;

		internal bool UseWidgetPreferences = true;
		private readonly bool _persistSource;
		internal Action ExternalWidgetRequest;
		private bool _hostUiActive = true;
		internal void SetHostUiActivity(bool active) { _hostUiActive = active; UpdateClockActivity(); }

		private bool _miniMode;

		public bool IsMiniMode { get { return _miniMode; } }

		private bool _shuttingDown;

		private TableLayoutPanel _rootLayout;

		private Panel _rootScroll;

		private ZoneDefinition _localZone;

		private ZoneDefinition _sourceZone;

		private bool _sliderMode;

		private bool _useSecondOccurrence;

		private bool _suppressRefresh;

		private float _uiScale = 1f;

		private DateTime _sliderBaseDate;

		private long _lastClockSecond = -1L;

		private WorkspacePage _workspacePage;

		private string _commonDateSignature;

		private Font _fontUi;

		private Font _fontUiBold;

		private Font _fontSmall;

		private Font _fontSmallBold;

		private Font _fontButton;

		private Font _fontTitle;

		private Font _fontSectionTitle;

		private Font _fontZoneName;

		private Font _fontClock;

		private Font _fontInputTime;

		private Font _fontSliderTime;

		private Font _fontResultTime;

		private Font _fontHeaderCell;

		private ToolTip _toolTip;

		private Timer _clockTimer;

		private Label _localStatusLabel, _citySummary;
		private Control _converterHeader;

		private LiveCard[] _liveCards;

		private Panel _pageHost;

		private Panel _singlePage;

		private Panel _intervalPage;

		private Panel _commonPage;

		private Button _singleNavButton;

		private Button _intervalNavButton;

		private Button _commonNavButton;

		private ComboBox _sourceCombo;

		private Button _pickerModeButton;

		private Button _sliderModeButton;

		private Panel _pickerPanel;

		private Panel _sliderPanel;

		private DateTimePicker _datePicker;

		private ClockNumber _hourBox;

		private ClockNumber _minuteBox;

		private Button _pickerNowButton;

		private TrackBar _slider;

		private Label _sliderTimeLabel;

		private Label _sliderDateLabel;

		private Button _minusMinuteButton;

		private Button _plusMinuteButton;

		private Button _sliderNowButton;

		private SurfacePanel _banner;

		private TableLayoutPanel _bannerLayout;

		private Label _bannerLabel;

		private Button _bannerActionButton;

		private Label _utcLabel;

		private TableLayoutPanel _resultGrid;

		private Label[,] _resultLabels;

		private ZoneDefinition _intervalSourceZone;

		private ComboBox _intervalSourceCombo;

		private DateTimePicker _intervalStartDate;

		private ClockNumber _intervalStartHour;

		private ClockNumber _intervalStartMinute;

		private DateTimePicker _intervalEndDate;

		private ClockNumber _intervalEndHour;

		private ClockNumber _intervalEndMinute;

		private Button _intervalNowButton;

		private bool _intervalUseSecondOccurrence, _intervalEndLater;

		private SurfacePanel _intervalBanner;

		private TableLayoutPanel _intervalBannerLayout;

		private Label _intervalBannerLabel;

		private Button _intervalBannerActionButton, _intervalEndActionButton;

		private Label _intervalSummaryLabel;

		private TableLayoutPanel _intervalResultGrid;

		private Label[,] _intervalResultLabels;

		private Panel _commonScroll;

		private TableLayoutPanel _commonTable;

		private Label _commonDateLabel;

		private Label[,] _commonLabels;

		private CommonReferenceTime[] _commonTimes;

		[DllImport("user32.dll")]
		private static extern uint GetDpiForWindow(IntPtr hwnd);

		[DllImport("user32.dll")]
		private static extern uint GetDpiForSystem();

		public MainForm():this(true){}

		internal MainForm(bool usePreferences)
		{
			_persistSource=usePreferences;
			_suppressRefresh = true;
			CreateFonts();
			base.AutoScaleMode = AutoScaleMode.None;
			_uiScale = DetermineUiScale();
			BackColor = PageBack;
			base.ClientSize = new Size(1120, 790);
			MinimumSize = new Size(980, 680);
			base.StartPosition = FormStartPosition.CenterScreen;
			Text = AppIdentity.ConverterTitle;
			DoubleBuffered = true;
			Font = _fontUi;
			try
			{
				base.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
			}
			catch
			{
			}
			_toolTip = new ToolTip();
			_toolTip.AutoPopDelay = 12000;
			_toolTip.InitialDelay = 350;
			_toolTip.ReshowDelay = 100;
			_localZone = ZoneCatalog.LocalSelection(DateTimeOffset.UtcNow);
			_sourceZone = (_persistSource ? LoadPreferredSource() : null) ?? (_localZone ?? ZoneCatalog.All[0]);
			_intervalSourceZone = _sourceZone;
			BuildUi();
			ApplyDpiScaling(this);
			Rectangle workArea = Screen.FromControl(this).WorkingArea;
			MinimumSize = new Size(Math.Min(S(980), workArea.Width - 24), Math.Min(S(680), workArea.Height - 24));
			base.Size = new Size(Math.Min(S(1120) + 16, workArea.Width - 40), Math.Min(S(790) + 40, workArea.Height - 40));
			LayoutRoot();
			PopulateSources();
			WireEvents();
			DateTimeOffset utcNow = DateTimeOffset.UtcNow;
			SeedInputs(utcNow);
			SeedIntervalInputs(utcNow);
			_suppressRefresh = false;
			UpdateLiveClocks(utcNow);
			UpdateLocalStatus(utcNow);
			UpdateModeButtonStyles();
			RefreshConversion();
			RefreshInterval();
			RefreshCommonTable(utcNow);
			SelectWorkspacePage(WorkspacePage.Single);
			StartClock();
			ZoneCatalog.Changed += ReloadCities;
		}

		private float DetermineUiScale()
		{
			try
			{
				uint dpiForWindow = GetDpiForWindow(base.Handle);
				if (dpiForWindow >= 96)
				{
					return ClampScale((float)dpiForWindow / 96f);
				}
			}
			catch
			{
			}
			try
			{
				uint dpiForSystem = GetDpiForSystem();
				if (dpiForSystem >= 96)
				{
					return ClampScale((float)dpiForSystem / 96f);
				}
			}
			catch
			{
			}
			try
			{
				using (Graphics graphics = CreateGraphics())
				{
					if (graphics.DpiX >= 96f)
					{
						return ClampScale(graphics.DpiX / 96f);
					}
				}
			}
			catch
			{
			}
			return 1f;
		}

		private static float ClampScale(float scale)
		{
			if (scale < 1f)
			{
				return 1f;
			}
			if (scale > 3f)
			{
				return 3f;
			}
			return scale;
		}

		private int S(int value)
		{
			return (int)Math.Round((float)value * _uiScale);
		}

		private Padding ScalePadding(Padding padding)
		{
			return new Padding(S(padding.Left), S(padding.Top), S(padding.Right), S(padding.Bottom));
		}

		private void ApplyDpiScaling(Control parent)
		{
			for (int i = 0; i < parent.Controls.Count; i++)
			{
				Control control = parent.Controls[i];
				control.Margin = ScalePadding(control.Margin);
				control.Padding = ScalePadding(control.Padding);
				if ((!(control is Label) || !control.AutoSize) && (!(control is FlowLayoutPanel) || !control.AutoSize))
				{
					control.Width = S(control.Width);
					control.Height = S(control.Height);
				}
				control.Location = new Point(S(control.Left), S(control.Top));
				if (control.MinimumSize != Size.Empty)
				{
					control.MinimumSize = new Size(S(control.MinimumSize.Width), S(control.MinimumSize.Height));
				}
				if (control.MaximumSize != Size.Empty)
				{
					control.MaximumSize = new Size(S(control.MaximumSize.Width), S(control.MaximumSize.Height));
				}
				TableLayoutPanel tableLayoutPanel = control as TableLayoutPanel;
				if (tableLayoutPanel != null)
				{
					for (int j = 0; j < tableLayoutPanel.ColumnStyles.Count; j++)
					{
						ColumnStyle columnStyle = tableLayoutPanel.ColumnStyles[j];
						if (columnStyle.SizeType == SizeType.Absolute)
						{
							columnStyle.Width *= _uiScale;
						}
					}
					for (int k = 0; k < tableLayoutPanel.RowStyles.Count; k++)
					{
						RowStyle rowStyle = tableLayoutPanel.RowStyles[k];
						if (rowStyle.SizeType == SizeType.Absolute)
						{
							rowStyle.Height *= _uiScale;
						}
					}
				}
				ApplyDpiScaling(control);
			}
		}

		protected override void OnFormClosed(FormClosedEventArgs e)
		{
			if (_clockTimer != null)
			{
				_clockTimer.Stop();
				_clockTimer.Dispose();
				_clockTimer = null;
			}
			base.OnFormClosed(e);
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				ZoneCatalog.Changed -= ReloadCities;
				_shuttingDown = true;
				if (_miniWindow != null) { _miniWindow.Dispose(); _miniWindow = null; }
				if (_clockTimer != null) { _clockTimer.Dispose(); _clockTimer = null; }
				if (_toolTip != null) { _toolTip.Dispose(); _toolTip = null; }
			}
			base.Dispose(disposing);
		}

		internal void EnterMiniMode()
		{
			if (_shuttingDown || IsDisposed) return;
			if (ExternalWidgetRequest != null) { ExternalWidgetRequest(); return; }
			if (_miniWindow == null || _miniWindow.IsDisposed)
			{
				_miniWindow = new MiniClockForm(UseWidgetPreferences);
				_miniWindow.ExpandRequested += delegate { ExitMiniMode(); };
				_miniWindow.ExitRequested += delegate { Close(); };
				_miniWindow.RevealRequested += delegate { EnterMiniMode(); };
				Rectangle area = Screen.FromControl(this).WorkingArea;
				if (!_miniWindow.HasUserPosition)
					_miniWindow.Location = new Point(Math.Max(area.Left, Math.Min(Left, area.Right - _miniWindow.Width)), Math.Max(area.Top, Math.Min(Top, area.Bottom - _miniWindow.Height)));
			}
			_miniMode = true;
			if (_miniWindow.WindowState == FormWindowState.Minimized) _miniWindow.WindowState = FormWindowState.Normal;
			_miniWindow.Show();
			Hide();
			_miniWindow.Activate();
		}

		private void ExitMiniMode()
		{
			if (_shuttingDown || IsDisposed || Disposing) return;
			_miniMode = false;
			if (_miniWindow != null && !_miniWindow.IsDisposed) _miniWindow.Hide();
			if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
			Show();
			Activate();
			_miniModeButton.Focus();
		}

		private void CreateFonts()
		{
			_fontUi = CreateUiFont(10.5f, FontStyle.Regular);
			_fontUiBold = CreateUiFont(10.5f, FontStyle.Bold);
			_fontSmall = CreateUiFont(9.5f, FontStyle.Regular);
			_fontSmallBold = CreateUiFont(9.5f, FontStyle.Bold);
			_fontButton = CreateUiFont(10f, FontStyle.Bold);
			_fontTitle = CreateUiFont(23f, FontStyle.Bold);
			_fontSectionTitle = CreateUiFont(11f, FontStyle.Bold);
			_fontZoneName = CreateUiFont(11f, FontStyle.Bold);
			_fontHeaderCell = CreateUiFont(9.5f, FontStyle.Bold);
			_fontClock = CreateMonoFont(29f, FontStyle.Bold);
			_fontInputTime = CreateMonoFont(13f, FontStyle.Bold);
			_fontSliderTime = CreateMonoFont(22f, FontStyle.Bold);
			_fontResultTime = CreateMonoFont(14f, FontStyle.Bold);
		}

		private static Font CreateUiFont(float size, FontStyle style)
		{
			try
			{
				return DesktopStyle.Ui(size, style);
			}
			catch
			{
				return new Font(SystemFonts.MessageBoxFont.FontFamily, size, style, GraphicsUnit.Point);
			}
		}

		private static Font CreateMonoFont(float size, FontStyle style)
		{
			try
			{
				return DesktopStyle.Numbers(size, (style & FontStyle.Bold) != 0);
			}
			catch
			{
				return new Font(SystemFonts.MessageBoxFont.FontFamily, size, style, GraphicsUnit.Point);
			}
		}

		private void BuildUi()
		{
			SuspendLayout();
			TableLayoutPanel tableLayoutPanel = new TableLayoutPanel();
			_rootLayout = tableLayoutPanel;
			tableLayoutPanel.Dock = DockStyle.Top;
			tableLayoutPanel.BackColor = PageBack;
			tableLayoutPanel.Margin = new Padding(0);
			tableLayoutPanel.Padding = new Padding(28, 20, 28, 12);
			tableLayoutPanel.ColumnCount = 1;
			tableLayoutPanel.RowCount = 7;
			tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
			tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 64f));
			tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 12f));
			tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 144f));
			tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 16f));
			tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
			tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 10f));
			tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 24f));
			_converterHeader=BuildHeader();
			tableLayoutPanel.Controls.Add(_converterHeader, 0, 0);
			tableLayoutPanel.Controls.Add(BuildLiveCards(), 0, 2);
			tableLayoutPanel.Controls.Add(BuildWorkspace(), 0, 4);
			tableLayoutPanel.Controls.Add(BuildFooter(), 0, 6);
			_rootScroll = new Panel();
			_rootScroll.Dock = DockStyle.Fill;
			_rootScroll.BackColor = PageBack;
			_rootScroll.AutoScroll = true;
			_rootScroll.Controls.Add(tableLayoutPanel);
			_rootScroll.Resize += delegate { LayoutRoot(); };
			base.Controls.Add(_rootScroll);
			ResumeLayout(false);
			PerformLayout();
		}

		internal void UseEmbeddedLayout()
		{
			// The outer navigation already names this page and contains the widget action.
			_converterHeader.Visible=false;
			_rootLayout.RowStyles[0].Height=0;
			_rootLayout.RowStyles[1].Height=0;
			_rootLayout.Padding=new Padding(S(12),S(8),S(12),S(9));
			LayoutRoot();
		}

		private void LayoutRoot()
		{
			if (_rootScroll == null || _rootLayout == null) return;
			_rootLayout.Height = Math.Max(_rootScroll.ClientSize.Height, S(TopLevel?750:658));
		}

		private static string PreferencesFile
		{
			get { return Path.Combine(RuntimeProfile.DataRoot, "source.txt"); }
		}

		private static ZoneDefinition LoadPreferredSource()
		{
			try
			{
				if (!File.Exists(PreferencesFile)) return null;
				string key = File.ReadAllText(PreferencesFile).Trim();
				ZoneDefinition preferred = ZoneCatalog.FindByKey(key);
				// Legacy keys are resolved in memory. Opening the converter never writes to disk.
				return preferred;
			}
			catch { return null; }
		}

		private static void SavePreferredSource(ZoneDefinition source)
		{
			try
			{
				Directory.CreateDirectory(Path.GetDirectoryName(PreferencesFile));
				File.WriteAllText(PreferencesFile, source.Key);
			}
			catch { }
		}

		protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
		{
			if (keyData == (Keys.Control | Keys.M)) { EnterMiniMode(); return true; }
			if (keyData == (Keys.Control | Keys.Shift | Keys.C)) { CopyCurrentResults(); return true; }
			if (keyData == (Keys.Control | Keys.D1)) { SelectWorkspacePage(WorkspacePage.Single); return true; }
			if (keyData == (Keys.Control | Keys.D2)) { SelectWorkspacePage(WorkspacePage.Interval); return true; }
			if (keyData == (Keys.Control | Keys.D3)) { SelectWorkspacePage(WorkspacePage.Common); return true; }
			return base.ProcessCmdKey(ref msg, keyData);
		}

		private void CopyCurrentResults()
		{
			StringBuilder text = new StringBuilder();
			if (_workspacePage == WorkspacePage.Single)
			{
				text.AppendLine(AppIdentity.Name + " · 单点换算");
				text.AppendLine(_utcLabel.Text);
				text.AppendLine(_bannerLabel.Text);
				for (int row = 0; row < 3; row++)
				{
					for (int col = 0; col < 6; col++) { if (col > 0) text.Append("  "); text.Append(_resultLabels[row, col].Text); }
					text.AppendLine();
				}
			}
			else if (_workspacePage == WorkspacePage.Interval)
			{
				text.AppendLine(AppIdentity.Name + " · 区间对比");
				text.AppendLine(_intervalSummaryLabel.Text);
				text.AppendLine(_intervalBannerLabel.Text);
				for (int row = 0; row < 3; row++)
				{
					for (int col = 0; col < 5; col++) { if (col > 0) text.Append("  "); text.Append(_intervalResultLabels[row, col].Text); }
					text.AppendLine();
				}
			}
			else
			{
				text.AppendLine(AppIdentity.Name + " · 常用对照");
				text.AppendLine(_commonDateLabel.Text);
				text.AppendLine("参照地点\t" + string.Join("\t", ZoneCatalog.All.Select(z=>z.PlaceName)));
				for (int row = 0; row < _commonTimes.Length; row++)
				{
					for (int col = 1; col < 5; col++) { if (col > 1) text.Append('\t'); text.Append(_commonLabels[row, col].Text); }
					text.AppendLine();
				}
			}
			try
			{
				Clipboard.SetText(text.ToString());
				_copyButton.Text = "已复制";
				Timer timer = new Timer();
				timer.Interval = 1800;
				timer.Tick += delegate { if (!_copyButton.IsDisposed) _copyButton.Text = "复制结果"; timer.Stop(); timer.Dispose(); };
				timer.Start();
			}
			catch (ExternalException) { MessageBox.Show(this, "剪贴板正在使用中，请稍后再试。", AppIdentity.Name, MessageBoxButtons.OK, MessageBoxIcon.Information); }
		}

		private Control BuildHeader()
		{
			TableLayoutPanel tableLayoutPanel = new TableLayoutPanel();
			tableLayoutPanel.Dock = DockStyle.Fill;
			tableLayoutPanel.BackColor = PageBack;
			tableLayoutPanel.Margin = new Padding(0);
			tableLayoutPanel.ColumnCount = 2;
			tableLayoutPanel.RowCount = 1;
			tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 53f));
			tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 47f));
			tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
			Panel panel = new Panel();
			panel.Dock = DockStyle.Fill;
			panel.Margin = new Padding(0);
			panel.BackColor = PageBack;
			Label label = new Label();
			label.AutoSize = true;
			label.BackColor = PageBack;
			label.Font = _fontTitle;
			label.ForeColor = Ink;
			label.Location = new Point(0, 0);
			label.Margin = new Padding(0);
			label.Text = AppIdentity.Name + "  时区换算";
			Label label2 = new Label();
			label2.AutoSize = true;
			label2.BackColor = PageBack;
			label2.Font = _fontSmall;
			label2.ForeColor = Muted;
			label2.Location = new Point(1, 43);
			label2.Margin = new Padding(0);
			_citySummary=label2;
			label2.Text = CitySummary();
			panel.Controls.Add(label);
			panel.Controls.Add(label2);
			_localStatusLabel = new Label();
			_localStatusLabel.Dock = DockStyle.Fill;
			_localStatusLabel.AutoSize = false;
			_localStatusLabel.AutoEllipsis = true;
			_localStatusLabel.BackColor = PageBack;
			_localStatusLabel.Font = _fontSmallBold;
			_localStatusLabel.ForeColor = LocalGreen;
			_localStatusLabel.Margin = new Padding(12, 0, 0, 0);
			_localStatusLabel.TextAlign = ContentAlignment.MiddleRight;
			_localStatusLabel.Text = "● 正在识别本机时区…";
			tableLayoutPanel.Controls.Add(panel, 0, 0);
			TableLayoutPanel right = new TableLayoutPanel();
			right.Dock = DockStyle.Fill;
			right.Margin = new Padding(0);
			right.BackColor = PageBack;
			right.ColumnCount = 1;
			right.RowCount = 2;
			right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
			right.RowStyles.Add(new RowStyle(SizeType.Absolute, 36f));
			right.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
			_miniModeButton = MakeSecondaryButton("小窗模式", 116);
			_miniModeButton.Name = "MiniModeButton";
			_miniModeButton.AccessibleName = "进入三地时钟小窗，快捷键 Ctrl+M";
			_miniModeButton.Font = _fontButton;
			_miniModeButton.ForeColor = Accent;
			_miniModeButton.Anchor = AnchorStyles.Right;
			_miniModeButton.Click += delegate { EnterMiniMode(); };
			_toolTip.SetToolTip(_miniModeButton, "打开无边框三地时钟卡片（Ctrl+M）。拖动移动，双击或 Esc 返回，右键打开菜单。");
			right.Controls.Add(_miniModeButton, 0, 0);
			right.Controls.Add(_localStatusLabel, 0, 1);
			tableLayoutPanel.Controls.Add(right, 1, 0);
			return tableLayoutPanel;
		}

		private Control BuildLiveCards()
		{
			TableLayoutPanel tableLayoutPanel = new TableLayoutPanel();
			tableLayoutPanel.Dock = DockStyle.Fill;
			tableLayoutPanel.BackColor = PageBack;
			tableLayoutPanel.Margin = new Padding(0);
			tableLayoutPanel.ColumnCount = 3;
			tableLayoutPanel.RowCount = 1;
			tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
			for (int i = 0; i < 3; i++)
			{
				tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.333f));
			}
			_liveCards = new LiveCard[3];
			for (int j = 0; j < ZoneCatalog.All.Count; j++)
			{
				ZoneDefinition zoneDefinition = ZoneCatalog.All[j];
				LiveCard liveCard = new LiveCard(zoneDefinition, j, zoneDefinition == _localZone, _fontZoneName, _fontClock, _fontSmall, _fontSmallBold);
				switch (j)
				{
				case 0:
					liveCard.Margin = new Padding(0, 0, 6, 0);
					break;
				case 1:
					liveCard.Margin = new Padding(6, 0, 6, 0);
					break;
				default:
					liveCard.Margin = new Padding(6, 0, 0, 0);
					break;
				}
				_liveCards[j] = liveCard;
				tableLayoutPanel.Controls.Add(liveCard, j, 0);
			}
			return tableLayoutPanel;
		}

		private Control BuildSourceRow()
		{
			TableLayoutPanel tableLayoutPanel = new TableLayoutPanel();
			tableLayoutPanel.Dock = DockStyle.Fill;
			tableLayoutPanel.BackColor = Surface;
			tableLayoutPanel.Margin = new Padding(0);
			tableLayoutPanel.ColumnCount = 4;
			tableLayoutPanel.RowCount = 1;
			tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 266f));
			tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
			tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
			Label label = MakeLabel("输入地点", _fontSmall, Muted, ContentAlignment.MiddleLeft);
			label.AutoSize = true;
			label.Margin = new Padding(0, 0, 10, 0);
			label.Anchor = AnchorStyles.Left;
			_sourceCombo = new ComboBox();
			_sourceCombo.Name = "SourceSelector";
			_sourceCombo.AccessibleName = "换算地点";
			_sourceCombo.DropDownStyle = ComboBoxStyle.DropDownList;
			_sourceCombo.FlatStyle = FlatStyle.Standard;
			_sourceCombo.Font = _fontUi;
			_sourceCombo.Width = 252;
			_sourceCombo.Margin = new Padding(0, 2, 8, 2);
			_sourceCombo.Anchor = AnchorStyles.Left;
			FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel();
			flowLayoutPanel.AutoSize = true;
			flowLayoutPanel.WrapContents = false;
			flowLayoutPanel.FlowDirection = FlowDirection.LeftToRight;
			flowLayoutPanel.BackColor = Surface;
			flowLayoutPanel.Margin = new Padding(0);
			flowLayoutPanel.Anchor = AnchorStyles.Right;
			_pickerModeButton = MakeTabButton("指定日期时间", 132);
			_pickerModeButton.Name = "PickerModeButton";
			_pickerModeButton.AccessibleName = "指定日期时间模式";
			_sliderModeButton = MakeTabButton("滑动时间轴", 118);
			_sliderModeButton.Name = "SliderModeButton";
			_sliderModeButton.AccessibleName = "当天滑动时间轴模式";
			_sliderModeButton.Margin = new Padding(4, 0, 0, 0);
			flowLayoutPanel.Controls.Add(_pickerModeButton);
			flowLayoutPanel.Controls.Add(_sliderModeButton);
			tableLayoutPanel.Controls.Add(label, 0, 0);
			tableLayoutPanel.Controls.Add(_sourceCombo, 1, 0);
			tableLayoutPanel.Controls.Add(flowLayoutPanel, 3, 0);
			return tableLayoutPanel;
		}

		private Control BuildInputHost()
		{
			Panel panel = new Panel();
			panel.Dock = DockStyle.Fill;
			panel.Margin = new Padding(0);
			panel.BackColor = Surface;
			_sliderPanel = BuildSliderPanel();
			_pickerPanel = BuildPickerPanel();
			panel.Controls.Add(_sliderPanel);
			panel.Controls.Add(_pickerPanel);
			_sliderPanel.Visible = false;
			_pickerPanel.Visible = true;
			return panel;
		}

		private Panel BuildPickerPanel()
		{
			Panel panel = new Panel();
			panel.Dock = DockStyle.Fill;
			panel.Margin = new Padding(0);
			panel.BackColor = Surface;
			TableLayoutPanel tableLayoutPanel = new TableLayoutPanel();
			tableLayoutPanel.Dock = DockStyle.Fill;
			tableLayoutPanel.BackColor = Surface;
			tableLayoutPanel.Margin = new Padding(0);
			tableLayoutPanel.ColumnCount = 10;
			tableLayoutPanel.RowCount = 1;
			tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
			Label label = MakeLabel("日期", _fontSmall, Muted, ContentAlignment.MiddleLeft);
			label.AutoSize = true;
			label.Margin = new Padding(0, 0, 8, 0);
			label.Anchor = AnchorStyles.Left;
			_datePicker = new DateTimePicker();
			_datePicker.Name = "DatePicker";
			_datePicker.AccessibleName = "日期";
			_datePicker.Font = _fontUi;
			_datePicker.Format = DateTimePickerFormat.Custom;
			_datePicker.CustomFormat = "yyyy-MM-dd";
			_datePicker.ShowUpDown = false;
			_datePicker.MinDate = new DateTime(1970, 1, 1);
			_datePicker.MaxDate = new DateTime(2100, 12, 31);
			_datePicker.Width = 158;
			_datePicker.Margin = new Padding(0, 0, 16, 0);
			_datePicker.Anchor = AnchorStyles.Left;
			Label label2 = MakeLabel("时间", _fontSmall, Muted, ContentAlignment.MiddleLeft);
			label2.AutoSize = true;
			label2.Margin = new Padding(0, 0, 8, 0);
			label2.Anchor = AnchorStyles.Left;
			_hourBox = MakeClockNumber(23);
			_hourBox.Name = "HourInput";
			_hourBox.AccessibleName = "小时";
			_hourBox.Margin = new Padding(0, 0, 2, 0);
			_hourBox.Anchor = AnchorStyles.Left;
			Label label3 = MakeLabel(":", _fontInputTime, Ink, ContentAlignment.MiddleCenter);
			label3.AutoSize = true;
			label3.Margin = new Padding(4, 0, 4, 0);
			label3.Anchor = AnchorStyles.Left;
			_minuteBox = MakeClockNumber(59);
			_minuteBox.Name = "MinuteInput";
			_minuteBox.AccessibleName = "分钟";
			_minuteBox.Margin = new Padding(2, 0, 14, 0);
			_minuteBox.Anchor = AnchorStyles.Left;
			_pickerNowButton = MakeSecondaryButton("现在", 72);
			_pickerNowButton.Name = "PickerNowButton";
			_pickerNowButton.AccessibleName = "使用现在的时间";
			_pickerNowButton.Anchor = AnchorStyles.Left;
			Label label4 = MakeLabel("按源地点当地钟表时间", _fontSmall, Muted, ContentAlignment.MiddleRight);
			label4.AutoSize = true;
			label4.Margin = new Padding(8, 0, 0, 0);
			label4.Anchor = AnchorStyles.Right;
			tableLayoutPanel.Controls.Add(label, 0, 0);
			tableLayoutPanel.Controls.Add(_datePicker, 1, 0);
			tableLayoutPanel.Controls.Add(label2, 2, 0);
			tableLayoutPanel.Controls.Add(_hourBox, 3, 0);
			tableLayoutPanel.Controls.Add(label3, 4, 0);
			tableLayoutPanel.Controls.Add(_minuteBox, 5, 0);
			tableLayoutPanel.Controls.Add(_pickerNowButton, 6, 0);
			tableLayoutPanel.Controls.Add(label4, 8, 0);
			tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
			tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			panel.Controls.Add(tableLayoutPanel);
			return panel;
		}

		private Panel BuildSliderPanel()
		{
			Panel panel = new Panel();
			panel.Dock = DockStyle.Fill;
			panel.Margin = new Padding(0);
			panel.BackColor = Surface;
			TableLayoutPanel tableLayoutPanel = new TableLayoutPanel();
			tableLayoutPanel.Dock = DockStyle.Fill;
			tableLayoutPanel.BackColor = Surface;
			tableLayoutPanel.Margin = new Padding(0);
			tableLayoutPanel.ColumnCount = 1;
			tableLayoutPanel.RowCount = 3;
			tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
			tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 32f));
			tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 28f));
			tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 18f));
			TableLayoutPanel tableLayoutPanel2 = new TableLayoutPanel();
			tableLayoutPanel2.Dock = DockStyle.Fill;
			tableLayoutPanel2.BackColor = Surface;
			tableLayoutPanel2.Margin = new Padding(0);
			tableLayoutPanel2.ColumnCount = 6;
			tableLayoutPanel2.RowCount = 1;
			tableLayoutPanel2.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
			tableLayoutPanel2.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			tableLayoutPanel2.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
			tableLayoutPanel2.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			tableLayoutPanel2.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			tableLayoutPanel2.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			tableLayoutPanel2.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			_sliderTimeLabel = MakeLabel("00:00", _fontSliderTime, Ink, ContentAlignment.MiddleLeft);
			_sliderTimeLabel.AutoSize = true;
			_sliderTimeLabel.Margin = new Padding(0, 0, 14, 0);
			_sliderTimeLabel.Anchor = AnchorStyles.Left;
			_sliderDateLabel = MakeLabel("源时区今天 · —", _fontSmall, Muted, ContentAlignment.MiddleLeft);
			_sliderDateLabel.AutoSize = true;
			_sliderDateLabel.Margin = new Padding(0);
			_sliderDateLabel.Anchor = AnchorStyles.Left;
			_minusMinuteButton = MakeSecondaryButton("−1 分", 62);
			_minusMinuteButton.Name = "MinusMinuteButton";
			_minusMinuteButton.AccessibleName = "减一分钟";
			_minusMinuteButton.Height = 28;
			_minusMinuteButton.Margin = new Padding(0, 3, 6, 0);
			_minusMinuteButton.Anchor = AnchorStyles.Right;
			_plusMinuteButton = MakeSecondaryButton("+1 分", 62);
			_plusMinuteButton.Name = "PlusMinuteButton";
			_plusMinuteButton.AccessibleName = "加一分钟";
			_plusMinuteButton.Height = 28;
			_plusMinuteButton.Margin = new Padding(0, 3, 12, 0);
			_plusMinuteButton.Anchor = AnchorStyles.Right;
			_sliderNowButton = MakeSecondaryButton("现在", 72);
			_sliderNowButton.Name = "SliderNowButton";
			_sliderNowButton.AccessibleName = "滑杆跳到现在";
			_sliderNowButton.Height = 28;
			_sliderNowButton.Margin = new Padding(0, 3, 0, 0);
			_sliderNowButton.Anchor = AnchorStyles.Right;
			tableLayoutPanel2.Controls.Add(_sliderTimeLabel, 0, 0);
			tableLayoutPanel2.Controls.Add(_sliderDateLabel, 1, 0);
			tableLayoutPanel2.Controls.Add(_minusMinuteButton, 2, 0);
			tableLayoutPanel2.Controls.Add(_plusMinuteButton, 3, 0);
			tableLayoutPanel2.Controls.Add(_sliderNowButton, 5, 0);
			_slider = new TrackBar();
			_slider.Name = "TimeSlider";
			_slider.AccessibleName = "当天时间轴";
			_slider.Dock = DockStyle.Fill;
			_slider.Minimum = 0;
			_slider.Maximum = 1440;
			_slider.TickStyle = TickStyle.None;
			_slider.SmallChange = 1;
			_slider.LargeChange = 60;
			_slider.BackColor = Surface;
			_slider.Margin = new Padding(0, 2, 0, 0);
			_slider.Value = 0;
			TableLayoutPanel tableLayoutPanel3 = new TableLayoutPanel();
			tableLayoutPanel3.Dock = DockStyle.Fill;
			tableLayoutPanel3.BackColor = Surface;
			tableLayoutPanel3.Margin = new Padding(0);
			tableLayoutPanel3.ColumnCount = 5;
			tableLayoutPanel3.RowCount = 1;
			for (int i = 0; i < 5; i++)
			{
				tableLayoutPanel3.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20f));
			}
			string[] array = new string[5] { "00:00", "06:00", "12:00", "18:00", "24:00" };
			for (int j = 0; j < array.Length; j++)
			{
				Label label = MakeLabel(array[j], _fontSmall, Muted, ContentAlignment.MiddleCenter);
				label.AutoSize = false;
				label.Dock = DockStyle.Fill;
				label.Margin = new Padding(0);
				if (j == 0)
				{
					label.TextAlign = ContentAlignment.TopLeft;
				}
				else if (j == array.Length - 1)
				{
					label.TextAlign = ContentAlignment.TopRight;
				}
				else
				{
					label.TextAlign = ContentAlignment.TopCenter;
				}
				tableLayoutPanel3.Controls.Add(label, j, 0);
			}
			tableLayoutPanel.Controls.Add(tableLayoutPanel2, 0, 0);
			tableLayoutPanel.Controls.Add(_slider, 0, 1);
			tableLayoutPanel.Controls.Add(tableLayoutPanel3, 0, 2);
			panel.Controls.Add(tableLayoutPanel);
			return panel;
		}

		private Control BuildBanner()
		{
			_banner = new SurfacePanel();
			_banner.Name = "NoticeBanner";
			_banner.Dock = DockStyle.Fill;
			_banner.Margin = new Padding(0);
			_banner.Padding = new Padding(1);
			_banner.BackColor = InfoBack;
			_banner.BorderColor = InfoBorder;
			_bannerLayout = new TableLayoutPanel();
			_bannerLayout.Dock = DockStyle.Fill;
			_bannerLayout.BackColor = InfoBack;
			_bannerLayout.Margin = new Padding(0);
			_bannerLayout.Padding = new Padding(12, 4, 8, 4);
			_bannerLayout.ColumnCount = 2;
			_bannerLayout.RowCount = 1;
			_bannerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
			_bannerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			_bannerLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
			_bannerLabel = new Label();
			_bannerLabel.AutoSize = false;
			_bannerLabel.Dock = DockStyle.Fill;
			_bannerLabel.BackColor = InfoBack;
			_bannerLabel.Font = _fontUi;
			_bannerLabel.ForeColor = InfoText;
			_bannerLabel.Margin = new Padding(0);
			_bannerLabel.Padding = new Padding(0, 0, 8, 0);
			_bannerLabel.TextAlign = ContentAlignment.MiddleLeft;
			_bannerLabel.Text = "以 UTC 为基准，自动应用三地当时的夏令时规则。";
			_bannerActionButton = new SoftButton();
			_bannerActionButton.Name = "OccurrenceButton";
			_bannerActionButton.AccessibleName = "切换重复时刻的第一次或第二次出现";
			_bannerActionButton.AutoSize = false;
			_bannerActionButton.Width = 106;
			_bannerActionButton.Height = 27;
			_bannerActionButton.FlatStyle = FlatStyle.Flat;
			_bannerActionButton.FlatAppearance.BorderSize = 0;
			_bannerActionButton.FlatAppearance.MouseOverBackColor = Color.FromArgb(180, 83, 9);
			_bannerActionButton.FlatAppearance.MouseDownBackColor = Color.FromArgb(124, 45, 18);
			_bannerActionButton.BackColor = WarnText;
			_bannerActionButton.ForeColor = Color.White;
			_bannerActionButton.Font = _fontSmallBold;
			_bannerActionButton.Cursor = Cursors.Hand;
			_bannerActionButton.UseVisualStyleBackColor = false;
			_bannerActionButton.Margin = new Padding(6, 0, 0, 0);
			_bannerActionButton.Anchor = AnchorStyles.Right;
			_bannerActionButton.Visible = false;
			_bannerLayout.Controls.Add(_bannerLabel, 0, 0);
			_bannerLayout.Controls.Add(_bannerActionButton, 1, 0);
			_banner.Controls.Add(_bannerLayout);
			return _banner;
		}

		private Control BuildResultHeader()
		{
			TableLayoutPanel tableLayoutPanel = new TableLayoutPanel();
			tableLayoutPanel.Dock = DockStyle.Fill;
			tableLayoutPanel.BackColor = Surface;
			tableLayoutPanel.Margin = new Padding(0);
			tableLayoutPanel.ColumnCount = 2;
			tableLayoutPanel.RowCount = 1;
			tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
			tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
			Label label = MakeLabel("换算结果", _fontSectionTitle, Ink, ContentAlignment.MiddleLeft);
			label.AutoSize = true;
			label.Anchor = AnchorStyles.Left;
			_utcLabel = MakeLabel("基准 UTC —", _fontSmall, Muted, ContentAlignment.MiddleRight);
			_utcLabel.AutoSize = true;
			_utcLabel.Anchor = AnchorStyles.Right;
			tableLayoutPanel.Controls.Add(label, 0, 0);
			tableLayoutPanel.Controls.Add(_utcLabel, 1, 0);
			return tableLayoutPanel;
		}

		private Control BuildResultGrid()
		{
			_resultGrid = new TableLayoutPanel();
			_resultGrid.Name = "ResultGrid";
			_resultGrid.Dock = DockStyle.Fill;
			_resultGrid.Margin = new Padding(0);
			_resultGrid.BackColor = Line;
			_resultGrid.ColumnCount = 6;
			_resultGrid.RowCount = 4;
			_resultGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 30f));
			_resultGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 33.333f));
			_resultGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 33.333f));
			_resultGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 33.334f));
			float[] array = new float[6] { 21f, 15f, 11f, 9f, 13f, 31f };
			for (int i = 0; i < array.Length; i++)
			{
				_resultGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, array[i]));
			}
			string[] array2 = new string[6] { "地点", "日期", "时间", "星期", "日期差", "时区 / 夏令时" };
			for (int j = 0; j < array2.Length; j++)
			{
				Label control = MakeGridLabel(array2[j], _fontHeaderCell, Muted, HeaderCellBack, ContentAlignment.MiddleLeft);
				_resultGrid.Controls.Add(control, j, 0);
			}
			_resultLabels = new Label[3, 6];
			Font[] array3 = new Font[6] { _fontUi, _fontUi, _fontResultTime, _fontSmall, _fontSmall, _fontSmall };
			for (int k = 0; k < 3; k++)
			{
				for (int l = 0; l < 6; l++)
				{
					Label label = MakeGridLabel("—", array3[l], Ink, Surface, ContentAlignment.MiddleLeft);
					_resultLabels[k, l] = label;
					_resultGrid.Controls.Add(label, l, k + 1);
				}
			}
			return _resultGrid;
		}

		private Control BuildFooter()
		{
			Label label = new Label();
			label.Dock = DockStyle.Fill;
			label.BackColor = PageBack;
			label.Font = _fontSmall;
			label.ForeColor = Muted;
			label.Margin = new Padding(0);
			label.TextAlign = ContentAlignment.MiddleLeft;
			label.Text = "离线时区规则 · 1970–2100 年 · 以输入城市的当地时间为准";
			return label;
		}

		private static string CitySummary()
		{
			return string.Join("   /   ",ZoneCatalog.All.Select(z=>z.PlaceName));
		}

		private void ReloadCities(object sender,EventArgs args)
		{
			if(IsDisposed || _shuttingDown)return;
			int singleSlot=Math.Max(0,_sourceCombo.SelectedIndex);
			int rangeSlot=Math.Max(0,_intervalSourceCombo.SelectedIndex);
			_suppressRefresh=true;
			try
			{
				_localZone=ZoneCatalog.LocalSelection(DateTimeOffset.UtcNow);
				var source=ZoneCatalog.FindByKey(_sourceZone.Key) ?? ZoneCatalog.All[singleSlot];
				var interval=ZoneCatalog.FindByKey(_intervalSourceZone.Key) ?? ZoneCatalog.All[rangeSlot];
				if(source.Key!=_sourceZone.Key)
				{
					_useSecondOccurrence=false;
					if(_persistSource)SavePreferredSource(source);
				}
				if(interval.Key!=_intervalSourceZone.Key)_intervalUseSecondOccurrence=_intervalEndLater=false;
				_sourceZone=source;
				_intervalSourceZone=interval;
				_sourceCombo.Items.Clear();
				_intervalSourceCombo.Items.Clear();
				PopulateSources();
				_citySummary.Text=CitySummary();
				InitCommonTimes();
				for(int i=0;i<3;i++)
				{
					_liveCards[i].BindCity(ZoneCatalog.All[i],ZoneCatalog.All[i]==_localZone);
					_commonTable.GetControlFromPosition(i+2,0).Text=ZoneCatalog.All[i].PlaceName;
				}
			}
			finally{_suppressRefresh=false;}
			DateTimeOffset now=DateTimeOffset.UtcNow;
			UpdateLiveClocks(now);
			UpdateLocalStatus(now);
			RefreshConversion();
			RefreshInterval();
			RefreshCommonTable(now);
		}

		private void PopulateSources()
		{
			for (int i = 0; i < ZoneCatalog.All.Count; i++)
			{
				_sourceCombo.Items.Add(ZoneCatalog.All[i]);
			}
			_sourceCombo.SelectedItem = _sourceZone;
			PopulateIntervalSources();
		}

		private void WireEvents()
		{
			_sourceCombo.SelectedIndexChanged += SourceCombo_SelectedIndexChanged;
			_pickerModeButton.Click += PickerModeButton_Click;
			_sliderModeButton.Click += SliderModeButton_Click;
			_datePicker.ValueChanged += PickerInputChanged;
			_hourBox.ValueChanged += PickerInputChanged;
			_minuteBox.ValueChanged += PickerInputChanged;
			_pickerNowButton.Click += PickerNowButton_Click;
			_slider.ValueChanged += Slider_ValueChanged;
			_minusMinuteButton.Click += MinusMinuteButton_Click;
			_plusMinuteButton.Click += PlusMinuteButton_Click;
			_sliderNowButton.Click += SliderNowButton_Click;
			_bannerActionButton.Click += BannerActionButton_Click;
			_toolTip.SetToolTip(_sourceCombo, "输入的时间按所选地点的当地钟表时间解释。");
			_toolTip.SetToolTip(_pickerModeButton, "可以选择任意日期和具体时刻。");
			_toolTip.SetToolTip(_sliderModeButton, "选择源时区今天 00:00–24:00；24:00 表示次日零点。");
			_toolTip.SetToolTip(_pickerNowButton, "把输入设置为源时区当前时刻。");
			_toolTip.SetToolTip(_sliderNowButton, "把时间轴移到源时区当前时刻。");
			_toolTip.SetToolTip(_slider, "拖动选择源时区今天的时间，左右方向键可微调。");
			WireFeatureEvents();
		}

		private void StartClock()
		{
			_clockTimer = new Timer();
			_clockTimer.Interval = 250;
			_clockTimer.Tick += ClockTimer_Tick;
			UpdateClockActivity();
		}

		protected override void OnVisibleChanged(EventArgs e)
		{
			base.OnVisibleChanged(e);
			UpdateClockActivity();
		}

		protected override void OnSizeChanged(EventArgs e)
		{
			base.OnSizeChanged(e);
			UpdateClockActivity();
		}

		private void UpdateClockActivity()
		{
			if (_clockTimer == null) return;
			bool active = _hostUiActive && !_shuttingDown && !IsDisposed && !Disposing && Visible
				&& !_miniMode && WindowState != FormWindowState.Minimized;
			bool wasActive = _clockTimer.Enabled;
			_clockTimer.Enabled = active;
			if (active && !wasActive)
			{
				_lastClockSecond = -1;
				ClockTimer_Tick(this, EventArgs.Empty);
			}
		}

		private void SeedInputs(DateTimeOffset now)
		{
			ZoneMoment zoneMoment = TimeMath.At(_sourceZone, now);
			_datePicker.Value = ClampDatePickerValue(zoneMoment.Wall.Date);
			_hourBox.Value = zoneMoment.Wall.Hour;
			_minuteBox.Value = zoneMoment.Wall.Minute;
			_slider.Value = zoneMoment.Wall.Hour * 60 + zoneMoment.Wall.Minute;
			_sliderBaseDate = zoneMoment.Wall.Date;
			_useSecondOccurrence = UseSecondOccurrenceForInstant(_sourceZone, now);
			UpdateSliderCaption(now);
		}

		private static bool UseSecondOccurrenceForInstant(ZoneDefinition source, DateTimeOffset instant)
		{
			ZoneMoment local = TimeMath.At(source, instant);
			return source.Rules.ValidOffsets(local.Wall).Length>1 && TimeMath.ConvertFromWall(source, local.Wall, true).Source.Offset == local.Offset;
		}

		private void ClockTimer_Tick(object sender, EventArgs e)
		{
			if (_shuttingDown || IsDisposed || Disposing || !Visible || _miniMode
				|| WindowState == FormWindowState.Minimized) return;
			DateTimeOffset utcNow = DateTimeOffset.UtcNow;
			long num = utcNow.UtcDateTime.Ticks / 10000000;
			if (num == _lastClockSecond)
			{
				return;
			}
			_lastClockSecond = num;
			UpdateLiveClocks(utcNow);
			UpdateLocalStatus(utcNow);
			RefreshCommonIfDateChanged(utcNow);
			if (_sliderMode)
			{
				DateTime dateTime = TimeMath.TodayIn(_sourceZone, utcNow);
				if (dateTime != _sliderBaseDate)
				{
					RefreshConversion();
				}
			}
		}

		private void UpdateLiveClocks(DateTimeOffset now)
		{
			var local=ZoneCatalog.LocalSelection(now);
			if(local!=_localZone)
			{
				_localZone=local;
				for(int i=0;i<_liveCards.Length;i++)
					_liveCards[i].BindCity(ZoneCatalog.All[i],ZoneCatalog.All[i]==local);
			}
			for (int i = 0; i < _liveCards.Length; i++)
			{
				_liveCards[i].UpdateMoment(TimeMath.At(_liveCards[i].Zone, now));
			}
		}

		private void UpdateLocalStatus(DateTimeOffset now)
		{
			string text;
			Color color;
			if (_localZone != null)
			{
				ZoneMoment zoneMoment = TimeMath.At(_localZone, now);
				text = "● 本机 · " + _localZone.DisplayName + " · " + TimeMath.FormatOffset(zoneMoment.Offset) + " · " + zoneMoment.DaylightLabel;
				color = LocalGreen;
			}
			else
			{
				text = "选择任一城市作为输入时区";
				color = Muted;
			}
			if (_localStatusLabel.Text != text)
			{
				_localStatusLabel.Text = text;
			}
			if (_localStatusLabel.ForeColor != color)
			{
				_localStatusLabel.ForeColor = color;
			}
		}

		private void SourceCombo_SelectedIndexChanged(object sender, EventArgs e)
		{
			if (!_suppressRefresh)
			{
				ZoneDefinition zoneDefinition = _sourceCombo.SelectedItem as ZoneDefinition;
				if (zoneDefinition != null && !object.ReferenceEquals(zoneDefinition, _sourceZone))
				{
					_sourceZone = zoneDefinition;
					if(_persistSource)SavePreferredSource(zoneDefinition);
					_useSecondOccurrence = false;
					RefreshConversion();
				}
			}
		}

		private void PickerModeButton_Click(object sender, EventArgs e)
		{
			SetSliderMode(false);
		}

		private void SliderModeButton_Click(object sender, EventArgs e)
		{
			SetSliderMode(true);
		}

		private void SetSliderMode(bool sliderMode)
		{
			if (_sliderMode != sliderMode)
			{
				_suppressRefresh = true;
				_sliderMode = sliderMode;
				if (sliderMode)
				{
					int val = (int)_hourBox.Value * 60 + (int)_minuteBox.Value;
					_slider.Value = Math.Max(0, Math.Min(1439, val));
					DateTimeOffset utcNow = DateTimeOffset.UtcNow;
					_sliderBaseDate = TimeMath.TodayIn(_sourceZone, utcNow);
					UpdateSliderCaption(utcNow);
				}
				else
				{
					DateTimeOffset utcNow2 = DateTimeOffset.UtcNow;
					ZoneMoment zoneMoment = TimeMath.At(_sourceZone, utcNow2);
					_datePicker.Value = ClampDatePickerValue(zoneMoment.Wall.Date.AddDays(_slider.Value / 1440));
					_hourBox.Value = (_slider.Value / 60) % 24;
					_minuteBox.Value = _slider.Value % 60;
				}
				_pickerPanel.Visible = !sliderMode;
				_sliderPanel.Visible = sliderMode;
				UpdateModeButtonStyles();
				_suppressRefresh = false;
				RefreshConversion();
			}
		}

		private void UpdateModeButtonStyles()
		{
			StyleModeButton(_pickerModeButton, !_sliderMode);
			StyleModeButton(_sliderModeButton, _sliderMode);
		}

		private void StyleModeButton(Button button, bool selected)
		{
			button.UseVisualStyleBackColor = false;
			button.FlatAppearance.BorderSize = 1;
			if (selected)
			{
				button.BackColor = Accent;
				button.ForeColor = Color.White;
				button.FlatAppearance.BorderColor = Accent;
				button.FlatAppearance.MouseOverBackColor = Color.FromArgb(15, 88, 84);
				button.FlatAppearance.MouseDownBackColor = Color.FromArgb(12, 76, 72);
			}
			else
			{
				button.BackColor = Surface;
				button.ForeColor = Muted;
				button.FlatAppearance.BorderColor = Line;
				button.FlatAppearance.MouseOverBackColor = Color.FromArgb(241, 245, 249);
				button.FlatAppearance.MouseDownBackColor = Color.FromArgb(226, 232, 240);
			}
		}

		private void PickerInputChanged(object sender, EventArgs e)
		{
			if (!_suppressRefresh)
			{
				_useSecondOccurrence = false;
				RefreshConversion();
			}
		}

		private void PickerNowButton_Click(object sender, EventArgs e)
		{
			DateTimeOffset utcNow = DateTimeOffset.UtcNow;
			ZoneMoment zoneMoment = TimeMath.At(_sourceZone, utcNow);
			_suppressRefresh = true;
			_datePicker.Value = ClampDatePickerValue(zoneMoment.Wall.Date);
			_hourBox.Value = zoneMoment.Wall.Hour;
			_minuteBox.Value = zoneMoment.Wall.Minute;
			_suppressRefresh = false;
			_useSecondOccurrence = UseSecondOccurrenceForInstant(_sourceZone, utcNow);
			RefreshConversion();
		}

		private void Slider_ValueChanged(object sender, EventArgs e)
		{
			if (!_suppressRefresh)
			{
				DateTimeOffset utcNow = DateTimeOffset.UtcNow;
				UpdateSliderCaption(utcNow);
				_useSecondOccurrence = false;
				RefreshConversion();
			}
		}

		private void MinusMinuteButton_Click(object sender, EventArgs e)
		{
			AdjustSlider(-1);
		}

		private void PlusMinuteButton_Click(object sender, EventArgs e)
		{
			AdjustSlider(1);
		}

		private void AdjustSlider(int delta)
		{
			int num = _slider.Value + delta;
			if (num < _slider.Minimum)
			{
				num = _slider.Minimum;
			}
			if (num > _slider.Maximum)
			{
				num = _slider.Maximum;
			}
			if (num != _slider.Value)
			{
				_slider.Value = num;
				_useSecondOccurrence = false;
				DateTimeOffset utcNow = DateTimeOffset.UtcNow;
				UpdateSliderCaption(utcNow);
				RefreshConversion();
			}
		}

		private void SliderNowButton_Click(object sender, EventArgs e)
		{
			DateTimeOffset utcNow = DateTimeOffset.UtcNow;
			ZoneMoment zoneMoment = TimeMath.At(_sourceZone, utcNow);
			_suppressRefresh = true;
			_slider.Value = zoneMoment.Wall.Hour * 60 + zoneMoment.Wall.Minute;
			_suppressRefresh = false;
			_useSecondOccurrence = UseSecondOccurrenceForInstant(_sourceZone, utcNow);
			UpdateSliderCaption(utcNow);
			RefreshConversion();
		}

		private void BannerActionButton_Click(object sender, EventArgs e)
		{
			_useSecondOccurrence = !_useSecondOccurrence;
			RefreshConversion();
		}

		private void UpdateSliderCaption(DateTimeOffset now)
		{
			int value = _slider.Value;
			_sliderTimeLabel.Text = FormatMinuteOfDay(value);
			_sliderBaseDate = TimeMath.TodayIn(_sourceZone, now);
			_sliderDateLabel.Text = (_slider.Value == 1440 ? "次日零点 · " + TimeMath.FormatDateWithWeekday(_sliderBaseDate.AddDays(1)) : "源时区今天 · " + TimeMath.FormatDateWithWeekday(_sliderBaseDate));
		}

		private void RefreshConversion()
		{
			if (_suppressRefresh)
			{
				return;
			}
			try
			{
				DateTimeOffset utcNow = DateTimeOffset.UtcNow;
				DateTime wall;
				if (_sliderMode)
				{
					UpdateSliderCaption(utcNow);
					wall = _sliderBaseDate.AddMinutes(_slider.Value);
				}
				else
				{
					wall = _datePicker.Value.Date.AddHours((int)_hourBox.Value).AddMinutes((int)_minuteBox.Value);
				}
				ConversionResult conversionResult = TimeMath.ConvertFromWall(_sourceZone, wall, _useSecondOccurrence);
				if (!conversionResult.InputAmbiguous && _useSecondOccurrence)
				{
					_useSecondOccurrence = false;
				}
				RenderConversion(conversionResult);
			}
			catch (Exception ex)
			{
				ClearResults();
				SetBanner(true, "换算失败：" + ex.Message, false, null);
			}
		}

		private void RenderConversion(ConversionResult result)
		{
			DateTime date = result.Source.Wall.Date;
			for (int i = 0; i < 3; i++)
			{
				ZoneMoment zoneMoment = result.Moments[i];
				bool flag = object.ReferenceEquals(zoneMoment.Zone, _sourceZone);
				Color color = Color.FromArgb(ZoneCatalog.Accent(i));
				Color backColor = (flag ? BlendWithWhite(color, 0.86) : ((i % 2 == 0) ? Surface : RowAlt));
				_resultLabels[i, 0].Text = zoneMoment.Zone.DisplayName + (flag ? "（源）" : "");
				_resultLabels[i, 0].ForeColor = color;
				_resultLabels[i, 0].Font = _fontUi;
				_resultLabels[i, 1].Text = TimeMath.FormatDate(zoneMoment.Wall.Date);
				_resultLabels[i, 1].ForeColor = Ink;
				_resultLabels[i, 2].Text = TimeMath.FormatTime(zoneMoment.Wall);
				_resultLabels[i, 2].ForeColor = Ink;
				_resultLabels[i, 3].Text = TimeMath.WeekdayName(zoneMoment.Wall.DayOfWeek);
				_resultLabels[i, 3].ForeColor = Muted;
				_resultLabels[i, 4].Text = TimeMath.DayDifference(date, zoneMoment.Wall.Date);
				_resultLabels[i, 4].ForeColor = Muted;
				_resultLabels[i, 5].Text = TimeMath.FormatOffset(zoneMoment.Offset) + " · " + zoneMoment.DaylightLabel;
				_resultLabels[i, 5].ForeColor = Ink;
				for (int j = 0; j < 6; j++)
				{
					_resultLabels[i, j].BackColor = backColor;
				}
			}
			_utcLabel.Text = "基准 UTC " + TimeMath.FormatUtc(result.Utc);
			if (result.InputInvalid)
			{
				string message = _sourceZone.DisplayName + " " + FormatGap(result,true);
				SetBanner(true, message, false, null);
			}
			else if (result.InputAmbiguous)
			{
				string text = (result.UsedSecondOccurrence ? "第二次" : "第一次");
				string message2 = string.Format(CultureInfo.InvariantCulture, "{0} {1} 因回拨出现两次，当前按{2}（{3}，{4}）换算。", _sourceZone.DisplayName, result.RequestedWall.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture), text, result.Source.DaylightLabel, TimeMath.FormatOffset(result.Source.Offset));
				SetBanner(true, message2, true, result.UsedSecondOccurrence ? "改用第一次" : "改用第二次");
			}
			else
			{
				string message3 = ((!_sliderMode) ? "每个结果都由同一个 UTC 瞬间换算，自动应用三地当时的夏令时规则。" : "滑杆时间按源时区的今天换算，跨日会自动更新；所有时区均使用当时的夏令时规则。");
				SetBanner(false, message3, false, null);
			}
		}

		private static string FormatGap(ConversionResult result,bool showDate)
		{
			// Dateline changes can skip a whole date, leaving the hour unchanged.
			bool crossesDate=result.RequestedWall.Date!=result.EffectiveSourceWall.Date;
			string before=result.RequestedWall.ToString(showDate || crossesDate?"yyyy-MM-dd HH:mm":"HH:mm",CultureInfo.InvariantCulture);
			string after=result.EffectiveSourceWall.ToString(crossesDate?"yyyy-MM-dd HH:mm":"HH:mm",CultureInfo.InvariantCulture);
			return before+" 不存在，已顺延为 "+after+"。";
		}

		private void SetBanner(bool warning, string message, bool showAction, string actionText)
		{
			Color backColor = (warning ? WarnBack : InfoBack);
			Color borderColor = (warning ? WarnBorder : InfoBorder);
			Color color = (warning ? WarnText : InfoText);
			_banner.BackColor = backColor;
			_banner.BorderColor = borderColor;
			_bannerLayout.BackColor = backColor;
			_bannerLabel.BackColor = backColor;
			_bannerLabel.ForeColor = color;
			_bannerLabel.Text = message;
			_bannerActionButton.Visible = showAction;
			if (showAction)
			{
				_bannerActionButton.Text = actionText;
				_bannerActionButton.BackColor = color;
			}
			_bannerLayout.PerformLayout();
		}

		private void ClearResults()
		{
			for (int i = 0; i < 3; i++)
			{
				for (int j = 0; j < 6; j++)
				{
					_resultLabels[i, j].Text = "—";
					_resultLabels[i, j].BackColor = ((i % 2 == 0) ? Surface : RowAlt);
				}
			}
			_utcLabel.Text = "基准 UTC —";
		}

		private DateTime ClampDatePickerValue(DateTime value)
		{
			if (value < _datePicker.MinDate)
			{
				return _datePicker.MinDate.Date;
			}
			if (value > _datePicker.MaxDate)
			{
				return _datePicker.MaxDate.Date;
			}
			return value.Date;
		}

		private static string FormatMinuteOfDay(int totalMinutes)
		{
			int num = totalMinutes / 60;
			int num2 = totalMinutes % 60;
			return num.ToString("00", CultureInfo.InvariantCulture) + ":" + num2.ToString("00", CultureInfo.InvariantCulture);
		}

		private static Color BlendWithWhite(Color color, double whiteAmount)
		{
			if (whiteAmount < 0.0)
			{
				whiteAmount = 0.0;
			}
			if (whiteAmount > 1.0)
			{
				whiteAmount = 1.0;
			}
			int red = (int)Math.Round((double)(int)color.R + (double)(255 - color.R) * whiteAmount);
			int green = (int)Math.Round((double)(int)color.G + (double)(255 - color.G) * whiteAmount);
			int blue = (int)Math.Round((double)(int)color.B + (double)(255 - color.B) * whiteAmount);
			return Color.FromArgb(red, green, blue);
		}

		private ClockNumber MakeClockNumber(int maximum)
		{
			ClockNumber clockNumber = new ClockNumber();
			clockNumber.Font = _fontInputTime;
			clockNumber.Minimum = 0m;
			clockNumber.Maximum = maximum;
			clockNumber.Increment = 1m;
			clockNumber.DecimalPlaces = 0;
			clockNumber.ThousandsSeparator = false;
			clockNumber.TextAlign = HorizontalAlignment.Center;
			clockNumber.Width = 64;
			clockNumber.Height = 34;
			clockNumber.Margin = new Padding(0);
			clockNumber.BackColor = Color.White;
			clockNumber.ForeColor = Ink;
			return clockNumber;
		}

		private Button MakeTabButton(string text, int width)
		{
			Button button = MakeFlatButton(text, width, 36);
			button.FlatAppearance.BorderSize = 1;
			button.FlatAppearance.BorderColor = Line;
			button.BackColor = Surface;
			button.ForeColor = Muted;
			return button;
		}

		private Button MakeSecondaryButton(string text, int width)
		{
			Button button = MakeFlatButton(text, width, 36);
			button.FlatAppearance.BorderSize = 1;
			button.FlatAppearance.BorderColor = Line;
			button.BackColor = Color.White;
			button.ForeColor = Ink;
			button.Font = _fontUi;
			return button;
		}

		private Button MakeFlatButton(string text, int width, int height)
		{
			Button button = new SoftButton();
			button.Text = text;
			button.Font = _fontButton;
			button.FlatStyle = FlatStyle.Flat;
			button.FlatAppearance.BorderSize = 0;
			button.FlatAppearance.MouseOverBackColor = Color.FromArgb(241, 245, 249);
			button.FlatAppearance.MouseDownBackColor = Color.FromArgb(226, 232, 240);
			button.BackColor = Color.White;
			button.ForeColor = Ink;
			button.UseVisualStyleBackColor = false;
			button.Cursor = Cursors.Hand;
			button.Width = width;
			button.Height = height;
			button.Margin = new Padding(0);
			return button;
		}

		private static Label MakeLabel(string text, Font font, Color color, ContentAlignment alignment)
		{
			Label label = new Label();
			label.Text = text;
			label.Font = font;
			label.ForeColor = color;
			label.BackColor = Color.Transparent;
			label.AutoSize = false;
			label.AutoEllipsis = true;
			label.TextAlign = alignment;
			label.Margin = new Padding(0);
			return label;
		}

		private static Label MakeGridLabel(string text, Font font, Color color, Color backColor, ContentAlignment alignment)
		{
			Label label = new Label();
			label.Text = text;
			label.Font = font;
			label.ForeColor = color;
			label.BackColor = backColor;
			label.AutoSize = false;
			label.AutoEllipsis = true;
			label.Dock = DockStyle.Fill;
			label.Margin = new Padding(0, 0, 0, 1);
			label.Padding = alignment==ContentAlignment.MiddleCenter ? Padding.Empty : new Padding(10, 0, 6, 0);
			label.TextAlign = alignment;
			return label;
		}

		private Control BuildWorkspace()
		{
			SurfacePanel surfacePanel = new SurfacePanel();
			surfacePanel.Dock = DockStyle.Fill;
			surfacePanel.Margin = new Padding(0);
			surfacePanel.Padding = new Padding(22, 16, 22, 16);
			surfacePanel.BackColor = Surface;
			surfacePanel.BorderColor = Line;
			TableLayoutPanel tableLayoutPanel = new TableLayoutPanel();
			tableLayoutPanel.Dock = DockStyle.Fill;
			tableLayoutPanel.BackColor = Surface;
			tableLayoutPanel.Margin = new Padding(0);
			tableLayoutPanel.ColumnCount = 1;
			tableLayoutPanel.RowCount = 3;
			tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
			tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 40f));
			tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 14f));
			tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
			tableLayoutPanel.Controls.Add(BuildWorkspaceNav(), 0, 0);
			_pageHost = new Panel();
			_pageHost.Dock = DockStyle.Fill;
			_pageHost.BackColor = Surface;
			_pageHost.Margin = new Padding(0);
			_singlePage = BuildSinglePage();
			_intervalPage = BuildIntervalPage();
			_commonPage = BuildCommonPage();
			_pageHost.Controls.Add(_commonPage);
			_pageHost.Controls.Add(_intervalPage);
			_pageHost.Controls.Add(_singlePage);
			_commonPage.Visible = false;
			_intervalPage.Visible = false;
			_singlePage.Visible = true;
			tableLayoutPanel.Controls.Add(_pageHost, 0, 2);
			surfacePanel.Controls.Add(tableLayoutPanel);
			return surfacePanel;
		}

		private Control BuildWorkspaceNav()
		{
			TableLayoutPanel tableLayoutPanel = new TableLayoutPanel();
			tableLayoutPanel.Dock = DockStyle.Fill;
			tableLayoutPanel.BackColor = Surface;
			tableLayoutPanel.Margin = new Padding(0);
			tableLayoutPanel.ColumnCount = 3;
			tableLayoutPanel.RowCount = 1;
			tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
			tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
			FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel();
			flowLayoutPanel.AutoSize = true;
			flowLayoutPanel.WrapContents = false;
			flowLayoutPanel.FlowDirection = FlowDirection.LeftToRight;
			flowLayoutPanel.BackColor = Surface;
			flowLayoutPanel.Margin = new Padding(0);
			flowLayoutPanel.Anchor = AnchorStyles.Left;
			_singleNavButton = MakeNavButton("单点换算", 104);
			_intervalNavButton = MakeNavButton("区间对比", 104);
			_commonNavButton = MakeNavButton("常用对照", 104);
			flowLayoutPanel.Controls.Add(_singleNavButton);
			flowLayoutPanel.Controls.Add(_intervalNavButton);
			flowLayoutPanel.Controls.Add(_commonNavButton);
			Label label = MakeLabel("时区自动适配夏令时", _fontSmall, Muted, ContentAlignment.MiddleRight);
			label.AutoSize = false;
			label.Dock = DockStyle.Fill;
			label.Margin = new Padding(12, 0, 0, 0);
			tableLayoutPanel.Controls.Add(flowLayoutPanel, 0, 0);
			tableLayoutPanel.Controls.Add(label, 1, 0);
			_copyButton = MakeSecondaryButton("复制结果", 104);
			_copyButton.Name = "CopyResultsButton";
			_copyButton.AccessibleName = "复制当前页面的换算结果";
			_copyButton.Anchor = AnchorStyles.Right;
			_copyButton.Margin = new Padding(18, 0, 0, 0);
			_copyButton.Click += delegate { CopyCurrentResults(); };
			tableLayoutPanel.Controls.Add(_copyButton, 2, 0);
			_toolTip.SetToolTip(_copyButton, "复制当前页面的结果（Ctrl+Shift+C）。");
			return tableLayoutPanel;
		}

		private Button MakeNavButton(string text, int width)
		{
			Button button = MakeFlatButton(text, width, 38);
			button.FlatAppearance.BorderSize = 0;
			button.Font = _fontUi;
			button.BackColor = Surface;
			button.ForeColor = Muted;
			button.Margin = new Padding(0, 0, 4, 0);
			return button;
		}

		private void StyleNavButton(Button button, bool selected)
		{
			button.UseVisualStyleBackColor = false;
			button.FlatAppearance.BorderSize = 0;
			button.Font = (selected ? _fontUiBold : _fontUi);
			button.BackColor = (selected ? NavSelectedBack : Surface);
			button.ForeColor = (selected ? Accent : Muted);
			button.FlatAppearance.MouseOverBackColor = (selected ? Color.FromArgb(216, 235, 225) : Color.FromArgb(244, 247, 245));
			button.FlatAppearance.MouseDownBackColor = (selected ? Color.FromArgb(201, 225, 213) : Color.FromArgb(234, 241, 235));
		}

		private void SelectWorkspacePage(WorkspacePage page)
		{
			_workspacePage = page;
			if (_singlePage == null)
			{
				return;
			}
			_singlePage.Visible = page == WorkspacePage.Single;
			_intervalPage.Visible = page == WorkspacePage.Interval;
			_commonPage.Visible = page == WorkspacePage.Common;
			StyleNavButton(_singleNavButton, page == WorkspacePage.Single);
			StyleNavButton(_intervalNavButton, page == WorkspacePage.Interval);
			StyleNavButton(_commonNavButton, page == WorkspacePage.Common);
			if (!_suppressRefresh)
			{
				switch (page)
				{
				case WorkspacePage.Interval:
					RefreshInterval();
					break;
				case WorkspacePage.Common:
					LayoutCommonTable();
					RefreshCommonTable(DateTimeOffset.UtcNow);
					break;
				}
			}
		}

		private Panel BuildSinglePage()
		{
			Panel panel = new Panel();
			panel.Dock = DockStyle.Fill;
			panel.Margin = new Padding(0);
			panel.BackColor = Surface;
			TableLayoutPanel tableLayoutPanel = new TableLayoutPanel();
			tableLayoutPanel.Dock = DockStyle.Fill;
			tableLayoutPanel.BackColor = Surface;
			tableLayoutPanel.Margin = new Padding(0);
			tableLayoutPanel.ColumnCount = 1;
			tableLayoutPanel.RowCount = 9;
			tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
			tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 42f));
			tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 8f));
			tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 80f));
			tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 8f));
			tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 50f));
			tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 8f));
			tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 28f));
			tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 4f));
			tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
			tableLayoutPanel.Controls.Add(BuildSourceRow(), 0, 0);
			tableLayoutPanel.Controls.Add(BuildInputHost(), 0, 2);
			tableLayoutPanel.Controls.Add(BuildBanner(), 0, 4);
			tableLayoutPanel.Controls.Add(BuildResultHeader(), 0, 6);
			tableLayoutPanel.Controls.Add(BuildResultGrid(), 0, 8);
			panel.Controls.Add(tableLayoutPanel);
			return panel;
		}

		private Panel BuildIntervalPage()
		{
			Panel panel = new Panel();
			panel.Dock = DockStyle.Fill;
			panel.Margin = new Padding(0);
			panel.BackColor = Surface;
			TableLayoutPanel tableLayoutPanel = new TableLayoutPanel();
			tableLayoutPanel.Dock = DockStyle.Fill;
			tableLayoutPanel.BackColor = Surface;
			tableLayoutPanel.Margin = new Padding(0);
			tableLayoutPanel.ColumnCount = 1;
			tableLayoutPanel.RowCount = 9;
			tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
			tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 42f));
			tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 8f));
			tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 54f));
			tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 8f));
			tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 54f));
			tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 8f));
			tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 28f));
			tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 4f));
			tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
			tableLayoutPanel.Controls.Add(BuildIntervalSourceRow(), 0, 0);
			tableLayoutPanel.Controls.Add(BuildIntervalEndpointRow(), 0, 2);
			tableLayoutPanel.Controls.Add(BuildIntervalBanner(), 0, 4);
			tableLayoutPanel.Controls.Add(BuildIntervalResultHeader(), 0, 6);
			tableLayoutPanel.Controls.Add(BuildIntervalResultGrid(), 0, 8);
			panel.Controls.Add(tableLayoutPanel);
			return panel;
		}

		private Control BuildIntervalSourceRow()
		{
			TableLayoutPanel tableLayoutPanel = new TableLayoutPanel();
			tableLayoutPanel.Dock = DockStyle.Fill;
			tableLayoutPanel.BackColor = Surface;
			tableLayoutPanel.Margin = new Padding(0);
			tableLayoutPanel.ColumnCount = 4;
			tableLayoutPanel.RowCount = 1;
			tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 266f));
			tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
			tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
			Label label = MakeLabel("输入地点", _fontSmall, Muted, ContentAlignment.MiddleLeft);
			label.AutoSize = true;
			label.Margin = new Padding(0, 0, 10, 0);
			label.Anchor = AnchorStyles.Left;
			_intervalSourceCombo = new ComboBox();
			_intervalSourceCombo.Name = "IntervalSourceSelector";
			_intervalSourceCombo.AccessibleName = "区间换算地点";
			_intervalSourceCombo.DropDownStyle = ComboBoxStyle.DropDownList;
			_intervalSourceCombo.FlatStyle = FlatStyle.Standard;
			_intervalSourceCombo.Font = _fontUi;
			_intervalSourceCombo.Width = 252;
			_intervalSourceCombo.Margin = new Padding(0, 2, 8, 2);
			_intervalSourceCombo.Anchor = AnchorStyles.Left;
			_intervalNowButton = MakeSecondaryButton("现在起 1 小时", 124);
			_intervalNowButton.Name = "IntervalNowButton";
			_intervalNowButton.AccessibleName = "将区间设为现在开始的一小时";
			_intervalNowButton.Height = 36;
			_intervalNowButton.Anchor = AnchorStyles.Right;
			tableLayoutPanel.Controls.Add(label, 0, 0);
			tableLayoutPanel.Controls.Add(_intervalSourceCombo, 1, 0);
			tableLayoutPanel.Controls.Add(_intervalNowButton, 3, 0);
			return tableLayoutPanel;
		}

		private Control BuildIntervalEndpointRow()
		{
			TableLayoutPanel row = new TableLayoutPanel();
			row.Dock = DockStyle.Fill;
			row.BackColor = Surface;
			row.Margin = new Padding(0);
			row.ColumnCount = 2;
			row.RowCount = 1;
			row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
			row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
			row.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
			DateTimePicker startDate, endDate;
			ClockNumber startHour, startMinute, endHour, endMinute;
			TableLayoutPanel start = (TableLayoutPanel)BuildIntervalEndpointEditor("开始", "IntervalStart", out startDate, out startHour, out startMinute);
			TableLayoutPanel end = (TableLayoutPanel)BuildIntervalEndpointEditor("结束", "IntervalEnd", out endDate, out endHour, out endMinute);
			start.AutoSize = true;
			start.AutoSizeMode = AutoSizeMode.GrowAndShrink;
			start.Anchor = AnchorStyles.Left;
			end.AutoSize = true;
			end.AutoSizeMode = AutoSizeMode.GrowAndShrink;
			end.Anchor = AnchorStyles.Left;
			_intervalStartDate = startDate;
			_intervalStartHour = startHour;
			_intervalStartMinute = startMinute;
			_intervalEndDate = endDate;
			_intervalEndHour = endHour;
			_intervalEndMinute = endMinute;
			row.Controls.Add(start, 0, 0);
			row.Controls.Add(end, 1, 0);
			return row;
		}

		private Control BuildIntervalEndpointEditor(string caption, string namePrefix, out DateTimePicker datePicker, out ClockNumber hourBox, out ClockNumber minuteBox)
		{
			TableLayoutPanel tableLayoutPanel = new TableLayoutPanel();
			tableLayoutPanel.BackColor = Surface;
			tableLayoutPanel.Margin = new Padding(0);
			tableLayoutPanel.ColumnCount = 5;
			tableLayoutPanel.RowCount = 1;
			tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 38f));
			Label label = MakeLabel(caption, _fontUiBold, Accent, ContentAlignment.MiddleLeft);
			label.AutoSize = true;
			label.Margin = new Padding(0, 0, 8, 0);
			label.Anchor = AnchorStyles.Left;
			DateTimePicker dateTimePicker = new DateTimePicker();
			dateTimePicker.Name = namePrefix + "Date";
			dateTimePicker.AccessibleName = caption + "日期";
			dateTimePicker.Font = _fontUi;
			dateTimePicker.Format = DateTimePickerFormat.Custom;
			dateTimePicker.CustomFormat = "yyyy-MM-dd";
			dateTimePicker.ShowUpDown = false;
			dateTimePicker.MinDate = new DateTime(1970, 1, 1);
			dateTimePicker.MaxDate = new DateTime(2100, 12, 31);
			dateTimePicker.Width = 146;
			dateTimePicker.Margin = new Padding(0, 0, 10, 0);
			dateTimePicker.Anchor = AnchorStyles.Left;
			ClockNumber clockNumber = MakeClockNumber(23);
			clockNumber.Name = namePrefix + "Hour";
			clockNumber.AccessibleName = caption + "小时";
			clockNumber.Width = 60;
			clockNumber.Margin = new Padding(0, 0, 2, 0);
			clockNumber.Anchor = AnchorStyles.Left;
			Label label2 = MakeLabel(":", _fontInputTime, Ink, ContentAlignment.MiddleCenter);
			label2.AutoSize = true;
			label2.Margin = new Padding(4, 0, 4, 0);
			label2.Anchor = AnchorStyles.Left;
			ClockNumber clockNumber2 = MakeClockNumber(59);
			clockNumber2.Name = namePrefix + "Minute";
			clockNumber2.AccessibleName = caption + "分钟";
			clockNumber2.Width = 60;
			clockNumber2.Margin = new Padding(2, 0, 0, 0);
			clockNumber2.Anchor = AnchorStyles.Left;
			tableLayoutPanel.Controls.Add(label, 0, 0);
			tableLayoutPanel.Controls.Add(dateTimePicker, 1, 0);
			tableLayoutPanel.Controls.Add(clockNumber, 2, 0);
			tableLayoutPanel.Controls.Add(label2, 3, 0);
			tableLayoutPanel.Controls.Add(clockNumber2, 4, 0);
			datePicker = dateTimePicker;
			hourBox = clockNumber;
			minuteBox = clockNumber2;
			return tableLayoutPanel;
		}

		private Control BuildIntervalBanner()
		{
			_intervalBanner = new SurfacePanel();
			_intervalBanner.Name = "IntervalNoticeBanner";
			_intervalBanner.Dock = DockStyle.Fill;
			_intervalBanner.Margin = new Padding(0);
			_intervalBanner.Padding = new Padding(1);
			_intervalBanner.BackColor = InfoBack;
			_intervalBanner.BorderColor = InfoBorder;
			_intervalBannerLayout = new TableLayoutPanel();
			_intervalBannerLayout.Dock = DockStyle.Fill;
			_intervalBannerLayout.BackColor = InfoBack;
			_intervalBannerLayout.Margin = new Padding(0);
			_intervalBannerLayout.Padding = new Padding(12, 4, 8, 4);
			_intervalBannerLayout.ColumnCount = 3;
			_intervalBannerLayout.RowCount = 1;
			_intervalBannerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
			_intervalBannerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			_intervalBannerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			_intervalBannerLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
			_intervalBannerLabel = new Label();
			_intervalBannerLabel.AutoSize = false;
			_intervalBannerLabel.Dock = DockStyle.Fill;
			_intervalBannerLabel.BackColor = InfoBack;
			_intervalBannerLabel.Font = _fontUi;
			_intervalBannerLabel.ForeColor = InfoText;
			_intervalBannerLabel.Margin = new Padding(0);
			_intervalBannerLabel.Padding = new Padding(0, 0, 8, 0);
			_intervalBannerLabel.TextAlign = ContentAlignment.MiddleLeft;
			_intervalBannerLabel.Text = "区间以 UTC 为基准；结束时间必须晚于开始时间。";
			_intervalBannerActionButton = new SoftButton();
			_intervalBannerActionButton.Name = "IntervalOccurrenceButton";
			_intervalBannerActionButton.AccessibleName = "切换开始时刻的第一次或第二次出现";
			_intervalBannerActionButton.AutoSize = false;
			_intervalBannerActionButton.Width = 132;
			_intervalBannerActionButton.Height = 27;
			_intervalBannerActionButton.FlatStyle = FlatStyle.Flat;
			_intervalBannerActionButton.FlatAppearance.BorderSize = 0;
			_intervalBannerActionButton.FlatAppearance.MouseOverBackColor = Color.FromArgb(180, 83, 9);
			_intervalBannerActionButton.FlatAppearance.MouseDownBackColor = Color.FromArgb(124, 45, 18);
			_intervalBannerActionButton.BackColor = WarnText;
			_intervalBannerActionButton.ForeColor = Color.White;
			_intervalBannerActionButton.Font = _fontSmallBold;
			_intervalBannerActionButton.Cursor = Cursors.Hand;
			_intervalBannerActionButton.UseVisualStyleBackColor = false;
			_intervalBannerActionButton.Margin = new Padding(6, 0, 0, 0);
			_intervalBannerActionButton.Anchor = AnchorStyles.Right;
			_intervalBannerActionButton.Visible = false;
			_intervalBannerLayout.Controls.Add(_intervalBannerLabel, 0, 0);
			_intervalBannerLayout.Controls.Add(_intervalBannerActionButton, 1, 0);
			_intervalEndActionButton=MakeSecondaryButton("结束改用第二次",132);
			_intervalEndActionButton.Name="IntervalEndOccurrenceButton";
			_intervalEndActionButton.AccessibleName="切换结束时刻的第一次或第二次出现";
			_intervalEndActionButton.Visible=false;
			_intervalEndActionButton.Height=27;
			_intervalEndActionButton.Font=_fontSmallBold;
			_intervalEndActionButton.Margin=new Padding(6,0,0,0);
			_intervalEndActionButton.Anchor=AnchorStyles.Right;
			_intervalEndActionButton.Click+=delegate{_intervalEndLater=!_intervalEndLater;RefreshInterval();};
			_intervalBannerLayout.Controls.Add(_intervalEndActionButton,2,0);
			_intervalBanner.Controls.Add(_intervalBannerLayout);
			return _intervalBanner;
		}

		private Control BuildIntervalResultHeader()
		{
			TableLayoutPanel tableLayoutPanel = new TableLayoutPanel();
			tableLayoutPanel.Dock = DockStyle.Fill;
			tableLayoutPanel.BackColor = Surface;
			tableLayoutPanel.Margin = new Padding(0);
			tableLayoutPanel.ColumnCount = 2;
			tableLayoutPanel.RowCount = 1;
			tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
			tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
			Label label = MakeLabel("区间结果", _fontSectionTitle, Ink, ContentAlignment.MiddleLeft);
			label.AutoSize = true;
			label.Anchor = AnchorStyles.Left;
			_intervalSummaryLabel = MakeLabel("—", _fontSmall, Muted, ContentAlignment.MiddleRight);
			_intervalSummaryLabel.AutoSize = false;
			_intervalSummaryLabel.Dock = DockStyle.Fill;
			_intervalSummaryLabel.Margin = new Padding(12, 0, 0, 0);
			tableLayoutPanel.Controls.Add(label, 0, 0);
			tableLayoutPanel.Controls.Add(_intervalSummaryLabel, 1, 0);
			return tableLayoutPanel;
		}

		private Control BuildIntervalResultGrid()
		{
			_intervalResultGrid = new TableLayoutPanel();
			_intervalResultGrid.Name = "IntervalResultGrid";
			_intervalResultGrid.Dock = DockStyle.Fill;
			_intervalResultGrid.Margin = new Padding(0);
			_intervalResultGrid.BackColor = Line;
			_intervalResultGrid.ColumnCount = 5;
			_intervalResultGrid.RowCount = 4;
			_intervalResultGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 30f));
			_intervalResultGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 33.333f));
			_intervalResultGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 33.333f));
			_intervalResultGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 33.334f));
			float[] array = new float[5] { 20f, 23f, 23f, 12f, 22f };
			for (int i = 0; i < array.Length; i++)
			{
				_intervalResultGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, array[i]));
			}
			string[] array2 = new string[5] { "地点", "开始（当地）", "结束（当地）", "当地用时", "UTC 偏移" };
			for (int j = 0; j < array2.Length; j++)
			{
				Label control = MakeGridLabel(array2[j], _fontHeaderCell, Muted, HeaderCellBack, ContentAlignment.MiddleLeft);
				_intervalResultGrid.Controls.Add(control, j, 0);
			}
			_intervalResultLabels = new Label[3, 5];
			Font[] array3 = new Font[5] { _fontUi, _fontSmall, _fontSmall, _fontSmall, _fontSmall };
			for (int k = 0; k < 3; k++)
			{
				for (int l = 0; l < 5; l++)
				{
					Label label = MakeGridLabel("—", array3[l], Ink, Surface, ContentAlignment.MiddleLeft);
					_intervalResultLabels[k, l] = label;
					_intervalResultGrid.Controls.Add(label, l, k + 1);
				}
			}
			return _intervalResultGrid;
		}

		private Panel BuildCommonPage()
		{
			InitCommonTimes();
			Panel panel = new Panel();
			panel.Dock = DockStyle.Fill;
			panel.Margin = new Padding(0);
			panel.BackColor = Surface;
			TableLayoutPanel tableLayoutPanel = new TableLayoutPanel();
			tableLayoutPanel.Dock = DockStyle.Fill;
			tableLayoutPanel.BackColor = Surface;
			tableLayoutPanel.Margin = new Padding(0);
			tableLayoutPanel.ColumnCount = 1;
			tableLayoutPanel.RowCount = 3;
			tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
			tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 30f));
			tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 6f));
			tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
			TableLayoutPanel tableLayoutPanel2 = new TableLayoutPanel();
			tableLayoutPanel2.Dock = DockStyle.Fill;
			tableLayoutPanel2.BackColor = Surface;
			tableLayoutPanel2.Margin = new Padding(0);
			tableLayoutPanel2.ColumnCount = 2;
			tableLayoutPanel2.RowCount = 1;
			tableLayoutPanel2.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			tableLayoutPanel2.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
			tableLayoutPanel2.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
			Label label = MakeLabel("常用时间对照", _fontSectionTitle, Ink, ContentAlignment.MiddleLeft);
			label.AutoSize = true;
			label.Anchor = AnchorStyles.Left;
			_commonDateLabel = MakeLabel("按各地今天换算", _fontSmall, Muted, ContentAlignment.MiddleRight);
			_commonDateLabel.AutoSize = false;
			_commonDateLabel.Dock = DockStyle.Fill;
			_commonDateLabel.Margin = new Padding(12, 0, 0, 0);
			_commonDateLabel.Text = "按各地当天换算，跨日显示相差天数";
			tableLayoutPanel2.Controls.Add(label, 0, 0);
			tableLayoutPanel2.Controls.Add(_commonDateLabel, 1, 0);
			_commonScroll = new Panel();
			_commonScroll.Dock = DockStyle.Fill;
			_commonScroll.BackColor = Surface;
			_commonScroll.Margin = new Padding(0);
			_commonScroll.AutoScroll = true;
			_commonScroll.Resize += delegate
			{
				LayoutCommonTable();
			};
			BuildCommonTable();
			tableLayoutPanel.Controls.Add(tableLayoutPanel2, 0, 0);
			tableLayoutPanel.Controls.Add(_commonScroll, 0, 2);
			panel.Controls.Add(tableLayoutPanel);
			return panel;
		}

		private void BuildCommonTable()
		{
			_commonTable = new TableLayoutPanel();
			_commonTable.Name = "CommonTimeTable";
			_commonTable.BackColor = Line;
			_commonTable.Margin = new Padding(0);
			_commonTable.AutoSize = false;
			_commonTable.ColumnCount = 5;
			_commonTable.RowCount = _commonTimes.Length + 1;
			_commonTable.Location = new Point(0, 0);
			_commonTable.Width = 820;
			float[] array = new float[5] { 6f, 20f, 24f, 24f, 26f };
			for (int i = 0; i < array.Length; i++)
			{
				_commonTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, array[i]));
			}
			for (int j = 0; j < _commonTable.RowCount; j++)
			{
				_commonTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 29f));
			}
			_commonTable.Height = 29 * _commonTable.RowCount;
			_commonTable.Controls.Add(MakeGridLabel("#", _fontHeaderCell, Muted, HeaderCellBack, ContentAlignment.MiddleCenter), 0, 0);
			_commonTable.Controls.Add(MakeGridLabel("参照地点", _fontHeaderCell, Muted, HeaderCellBack, ContentAlignment.MiddleLeft), 1, 0);
			_commonTable.Controls.Add(MakeGridLabel(ZoneCatalog.All[0].PlaceName, _fontHeaderCell, Muted, HeaderCellBack, ContentAlignment.MiddleLeft), 2, 0);
			_commonTable.Controls.Add(MakeGridLabel(ZoneCatalog.All[1].PlaceName, _fontHeaderCell, Muted, HeaderCellBack, ContentAlignment.MiddleLeft), 3, 0);
			_commonTable.Controls.Add(MakeGridLabel(ZoneCatalog.All[2].PlaceName, _fontHeaderCell, Muted, HeaderCellBack, ContentAlignment.MiddleLeft), 4, 0);
			_commonLabels = new Label[_commonTimes.Length, 5];
			for (int k = 0; k < _commonTimes.Length; k++)
			{
				for (int l = 0; l < 5; l++)
				{
					Font font = ((l == 0) ? _fontSmall : _fontUi);
					Label label = MakeGridLabel("—", font, Ink, (k % 2 == 0) ? Surface : RowAlt, (l == 0) ? ContentAlignment.MiddleCenter : ContentAlignment.MiddleLeft);
					_commonLabels[k, l] = label;
					_commonTable.Controls.Add(label, l, k + 1);
				}
			}
			_commonScroll.Controls.Add(_commonTable);
		}

		private void InitCommonTimes()
		{
			if(!ZoneCatalog.IsDefault)
			{
				_commonTimes=new[]{6,8,9,10,12,14,16,18,20,22,23}.Select(h=>new CommonReferenceTime(ZoneCatalog.All[0],h,0)).ToArray();
				return;
			}
			_commonTimes = new CommonReferenceTime[11]
			{
				new CommonReferenceTime(ZoneCatalog.All[0], 6, 0),
				new CommonReferenceTime(ZoneCatalog.All[0], 7, 30),
				new CommonReferenceTime(ZoneCatalog.All[0], 8, 30),
				new CommonReferenceTime(ZoneCatalog.All[0], 11, 30),
				new CommonReferenceTime(ZoneCatalog.All[0], 14, 0),
				new CommonReferenceTime(ZoneCatalog.All[0], 17, 30),
				new CommonReferenceTime(ZoneCatalog.All[0], 22, 0),
				new CommonReferenceTime(ZoneCatalog.All[2], 0, 0),
				new CommonReferenceTime(ZoneCatalog.All[2], 10, 0),
				new CommonReferenceTime(ZoneCatalog.All[1], 17, 30),
				new CommonReferenceTime(ZoneCatalog.All[1], 10, 0)
			};
		}

		protected override void OnShown(EventArgs e)
		{
			base.OnShown(e);
			DesktopStyle.ApplyWindowCorners(this);
			LayoutCommonTable();
		}

		private void PopulateIntervalSources()
		{
			if (_intervalSourceCombo != null)
			{
				for (int i = 0; i < ZoneCatalog.All.Count; i++)
				{
					_intervalSourceCombo.Items.Add(ZoneCatalog.All[i]);
				}
				_intervalSourceCombo.SelectedItem = _intervalSourceZone;
			}
		}

		private void WireFeatureEvents()
		{
			_singleNavButton.Click += delegate
			{
				SelectWorkspacePage(WorkspacePage.Single);
			};
			_intervalNavButton.Click += delegate
			{
				SelectWorkspacePage(WorkspacePage.Interval);
			};
			_commonNavButton.Click += delegate
			{
				SelectWorkspacePage(WorkspacePage.Common);
			};
			_intervalSourceCombo.SelectedIndexChanged += IntervalSourceCombo_SelectedIndexChanged;
			_intervalStartDate.ValueChanged += IntervalInputChanged;
			_intervalStartHour.ValueChanged += IntervalInputChanged;
			_intervalStartMinute.ValueChanged += IntervalInputChanged;
			_intervalEndDate.ValueChanged += IntervalInputChanged;
			_intervalEndHour.ValueChanged += IntervalInputChanged;
			_intervalEndMinute.ValueChanged += IntervalInputChanged;
			_intervalNowButton.Click += IntervalNowButton_Click;
			_intervalBannerActionButton.Click += IntervalBannerActionButton_Click;
			_toolTip.SetToolTip(_singleNavButton, "单点时间和滑杆换算。");
			_toolTip.SetToolTip(_intervalNavButton, "输入开始与结束时间，比较三地区间。");
			_toolTip.SetToolTip(_commonNavButton, "常用时间对照表，按各地今天自动换算。");
			_toolTip.SetToolTip(_intervalSourceCombo, "区间开始和结束时间按这个地点的当地钟表时间解释。");
			_toolTip.SetToolTip(_intervalNowButton, "开始设为源时区当前时刻，结束设为 1 小时后。");
			_toolTip.SetToolTip(_intervalBannerActionButton, "时钟回拨时，切换开始时刻的第一次或第二次出现。");
		}

		private void SeedIntervalInputs(DateTimeOffset now)
		{
			ZoneMoment zoneMoment = TimeMath.At(_intervalSourceZone, now);
			DateTime value = new DateTime(zoneMoment.Wall.Year, zoneMoment.Wall.Month, zoneMoment.Wall.Day, zoneMoment.Wall.Hour, zoneMoment.Wall.Minute, 0, DateTimeKind.Unspecified);
			DateTime value2 = TimeMath.At(_intervalSourceZone,now.AddHours(1)).Wall;
			_intervalStartDate.Value = ClampPickerValue(_intervalStartDate, value);
			_intervalStartHour.Value = value.Hour;
			_intervalStartMinute.Value = value.Minute;
			_intervalEndDate.Value = ClampPickerValue(_intervalEndDate, value2);
			_intervalEndHour.Value = value2.Hour;
			_intervalEndMinute.Value = value2.Minute;
			_intervalUseSecondOccurrence = UseSecondOccurrenceForInstant(_intervalSourceZone, now);
			_intervalEndLater = UseSecondOccurrenceForInstant(_intervalSourceZone, now.AddHours(1));
		}

		private static DateTime ClampPickerValue(DateTimePicker picker, DateTime value)
		{
			if (value < picker.MinDate)
			{
				return picker.MinDate.Date;
			}
			if (value > picker.MaxDate)
			{
				return picker.MaxDate.Date;
			}
			return value.Date;
		}

		private void IntervalSourceCombo_SelectedIndexChanged(object sender, EventArgs e)
		{
			if (!_suppressRefresh)
			{
				ZoneDefinition zoneDefinition = _intervalSourceCombo.SelectedItem as ZoneDefinition;
				if (zoneDefinition != null && !object.ReferenceEquals(zoneDefinition, _intervalSourceZone))
				{
					_intervalSourceZone = zoneDefinition;
					if(_persistSource)SavePreferredSource(zoneDefinition);
					_intervalUseSecondOccurrence = _intervalEndLater = false;
					RefreshInterval();
				}
			}
		}

		private void IntervalInputChanged(object sender, EventArgs e)
		{
			if (!_suppressRefresh)
			{
				if(sender==_intervalStartDate || sender==_intervalStartHour || sender==_intervalStartMinute)_intervalUseSecondOccurrence=false;
				else _intervalEndLater=false;
				RefreshInterval();
			}
		}

		private void IntervalNowButton_Click(object sender, EventArgs e)
		{
			DateTimeOffset utcNow = DateTimeOffset.UtcNow;
			ZoneMoment zoneMoment = TimeMath.At(_intervalSourceZone, utcNow);
			DateTime value = new DateTime(zoneMoment.Wall.Year, zoneMoment.Wall.Month, zoneMoment.Wall.Day, zoneMoment.Wall.Hour, zoneMoment.Wall.Minute, 0, DateTimeKind.Unspecified);
			DateTime value2 = TimeMath.At(_intervalSourceZone,utcNow.AddHours(1)).Wall;
			_suppressRefresh = true;
			_intervalStartDate.Value = ClampPickerValue(_intervalStartDate, value);
			_intervalStartHour.Value = value.Hour;
			_intervalStartMinute.Value = value.Minute;
			_intervalEndDate.Value = ClampPickerValue(_intervalEndDate, value2);
			_intervalEndHour.Value = value2.Hour;
			_intervalEndMinute.Value = value2.Minute;
			_suppressRefresh = false;
			_intervalUseSecondOccurrence = UseSecondOccurrenceForInstant(_intervalSourceZone, utcNow);
			_intervalEndLater = UseSecondOccurrenceForInstant(_intervalSourceZone, utcNow.AddHours(1));
			RefreshInterval();
		}

		private void IntervalBannerActionButton_Click(object sender, EventArgs e)
		{
			_intervalUseSecondOccurrence = !_intervalUseSecondOccurrence;
			RefreshInterval();
		}

		private void RefreshInterval()
		{
			if (_suppressRefresh)
			{
				return;
			}
			try
			{
				DateTime startWall = BuildIntervalWall(_intervalStartDate, _intervalStartHour, _intervalStartMinute);
				DateTime endWall = BuildIntervalWall(_intervalEndDate, _intervalEndHour, _intervalEndMinute);
				IntervalResult intervalResult = TimeMath.ConvertInterval(_intervalSourceZone, startWall, endWall, _intervalUseSecondOccurrence, _intervalEndLater);
				if (!intervalResult.Start.InputAmbiguous)_intervalUseSecondOccurrence=false;
				if (!intervalResult.End.InputAmbiguous)_intervalEndLater=false;
				_intervalEndActionButton.Visible=intervalResult.End.InputAmbiguous;
				_intervalEndActionButton.Text=_intervalEndLater?"结束改用第一次":"结束改用第二次";
				RenderInterval(intervalResult);
			}
			catch (Exception ex)
			{
				ClearIntervalResults();
				_intervalEndActionButton.Visible=false;
				SetIntervalBanner(true, "区间换算失败：" + ex.Message, false, null);
			}
		}

		private static DateTime BuildIntervalWall(DateTimePicker datePicker, ClockNumber hourBox, ClockNumber minuteBox)
		{
			return datePicker.Value.Date.AddHours((int)hourBox.Value).AddMinutes((int)minuteBox.Value);
		}

		private void RenderInterval(IntervalResult interval)
		{
			bool flag = interval.HasInvalidEndpoint || interval.HasAmbiguousEndpoint;
			string message = BuildIntervalEndpointNotice(interval);
			string text = (_intervalUseSecondOccurrence ? "开始改用第一次" : "开始改用第二次");
			if (!interval.IsValid)
			{
				ClearIntervalResults();
				_intervalSummaryLabel.Text = "结束时间需晚于开始时间";
				_intervalSummaryLabel.ForeColor = WarnText;
				string reason = interval.HasInvalidEndpoint ? message + " 顺延后结束时间须晚于开始时间。" : "结束时间必须晚于开始时间。请调整开始或结束的日期与时刻。";
				SetIntervalBanner(true, reason, interval.Start.InputAmbiguous, interval.Start.InputAmbiguous ? text : null);
				return;
			}
			DateTime date = interval.Start.Source.Wall.Date;
			for (int i = 0; i < ZoneCatalog.All.Count; i++)
			{
				ZoneDefinition zoneDefinition = ZoneCatalog.All[i];
				ZoneMoment zoneMoment = interval.StartMomentFor(zoneDefinition);
				ZoneMoment zoneMoment2 = interval.EndMomentFor(zoneDefinition);
				bool flag2 = object.ReferenceEquals(zoneDefinition, _intervalSourceZone);
				Color color = Color.FromArgb(ZoneCatalog.Accent(i));
				Color backColor = (flag2 ? BlendWithWhite(color, 0.86) : ((i % 2 == 0) ? Surface : RowAlt));
				_intervalResultLabels[i, 0].Text = zoneDefinition.DisplayName + (flag2 ? "（源）" : "");
				_intervalResultLabels[i, 0].ForeColor = color;
				_intervalResultLabels[i, 0].Font = _fontUi;
				_intervalResultLabels[i, 1].Text = TimeMath.FormatDateWithWeekday(zoneMoment.Wall.Date) + " " + TimeMath.FormatTime(zoneMoment.Wall);
				_intervalResultLabels[i, 1].ForeColor = Ink;
				_intervalResultLabels[i, 2].Text = TimeMath.FormatDateWithWeekday(zoneMoment2.Wall.Date) + " " + TimeMath.FormatTime(zoneMoment2.Wall);
				_intervalResultLabels[i, 2].ForeColor = Ink;
				_intervalResultLabels[i, 3].Text = TimeMath.FormatDuration(interval.LocalClockSpanFor(zoneDefinition));
				_intervalResultLabels[i, 3].ForeColor = Muted;
				string text2 = ((!(zoneMoment.Offset == zoneMoment2.Offset)) ? (TimeMath.FormatOffset(zoneMoment.Offset) + " → " + TimeMath.FormatOffset(zoneMoment2.Offset)) : TimeMath.FormatOffset(zoneMoment.Offset));
				_intervalResultLabels[i, 4].Text = text2;
				_intervalResultLabels[i, 4].ForeColor = Ink;
				for (int j = 0; j < 5; j++)
				{
					_intervalResultLabels[i, j].BackColor = backColor;
				}
			}
			_intervalSummaryLabel.Text = "实际经过 " + TimeMath.FormatDuration(interval.UtcDuration) + " · UTC " + TimeMath.FormatUtc(interval.Start.Utc) + " → " + TimeMath.FormatUtc(interval.End.Utc);
			_intervalSummaryLabel.ForeColor = Muted;
			if (flag)
			{
				SetIntervalBanner(true, message, interval.Start.InputAmbiguous, interval.Start.InputAmbiguous ? text : null);
			}
			else
			{
				SetIntervalBanner(false, "区间按 UTC 精确计算；当地用时和偏移变化会自动体现夏令时。", false, null);
			}
		}

		private static string BuildIntervalEndpointNotice(IntervalResult interval)
		{
			StringBuilder stringBuilder = new StringBuilder();
			AppendIntervalEndpointNotice(stringBuilder, "起点", interval.Start);
			AppendIntervalEndpointNotice(stringBuilder, "终点", interval.End);
			return stringBuilder.ToString();
		}

		private static void AppendIntervalEndpointNotice(StringBuilder builder, string label, ConversionResult endpoint)
		{
			if (endpoint.InputInvalid)
			{
				if (builder.Length > 0)
				{
					builder.Append(' ');
				}
				builder.Append(label);
				builder.Append(' ');
				builder.Append(FormatGap(endpoint,false));
			}
			else if (endpoint.InputAmbiguous)
			{
				if (builder.Length > 0)
				{
					builder.Append(' ');
				}
				builder.Append(label);
				builder.Append(endpoint.UsedSecondOccurrence ? "第二次" : "第一次");
				builder.Append("（");
				builder.Append(TimeMath.FormatOffset(endpoint.Source.Offset));
				builder.Append("）。");
			}
		}

		private void SetIntervalBanner(bool warning, string message, bool showAction, string actionText)
		{
			Color backColor = (warning ? WarnBack : InfoBack);
			Color borderColor = (warning ? WarnBorder : InfoBorder);
			Color color = (warning ? WarnText : InfoText);
			_intervalBanner.BackColor = backColor;
			_intervalBanner.BorderColor = borderColor;
			_intervalBannerLayout.BackColor = backColor;
			_intervalBannerLabel.BackColor = backColor;
			_intervalBannerLabel.ForeColor = color;
			_intervalBannerLabel.Text = message;
			_intervalBannerActionButton.Visible = showAction;
			if (showAction)
			{
				_intervalBannerActionButton.Text = actionText;
				_intervalBannerActionButton.BackColor = color;
			}
			_intervalBannerLayout.PerformLayout();
		}

		private void ClearIntervalResults()
		{
			for (int i = 0; i < 3; i++)
			{
				for (int j = 0; j < 5; j++)
				{
					_intervalResultLabels[i, j].Text = "—";
					_intervalResultLabels[i, j].BackColor = ((i % 2 == 0) ? Surface : RowAlt);
				}
			}
			_intervalSummaryLabel.Text = "—";
			_intervalSummaryLabel.ForeColor = Muted;
		}

		private void RefreshCommonTable(DateTimeOffset now)
		{
			if (_commonTable == null || _commonDateLabel == null)
			{
				return;
			}
			_commonDateLabel.Text = string.Join("   ·   ", ZoneCatalog.All.Select(z=>z.PlaceName+" "+TimeMath.TodayIn(z,now).ToString("M月d日", CultureInfo.InvariantCulture)));
			for (int i = 0; i < _commonTimes.Length; i++)
			{
				CommonReferenceTime commonReferenceTime = _commonTimes[i];
				DateTime dateTime = TimeMath.TodayIn(commonReferenceTime.Zone, now);
				ConversionResult conversionResult = TimeMath.ConvertFromWall(wall: new DateTime(dateTime.Year, dateTime.Month, dateTime.Day, commonReferenceTime.Hour, commonReferenceTime.Minute, 0, DateTimeKind.Unspecified), source: commonReferenceTime.Zone, secondOccurrence: false);
				Color color = Color.FromArgb(ZoneCatalog.Accent(ZoneCatalog.All.IndexOf(commonReferenceTime.Zone)));
				Color color2 = ((i % 2 == 0) ? Surface : RowAlt);
				for (int j = 0; j < 5; j++)
				{
					_commonLabels[i, j].BackColor = color2;
				}
				_commonLabels[i, 0].Text = (i + 1).ToString(CultureInfo.InvariantCulture);
				_commonLabels[i, 0].ForeColor = Muted;
				_commonLabels[i, 0].Font = _fontSmall;
				_commonLabels[i, 1].Text = CommonZoneName(commonReferenceTime.Zone);
				_commonLabels[i, 1].ForeColor = color;
				_commonLabels[i, 1].Font = _fontUiBold;
				for (int k = 0; k < ZoneCatalog.All.Count; k++)
				{
					ZoneDefinition zoneDefinition = ZoneCatalog.All[k];
					ZoneMoment zoneMoment = conversionResult.MomentFor(zoneDefinition);
					int days = (zoneMoment.Wall.Date - conversionResult.Source.Wall.Date).Days;
					Label label = _commonLabels[i, k + 2];
					bool flag = object.ReferenceEquals(zoneDefinition, commonReferenceTime.Zone);
					label.Text = TimeMath.FormatTime(zoneMoment.Wall) + DayMarker(days);
					label.Font = (flag ? _fontUiBold : _fontUi);
					label.ForeColor = (flag ? color : Ink);
					label.BackColor = (flag ? BlendWithWhite(color, 0.86) : color2);
				}
			}
			_commonDateSignature = BuildCommonDateSignature(now);
			LayoutCommonTable();
		}

		private void LayoutCommonTable()
		{
			if (_commonScroll != null && _commonTable != null)
			{
				int num = _commonScroll.ClientSize.Width;
				if (num > 0)
				{
					_commonTable.Width = num;
				}
			}
		}

		private void RefreshCommonIfDateChanged(DateTimeOffset now)
		{
			if (_commonTable != null)
			{
				string a = BuildCommonDateSignature(now);
				if (!string.Equals(a, _commonDateSignature, StringComparison.Ordinal))
				{
					RefreshCommonTable(now);
				}
			}
		}

		private static string BuildCommonDateSignature(DateTimeOffset now)
		{
			return TimeMath.FormatDate(TimeMath.TodayIn(ZoneCatalog.All[0], now)) + "|" + TimeMath.FormatDate(TimeMath.TodayIn(ZoneCatalog.All[1], now)) + "|" + TimeMath.FormatDate(TimeMath.TodayIn(ZoneCatalog.All[2], now));
		}

		private static string CommonZoneName(ZoneDefinition zone)
		{
			return zone.PlaceName;
		}

		private static string DayMarker(int dayDifference)
		{
			if (dayDifference == 0)
			{
				return string.Empty;
			}
			return "（" + ((dayDifference > 0) ? "+" : "−") + Math.Abs(dayDifference).ToString(CultureInfo.InvariantCulture) + "天）";
		}
	}
}
