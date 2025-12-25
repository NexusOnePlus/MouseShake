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
        private const float MaxScale = 4.0f;
        private const float GrowSpeed = 0.4f;
        private const float ShrinkSpeed = 0.15f;
        private bool _isGrowing = false;
        private Bitmap _cursorBitmap;

        public OverlayForm()
        {
            this.FormBorderStyle = FormBorderStyle.None;
            this.ShowInTaskbar = false;
            this.TopMost = true;
            this.StartPosition = FormStartPosition.Manual;
            this.Size = new Size(1, 1);
            
            // Usamos un color muy específico y poco común para la transparencia
            this.BackColor = Color.Fuchsia; // Fuchsia es Magenta puro (0xFF00FF)
            this.TransparencyKey = Color.Fuchsia;
            
            this.DoubleBuffered = true;

            // Hacer la ventana transparente a los clicks (Click-through)
            int initialStyle = NativeMethods.GetWindowLong(this.Handle, NativeMethods.GWL_EXSTYLE);
            NativeMethods.SetWindowLong(this.Handle, NativeMethods.GWL_EXSTYLE, initialStyle | NativeMethods.WS_EX_LAYERED | NativeMethods.WS_EX_TRANSPARENT);

            _animationTimer = new System.Windows.Forms.Timer();
            _animationTimer.Interval = 16; // 60 FPS
            _animationTimer.Tick += AnimationTimer_Tick;
        }

        public void TriggerShake()
        {
            if (!_isGrowing && _currentScale <= 0.1f)
            {
                CaptureCursor();
                _currentScale = 1.0f;
                _isGrowing = true;
                _animationTimer.Start();
                UpdatePosition();
                this.Show();
            }
            else
            {
                _isGrowing = true;
            }
        }

        private void CaptureCursor()
        {
            try
            {
                if (_cursorBitmap != null)
                {
                    _cursorBitmap.Dispose();
                    _cursorBitmap = null;
                }

                NativeMethods.CURSORINFO pci = new NativeMethods.CURSORINFO();
                pci.cbSize = Marshal.SizeOf(typeof(NativeMethods.CURSORINFO));
                
                if (NativeMethods.GetCursorInfo(ref pci) && pci.flags == NativeMethods.CURSOR_SHOWING)
                {
                    IntPtr hIcon = NativeMethods.CopyIcon(pci.hCursor);
                    if (hIcon != IntPtr.Zero)
                    {
                        using (Bitmap rawBitmap = Icon.FromHandle(hIcon).ToBitmap())
                        {
                            // Post-process to remove semi-transparency (anti-aliasing)
                            // This prevents blending with the Fuchsia background
                            _cursorBitmap = new Bitmap(rawBitmap.Width, rawBitmap.Height);
                            for (int x = 0; x < rawBitmap.Width; x++)
                            {
                                for (int y = 0; y < rawBitmap.Height; y++)
                                {
                                    Color pixel = rawBitmap.GetPixel(x, y);
                                    // If pixel is mostly opaque, keep it full opaque. Otherwise, transparent.
                                    // Threshold 128 is standard cutoff.
                                    if (pixel.A > 100) 
                                    {
                                        _cursorBitmap.SetPixel(x, y, Color.FromArgb(255, pixel.R, pixel.G, pixel.B));
                                    }
                                    else
                                    {
                                        // Set to TransparencyKey color (Fuchsia) so Windows cuts it out
                                        _cursorBitmap.SetPixel(x, y, Color.Fuchsia);
                                    }
                                }
                            }
                        }
                        NativeMethods.DestroyIcon(hIcon);
                    }
                }
            }
            catch { }
            
            if (_cursorBitmap == null)
            {
                var cursor = Cursors.Arrow;
                _cursorBitmap = new Bitmap(32, 32);
                using (var g = Graphics.FromImage(_cursorBitmap))
                {
                    g.Clear(Color.Fuchsia);
                    cursor.Draw(g, new Rectangle(0, 0, 32, 32));
                }
            }
        }

        private void AnimationTimer_Tick(object sender, EventArgs e)
        {
            if (_isGrowing)
            {
                _currentScale += GrowSpeed;
                if (_currentScale >= MaxScale)
                {
                    _currentScale = MaxScale;
                    _isGrowing = false;
                }
            }
            else
            {
                _currentScale -= ShrinkSpeed;
                if (_currentScale <= 0)
                {
                    _currentScale = 0;
                    _animationTimer.Stop();
                    this.Hide();
                    return;
                }
            }

            UpdatePosition();
            this.Invalidate();
        }

        private void UpdatePosition()
        {
            if (_cursorBitmap == null) return;

            // Calculamos el tamaño
            int size = (int)(32 * _currentScale * 1.5); 
            this.Size = new Size(size, size);
            
            // Posicionamos exactamente en el mouse
            Point mousePos = Cursor.Position;
            this.Location = new Point(mousePos.X, mousePos.Y);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (_cursorBitmap != null && _currentScale > 0)
            {
                // IMPORTANTE: Desactivar suavizado para evitar bordes rosados
                // Al usar NearestNeighbor, los bordes son duros y el color de fondo es exacto,
                // por lo que la transparencia funciona perfecta.
                e.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
                e.Graphics.SmoothingMode = SmoothingMode.None;
                e.Graphics.PixelOffsetMode = PixelOffsetMode.Half;

                float width = _cursorBitmap.Width * _currentScale;
                float height = _cursorBitmap.Height * _currentScale;

                e.Graphics.DrawImage(_cursorBitmap, 0, 0, width, height);
            }
        }
    }
}
