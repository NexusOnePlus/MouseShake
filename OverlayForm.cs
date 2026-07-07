using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Runtime.InteropServices;

namespace MouseShake
{
    public class OverlayForm : Form
    {
        private System.Windows.Forms.Timer _animationTimer;
        private float _currentScale = 0f;
        private const float MaxScale = 3.0f;
        private const float GrowSpeed = 0.3f;
        private const float ShrinkSpeed = 0.08f;
        private bool _isGrowing = false;
        private bool _atMaxScale = false;
        private int _holdFramesAtMax = 0;
        private const int HoldFramesAtMax = 10;

        private Bitmap? _renderedBitmap;
        private float _lastRenderedScale = -1f;

        private bool _cursorHidden = false;

        private int _cursorHotspotX = 0;
        private int _cursorHotspotY = 0;
        private readonly float _dpiScale = 1.0f;
        private const int BaseCursorSize = 32;
        private IntPtr _lastCursorHandle = IntPtr.Zero;

        public OverlayForm()
        {
            this.FormBorderStyle = FormBorderStyle.None;
            this.ShowInTaskbar = false;
            this.TopMost = true;
            this.StartPosition = FormStartPosition.Manual;
            this.Size = new Size(1, 1);
            this.Visible = false;

            using (var g = this.CreateGraphics())
            {
                _dpiScale = g.DpiX / 96.0f;
            }

            int initialStyle = NativeMethods.GetWindowLong(this.Handle, NativeMethods.GWL_EXSTYLE);
            NativeMethods.SetWindowLong(this.Handle, NativeMethods.GWL_EXSTYLE, initialStyle | NativeMethods.WS_EX_LAYERED | NativeMethods.WS_EX_TRANSPARENT);

            _animationTimer = new System.Windows.Forms.Timer();
            _animationTimer.Interval = 16;
            _animationTimer.Tick += AnimationTimer_Tick;

            // Restore system cursors in case a previous crash left them broken
            NativeMethods.SystemParametersInfo(NativeMethods.SPI_SETCURSORS, 0, IntPtr.Zero, NativeMethods.SPIF_SENDCHANGE);
            Console.WriteLine("[Overlay] Constructor done, system cursors restored");
        }

        public void TriggerShake()
        {
            Console.WriteLine($"[Overlay] TriggerShake called! _isGrowing={_isGrowing} _currentScale={_currentScale}");
            
            if (!_isGrowing && _currentScale <= 0.1f)
            {
                RefreshCursorInfo();
                Console.WriteLine($"[Overlay] Cursor: handle={_lastCursorHandle} hotspot=({_cursorHotspotX},{_cursorHotspotY})");

                if (_lastCursorHandle == IntPtr.Zero)
                {
                    _lastCursorHandle = Cursors.Arrow.Handle;
                    _cursorHotspotX = 2;
                    _cursorHotspotY = 2;
                }

                HideSystemCursor();

                _currentScale = 1.0f;
                _isGrowing = true;
                _lastRenderedScale = -1f;
                _renderedBitmap?.Dispose();
                _renderedBitmap = null;
                _animationTimer.Start();
                UpdatePosition();
                this.Show();
                Console.WriteLine($"[Overlay] Form shown! Size={this.Size} Location={this.Location}");
                RenderCursorAtScale();
            }
            else
            {
                Console.WriteLine("[Overlay] Already animating - setting _isGrowing=true");
                _isGrowing = true;
            }
        }

        private void RefreshCursorInfo()
        {
            try
            {
                NativeMethods.CURSORINFO pci = new NativeMethods.CURSORINFO();
                pci.cbSize = Marshal.SizeOf(typeof(NativeMethods.CURSORINFO));

                bool gotInfo = NativeMethods.GetCursorInfo(ref pci);
                Console.WriteLine($"[Overlay] GetCursorInfo: success={gotInfo} flags={pci.flags} hCursor={pci.hCursor}");
                
                if (gotInfo && pci.flags == NativeMethods.CURSOR_SHOWING)
                {
                    _lastCursorHandle = pci.hCursor;

                    NativeMethods.ICONINFO iconInfo = new NativeMethods.ICONINFO();
                    if (NativeMethods.GetIconInfo(pci.hCursor, ref iconInfo))
                    {
                        _cursorHotspotX = iconInfo.xHotspot;
                        _cursorHotspotY = iconInfo.yHotspot;
                        Console.WriteLine($"[Overlay] Hotspot: ({_cursorHotspotX},{_cursorHotspotY})");
                        if (iconInfo.hbmMask != IntPtr.Zero) NativeMethods.DeleteObject(iconInfo.hbmMask);
                        if (iconInfo.hbmColor != IntPtr.Zero) NativeMethods.DeleteObject(iconInfo.hbmColor);
                    }
                }
                else
                {
                    Console.WriteLine($"[Overlay] Cursor not showing! flags={pci.flags}");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Overlay] RefreshCursorInfo EXCEPTION: {ex.Message}");
            }
        }

        private void HideSystemCursor()
        {
            if (!_cursorHidden)
            {
                Console.WriteLine("[Overlay] Hiding cursor via ShowCursor(false)...");
                NativeMethods.ShowCursor(false);
                _cursorHidden = true;
                Console.WriteLine("[Overlay] Cursor hidden");
            }
        }

        private void RestoreSystemCursor()
        {
            if (_cursorHidden)
            {
                Console.WriteLine("[Overlay] Showing cursor via ShowCursor(true)...");
                NativeMethods.ShowCursor(true);
                _cursorHidden = false;
                Console.WriteLine("[Overlay] Cursor shown");
            }
        }

        private int _tickCount = 0;
        private void AnimationTimer_Tick(object? sender, EventArgs e)
        {
            _tickCount++;
            
            if (_isGrowing)
            {
                _currentScale += GrowSpeed;
                if (_currentScale >= MaxScale)
                {
                    _currentScale = MaxScale;
                    _isGrowing = false;
                    _atMaxScale = true;
                    _holdFramesAtMax = 0;
                    Console.WriteLine($"[Overlay] Reached max scale {MaxScale}x");
                }
            }
            else if (_atMaxScale)
            {
                _holdFramesAtMax++;
                if (_holdFramesAtMax >= HoldFramesAtMax)
                {
                    _atMaxScale = false;
                    Console.WriteLine("[Overlay] Hold done, starting shrink");
                }
            }
            else
            {
                _currentScale -= ShrinkSpeed;
                if (_currentScale <= 1.0f)
                {
                    _currentScale = 0f;
                    _animationTimer.Stop();

                    Console.WriteLine("[Overlay] Shrink done, restoring cursor");
                    RestoreSystemCursor();
                    this.Hide();
                    Console.WriteLine("[Overlay] Hidden");
                    return;
                }
            }

            UpdatePosition();
            RenderCursorAtScale();

            if (_tickCount % 10 == 0)
                Console.WriteLine($"[Overlay] Tick#{_tickCount}: scale={_currentScale:F2} size={this.Size} cursorHandle={_lastCursorHandle}");
        }

        private void UpdatePosition()
        {
            int displaySize = (int)(BaseCursorSize * _dpiScale * _currentScale);
            this.Size = new Size(displaySize, displaySize);

            Point mousePos = Cursor.Position;
            int offsetX = (int)(_cursorHotspotX * _dpiScale * _currentScale);
            int offsetY = (int)(_cursorHotspotY * _dpiScale * _currentScale);
            this.Location = new Point(mousePos.X - offsetX, mousePos.Y - offsetY);
        }

        private void RenderCursorAtScale()
        {
            if (_currentScale <= 0) return;

            int displaySize = (int)(BaseCursorSize * _dpiScale * _currentScale);

            if (_renderedBitmap == null || Math.Abs(_lastRenderedScale - _currentScale) > 0.05f)
            {
                _renderedBitmap?.Dispose();
                _renderedBitmap = new Bitmap(displaySize, displaySize, System.Drawing.Imaging.PixelFormat.Format32bppArgb);

                bool rendered = false;
                using (Graphics g = Graphics.FromImage(_renderedBitmap))
                {
                    g.Clear(Color.Transparent);
                    g.CompositingMode = CompositingMode.SourceOver;
                    g.SmoothingMode = SmoothingMode.HighQuality;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.CompositingQuality = CompositingQuality.HighQuality;

                    if (_lastCursorHandle != IntPtr.Zero)
                    {
                        IntPtr hdc = g.GetHdc();
                        bool drawResult = NativeMethods.DrawIconEx(hdc, 0, 0, _lastCursorHandle,
                            displaySize, displaySize, 0, IntPtr.Zero, 0x0003);
                        g.ReleaseHdc();
                        rendered = drawResult;
                    }
                    else
                    {
                        Console.WriteLine("[Overlay]  SKIP DrawIconEx: cursor handle is ZERO");
                        g.FillRectangle(Brushes.Blue, 0, 0, displaySize, displaySize);
                    }
                }
                _lastRenderedScale = _currentScale;

                if (rendered)
                {
                    Console.WriteLine($"[Overlay] Bitmap rendered OK: {displaySize}x{displaySize}");
                }
            }

            if (_renderedBitmap == null) return;

            IntPtr screenDc = NativeMethods.GetDC(IntPtr.Zero);
            IntPtr memDc = NativeMethods.CreateCompatibleDC(screenDc);
            IntPtr hBitmap = _renderedBitmap.GetHbitmap(Color.FromArgb(0, 0, 0, 0));
            IntPtr oldBitmap = NativeMethods.SelectObject(memDc, hBitmap);

            NativeMethods.SIZE size = new NativeMethods.SIZE(displaySize, displaySize);
            NativeMethods.POINT pointSource = new NativeMethods.POINT();
            pointSource.x = 0;
            pointSource.y = 0;
            NativeMethods.POINT pointDest = new NativeMethods.POINT();
            pointDest.x = this.Left;
            pointDest.y = this.Top;
            NativeMethods.BLENDFUNCTION blend = new NativeMethods.BLENDFUNCTION();
            blend.BlendOp = NativeMethods.AC_SRC_OVER;
            blend.SourceConstantAlpha = 255;
            blend.AlphaFormat = NativeMethods.AC_SRC_ALPHA;

            NativeMethods.UpdateLayeredWindow(this.Handle, screenDc, ref pointDest, ref size, memDc, ref pointSource, 0, ref blend, NativeMethods.ULW_ALPHA);

            NativeMethods.ReleaseDC(IntPtr.Zero, screenDc);
            NativeMethods.SelectObject(memDc, oldBitmap);
            NativeMethods.DeleteObject(hBitmap);
            NativeMethods.DeleteDC(memDc);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            RestoreSystemCursor();
            _renderedBitmap?.Dispose();
            base.OnFormClosing(e);
        }
    }
}