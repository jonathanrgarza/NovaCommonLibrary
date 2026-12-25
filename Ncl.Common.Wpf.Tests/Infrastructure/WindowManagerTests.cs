using System;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows;
using Ncl.Common.Wpf.Infrastructure;
using Xunit;

namespace Ncl.Common.Wpf.Tests.Infrastructure
{
    public class WindowManagerTests
    {
        [Fact]
        public void ShowDialog_WhenShowThrows_ShouldNotTrackDialog()
        {
            RunOnStaThread(() =>
            {
                var manager = new WindowManager();
                Window dialog = CreateWindow();
                dialog.Close(); // A closed window can't be shown again

                Assert.Throws<InvalidOperationException>(() => manager.ShowDialog(dialog));

                AssertNothingTracked(manager);
            });
        }

        [Fact]
        public void ShowDialog_WhenClosedWithoutParent_ShouldNotTrackDialog()
        {
            RunOnStaThread(() =>
            {
                var manager = new WindowManager();
                Window dialog = CreateWindow();
                dialog.Loaded += (_, _) => dialog.Dispatcher.BeginInvoke(dialog.Close);

                manager.ShowDialog(dialog);

                AssertNothingTracked(manager);
            });
        }

        [Fact]
        public void ShowDialog_WhenShowThrows_ShouldKeepOpenWindowTracked()
        {
            RunOnStaThread(() =>
            {
                var manager = new WindowManager();
                Window window = CreateWindow();
                manager.ShowWindow(window);

                try
                {
                    Window activeWindow = manager.ActiveWindow;

                    // A visible window can't be shown as a dialog
                    Assert.Throws<InvalidOperationException>(() => manager.ShowDialog(window, false));

                    Assert.Same(window, Assert.Single(manager.OpenWindows));
                    Assert.Empty(manager.OpenDialogs);
                    Assert.Same(activeWindow, manager.ActiveWindow);
                    Assert.Same(window, manager.MainWindow);
                }
                finally
                {
                    window.Close();
                }
            });
        }

        private static void AssertNothingTracked(WindowManager manager)
        {
            Assert.Empty(manager.OpenWindows);
            Assert.Empty(manager.OpenDialogs);
            Assert.Null(manager.ActiveWindow);
            Assert.Null(manager.MainWindow);
        }

        private static Window CreateWindow()
        {
            return new Window
            {
                Width = 1, Height = 1, Left = -10000, Top = -10000,
                WindowStartupLocation = WindowStartupLocation.Manual, ShowInTaskbar = false
            };
        }

        private static void RunOnStaThread(Action test)
        {
            ExceptionDispatchInfo failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    test();
                }
                catch (Exception e)
                {
                    failure = ExceptionDispatchInfo.Capture(e);
                }
            }) { IsBackground = true };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();

            Assert.True(thread.Join(TimeSpan.FromSeconds(10)), "The WPF test did not finish.");
            failure?.Throw();
        }
    }
}
