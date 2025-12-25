using System;
using System.Drawing;
using System.Windows.Forms;

namespace MouseShake
{
    static class Program
    {
        private static NotifyIcon _notifyIcon;
        private static ShakeDetector _detector;
        private static OverlayForm _overlay;

        [STAThread]
        static void Main()
        {
            Application.SetHighDpiMode(HighDpiMode.SystemAware);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // Initialize Shake Detector
            _detector = new ShakeDetector();
            
            // Initialize Overlay
            _overlay = new OverlayForm();
            
            // Wire up event
            _detector.OnShakeDetected += (s, e) => 
            {
                // Invoke on UI thread
                _overlay.Invoke(new Action(() => _overlay.TriggerShake()));
            };

            // Setup System Tray Icon
            _notifyIcon = new NotifyIcon();
            _notifyIcon.Icon = SystemIcons.Application; // Use default app icon
            _notifyIcon.Text = "Mouse Shake Detector";
            _notifyIcon.Visible = true;

            ContextMenuStrip contextMenu = new ContextMenuStrip();
            contextMenu.Items.Add("Exit", null, (s, e) => Application.Exit());
            _notifyIcon.ContextMenuStrip = contextMenu;

            // Run application loop without a main form visible
            Application.Run();

            // Cleanup
            _notifyIcon.Visible = false;
            _detector.Dispose();
        }
    }
}
