using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MouseShake
{
    public class ShakeDetector : IDisposable
    {
        private static IntPtr _hookID = IntPtr.Zero;
        private NativeMethods.LowLevelMouseProc _proc;
        
        // Shake detection parameters
        private const int HistoryDurationMs = 400; // Look at last 400ms
        private const int MinShakeReversals = 4;   // Minimum direction changes
        private const int MinShakeDistance = 800;  // Minimum total pixels traveled
        
        private readonly List<(Point Point, long Time)> _mouseHistory = new List<(Point, long)>();
        private readonly Stopwatch _stopwatch = new Stopwatch();

        public event EventHandler OnShakeDetected;

        public ShakeDetector()
        {
            _proc = HookCallback;
            _hookID = SetHook(_proc);
            _stopwatch.Start();
        }

        private IntPtr SetHook(NativeMethods.LowLevelMouseProc proc)
        {
            using (Process curProcess = Process.GetCurrentProcess())
            using (ProcessModule curModule = curProcess.MainModule)
            {
                return NativeMethods.SetWindowsHookEx(NativeMethods.WH_MOUSE_LL, proc,
                    NativeMethods.GetModuleHandle(curModule.ModuleName), 0);
            }
        }

        private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && wParam == (IntPtr)NativeMethods.WM_MOUSEMOVE)
            {
                NativeMethods.MSLLHOOKSTRUCT hookStruct = (NativeMethods.MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(NativeMethods.MSLLHOOKSTRUCT));
                Point currentPos = new Point(hookStruct.pt.x, hookStruct.pt.y);
                
                ProcessMouseMove(currentPos);
            }
            return NativeMethods.CallNextHookEx(_hookID, nCode, wParam, lParam);
        }

        private void ProcessMouseMove(Point currentPos)
        {
            long now = _stopwatch.ElapsedMilliseconds;
            _mouseHistory.Add((currentPos, now));

            // Prune old history
            while (_mouseHistory.Count > 0 && (now - _mouseHistory[0].Time) > HistoryDurationMs)
            {
                _mouseHistory.RemoveAt(0);
            }

            CheckForShake();
        }

        private void CheckForShake()
        {
            if (_mouseHistory.Count < 10) return;

            int reversals = 0;
            double totalDistance = 0;
            int lastDirX = 0;

            for (int i = 1; i < _mouseHistory.Count; i++)
            {
                var p1 = _mouseHistory[i - 1].Point;
                var p2 = _mouseHistory[i].Point;

                double dist = Math.Sqrt(Math.Pow(p2.X - p1.X, 2) + Math.Pow(p2.Y - p1.Y, 2));
                totalDistance += dist;

                int dx = p2.X - p1.X;
                if (dx != 0)
                {
                    int dirX = Math.Sign(dx);
                    if (lastDirX != 0 && dirX != lastDirX)
                    {
                        reversals++;
                    }
                    lastDirX = dirX;
                }
            }

            if (reversals >= MinShakeReversals && totalDistance > MinShakeDistance)
            {
                // Clear history to prevent multiple triggers for the same shake
                _mouseHistory.Clear();
                OnShakeDetected?.Invoke(this, EventArgs.Empty);
            }
        }

        public void Dispose()
        {
            NativeMethods.UnhookWindowsHookEx(_hookID);
        }
    }
}
