using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace TriTime
{
    internal static class DesktopStyle
    {
        internal static readonly Color Background = Color.FromArgb(245,247,245);
        internal static readonly Color Surface = Color.White;
        internal static readonly Color Ink = Color.FromArgb(27,48,48);
        internal static readonly Color Muted = Color.FromArgb(91,112,112);
        internal static readonly Color Border = Color.FromArgb(222,232,226);
        internal static readonly Color Accent = Color.FromArgb(18,103,99);

        internal static Font Ui(float size, FontStyle style)
        {
            return new Font("Microsoft YaHei UI",size,style,GraphicsUnit.Point);
        }

        internal static Font Numbers(float size, bool bold)
        {
            return new Font(bold ? "Segoe UI Semibold" : "Segoe UI",size,FontStyle.Regular,GraphicsUnit.Point);
        }

        internal static GraphicsPath RoundedRectangle(RectangleF bounds,float radius)
        {
            GraphicsPath path = new GraphicsPath();
            if(bounds.Width<=0 || bounds.Height<=0) return path;
            float diameter=Math.Min(radius*2,Math.Min(bounds.Width,bounds.Height));
            if(diameter<=1){path.AddRectangle(bounds);path.CloseFigure();return path;}
            path.AddArc(bounds.Left,bounds.Top,diameter,diameter,180,90);
            path.AddArc(bounds.Right-diameter,bounds.Top,diameter,diameter,270,90);
            path.AddArc(bounds.Right-diameter,bounds.Bottom-diameter,diameter,diameter,0,90);
            path.AddArc(bounds.Left,bounds.Bottom-diameter,diameter,diameter,90,90);
            path.CloseFigure();return path;
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr handle,int attribute,ref int value,int size);
        internal static void ApplyWindowCorners(Form form)
        {
            try { int preference=3; DwmSetWindowAttribute(form.Handle,33,ref preference,sizeof(int)); }
            catch(DllNotFoundException) { }
            catch(EntryPointNotFoundException) { }
        }
    }

    internal class RoundedPanel : Panel
    {
        private int _cornerRadius=10;
        private Color _borderColor=DesktopStyle.Border;
        internal int CornerRadius { get{return _cornerRadius;} set{_cornerRadius=Math.Max(0,value);UpdateShape();Invalidate();} }
        public Color BorderColor { get{return _borderColor;} set{_borderColor=value;Invalidate();} }
        internal RoundedPanel(){DoubleBuffered=true;ResizeRedraw=true;BackColor=DesktopStyle.Surface;}
        private float Radius { get{using(Graphics graphics=CreateGraphics()) return _cornerRadius*graphics.DpiX/96f;} }
        private void UpdateShape()
        {
            if(Width<=0 || Height<=0)return;
            using(GraphicsPath path=DesktopStyle.RoundedRectangle(new RectangleF(0,0,Width,Height),Radius))
            { Region old=Region;Region=new Region(path);if(old!=null)old.Dispose(); }
        }
        protected override void OnSizeChanged(EventArgs e){base.OnSizeChanged(e);UpdateShape();}
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);if(Width<2||Height<2)return;
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            using(GraphicsPath path=DesktopStyle.RoundedRectangle(new RectangleF(.5f,.5f,Width-1,Height-1),Radius))
            using(Pen pen=new Pen(_borderColor))e.Graphics.DrawPath(pen,path);
        }
    }

    internal class SoftButton : Button
    {
        private bool _hovered,_pressed;
        internal SoftButton()
        {
            FlatStyle=FlatStyle.Flat;UseVisualStyleBackColor=false;
            SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
        }
        protected override void OnMouseEnter(EventArgs e){_hovered=true;Invalidate();base.OnMouseEnter(e);}
        protected override void OnMouseLeave(EventArgs e){_hovered=false;_pressed=false;Invalidate();base.OnMouseLeave(e);}
        protected override void OnMouseDown(MouseEventArgs e){_pressed=e.Button==MouseButtons.Left;Invalidate();base.OnMouseDown(e);}
        protected override void OnMouseUp(MouseEventArgs e){_pressed=false;Invalidate();base.OnMouseUp(e);}
        protected override void OnPaint(PaintEventArgs e)
        {
            if(Width<2||Height<2)return;
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            Color fill=BackColor;
            if(Enabled && _pressed && !FlatAppearance.MouseDownBackColor.IsEmpty)fill=FlatAppearance.MouseDownBackColor;
            else if(Enabled && _hovered && !FlatAppearance.MouseOverBackColor.IsEmpty)fill=FlatAppearance.MouseOverBackColor;
            using(Brush parent=new SolidBrush(Parent==null?DesktopStyle.Background:Parent.BackColor))e.Graphics.FillRectangle(parent,ClientRectangle);
            float scale=e.Graphics.DpiX/96f;
            using(GraphicsPath path=DesktopStyle.RoundedRectangle(new RectangleF(.5f,.5f,Width-1,Height-1),8*scale))
            {
                using(Brush brush=new SolidBrush(fill))e.Graphics.FillPath(brush,path);
                if(FlatAppearance.BorderSize>0)
                using(Pen pen=new Pen(FlatAppearance.BorderColor.IsEmpty?DesktopStyle.Border:FlatAppearance.BorderColor,FlatAppearance.BorderSize))e.Graphics.DrawPath(pen,path);
            }
            Rectangle textBounds=Rectangle.FromLTRB(Padding.Left,Padding.Top,Width-Padding.Right,Height-Padding.Bottom);
            TextFormatFlags flags=TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis;
            if(!UseMnemonic)flags|=TextFormatFlags.NoPrefix;
            if(!ShowKeyboardCues)flags|=TextFormatFlags.HidePrefix;
            if(Text.IndexOf('\n')>=0)flags|=TextFormatFlags.WordBreak;
            TextRenderer.DrawText(e.Graphics,Text,Font,textBounds,Enabled?ForeColor:SystemColors.GrayText,flags);
            if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(e.Graphics,Rectangle.Inflate(ClientRectangle,-5,-5),ForeColor,fill);
        }
    }
}
