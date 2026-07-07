using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace MouseShake
{
    static class Program
    {
        private static NotifyIcon? _notifyIcon;
        private static ShakeDetector? _detector;
        private static OverlayForm? _overlay;

        [STAThread]
        static void Main()
        {
            Application.SetHighDpiMode(HighDpiMode.SystemAware);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // Show console for logs
            NativeMethods.AllocConsole();
            Console.WriteLine("=== MouseShake started ===");

            // Initialize Shake Detector
            _detector = new ShakeDetector();
            
            // Initialize Overlay
            _overlay = new OverlayForm();
            
            // Wire up event
            _detector.OnShakeDetected += (s, e) => 
            {
                Console.WriteLine($"[Detector] SHAKE DETECTED at {DateTime.Now:mm:ss.fff}");
                if (_overlay.InvokeRequired)
                {
                    _overlay.Invoke(new Action(() => _overlay.TriggerShake()));
                }
                else
                {
                    _overlay.TriggerShake();
                }
            };

            // Setup System Tray Icon
            _notifyIcon = new NotifyIcon();
            _notifyIcon.Icon = SystemIcons.Application;
            _notifyIcon.Text = "Mouse Shake Detector";
            _notifyIcon.Visible = true;

            ContextMenuStrip contextMenu = new ContextMenuStrip();
            contextMenu.Items.Add("Exit", null, (s, e) => Application.Exit());
            _notifyIcon.ContextMenuStrip = contextMenu;

            Console.WriteLine("[Main] Running application loop...");
            Application.Run();

            Console.WriteLine("[Main] Cleaning up...");
            _notifyIcon.Visible = false;
            _detector.Dispose();
        }
    }
}
