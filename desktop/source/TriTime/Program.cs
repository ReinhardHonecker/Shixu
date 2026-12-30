using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace TriTime
{
	internal static class Program
	{
		[DllImport("user32.dll", CharSet = CharSet.Unicode)]
		private static extern IntPtr FindWindow(string className, string windowName);

		[DllImport("user32.dll")]
		private static extern bool ShowWindow(IntPtr windowHandle, int command);

		[DllImport("user32.dll")]
		private static extern bool SetForegroundWindow(IntPtr windowHandle);

		[DllImport("user32.dll")]
		private static extern bool IsWindowVisible(IntPtr windowHandle);

		[STAThread]
		private static void Main(string[] args)
		{
			CultureInfo cultureInfo = CultureInfo.GetCultureInfo("zh-CN");
			Thread.CurrentThread.CurrentCulture = cultureInfo;
			Thread.CurrentThread.CurrentUICulture = cultureInfo;
			bool preview = Array.Exists(args, x=>string.Equals(x,"--preview",StringComparison.OrdinalIgnoreCase));
			bool createdNew;
			using (new Mutex(true, preview?null:RuntimeProfile.MutexName, out createdNew))
			{
				if (!createdNew)
				{
					ActivateExistingWindow();
					return;
				}
				Application.EnableVisualStyles();
				Application.SetCompatibleTextRenderingDefault(false);
				Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
				Application.ThreadException += Application_ThreadException;
				AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;
				try
				{
					if(!preview)ZoneCatalog.Load(RuntimeProfile.DataRoot);
					DashboardForm mainForm = new DashboardForm(!preview);
					if(preview)
					{
						mainForm.Text+=" · 临时预览";
						mainForm.Widget.Text+=" · 临时预览";
					}
					if (LaunchWidgetRequested(args))
					{
						mainForm.Shown += delegate
						{
							mainForm.BeginInvoke(new MethodInvoker(mainForm.EnterMiniMode));
						};
					}
					Application.Run(mainForm);
				}
				catch (Exception exception)
				{
					ShowStartupError(exception);
				}
			}
		}

		private static bool LaunchWidgetRequested(string[] args)
		{
			if (args == null) return false;
			foreach (string argument in args)
				if (string.Equals(argument, "--widget", StringComparison.OrdinalIgnoreCase)) return true;
			return false;
		}

		private static void ActivateExistingWindow()
		{
			// Keep the old mutex and title fallbacks so an upgraded launcher restores
			// a running older version instead of starting a second data controller.
			string[] titles = RuntimeProfile.ActivationTitles();
			IntPtr fallback = IntPtr.Zero;
			foreach (string title in titles)
			{
				IntPtr handle = FindWindow(null, title);
				if (handle == IntPtr.Zero) continue;
				if (fallback == IntPtr.Zero) fallback = handle;
				if (!IsWindowVisible(handle)) continue;
				ShowWindow(handle, 9);
				SetForegroundWindow(handle);
				return;
			}
			if (fallback == IntPtr.Zero) return;
			ShowWindow(fallback, 9);
			SetForegroundWindow(fallback);
		}

		private static void Application_ThreadException(object sender, ThreadExceptionEventArgs e)
		{
			ShowRuntimeError(e.Exception);
		}

		private static void CurrentDomain_UnhandledException(object sender, UnhandledExceptionEventArgs e)
		{
			ShowRuntimeError(e.ExceptionObject as Exception);
		}

		private static void ShowStartupError(Exception exception)
		{
			Exception ex = Unwrap(exception);
			MessageBox.Show("程序启动失败：\r\n" + ex.Message + "\r\n\r\n请确认这台 Windows 带有完整的 .NET Framework 4.8 与时区数据。", AppIdentity.Name, MessageBoxButtons.OK, MessageBoxIcon.Hand);
		}

		private static void ShowRuntimeError(Exception exception)
		{
			Exception ex = Unwrap(exception);
			MessageBox.Show("程序遇到错误：\r\n" + ex.Message, AppIdentity.Name, MessageBoxButtons.OK, MessageBoxIcon.Hand);
		}

		private static Exception Unwrap(Exception exception)
		{
			Exception ex = exception;
			while (ex != null && ex is TypeInitializationException && ex.InnerException != null)
			{
				ex = ex.InnerException;
			}
			if (ex == null)
			{
				return new InvalidOperationException("未知错误");
			}
			return ex;
		}
	}
}
