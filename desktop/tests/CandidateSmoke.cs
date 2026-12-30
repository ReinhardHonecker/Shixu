using System;
using System.Linq;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

// Run the delivered executable's entry point in-process on an isolated message
// loop. All form interactions below are in this test process, never in a user's
// running program. --preview skips preference reads, startup changes and the mutex.
internal static class CandidateSmoke
{
    const BindingFlags NonPublic=BindingFlags.Instance|BindingFlags.NonPublic;
    static int checks;
    static void Check(bool value,string note){if(!value)throw new Exception(note);checks++;}
    static object Field(object target,string key){return target.GetType().GetField(key,NonPublic).GetValue(target);}
    static object Call(object target,string name,params object[] args){
        return target.GetType().GetMethod(name,NonPublic).Invoke(target,args);
    }
    static void Shot(Form window,string path){
        using(var image=new Bitmap(window.Width,window.Height)){
            window.DrawToBitmap(image,new Rectangle(Point.Empty,window.Size));image.Save(path,ImageFormat.Png);
        }
    }
    static void CheckEditor(Assembly app,Form dashboard,string output)
    {
        var dir=Directory.CreateDirectory(Path.Combine(output,"synthetic")).FullName;
        var type=app.GetType("TriTime.PlannerStore",true);
        var store=Activator.CreateInstance(type,NonPublic,null,new object[]{dir},null);
        var timer=Field(Field(dashboard,"_widget"),"<FocusTimer>k__BackingField");
        var editorType=app.GetType("TriTime.WorkspaceEditorForm",true);
        string source=Path.Combine(output,"synthetic-export.xml");
        File.WriteAllText(source,"<TriTimePlanner version='1'><Events><Event id='demo1' date='2028-02-29' title='跨年回顾' high='true' completed='false'><Notes>示例 &amp; 测试</Notes></Event></Events><Courses><Course id='demo2' title='课程示例' day='0' start='23:00' end='24:00' location='示例教室' semester='2028-02-28' first='1' last='6' pattern='1'/></Courses></TriTimePlanner>");
        using(var editor=(Form)Activator.CreateInstance(editorType,NonPublic,null,new object[]{store,timer,null},null)){
            editor.ShowInTaskbar=false;editor.Show();Application.DoEvents();
            var tabs=(TabControl)Field(editor,"_tabs");tabs.SelectedIndex=3;
            float scale=(float)Field(dashboard,"_scale");
            editor.ClientSize=new Size((int)(780*scale),(int)(564*scale));Application.DoEvents();
            var export=editor.Controls.Find("ExportXmlButton",true).Single();
            Check(export.Visible && export.Width>80 && export.Height>=30,"Export control unavailable.");
            Shot(editor,Path.Combine(output,"backup.png"));
            object preview=Call(store,"PreviewFile",source);
            using(var dialog=(Form)Call(editor,"TransferPreview",preview)){
                dialog.ShowInTaskbar=false;dialog.Show();Application.DoEvents();
                var grid=dialog.Controls.Find("ConfirmTransfer",true).Single();
                Check(grid.Visible && grid.Top>=0,"Confirmation must remain available.");
                var data=dialog.Controls.OfType<TableLayoutPanel>().Single().Controls.OfType<TabControl>().Single().SelectedTab.Controls.OfType<DataGridView>().Single();
                Check(data.DisplayedRowCount(false)>=1,"High-DPI preview must display at least one complete data row.");
                Shot(dialog,Path.Combine(output,"preview.png"));
                ((Button)dialog.Controls.Find("CancelTransfer",true).Single()).PerformClick();
                Check(!File.Exists(Path.Combine(dir,"planner.xml")),"Cancel must not write.");
            }
            using(var dialog=(Form)Call(editor,"TransferPreview",preview)){
                dialog.ShowInTaskbar=false;dialog.Show();Application.DoEvents();
                ((Button)dialog.Controls.Find("ConfirmTransfer",true).Single()).PerformClick();
                Check(dialog.DialogResult==DialogResult.OK && File.Exists(Path.Combine(dir,"planner.xml")),"Confirmed import was not saved.");
            }
            Call(store,"ToggleCompleted","demo1");
            object previous=Call(store,"PreviewPrevious");
            using(var dialog=(Form)Call(editor,"TransferPreview",previous)){
                dialog.ShowInTaskbar=false;dialog.Show();Application.DoEvents();
                ((Button)dialog.Controls.Find("ConfirmTransfer",true).Single()).PerformClick();
                Check(dialog.DialogResult==DialogResult.OK && File.ReadAllText(Path.Combine(dir,"planner.xml")).Contains("completed=\"false\""),"Restore previous failed.");
            }
            Call(store,"ExportXml",Path.Combine(output,"windows.xml"));
            Call(editor,"LoadData");Call(editor,"SelectCourse","demo2");
            Check(((DataGridView)Field(editor,"_courses")).CurrentCell.RowIndex==0,"Rule activation failed.");
            editor.Close();
        }
    }
    [STAThread]static int Main(string[] args){
        string file=Path.GetFullPath(args[0]),output=Path.GetFullPath(args[1]);
        if(Directory.Exists(output))throw new ArgumentException("Use a new test folder.");
        Directory.CreateDirectory(output);
        var app=Assembly.LoadFile(file);
        bool widget=args.Length>2;
        var start=DateTime.UtcNow;
        Exception failure=null;
        bool fired=false;
        Application.Idle+=delegate{
            if(fired)return;
            Form dashboard=Application.OpenForms["ShixuDashboard"];
            if(dashboard==null || (widget&&Application.OpenForms["ShixuWidget"]==null)){
                if((DateTime.UtcNow-start).TotalSeconds<8)return;
                failure=new Exception("Entry window not found.");fired=true;Application.ExitThread();return;
            }
            fired=true;
            try{
                Check(dashboard.Text.Contains("临时预览") && !(bool)Field(dashboard,"_allowStartupChanges"),"Unexpected active profile.");
                var mini=(Form)Field(dashboard,"_widget");
                Check(!(bool)Field(mini,"_usePreferences"),"Preview cannot access a personal workspace.");
                Check(((CheckBox)Field(dashboard,"_startupToggle")).Enabled==false,"Startup must be disabled.");
                if(widget){
                    Check(mini.Visible && !dashboard.Visible,"Widget launch failed.");
                    Check(mini.Width<=(int)Math.Round(416*(float)Field(dashboard,"_scale"))+1,"Default sizing.");
                    using(var bmp=(Bitmap)Call(mini,"RenderSnapshot"))bmp.Save(Path.Combine(output,"card.png"),ImageFormat.Png);
                }else{
                    Check(dashboard.Visible && !mini.Visible,"Dashboard launch failed.");
                    float scale=(float)Field(dashboard,"_scale");
                    dashboard.ClientSize=new Size((int)(960*scale),(int)(640*scale));Application.DoEvents();
                    Shot(dashboard,Path.Combine(output,"narrow.png"));
                    CheckEditor(app,dashboard,output);
                }
            }catch(Exception error){failure=error;}
            finally{dashboard.Close();}
        };
        app.EntryPoint.Invoke(null,new object[]{widget?new[]{"--preview","--widget"}:new[]{"--preview"}});
        if(failure!=null)throw failure;
        Check(checks>=4,"Candidate must run through real message loop.");
        Console.WriteLine("PASS: "+checks+" candidate entry checks, "+Path.GetFileName(file)+(widget?" --preview --widget":" --preview"));
        return 0;
    }
}
