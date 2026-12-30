using System;
using System.Drawing;
using System.Windows.Forms;
using System.Reflection;
using TriTime;

// Same system-DPI-aware manifest as the shipping program. Only our in-memory
// widget is exercised. No monitor settings, window handles of other processes,
// real app profiles, or user display preferences are read or changed.
internal static class WidgetDisplayChecks
{
    private static int passed;
    private static void Check(bool ok,string description)
    {
        if(!ok)throw new InvalidOperationException(description);
        passed++;
    }
    private static void SimulateGeometry()
    {
        var areas=new[]{
            new Rectangle(0,0,3072,1824), new Rectangle(-1920,0,1920,1040),
            new Rectangle(1920,-1030,1280,680), new Rectangle(-1080,-1920,1080,1856),
            new Rectangle(80,60,544,320), new Rectangle(0,-900,1600,860)
        };
        foreach(int dpi in new[]{96,120,144,168,192,240,288})
        foreach(int height in new[]{260,498,624,862,872,912,1032})
        foreach(int logical in new[]{416,520,624,719})
        foreach(Rectangle area in areas)
        {
            int requested=(int)Math.Round(logical*dpi/96.0);
            int standard=(int)Math.Round(416*dpi/96.0);
            Size minimum;
            var card=MiniClockForm.CardBounds(area,new Point(1800,-2000),requested,standard,height,0,out minimum);
            Check(area.Contains(card),"The entire card must remain in the target work area.");
            Check(card.Width>=minimum.Width && card.Height>=minimum.Height,"The minimum cannot exceed the fitted size.");
            Check(card.Width<=requested && Math.Abs(card.Height-card.Width*height/520.0)<=0.51,"A constrained card must keep its proportions.");
            if(requested<=area.Width && requested*height/520.0<=area.Height-16)
                Check(card.Width==requested,"A larger display must restore the original size.");
            Point near=new Point(area.Right-card.Width-Math.Min(3,(area.Width-card.Width)/3),
                area.Bottom-card.Height-Math.Min(4,(area.Height-card.Height)/3));
            card=MiniClockForm.CardBounds(area,near,requested,standard,height,16,out minimum);
            Check(area.Contains(card) && card.Right==area.Right && card.Bottom==area.Bottom,"Unexpected edge snap: "+area+" / "+card+" / "+near+" @ "+dpi);
        }
    }
    private static void CheckWidget(float scale)
    {
        using(var mini=new MiniClockForm(false))
        {
            Check(mini.PreferredLogicalWidth==416 && MiniClockForm.DefaultWidthPercent==80,"New profile default is 80%.");
            mini.SetCalendarVisible(false);
            ((ToolStripMenuItem)mini.ContextMenuStrip.Items.Find("MiniSize120",true)[0]).PerformClick();
            int desired=mini.Width;
            mini.SetCalendarVisible(true);
            int fitted=mini.Width;
            Check(mini.PreferredLogicalWidth==624 && fitted<=desired,"Toggling a module may constrain but never replace the preset.");
            mini.SetCalendarVisible(false);
            Check(mini.Width==desired,"Removing the calendar must restore the previous 120% width.");
            Console.WriteLine("120% no calendar / with calendar / no calendar: {0} / {1} / {2} px.",desired,fitted,mini.Width);
            mini.SetCalendarVisible(true);
            var shortArea=new Rectangle(-1680,32,1680,640);
            var largeArea=new Rectangle(0,0,3840,3840);
            mini.FitWorkArea(shortArea,true);
            Check(shortArea.Contains(mini.Bounds) && mini.PreferredLogicalWidth==624,"Moving to a short display must fit and preserve the preset.");
            string saved=mini.PreferenceText();
            Check(saved.Contains("\nlogicalWidth=624\n") && saved.Contains("\nwidth="+mini.Width+"\n"),"Persist requested logical width separately from the old pixel-width field.");
            using(var restored=new MiniClockForm(false))
            {
                restored.ApplyPreferences(saved.Split('\n'));
                restored.FitWorkArea(largeArea,false);
                Check(restored.Width==(int)Math.Round(624*scale),"A short-screen session must reopen at the preferred width when there is space.");
                int legacy=(int)Math.Round(520*scale);
                restored.ApplyPreferences(new[]{"width="+legacy,"x=-31000","y=-31000"});
                Check(Screen.FromRectangle(restored.Bounds).WorkingArea.Contains(restored.Bounds),"A disconnected monitor cannot strand the card.");
                restored.FitWorkArea(largeArea,false);
                Check(restored.Width==legacy,"Legacy pixel-only settings still load.");
            }
            using(var bitmap=mini.RenderSnapshot())
                Check(bitmap.Width==mini.Width && bitmap.Height==mini.Height && bitmap.GetPixel(0,0).A==0,"The reduced rounded surface matches the new size.");
            mini.FitWorkArea(largeArea,false);
            Check(largeArea.Contains(mini.Bounds) && mini.Width==(int)Math.Round(624*scale),"Larger work area restores the selected logical width.");
            Message message=Message.Create(IntPtr.Zero,0,IntPtr.Zero,IntPtr.Zero);
            var key=typeof(MiniClockForm).GetMethod("ProcessCmdKey",BindingFlags.Instance|BindingFlags.NonPublic);
            Check((bool)key.Invoke(mini,new object[]{message,Keys.Control|Keys.D0}),"Ctrl+0 is handled.");
            Check(mini.PreferredLogicalWidth==416,"Ctrl+0 resets the preferred size.");
            mini.FitWorkArea(shortArea,false);
            mini.FitWorkArea(largeArea,false);
            Check(mini.Width==(int)Math.Round(416*scale),"Restoring a larger area keeps the new 80% default.");
            Check(!mini.ClockActive && mini.RenderCount==0,"Testing a hidden instance must not present frames.");
            var wide=new Rectangle(0,0,4000,4000);
            mini.ApplyPreferences(new[]{"logicalWidth=624","workspace=0","calendar=1"});
            mini.FitWorkArea(wide,false);
            using(var bitmap=mini.RenderSnapshot())
            {
                var bounds=typeof(MiniClockForm).GetMethod("ScreenBounds",BindingFlags.Instance|BindingFlags.NonPublic);
                using(var renderer=new WidgetRenderer()){
                    var row1=(Rectangle)bounds.Invoke(mini,new object[]{renderer.ClockBounds(0)});
                    var row2=(Rectangle)bounds.Invoke(mini,new object[]{renderer.ClockBounds(1)});
                    Check(row1.Bottom==row2.Top,"Fractional-scale accessibility rectangles must share exactly one edge.");
                }
            }
            mini.SetCalendarVisible(false);
            int custom=(int)Math.Round(490*scale);
            var manual=typeof(MiniClockForm).GetField("_manualSizing",BindingFlags.Instance|BindingFlags.NonPublic);
            manual.SetValue(mini,true);
            try{mini.Width=custom;}
            finally{manual.SetValue(mini,false);}
            if(Screen.FromRectangle(mini.Bounds).WorkingArea.Height>=custom/2+16 && Screen.FromRectangle(mini.Bounds).WorkingArea.Width>=custom)
            {
                Check(mini.Width==custom && mini.PreferredLogicalWidth==490,"An explicit edge resize becomes the new preferred width.");
                mini.FitWorkArea(shortArea,false);mini.FitWorkArea(largeArea,false);
                Check(mini.Width==custom,"A manual width survives a work-area round trip.");
            }
        }
    }
    [STAThread] static int Main()
    {
        try
        {
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            float dpi;
            using(var graphics=Graphics.FromHwnd(IntPtr.Zero))dpi=graphics.DpiX;
            Console.WriteLine("Actual system DPI {0}. Displays detected: {1}.",dpi,Screen.AllScreens.Length);
            foreach(var screen in Screen.AllScreens)Console.WriteLine("Bounds {0}, work area {1}",screen.Bounds,screen.WorkingArea);
            SimulateGeometry();
            CheckWidget(Math.Max(1f,Math.Min(3f,dpi/96f)));
            Console.WriteLine("PASS: {0} widget geometry and isolated form checks. Cross-display cases use simulated work areas, not a hardware drag.",passed);
            return 0;
        }
        catch(Exception error){Console.Error.WriteLine(error);return 1;}
    }
}
