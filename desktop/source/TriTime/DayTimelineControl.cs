using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace TriTime
{
    internal sealed class TimelineItemEventArgs : EventArgs
    {
        internal PlannerAgendaItem Item { get; private set; }
        internal TimelineItemEventArgs(PlannerAgendaItem item) { Item=item; }
    }

    /// <summary>A full Beijing calendar day; its parent scroll panel supplies the viewport.</summary>
    internal sealed class DayTimelineControl : Control
    {
        private readonly Font _hourFont,_titleFont,_detailFont;
        private readonly ToolTip _tips=new ToolTip();
        private readonly List<PlannerAgendaItem> _items=new List<PlannerAgendaItem>();
        private readonly List<DayTimelinePlacement> _placements=new List<DayTimelinePlacement>();
        private readonly List<Rectangle> _blocks=new List<Rectangle>();
        private readonly float _scale;
        private DateTime _date;
        private int _nowMinute=-1,_hover=-1,_selected=-1,_agendaVersion;
        internal event EventHandler<TimelineItemEventArgs> ItemActivated;
        internal int ItemCount {get{return _items.Count;}}
        internal int CurrentMinute {get{return _nowMinute;}}
        internal float HourHeight {get{return 54*_scale;}}
        internal int FirstMinute {get{return _items.Count==0?8*60:(int)_items[0].StartTime.Value.TotalMinutes;}}
        internal IList<Rectangle> BlockBounds {get{return _blocks.AsReadOnly();}}
        private int S(float value){return (int)Math.Round(value*_scale);}
        internal DayTimelineControl(float scale)
        {
            _scale=scale;Name="BeijingDayTimeline";AccessibleName="北京时间一日时间条";
            AccessibleDescription="从零点到二十四点的课程和有明确时段的安排。滚动查看，点击安排可编辑。";
            BackColor=Color.White;ForeColor=DesktopStyle.Ink;
            SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
            _hourFont=DesktopStyle.Numbers(9,false);
            _titleFont=DesktopStyle.Ui(10,FontStyle.Bold);_detailFont=DesktopStyle.Ui(9,FontStyle.Regular);
            Height=S(24*54+42);Width=S(600);TabStop=true;
            _tips.InitialDelay=350;_tips.ReshowDelay=150;_tips.AutoPopDelay=12000;
        }
        internal void SetAgenda(DateTime date,IList<PlannerAgendaItem> items,DateTime beijingNow)
        {
            _date=date.Date;_agendaVersion++;_tips.SetToolTip(this,"");Cursor=Cursors.Default;_items.Clear();
            foreach(PlannerAgendaItem item in items)
                if(item.StartTime.HasValue && item.EndTime.HasValue && item.EndTime.Value>item.StartTime.Value)_items.Add(item);
            _items.Sort(delegate(PlannerAgendaItem a,PlannerAgendaItem b)
            {
                int compare=a.StartTime.Value.CompareTo(b.StartTime.Value);
                return compare!=0?compare:string.Compare(a.Id,b.Id,StringComparison.Ordinal);
            });
            List<DayTimelineSpan> spans=new List<DayTimelineSpan>();
            for(int i=0;i<_items.Count;i++)spans.Add(new DayTimelineSpan{SourceIndex=i,StartMinute=_items[i].StartTime.Value.TotalMinutes,EndMinute=_items[i].EndTime.Value.TotalMinutes});
            _placements.Clear();foreach(DayTimelinePlacement placement in DayTimelineLayout.Arrange(spans))_placements.Add(placement);
            _hover=-1;_selected=-1;UpdateNow(beijingNow);LayoutBlocks();Invalidate();if(IsHandleCreated)AccessibilityNotifyClients(AccessibleEvents.Reorder,-1);
        }
        internal void UpdateNow(DateTime beijingNow)
        {
            int minute=beijingNow.Date==_date?beijingNow.Hour*60+beijingNow.Minute:-1;
            if(minute==_nowMinute)return;_nowMinute=minute;Invalidate();
        }
        internal int ScrollPositionForMinute(int minute){return Math.Max(0,S(16)+(int)(Math.Max(0,Math.Min(1440,minute))/60.0*HourHeight)-S(35));}
        internal Rectangle CaptionBoundsForBlock(int index,int viewportTop)
        {
            if(index<0 || index>=_blocks.Count)return Rectangle.Empty;
            Rectangle rect=_blocks[index];
            int height=Math.Min(S(58),Math.Max(0,rect.Height-S(12)));
            int first=rect.Top+S(6),last=Math.Max(first,rect.Bottom-S(6)-height);
            int top=Math.Min(last,Math.Max(first,viewportTop+S(6)));
            return new Rectangle(rect.Left+S(11),top,Math.Max(0,rect.Width-S(22)),height);
        }
        private void LayoutBlocks()
        {
            _blocks.Clear();
            for(int i=0;i<_items.Count;i++)_blocks.Add(Rectangle.Empty);
            foreach(DayTimelinePlacement p in _placements)
            {
                PlannerAgendaItem item=_items[p.SourceIndex];
                float laneWidth=Math.Max(S(8),(Width-S(85))/(float)Math.Max(1,p.LaneCount));
                int left=S(65)+(int)(laneWidth*p.Lane),right=S(65)+(int)(laneWidth*(p.Lane+1))-S(7);
                int top=S(16)+(int)(item.StartTime.Value.TotalMinutes/60*HourHeight);
                int bottom=S(16)+(int)(item.EndTime.Value.TotalMinutes/60*HourHeight);
                _blocks[p.SourceIndex]=new Rectangle(left,top,Math.Max(S(3),right-left),Math.Max(1,bottom-top-S(2)));
            }
        }
        protected override void OnSizeChanged(EventArgs e){base.OnSizeChanged(e);LayoutBlocks();}
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);Graphics g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            using(Pen line=new Pen(Color.FromArgb(231,238,233)))
            using(Brush hourBrush=new SolidBrush(DesktopStyle.Muted))
            {
                for(int hour=0;hour<=24;hour++)
                {
                    int y=S(16)+(int)(hour*HourHeight);
                    if(y+S(20)<e.ClipRectangle.Top || y-S(20)>e.ClipRectangle.Bottom)continue;
                    string label=hour.ToString("00",CultureInfo.InvariantCulture)+":00";
                    g.DrawString(label,_hourFont,hourBrush,new RectangleF(S(8),y-S(8),S(49),S(20)));
                    g.DrawLine(line,S(62),y,Width-S(12),y);
                }
            }
            if(_items.Count==0)
            {
                using(Brush b=new SolidBrush(DesktopStyle.Muted))
                    g.DrawString("当天没有定时安排",_detailFont,b,new RectangleF(S(78),
                        Math.Max(S(24),Math.Min(Height-S(48),(Parent==null?0:Math.Max(0,-Top))+S(31))),
                        Math.Max(50,Width-S(100)),S(24)));
            }
            for(int i=0;i<_items.Count;i++)
            {
                Rectangle rect=_blocks[i];if(!rect.IntersectsWith(e.ClipRectangle))continue;
                PlannerAgendaItem item=_items[i];
                Color accent=item.Title.IndexOf("实习",StringComparison.Ordinal)>=0?Color.FromArgb(154,112,50):
                    item.Title.IndexOf("组会",StringComparison.Ordinal)>=0?Color.FromArgb(85,109,164):DesktopStyle.Accent;
                Color fill=Color.FromArgb(241,247,242);
                if(i==_hover)fill=Color.FromArgb(229,240,231);
                GraphicsState previous=g.Save();g.SetClip(rect,CombineMode.Intersect);
                try
                {
                if(rect.Height<S(18))
                {using(Brush b=new SolidBrush(accent))g.FillRectangle(b,rect);continue;}
                using(GraphicsPath path=DesktopStyle.RoundedRectangle(rect,S(7)))
                {
                    using(Brush b=new SolidBrush(fill))g.FillPath(b,path);
                    using(Pen pen=new Pen(Color.FromArgb(196,218,202),Math.Max(1,_scale)))g.DrawPath(pen,path);
                }
                using(Brush stripe=new SolidBrush(accent))g.FillRectangle(stripe,rect.Left+S(1),rect.Top+S(7),S(3),Math.Max(S(3),rect.Height-S(14)));
                // A long event keeps its identifying text visible while its start is
                // above the scrolled viewport; geometry still reflects its real time.
                Rectangle content=CaptionBoundsForBlock(i,Parent==null?0:Math.Max(0,-Top));
                string range=PlannerStore.FormatTime(item.StartTime.Value)+"–"+PlannerStore.FormatTime(item.EndTime.Value);
                if(content.Width>0 && content.Height>=S(18))TextRenderer.DrawText(g,range,_detailFont,new Rectangle(content.Left,content.Top,content.Width,S(18)),accent,TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
                if(content.Width>0 && rect.Height>=S(45))TextRenderer.DrawText(g,item.Title,_titleFont,new Rectangle(content.Left,content.Top+S(18),content.Width,S(22)),DesktopStyle.Ink,TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
                if(content.Width>0 && rect.Height>=S(62) && !string.IsNullOrEmpty(item.Location))
                    TextRenderer.DrawText(g,item.Location,_detailFont,new Rectangle(content.Left,content.Top+S(40),content.Width,S(18)),DesktopStyle.Muted,TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
                if(Focused && _selected==i)ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(rect,-S(5),-S(5)),DesktopStyle.Accent,fill);
                }
                finally{g.Restore(previous);}
            }
            if(_nowMinute>=0)
            {
                int y=S(16)+(int)(_nowMinute/60.0*HourHeight);
                using(Pen pen=new Pen(Color.FromArgb(180,81,60),Math.Max(1,S(1.5f))))g.DrawLine(pen,S(60),y,Width-S(9),y);
                using(Brush b=new SolidBrush(Color.FromArgb(180,81,60)))g.FillEllipse(b,S(57),y-S(3),S(6),S(6));
            }
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);int hover=-1;
            for(int i=_blocks.Count-1;i>=0;i--)if(_blocks[i].Contains(e.Location)){hover=i;break;}
            if(hover==_hover)return;_hover=hover;Cursor=hover>=0?Cursors.Hand:Cursors.Default;
            if(hover>=0)
            {
                PlannerAgendaItem item=_items[hover];
                _tips.SetToolTip(this,item.Title+"\n"+PlannerStore.FormatTime(item.StartTime.Value)+"–"+PlannerStore.FormatTime(item.EndTime.Value)+"\n"+item.Location+"\n"+item.Detail);
            }
            else _tips.SetToolTip(this,"");
            Invalidate();
        }
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);_tips.SetToolTip(this,"");Cursor=Cursors.Default;if(_hover!=-1){_hover=-1;Invalidate();}}
        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);if(e.Button!=MouseButtons.Left)return;
            for(int i=_blocks.Count-1;i>=0;i--)if(_blocks[i].Contains(e.Location))
            {_selected=i;Focus();ActivateItem(i);break;}
        }
        private void ActivateItem(int index)
        {
            if(index<0 || index>=_items.Count)return;
            EventHandler<TimelineItemEventArgs> handler=ItemActivated;if(handler!=null)handler(this,new TimelineItemEventArgs(_items[index]));
        }
        protected override bool IsInputKey(Keys keyData){return keyData==Keys.Up || keyData==Keys.Down || base.IsInputKey(keyData);}
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if((e.KeyCode==Keys.Up || e.KeyCode==Keys.Down) && _items.Count>0)
            {
                _selected=Math.Max(0,Math.Min(_items.Count-1,_selected+(e.KeyCode==Keys.Up?-1:1)));
                ScrollableControl parent=Parent as ScrollableControl;if(parent!=null)parent.AutoScrollPosition=new Point(0,Math.Max(0,_blocks[_selected].Top-S(30)));
                Invalidate();AccessibilityNotifyClients(AccessibleEvents.Focus,_selected);e.Handled=true;
            }
            if(e.KeyCode==Keys.Enter && _selected>=0){ActivateItem(_selected);e.Handled=true;}
        }
        protected override AccessibleObject CreateAccessibilityInstance(){return new TimelineAccessibleObject(this);}
        private sealed class TimelineAccessibleObject:ControlAccessibleObject
        {
            private readonly DayTimelineControl _owner;
            internal TimelineAccessibleObject(DayTimelineControl owner):base(owner){_owner=owner;}
            public override AccessibleRole Role{get{return AccessibleRole.List;}}
            public override int GetChildCount(){return _owner._items.Count;}
            public override AccessibleObject GetChild(int index){return index>=0 && index<_owner._items.Count?new TimelineItemAccessibleObject(_owner,index):null;}
            public override AccessibleObject GetFocused(){return _owner.Focused && _owner._selected>=0?GetChild(_owner._selected):null;}
        }
        private sealed class TimelineItemAccessibleObject:AccessibleObject
        {
            private readonly DayTimelineControl _owner;private readonly int _index,_version;
            internal TimelineItemAccessibleObject(DayTimelineControl owner,int index){_owner=owner;_index=index;_version=owner._agendaVersion;}
            private bool Valid{get{return !_owner.IsDisposed && _version==_owner._agendaVersion && _index>=0 && _index<_owner._items.Count && _index<_owner._blocks.Count;}}
            public override string Name{get{if(!Valid)return "";PlannerAgendaItem item=_owner._items[_index];return item.Title+"，"+PlannerStore.FormatTime(item.StartTime.Value)+"至"+PlannerStore.FormatTime(item.EndTime.Value)+"，"+item.Location;}set{}}
            public override AccessibleRole Role{get{return AccessibleRole.ListItem;}}
            public override AccessibleObject Parent{get{return _owner.IsDisposed?null:_owner.AccessibilityObject;}}
            public override Rectangle Bounds{get{return Valid && _owner.IsHandleCreated?_owner.RectangleToScreen(_owner._blocks[_index]):Rectangle.Empty;}}
            public override AccessibleStates State{get{return !Valid?AccessibleStates.Unavailable|AccessibleStates.Offscreen:AccessibleStates.Focusable|AccessibleStates.ReadOnly|(_owner.Focused && _owner._selected==_index?AccessibleStates.Focused|AccessibleStates.Selected:AccessibleStates.None);}}
            public override string DefaultAction{get{return Valid?"编辑当天安排":"";}}
            public override void DoDefaultAction(){if(!Valid)return;if(_owner.InvokeRequired)_owner.BeginInvoke(new MethodInvoker(delegate{if(Valid)_owner.ActivateItem(_index);}));else _owner.ActivateItem(_index);}
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing){_tips.Dispose();_hourFont.Dispose();_titleFont.Dispose();_detailFont.Dispose();}
            base.Dispose(disposing);
        }
    }
}
