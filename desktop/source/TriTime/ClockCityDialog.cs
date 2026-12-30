using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace TriTime
{
    /// <summary>Changes are staged until Save. Selecting a city already shown swaps the two positions.</summary>
    internal sealed class ClockCityDialog : Form
    {
        private readonly float _scale;
        private readonly Font _body, _heading, _minor, _bold, _digits;
        private readonly TextBox _search;
        private readonly ListBox _results;
        private readonly Label _hint;
        private readonly SoftButton[] _slots=new SoftButton[3];
        private readonly string _dataRoot;
        private ZoneDefinition[] _draft=ZoneCatalog.All.ToArray();
        private int _active;
        private DateTimeOffset _preview=DateTimeOffset.UtcNow;
        private readonly Timer _minuteTimer=new Timer();
        [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr handle,int message,IntPtr wparam,string text);
        private static readonly Color Tint=Color.FromArgb(226,241,235);
        private int S(float n){return (int)Math.Round(n*_scale);}

        internal ClockCityDialog(int active,string dataRoot)
        {
            _dataRoot=dataRoot;
            _active=Math.Max(0,Math.Min(2,active));
            using(Graphics g=Graphics.FromHwnd(IntPtr.Zero))_scale=Math.Max(1,Math.Min(3,g.DpiX/96f));
            _body=DesktopStyle.Ui(10,FontStyle.Regular);
            _minor=DesktopStyle.Ui(9,FontStyle.Regular);
            _heading=DesktopStyle.Ui(16,FontStyle.Bold);
            _bold=DesktopStyle.Ui(10,FontStyle.Bold);
            _digits=DesktopStyle.Numbers(14,true);
            Text="时序 · 三地时钟";
            Name="ClockCityEditor";
            Font=_body;
            BackColor=DesktopStyle.Background;
            AutoScaleMode=AutoScaleMode.None;
            StartPosition=FormStartPosition.CenterParent;
            ShowInTaskbar=false;
            MinimizeBox=false;
            SizeGripStyle=SizeGripStyle.Show;
            KeyPreview=true;
            Rectangle screen=Screen.FromPoint(Cursor.Position).WorkingArea;
            ClientSize=new Size(Math.Min(S(638),screen.Width-S(44)),Math.Min(S(625),screen.Height-S(75)));
            MinimumSize=new Size(Math.Min(S(494),Width),Math.Min(S(468),Height));

            var layout=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(S(22),S(13),S(22),S(16)),ColumnCount=1,RowCount=8};
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            foreach(int height in new[]{39,31,76,48,30,-1,37,41})
                layout.RowStyles.Add(height<0?new RowStyle(SizeType.Percent,100):new RowStyle(SizeType.Absolute,S(height)));
            Controls.Add(layout);
            layout.Controls.Add(LabelFor("编辑三地时钟",_heading,DesktopStyle.Ink),0,0);
            layout.Controls.Add(LabelFor("选择要更换的时钟，再搜索城市。日程仍按北京时间。",_minor,DesktopStyle.Muted),0,1);
            var positions=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,Margin=Padding.Empty};
            positions.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            for(int i=0;i<3;i++)
            {
                int slot=i;
                positions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100f/3));
                var button=ActionButton("ClockSlot"+i,"",false,delegate{_active=slot;_search.Clear();RefreshSlots();_search.Focus();});
                button.Dock=DockStyle.Fill;
                button.Margin=new Padding(i==0?0:S(4),S(3),i==2?0:S(4),S(7));
                button.Font=_bold;
                positions.Controls.Add(button,i,0);
                _slots[i]=button;
            }
            layout.Controls.Add(positions,0,2);
            var searchLine=new TableLayoutPanel{ColumnCount=3,RowCount=1,Dock=DockStyle.Fill,Margin=Padding.Empty};
            searchLine.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            searchLine.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,S(83)));
            searchLine.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,S(88)));
            searchLine.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            var searchBox=new RoundedPanel{Dock=DockStyle.Fill,CornerRadius=9,Padding=new Padding(S(11),S(9),S(9),0),Margin=new Padding(0,S(4),S(7),S(4))};
            _search=new TextBox{Name="CityQuery",AccessibleName="搜索城市、拼音、英文、时区或 UTC 偏移",BorderStyle=BorderStyle.None,Font=_body,ForeColor=DesktopStyle.Ink,Dock=DockStyle.Top,MaxLength=100};
            searchBox.Controls.Add(_search);
            searchBox.Click+=delegate{_search.Focus();};
            searchLine.Controls.Add(searchBox,0,0);
            var clear=ActionButton("CityClear","清空",false,delegate{_search.Clear();_search.Focus();});
            searchLine.Controls.Add(clear,1,0);
            var local=ActionButton("CityLocal","本机时区",false,delegate{
                var choice=ZoneCatalog.LocalChoice(_draft,TimeZoneInfo.Local,DateTimeOffset.UtcNow);
                if(choice!=null)Pick(choice);else _hint.Text="没有匹配本机时区规则的城市，请手动搜索。";
            });
            searchLine.Controls.Add(local,2,0);
            layout.Controls.Add(searchLine,0,3);
            _hint=LabelFor("",_minor,DesktopStyle.Muted);
            layout.Controls.Add(_hint,0,4);
            _results=new ListBox{Name="ClockCityResults",AccessibleName="城市及当地时间",Dock=DockStyle.Fill,DrawMode=DrawMode.OwnerDrawFixed,ItemHeight=S(50),BorderStyle=BorderStyle.None,IntegralHeight=false,BackColor=Color.White,ForeColor=DesktopStyle.Ink,Margin=Padding.Empty};
            _results.DrawItem+=DrawCity;
            _results.MouseClick+=delegate(object sender,MouseEventArgs e){
                int index=_results.IndexFromPoint(e.Location);
                if(e.Button==MouseButtons.Left && index>=0)Pick((ZoneDefinition)_results.Items[index]);
            };
            _results.KeyDown+=delegate(object sender,KeyEventArgs e){
                if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;Pick(_results.SelectedItem as ZoneDefinition);}
            };
            _search.TextChanged+=delegate{FillResults();};
            _search.KeyDown+=delegate(object sender,KeyEventArgs e){
                if(e.KeyCode==Keys.Down && _results.Items.Count>0){_results.Focus();_results.SelectedIndex=0;e.SuppressKeyPress=true;}
                if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;if(_results.Items.Count>0)Pick((ZoneDefinition)_results.Items[0]);}
            };
            layout.Controls.Add(_results,0,5);
            layout.Controls.Add(LabelFor("选择已显示的城市可交换位置。保存后，换算和桌面组件会一起更新。",_minor,DesktopStyle.Muted),0,6);
            var footer=new TableLayoutPanel{ColumnCount=4,RowCount=1,Dock=DockStyle.Fill,Margin=Padding.Empty};
            foreach(int width in new[]{112,-1,92,108})footer.ColumnStyles.Add(width<0?new ColumnStyle(SizeType.Percent,100):new ColumnStyle(SizeType.Absolute,S(width)));
            footer.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            footer.Controls.Add(ActionButton("CityDefaults","恢复默认",false,delegate{_draft=ZoneCatalog.Defaults();_active=0;_search.Clear();RefreshSlots();}),0,0);
            var cancel=ActionButton("CityCancel","取消",false,delegate{DialogResult=DialogResult.Cancel;});
            CancelButton=cancel;
            footer.Controls.Add(cancel,2,0);
            footer.Controls.Add(ActionButton("CitySave","保存",true,delegate{SaveDraft();}),3,0);
            layout.Controls.Add(footer,0,7);
            RefreshSlots();
            FillResults();
            _minuteTimer.Tick+=delegate{
                _preview=DateTimeOffset.UtcNow;
                _minuteTimer.Interval=(60-_preview.Second)*1000;
                RefreshSlots();
                if(_search.Text.IndexOfAny(new[]{'+','-','−'})>=0)FillResults();
            };
            Shown+=delegate{
                DesktopStyle.ApplyWindowCorners(this);
                SendMessage(_search.Handle,0x1501,new IntPtr(1),"搜索城市、拼音、英文或 UTC 偏移");
                _search.Focus();
                _minuteTimer.Interval=(60-DateTimeOffset.UtcNow.Second)*1000;
                _minuteTimer.Start();
            };
        }
        private SoftButton ActionButton(string name,string title,bool primary,EventHandler action)
        {
            var b=new SoftButton{Name=name,Text=title,Font=_body,Dock=DockStyle.Fill,UseMnemonic=false,Cursor=Cursors.Hand,
                Margin=new Padding(S(3),S(4),0,S(3)),ForeColor=primary?Color.White:DesktopStyle.Accent,BackColor=primary?DesktopStyle.Accent:Color.White};
            b.FlatAppearance.BorderSize=primary?0:1;
            b.FlatAppearance.BorderColor=DesktopStyle.Border;
            b.Click+=action;
            return b;
        }
        private Label LabelFor(string text,Font font,Color ink)
        {
            return new Label{Text=text,Font=font,ForeColor=ink,TextAlign=ContentAlignment.MiddleLeft,Margin=Padding.Empty,Dock=DockStyle.Fill,AutoEllipsis=true,UseMnemonic=false};
        }
        private void RefreshSlots()
        {
            for(int i=0;i<3;i++)
            {
                var city=_draft[i];
                var button=_slots[i];
                button.Text=(i==0?"主时钟":"时钟 "+(i+1))+"  ·  "+TimeMath.FormatTime(TimeMath.At(city,_preview).Wall)+"\n"+city.PlaceName;
                button.AccessibleName="时钟 "+(i+1)+"，"+city.FullName+(i==_active?"，正在编辑":"");
                button.BackColor=i==_active?Tint:Color.White;
                button.ForeColor=Color.FromArgb(ZoneCatalog.Accent(i));
                button.FlatAppearance.BorderColor=i==_active?DesktopStyle.Accent:DesktopStyle.Border;
                button.FlatAppearance.BorderSize=i==_active?2:1;
                button.Invalidate();
            }
            _results.Invalidate();
            ShowHint();
        }
        private void ShowHint()
        {
            _hint.Text=_results.Items.Count==0?"没有匹配的城市，请试试城市名、地区或 UTC 偏移。":
                "更换"+(_active==0?"主时钟":"时钟 "+(_active+1))+"   ·   "+(_search.Text.Length==0?_results.Items.Count+" 个城市和地区":_results.Items.Count+" 个匹配");
        }
        private void FillResults()
        {
            var list=ZoneCatalog.Search(_search.Text,_preview);
            _results.BeginUpdate();
            try{_results.Items.Clear();_results.Items.AddRange(list.Cast<object>().ToArray());if(list.Count>0)_results.TopIndex=0;}
            finally{_results.EndUpdate();}
            ShowHint();
        }
        private void Pick(ZoneDefinition item)
        {
            if(item==null)return;
            _draft=ZoneCatalog.WithReplacement(_draft,_active,item);
            RefreshSlots();
            _hint.Text="已选择 "+item.PlaceName+"，可继续选择其他位置或保存。";
        }
        private void SaveDraft()
        {
            try{ZoneCatalog.Save(_draft,_dataRoot);DialogResult=DialogResult.OK;}
            catch(Exception error){MessageBox.Show(this,"无法保存城市设置。\r\n"+error.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);}
        }
        private void DrawCity(object sender,DrawItemEventArgs e)
        {
            if(e.Index<0)return;
            var city=(ZoneDefinition)_results.Items[e.Index];
            var local=TimeMath.At(city,_preview);
            int position=Array.FindIndex(_draft,c=>c.Key==city.Key);
            Color back=((e.State&DrawItemState.Selected)!=0 || position==_active)?Tint:Color.White;
            using(var b=new SolidBrush(back))e.Graphics.FillRectangle(b,e.Bounds);
            using(var p=new Pen(DesktopStyle.Border))e.Graphics.DrawLine(p,0,e.Bounds.Bottom-1,e.Bounds.Right,e.Bounds.Bottom-1);
            var flags=TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter;
            int x=S(12),y=e.Bounds.Top,width=e.Bounds.Width-S(132);
            string chosen=position<0?"":position==_active?"  ·  当前":"  ·  交换 "+(position+1);
            TextRenderer.DrawText(e.Graphics,city.FullName+chosen,_bold,new Rectangle(x,y+S(3),width,S(23)),position<0?DesktopStyle.Ink:DesktopStyle.Accent,flags);
            TextRenderer.DrawText(e.Graphics,city.IanaId,_minor,new Rectangle(x,y+S(23),width,S(22)),DesktopStyle.Muted,flags);
            TextRenderer.DrawText(e.Graphics,TimeMath.FormatTime(local.Wall),_digits,new Rectangle(width,y+S(2),S(118),S(25)),DesktopStyle.Ink,flags|TextFormatFlags.Right);
            TextRenderer.DrawText(e.Graphics,TimeMath.FormatOffset(local.Offset),_minor,new Rectangle(width,y+S(24),S(118),S(21)),DesktopStyle.Muted,flags|TextFormatFlags.Right);
            if((e.State&DrawItemState.Focus)!=0)e.DrawFocusRectangle();
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing)_minuteTimer.Dispose();
            base.Dispose(disposing);
            if(disposing)foreach(Font f in new[]{_body,_heading,_minor,_bold,_digits})if(f!=null)f.Dispose();
        }
    }
}
