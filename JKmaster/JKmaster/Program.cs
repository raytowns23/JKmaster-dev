using System;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

namespace JKmaster;

public static class Program
{
	[STAThread]
	public static void Main()
	{
		bool createdNew;
		using (new Mutex(initiallyOwned: true, "Local\\JKmaster.Desktop", out createdNew))
		{
			if (!createdNew)
			{
				MessageBox.Show("JKmaster 已经在运行。请使用已打开的窗口。");
				return;
			}
			Application application = new Application();
			application.DispatcherUnhandledException += delegate(object _, DispatcherUnhandledExceptionEventArgs e)
			{
				MessageBox.Show(e.Exception.Message, "JKmaster", MessageBoxButton.OK, MessageBoxImage.Hand);
				e.Handled = true;
			};
			application.Run(new MainWindow());
		}
	}
}
