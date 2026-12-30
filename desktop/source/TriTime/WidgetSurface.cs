using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace TriTime
{
    // Reuse one premultiplied DIB/DC. Updating a layered window submits the whole card;
    // static drawing is cached by the renderer, rather than promising partial GPU updates.
    internal sealed class WidgetSurface : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)] private struct Point { internal int X,Y; internal Point(int x,int y){X=x;Y=y;} }
        [StructLayout(LayoutKind.Sequential)] private struct Size { internal int Width,Height; internal Size(int w,int h){Width=w;Height=h;} }
        [StructLayout(LayoutKind.Sequential,Pack=1)] private struct Blend { internal byte Operation,Flags,Alpha,Format; }
        [StructLayout(LayoutKind.Sequential)] private struct BitmapInfo
        {
            internal uint HeaderSize; internal int Width,Height; internal ushort Planes,BitCount;
            internal uint Compression,ImageSize; internal int XPels,YPels; internal uint Colors,Important;
        }
        [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr handle);
        [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr handle,IntPtr dc);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc,IntPtr value);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr value);
        [DllImport("gdi32.dll",SetLastError=true)] private static extern IntPtr CreateDIBSection(IntPtr dc,ref BitmapInfo info,uint usage,out IntPtr bits,IntPtr section,uint offset);
        [DllImport("kernel32.dll",EntryPoint="RtlMoveMemory")] private static extern void CopyMemory(IntPtr destination,IntPtr source,UIntPtr length);
        [DllImport("user32.dll",SetLastError=true)] private static extern bool UpdateLayeredWindow(IntPtr window,IntPtr screen,ref Point destination,ref Size size,IntPtr source,ref Point origin,uint key,ref Blend blend,uint flags);
        private IntPtr _dc,_bitmap,_previous,_bits;
        private int _width,_height;

        internal void Present(IntPtr window,Bitmap image,System.Drawing.Point location)
        {
            EnsureSize(image.Width,image.Height);
            BitmapData pixels=image.LockBits(new Rectangle(0,0,image.Width,image.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
            try
            {
                if(pixels.Stride==image.Width*4)
                    CopyMemory(_bits,pixels.Scan0,new UIntPtr((uint)(image.Width*image.Height*4)));
                else for(int row=0;row<image.Height;row++)
                    CopyMemory(IntPtr.Add(_bits,row*image.Width*4),IntPtr.Add(pixels.Scan0,row*pixels.Stride),new UIntPtr((uint)(image.Width*4)));
            }
            finally{image.UnlockBits(pixels);}
            Point destination=new Point(location.X,location.Y),origin=new Point(0,0);
            Size size=new Size(image.Width,image.Height);
            Blend blend=new Blend{Operation=0,Flags=0,Alpha=255,Format=1};
            if(!UpdateLayeredWindow(window,IntPtr.Zero,ref destination,ref size,_dc,ref origin,0,ref blend,2))
                throw new Win32Exception(Marshal.GetLastWin32Error(),"无法更新桌面小组件表面。");
        }
        private void EnsureSize(int width,int height)
        {
            if(_dc!=IntPtr.Zero && width==_width && height==_height)return;
            Dispose();
            IntPtr screen=GetDC(IntPtr.Zero);
            try
            {
                _dc=CreateCompatibleDC(screen);
                BitmapInfo info=new BitmapInfo{HeaderSize=(uint)Marshal.SizeOf(typeof(BitmapInfo)),Width=width,Height=-height,Planes=1,BitCount=32};
                _bitmap=CreateDIBSection(screen,ref info,0,out _bits,IntPtr.Zero,0);
                if(_dc==IntPtr.Zero || _bitmap==IntPtr.Zero){Dispose();throw new Win32Exception(Marshal.GetLastWin32Error());}
                _previous=SelectObject(_dc,_bitmap);_width=width;_height=height;
            }
            finally{if(screen!=IntPtr.Zero)ReleaseDC(IntPtr.Zero,screen);}
        }
        public void Dispose()
        {
            if(_dc!=IntPtr.Zero && _previous!=IntPtr.Zero)SelectObject(_dc,_previous);
            if(_bitmap!=IntPtr.Zero)DeleteObject(_bitmap);
            if(_dc!=IntPtr.Zero)DeleteDC(_dc);
            _dc=_bitmap=_previous=_bits=IntPtr.Zero;_width=_height=0;
        }
    }
}
