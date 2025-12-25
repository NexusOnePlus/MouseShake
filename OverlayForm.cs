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

        // Variables para ocultar el cursor
        private IntPtr _hBlankCursor;
        private bool _cursorHidden = false;

        public OverlayForm()
        {
            this.FormBorderStyle = FormBorderStyle.None;
            this.ShowInTaskbar = false;
            this.TopMost = true;
            this.StartPosition = FormStartPosition.Manual;
            this.Size = new Size(1, 1);
            
            this.BackColor = Color.Fuchsia;
            this.TransparencyKey = Color.Fuchsia;
            this.DoubleBuffered = true;

            int initialStyle = NativeMethods.GetWindowLong(this.Handle, NativeMethods.GWL_EXSTYLE);
            NativeMethods.SetWindowLong(this.Handle, NativeMethods.GWL_EXSTYLE, initialStyle | NativeMethods.WS_EX_LAYERED | NativeMethods.WS_EX_TRANSPARENT);

            _animationTimer = new System.Windows.Forms.Timer();
            _animationTimer.Interval = 16;
            _animationTimer.Tick += AnimationTimer_Tick;

            CreateBlankCursor();
        }

        private void CreateBlankCursor()
        {
            // Crea un cursor 1x1 transparente
            int w = 1, h = 1;
            byte[] andPlane = new byte[w * h / 8 + 1]; 
            for(int i=0; i<andPlane.Length; i++) andPlane[i] = 0xFF; // Máscara AND (1=Transparente en monocromo)
            byte[] xorPlane = new byte[w * h / 8 + 1]; 

            _hBlankCursor = NativeMethods.CreateCursor(IntPtr.Zero, 0, 0, w, h, andPlane, xorPlane);
        }

        public void TriggerShake()
        {
            if (!_isGrowing && _currentScale <= 0.1f)
            {
                CaptureCursor();
                HideSystemCursor(); // OCULTAR MOUSE REAL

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

        private void HideSystemCursor()
        {
            if (!_cursorHidden && _hBlankCursor != IntPtr.Zero)
            {
                // IMPORTANTE: SetSystemCursor DESTRUYE el handle que se le pasa.
                // Por eso SIEMPRE debemos pasar una COPIA de nuestro cursor blanco.
                IntPtr hCursorCopy = NativeMethods.CopyIcon(_hBlankCursor);
                NativeMethods.SetSystemCursor(hCursorCopy, NativeMethods.OCR_NORMAL);
                _cursorHidden = true;
            }
        }

        private void RestoreSystemCursor()
        {
            if (_cursorHidden)
            {
                // Restaura los cursores del sistema desde el registro/configuración por defecto
                NativeMethods.SystemParametersInfo(NativeMethods.SPI_SETCURSORS, 0, IntPtr.Zero, NativeMethods.SPIF_SENDCHANGE);
                _cursorHidden = false;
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
                            // Post-proceso para eliminar bordes semi-transparentes (anti-aliasing)
                            _cursorBitmap = new Bitmap(rawBitmap.Width, rawBitmap.Height);
                            for (int x = 0; x < rawBitmap.Width; x++)
                            {
                                for (int y = 0; y < rawBitmap.Height; y++)
                                {
                                    Color pixel = rawBitmap.GetPixel(x, y);
                                    if (pixel.A > 100) 
                                    {
                                        _cursorBitmap.SetPixel(x, y, Color.FromArgb(255, pixel.R, pixel.G, pixel.B));
                                    }
                                    else
                                    {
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
                    
                    RestoreSystemCursor(); // RESTAURAR MOUSE REAL
                    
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

            int size = (int)(32 * _currentScale * 1.5); 
            this.Size = new Size(size, size);
            
            // Al estar oculto el mouse real, podemos centrar nuestro "blob"
            // ligeramente para que se sienta que sale del centro de acción
            Point mousePos = Cursor.Position;
            this.Location = new Point(mousePos.X, mousePos.Y);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (_cursorBitmap != null && _currentScale > 0)
            {
                e.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
                e.Graphics.SmoothingMode = SmoothingMode.None;
                e.Graphics.PixelOffsetMode = PixelOffsetMode.Half;

                float width = _cursorBitmap.Width * _currentScale;
                float height = _cursorBitmap.Height * _currentScale;

                e.Graphics.DrawImage(_cursorBitmap, 0, 0, width, height);
            }
        }

        // Seguridad: Si se cierra la app, restaurar cursor
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            RestoreSystemCursor();
            if (_hBlankCursor != IntPtr.Zero)
            {
                NativeMethods.DestroyIcon(_hBlankCursor);
            }
            base.OnFormClosing(e);
        }
    }
}