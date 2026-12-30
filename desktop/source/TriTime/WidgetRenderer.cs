using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.Runtime.InteropServices;

namespace TriTime
{
    internal sealed class WidgetRenderer : IDisposable
    {
        internal const int LogicalWidth=520, CalendarHeight=624, ClockHeight=260, WorkspaceHeight=288, AgendaRowHeight=40;
        internal static int WorkspaceHeightForRows(int rows){return 208+(rows<=0?30:Math.Min(5,rows)*AgendaRowHeight);}
        private Bitmap _background,_frame;
        private Font _city,_time,_meta,_month,_day,_small,_symbol;
        private string _cacheKey;
        private float _scale;
        [DllImport("kernel32.dll",EntryPoint="RtlMoveMemory")]
        private static extern void CopyMemory(IntPtr target,IntPtr source,UIntPtr length);
        private static readonly string[] Weekdays={"一","二","三","四","五","六","日"};
        internal RectangleF PreviousMonth {get{return new RectangleF(338,269,44,30);}}
        internal RectangleF TodayButton {get{return new RectangleF(385,269,55,30);}}
        internal RectangleF NextMonth {get{return new RectangleF(443,269,49,30);}}
        internal RectangleF CellBounds(int index){return new RectangleF(24+(index%7)*(472f/7),340+(index/7)*38,472f/7,38);}
        internal RectangleF ClockBounds(int index){return new RectangleF(24,15+index*74,472,74);}
        internal PointF LogicalPoint(Point point){return new PointF(point.X/_scale,point.Y/_scale);}
        internal float Scale {get{return _scale;}}
        internal RectangleF FocusInfoBounds(bool calendar){return new RectangleF(28,(calendar?CalendarHeight:ClockHeight)+12,288,110);}
        internal RectangleF FocusStartBounds(bool calendar){return new RectangleF(336,(calendar?CalendarHeight:ClockHeight)+42,84,34);}
        internal RectangleF FocusResetBounds(bool calendar){return new RectangleF(432,(calendar?CalendarHeight:ClockHeight)+42,60,34);}
        internal RectangleF PlannerEditBounds(bool calendar){return new RectangleF(440,(calendar?CalendarHeight:ClockHeight)+138,52,28);}
        internal RectangleF AgendaRowBounds(bool calendar,int index){return new RectangleF(28,(calendar?CalendarHeight:ClockHeight)+169+index*AgendaRowHeight,407,AgendaRowHeight);}
        internal RectangleF AgendaActionBounds(bool calendar,int index){return new RectangleF(440,(calendar?CalendarHeight:ClockHeight)+175+index*AgendaRowHeight,52,28);}
        internal RectangleF AgendaFooterBounds(bool calendar,int rows){return new RectangleF(28,(calendar?CalendarHeight:ClockHeight)+174+(rows<=0?30:Math.Min(5,rows)*AgendaRowHeight),464,24);}
        internal RectangleF AgendaToggleBounds(bool calendar,int rows){RectangleF footer=AgendaFooterBounds(calendar,rows);return new RectangleF(358,footer.Y,134,24);}

        internal Bitmap Render(Size size,bool calendarVisible,bool light,byte alpha,WidgetCalendar calendar,ZoneMoment[] moments,int hover,bool keyboardFocus)
        {
            return Render(size,calendarVisible,light,alpha,calendar,moments,hover,keyboardFocus,null);
        }
        internal Bitmap Render(Size size,bool calendarVisible,bool light,byte alpha,WidgetCalendar calendar,ZoneMoment[] moments,int hover,bool keyboardFocus,WorkspaceCardView workspace)
        {
            EnsureSize(size);
            string metadata="";
            for(int i=0;i<3;i++)metadata+=moments[i].Zone.Key+"|"+Metadata(moments[i])+"|";
            string key=size+"|"+calendarVisible+"|"+light+"|"+alpha+"|"+calendar.DisplayMonth.Ticks+"|"+calendar.Today.Ticks+"|"+calendar.SelectedDate.Ticks+"|"+hover+"|"+keyboardFocus+"|"+metadata+"|"+(workspace==null?"":workspace.StaticKey);
            if(_cacheKey!=key)
            {
                DrawBackground(calendarVisible,light,alpha,calendar,moments,hover,keyboardFocus,workspace);
                _cacheKey=key;
            }
            CopyBackgroundPixels();
            using(Graphics g=Graphics.FromImage(_frame))
            {
                g.CompositingMode=CompositingMode.SourceOver;Prepare(g);
                Color ink=light?Color.FromArgb(24,57,52):Color.FromArgb(244,247,239);
                for(int i=0;i<3;i++)Text(g,moments[i].Wall.ToString("HH:mm:ss",CultureInfo.InvariantCulture),_time,ink,new RectangleF(195,14+i*74,301,52),StringAlignment.Near);
                if(workspace!=null)
                {
                    float top=calendarVisible?CalendarHeight:ClockHeight;
                    Text(g,workspace.Countdown,_time,ink,new RectangleF(28,top+34,292,55),StringAlignment.Near);
                    Color track=light?Color.FromArgb(50,70,120,100):Color.FromArgb(42,199,226,211);
                    Color progress=workspace.IsBreak?Color.FromArgb(227,190,125):Color.FromArgb(111,198,167);
                    using(Brush b=new SolidBrush(track))g.FillRectangle(b,28,top+94,464,4);
                    using(Brush b=new SolidBrush(progress))g.FillRectangle(b,28,top+94,(float)(464*Math.Max(0,Math.Min(1,workspace.Progress))),4);
                }
            }
            return _frame;
        }
        private void CopyBackgroundPixels()
        {
            BitmapData source=null,target=null;
            Rectangle bounds=new Rectangle(Point.Empty,_frame.Size);
            try
            {
                source=_background.LockBits(bounds,ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
                target=_frame.LockBits(bounds,ImageLockMode.WriteOnly,PixelFormat.Format32bppPArgb);
                int rowBytes=_frame.Width*4;
                if(source.Stride==rowBytes && target.Stride==rowBytes)
                    CopyMemory(target.Scan0,source.Scan0,new UIntPtr((uint)(rowBytes*_frame.Height)));
                else for(int row=0;row<_frame.Height;row++)
                    CopyMemory(IntPtr.Add(target.Scan0,row*target.Stride),IntPtr.Add(source.Scan0,row*source.Stride),new UIntPtr((uint)rowBytes));
            }
            finally
            {
                if(target!=null)_frame.UnlockBits(target);
                if(source!=null)_background.UnlockBits(source);
            }
        }
        internal static string Metadata(ZoneMoment moment)
        {
            DateTime local=moment.Wall;
            return local.ToString("M月d日",CultureInfo.InvariantCulture)+" "+TimeMath.WeekdayName(local.DayOfWeek)+" · "+TimeMath.FormatOffset(moment.Offset)+" "+(moment.IsDaylight?"夏令时":"标准时");
        }
        internal static string AccessibleClock(int index,ZoneMoment moment)
        {
            return moment.Zone.FullName+"，"+moment.Wall.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture)+" "+TimeMath.WeekdayName(moment.Wall.DayOfWeek)+"，"+TimeMath.FormatOffset(moment.Offset)+"，"+(moment.IsDaylight?"夏令时":"标准时");
        }
        private void EnsureSize(Size size)
        {
            if(_frame!=null && _frame.Size==size)return;
            Dispose();_scale=size.Width/(float)LogicalWidth;
            _background=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppPArgb);
            _frame=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppPArgb);
            _city=Font("Microsoft YaHei UI",16,FontStyle.Bold);_time=Font("Segoe UI",42,FontStyle.Bold);
            _meta=Font("Microsoft YaHei UI",12,FontStyle.Regular);_month=Font("Microsoft YaHei UI",22,FontStyle.Bold);
            _day=Font("Segoe UI",21,FontStyle.Bold);_small=Font("Microsoft YaHei UI",12,FontStyle.Regular);
            _symbol=Font("Microsoft YaHei UI",12,FontStyle.Bold);
        }
        private Font Font(string name,float size,FontStyle style){return new Font(name,size,style,GraphicsUnit.Pixel);}
        private void Prepare(Graphics g)
        {
            g.ScaleTransform(_scale,_scale);g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
        }
        private void DrawBackground(bool visible,bool light,byte alpha,WidgetCalendar calendar,ZoneMoment[] moments,int hover,bool keyboardFocus,WorkspaceCardView workspace)
        {
            using(Graphics g=Graphics.FromImage(_background))
            {
                g.Clear(Color.Transparent);Prepare(g);
                float height=_background.Height/_scale;
                Color fill=light?Color.FromArgb(alpha,250,252,249):Color.FromArgb(alpha,19,37,38);
                Color ink=light?Color.FromArgb(24,57,52):Color.FromArgb(244,247,239);
                Color soft=light?Color.FromArgb(86,106,102):Color.FromArgb(184,202,196);
                Color[] colors=light?new[]{Color.FromArgb(154,103,45),Color.FromArgb(23,109,103),Color.FromArgb(89,107,160)}:new[]{Color.FromArgb(228,193,134),Color.FromArgb(126,210,187),Color.FromArgb(171,191,238)};
                using(GraphicsPath shape=DesktopStyle.RoundedRectangle(new RectangleF(1,1,518,height-2),14))
                {
                    using(Brush b=new SolidBrush(fill))g.FillPath(b,shape);
                    using(Pen p=new Pen(light?Color.FromArgb(170,210,222,212):Color.FromArgb(94,211,228,217),1))g.DrawPath(p,shape);
                }
                for(int i=0;i<3;i++)
                {
                    ZoneDefinition city=moments[i].Zone;
                    Text(g,city.PlaceName,_city,colors[i],new RectangleF(28,23+i*74,161,26),StringAlignment.Near);
                    string sub=city.Region==city.PlaceName?TimeMath.FormatOffset(moments[i].Offset):city.Region;
                    Text(g,sub,_small,soft,new RectangleF(28,50+i*74,161,22),StringAlignment.Near);
                    Text(g,Metadata(moments[i]),_meta,soft,new RectangleF(198,64+i*74,299,20),StringAlignment.Near);
                }
                if(visible)
                {
                using(Pen line=new Pen(light?Color.FromArgb(92,147,171,157):Color.FromArgb(65,186,211,198),1))g.DrawLine(line,28,250,492,250);
                Text(g,calendar.DisplayMonth.ToString("yyyy年M月",CultureInfo.InvariantCulture),_month,ink,new RectangleF(28,265,279,38),StringAlignment.Near);
                Nav(g,PreviousMonth,"上月",hover==100,light,soft);Nav(g,TodayButton,"今天",hover==101,light,soft);Nav(g,NextMonth,"下月",hover==102,light,soft);
                for(int col=0;col<7;col++)Text(g,Weekdays[col],_small,col>=5?colors[0]:soft,new RectangleF(24+col*(472f/7),307,472f/7,25),StringAlignment.Center);
                DateTime[] days=calendar.Days;
                for(int i=0;i<42;i++)
                {
                    DateTime date=days[i];RectangleF cell=CellBounds(i),pill=new RectangleF(cell.X+12,cell.Y+2,cell.Width-24,cell.Height-4);
                    bool today=date==calendar.Today,selected=date==calendar.SelectedDate;
                    if(today || hover==i || (selected && keyboardFocus))
                    {
                        Color tint=today?(light?Color.FromArgb(255,31,108,93):Color.FromArgb(255,105,188,157)):(light?Color.FromArgb(55,31,108,93):Color.FromArgb(45,198,225,213));
                        using(GraphicsPath shape=DesktopStyle.RoundedRectangle(pill,9))using(Brush b=new SolidBrush(tint))g.FillPath(b,shape);
                    }
                    if(selected && (!today || keyboardFocus))
                        using(GraphicsPath shape=DesktopStyle.RoundedRectangle(pill,9))using(Pen p=new Pen(light?Color.FromArgb(42,121,102):Color.FromArgb(171,224,203),1.2f))g.DrawPath(p,shape);
                    Color dayInk=today?(light?Color.White:Color.FromArgb(17,47,39)):date.Month!=calendar.DisplayMonth.Month?(light?Color.FromArgb(135,151,145):Color.FromArgb(108,133,126)):ink;
                    Text(g,date.Day.ToString(CultureInfo.InvariantCulture),_day,dayInk,cell,StringAlignment.Center);
                    if(workspace!=null && workspace.MarkedDays.Contains(date))
                        using(Brush marker=new SolidBrush(today?(light?Color.White:Color.FromArgb(20,69,52)):colors[1]))g.FillEllipse(marker,cell.X+cell.Width/2-2,cell.Bottom-5,4,3);
                }
                Text(g,"日历按北京时间",_small,soft,new RectangleF(28,586,230,22),StringAlignment.Near);
                Text(g,calendar.SelectedDate.ToString("M月d日",CultureInfo.InvariantCulture)+" "+TimeMath.WeekdayName(calendar.SelectedDate.DayOfWeek),_small,soft,new RectangleF(273,586,219,22),StringAlignment.Far);
                }
                if(workspace!=null)DrawWorkspace(g,visible,light,ink,soft,workspace,hover);
            }
        }
        private void DrawWorkspace(Graphics g,bool calendar,bool light,Color ink,Color soft,WorkspaceCardView view,int hover)
        {
            float top=calendar?CalendarHeight:ClockHeight;
            using(Pen p=new Pen(light?Color.FromArgb(92,147,171,157):Color.FromArgb(65,186,211,198),1))
            {g.DrawLine(p,28,top+2,492,top+2);g.DrawLine(p,28,top+132,492,top+132);}
            Text(g,"番茄钟 · "+view.PlanName,_symbol,soft,new RectangleF(28,top+10,464,25),StringAlignment.Near);
            RectangleF start=FocusStartBounds(calendar);
            using(GraphicsPath shape=DesktopStyle.RoundedRectangle(start,8))
            using(Brush b=new SolidBrush(light?Color.FromArgb(255,31,108,93):Color.FromArgb(255,115,195,166)))g.FillPath(b,shape);
            if(hover==200)using(GraphicsPath shape=DesktopStyle.RoundedRectangle(RectangleF.Inflate(start,2,2),9))using(Pen p=new Pen(ink,1))g.DrawPath(p,shape);
            Text(g,view.PrimaryAction,_symbol,light?Color.White:Color.FromArgb(15,48,37),start,StringAlignment.Center);
            Nav(g,FocusResetBounds(calendar),"重置",hover==201,light,soft);
            Text(g,view.StageSummary,_small,soft,new RectangleF(28,top+101,464,24),StringAlignment.Near);
            Text(g,view.AgendaHeading,_symbol,ink,new RectangleF(28,top+140,402,25),StringAlignment.Near);
            Nav(g,PlannerEditBounds(calendar),"全部",hover==202,light,soft);
            if(view.Rows.Length==0)Text(g,"当天暂无安排，点「全部」查看日程",_small,soft,new RectangleF(28,top+171,464,29),StringAlignment.Near);
            for(int i=0;i<Math.Min(5,view.Rows.Length);i++)
            {
                PlannerAgendaItem item=view.Rows[i];
                string prefix=item.Completed?"已完成 · ":item.IsHighPriority?"重要 · ":"";
                if(view.Upcoming)prefix=item.Date.ToString("M/d",CultureInfo.InvariantCulture)+" · "+prefix;
                Color color=item.Completed?soft:ink;
                RectangleF row=AgendaRowBounds(calendar,i);
                Text(g,prefix+item.Title,_symbol,color,new RectangleF(row.X,row.Y,row.Width,21),StringAlignment.Near);
                Text(g,AgendaDetail(item),_small,soft,new RectangleF(row.X,row.Y+20,row.Width,18),StringAlignment.Near);
                string action=item.IsCourse?(string.IsNullOrEmpty(item.Folder)?"查看":"目录"):item.Completed?"撤回":"完成";
                Nav(g,AgendaActionBounds(calendar,i),action,hover==210+i,light,soft);
            }
            string footer=string.IsNullOrEmpty(view.Warning)?view.AgendaFooter:"保存或导入有提示，请打开工作台查看";
            RectangleF footerBounds=AgendaFooterBounds(calendar,view.Rows.Length);
            if(view.CanToggleAgenda)footerBounds.Width=326;
            Text(g,footer,_small,string.IsNullOrEmpty(view.Warning)?soft:Color.FromArgb(229,185,121),footerBounds,StringAlignment.Near);
            if(view.CanToggleAgenda)Nav(g,AgendaToggleBounds(calendar,view.Rows.Length),view.AgendaToggleText,hover==203,light,soft);
        }
        internal static string AgendaDetail(PlannerAgendaItem item)
        {
            if(item.StartTime.HasValue)
            {
                string range=PlannerStore.FormatTime(item.StartTime.Value)+(item.EndTime.HasValue?"–"+PlannerStore.FormatTime(item.EndTime.Value):"");
                return range+(string.IsNullOrWhiteSpace(item.Location)?"":" · "+item.Location);
            }
            return "日期事项"+(item.IsHighPriority?" · 重要":"")+(string.IsNullOrWhiteSpace(item.Detail)?"":" · "+item.Detail);
        }
        private void Nav(Graphics g,RectangleF rect,string text,bool hover,bool light,Color color)
        {
            if(hover)using(GraphicsPath p=DesktopStyle.RoundedRectangle(rect,6))using(Brush b=new SolidBrush(light?Color.FromArgb(35,31,108,93):Color.FromArgb(35,198,225,213)))g.FillPath(b,p);
            Text(g,text,_symbol,color,rect,StringAlignment.Center);
        }
        private static void Text(Graphics g,string text,Font font,Color color,RectangleF rect,StringAlignment align)
        {
            using(StringFormat format=new StringFormat(StringFormat.GenericTypographic))
            using(Brush b=new SolidBrush(color))
            {format.Alignment=align;format.LineAlignment=StringAlignment.Center;format.FormatFlags=StringFormatFlags.NoWrap;format.Trimming=StringTrimming.EllipsisCharacter;g.DrawString(text,font,b,rect,format);}
        }
        public void Dispose()
        {
            if(_background!=null)_background.Dispose();if(_frame!=null)_frame.Dispose();
            foreach(Font f in new[]{_city,_time,_meta,_month,_day,_small,_symbol})if(f!=null)f.Dispose();
            _background=_frame=null;_cacheKey=null;
        }
    }
}
