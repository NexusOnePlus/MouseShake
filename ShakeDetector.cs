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
        private int _moveCount = 0;
        private const int LogEveryN = 100;
        
        // Shake detection parameters
        private const int HistoryDurationMs = 500;
        private const int MinShakeReversals = 3;
        private const int MinShakeDistance = 400;
        
        private readonly List<(Point Point, long Time)> _mouseHistory = new List<(Point, long)>();
        private readonly Stopwatch _stopwatch = new Stopwatch();

        public event EventHandler? OnShakeDetected;

        public ShakeDetector()
        {
            Console.WriteLine("[ShakeDetector] Constructor - creating hook...");
            _proc = HookCallback;
            _hookID = SetHook(_proc);
            Console.WriteLine($"[ShakeDetector] Hook installed: hookID={_hookID}");
            _stopwatch.Start();
        }

        private IntPtr SetHook(NativeMethods.LowLevelMouseProc proc)
        {
            using (Process curProcess = Process.GetCurrentProcess())
            using (ProcessModule? curModule = curProcess.MainModule)
            {
                string moduleName = curModule?.ModuleName ?? "";
                Console.WriteLine($"[ShakeDetector] SetHook - moduleName='{moduleName}'");
                if (curModule == null)
                    Console.WriteLine("[ShakeDetector]  WARNING: MainModule is null!");
                return NativeMethods.SetWindowsHookEx(NativeMethods.WH_MOUSE_LL, proc,
                    NativeMethods.GetModuleHandle(moduleName), 0);
            }
        }

        private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && wParam == (IntPtr)NativeMethods.WM_MOUSEMOVE && lParam != IntPtr.Zero)
            {
                object? hookStructObj = Marshal.PtrToStructure(lParam, typeof(NativeMethods.MSLLHOOKSTRUCT));
                if (hookStructObj is NativeMethods.MSLLHOOKSTRUCT hookStruct)
                {
                    Point currentPos = new Point(hookStruct.pt.x, hookStruct.pt.y);
                    ProcessMouseMove(currentPos);
                }
            }
            return NativeMethods.CallNextHookEx(_hookID, nCode, wParam, lParam);
        }

        private void ProcessMouseMove(Point currentPos)
        {
            _moveCount++;
            long now = _stopwatch.ElapsedMilliseconds;
            _mouseHistory.Add((currentPos, now));

            if (_moveCount % LogEveryN == 0)
            {
                Console.WriteLine($"[ShakeDetector] Mouse #{_moveCount}: pos=({currentPos.X},{currentPos.Y}) history={_mouseHistory.Count} time={now}ms");
            }

            while (_mouseHistory.Count > 0 && (now - _mouseHistory[0].Time) > HistoryDurationMs)
            {
                _mouseHistory.RemoveAt(0);
            }

            if (_moveCount % LogEveryN == 0)
            {
                Console.WriteLine($"[ShakeDetector]  After prune: history={_mouseHistory.Count}");
            }

            CheckForShake();
        }

        private void CheckForShake()
        {
            if (_mouseHistory.Count < 5) return;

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
                Console.WriteLine($"[ShakeDetector] >>> SHAKE DETECTED! rev={reversals}/{MinShakeReversals} dist={totalDistance:F0}/{MinShakeDistance}");
                _mouseHistory.Clear();
                OnShakeDetected?.Invoke(this, EventArgs.Empty);
            }
            else if (_moveCount % LogEveryN == 0)
            {
                Console.WriteLine($"[ShakeDetector] No shake: rev={reversals}/{MinShakeReversals} dist={totalDistance:F0}/{MinShakeDistance}");
            }
        }

        public void Dispose()
        {
            Console.WriteLine("[ShakeDetector] Dispose - unhooking...");
            NativeMethods.UnhookWindowsHookEx(_hookID);
            Console.WriteLine("[ShakeDetector] Hook removed");
        }
    }
}
