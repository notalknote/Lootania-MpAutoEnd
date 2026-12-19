using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace MpAutoEnd
{
    /// <summary>
    /// 全螢幕（支援多螢幕）拖曳框選狀態條區域的覆蓋視窗
    /// </summary>
    public sealed class RegionSelectForm : Form
    {
        private readonly Bitmap _screenSnapshot;
        private readonly Rectangle _virtualBounds;
        private readonly string _barLabel;
        private bool _isDragging;
        private Point _startPoint;
        private Point _currentPoint;

        public Rectangle SelectedRegion { get; private set; }

        public RegionSelectForm(string barLabel = "MP")
        {
            _barLabel = string.IsNullOrEmpty(barLabel) ? "MP" : barLabel;
            _virtualBounds = SystemInformation.VirtualScreen;
            _screenSnapshot = CaptureVirtualScreen(_virtualBounds);

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            DoubleBuffered = true;
            Cursor = Cursors.Cross;
            StartPosition = FormStartPosition.Manual;
            Bounds = _virtualBounds;
            KeyPreview = true;
        }

        private static Bitmap CaptureVirtualScreen(Rectangle bounds)
        {
            var bmp = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.CopyFromScreen(bounds.Left, bounds.Top, 0, 0, bounds.Size, CopyPixelOperation.SourceCopy);
            }
            return bmp;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
                Close();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Right)
            {
                DialogResult = DialogResult.Cancel;
                Close();
                return;
            }

            if (e.Button == MouseButtons.Left)
            {
                _isDragging = true;
                _startPoint = e.Location;
                _currentPoint = e.Location;
                Invalidate();
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            _currentPoint = e.Location;
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (!_isDragging || e.Button != MouseButtons.Left) return;

            _isDragging = false;
            Rectangle localRect = GetNormalizedRect(_startPoint, e.Location);
            if (localRect.Width >= 4 && localRect.Height >= 2)
            {
                SelectedRegion = new Rectangle(
                    localRect.X + _virtualBounds.Left,
                    localRect.Y + _virtualBounds.Top,
                    localRect.Width,
                    localRect.Height);
                DialogResult = DialogResult.OK;
                Close();
            }
            else
            {
                Invalidate();
            }
        }

        private static Rectangle GetNormalizedRect(Point p1, Point p2)
        {
            int x = Math.Min(p1.X, p2.X);
            int y = Math.Min(p1.Y, p2.Y);
            int w = Math.Abs(p1.X - p2.X);
            int h = Math.Abs(p1.Y - p2.Y);
            return new Rectangle(x, y, w, h);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.DrawImage(_screenSnapshot, 0, 0);

            using (var dimBrush = new SolidBrush(Color.FromArgb(115, 0, 0, 0)))
            {
                g.FillRectangle(dimBrush, ClientRectangle);
            }

            Rectangle primary = Screen.PrimaryScreen.Bounds;
            int tipX = primary.Left - _virtualBounds.Left + (primary.Width / 2) - 240;
            int tipY = primary.Top - _virtualBounds.Top + 24;
            var tipRect = new Rectangle(tipX, tipY, 480, 38);
            using (var bg = new SolidBrush(Color.FromArgb(220, 20, 24, 34)))
            using (var border = new Pen(Color.FromArgb(80, 170, 255), 1.5f))
            using (var font = new Font("Microsoft JhengHei UI", 10.5f, FontStyle.Bold))
            {
                g.FillRectangle(bg, tipRect);
                g.DrawRectangle(border, tipRect);
                TextRenderer.DrawText(
                    g,
                    string.Format("請用滑鼠左鍵拖曳框選 {0} 條（從左端 0% 到右端 100%），ESC 或右鍵取消", _barLabel),
                    font,
                    tipRect,
                    Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }

            if (_isDragging)
            {
                Rectangle rect = GetNormalizedRect(_startPoint, _currentPoint);
                if (rect.Width > 0 && rect.Height > 0)
                {
                    g.DrawImage(_screenSnapshot, rect, rect, GraphicsUnit.Pixel);

                    using (var pen = new Pen(Color.Lime, 2f))
                    {
                        g.DrawRectangle(pen, rect);
                    }
                    int midX = rect.Left + rect.Width / 2;
                    using (var midPen = new Pen(Color.Gold, 1f) { DashStyle = DashStyle.Dash })
                    {
                        g.DrawLine(midPen, midX, rect.Top, midX, rect.Bottom);
                    }

                    string info = string.Format(
                        "X:{0} Y:{1}  寬:{2} 高:{3}",
                        rect.X + _virtualBounds.Left,
                        rect.Y + _virtualBounds.Top,
                        rect.Width,
                        rect.Height);

                    using (var font = new Font("Consolas", 9.5f, FontStyle.Bold))
                    using (var bg = new SolidBrush(Color.FromArgb(220, 0, 0, 0)))
                    {
                        Size textSize = TextRenderer.MeasureText(info, font);
                        int labelX = rect.Left;
                        int labelY = rect.Top - textSize.Height - 6;
                        if (labelY < 4) labelY = rect.Bottom + 6;
                        var labelRect = new Rectangle(labelX, labelY, textSize.Width + 8, textSize.Height + 4);
                        g.FillRectangle(bg, labelRect);
                        TextRenderer.DrawText(g, info, font, labelRect, Color.Lime,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                    }
                }
            }
            else
            {
                using (var guidePen = new Pen(Color.FromArgb(140, 255, 255, 255), 1f) { DashStyle = DashStyle.Dot })
                {
                    g.DrawLine(guidePen, _currentPoint.X, 0, _currentPoint.X, Height);
                    g.DrawLine(guidePen, 0, _currentPoint.Y, Width, _currentPoint.Y);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _screenSnapshot != null)
            {
                _screenSnapshot.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    /// <summary>
    /// 全螢幕吸管取色視窗（附像素放大鏡）
    /// </summary>
    public sealed class ColorPickerForm : Form
    {
        private readonly Bitmap _screenSnapshot;
        private readonly Rectangle _virtualBounds;
        private Point _cursorPos;

        public Color SelectedColor { get; private set; }

        public ColorPickerForm()
        {
            _virtualBounds = SystemInformation.VirtualScreen;
            _screenSnapshot = new Bitmap(_virtualBounds.Width, _virtualBounds.Height, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(_screenSnapshot))
            {
                g.CopyFromScreen(_virtualBounds.Left, _virtualBounds.Top, 0, 0, _virtualBounds.Size, CopyPixelOperation.SourceCopy);
            }

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            DoubleBuffered = true;
            Cursor = Cursors.Cross;
            StartPosition = FormStartPosition.Manual;
            Bounds = _virtualBounds;
            KeyPreview = true;
            _cursorPos = new Point(Width / 2, Height / 2);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
                Close();
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            _cursorPos = e.Location;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Right)
            {
                DialogResult = DialogResult.Cancel;
                Close();
                return;
            }

            if (e.Button == MouseButtons.Left)
            {
                int px = Math.Max(0, Math.Min(_screenSnapshot.Width - 1, e.X));
                int py = Math.Max(0, Math.Min(_screenSnapshot.Height - 1, e.Y));
                SelectedColor = _screenSnapshot.GetPixel(px, py);
                DialogResult = DialogResult.OK;
                Close();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.DrawImage(_screenSnapshot, 0, 0);

            int px = Math.Max(0, Math.Min(_screenSnapshot.Width - 1, _cursorPos.X));
            int py = Math.Max(0, Math.Min(_screenSnapshot.Height - 1, _cursorPos.Y));
            Color hoverColor = _screenSnapshot.GetPixel(px, py);

            const int radius = 5;
            const int cellSize = 10;
            int magSize = (radius * 2 + 1) * cellSize;
            int boxX = _cursorPos.X + 20;
            int boxY = _cursorPos.Y + 20;
            if (boxX + magSize + 10 > Width) boxX = _cursorPos.X - magSize - 20;
            if (boxY + magSize + 44 > Height) boxY = _cursorPos.Y - magSize - 60;

            var panelRect = new Rectangle(boxX - 4, boxY - 4, magSize + 8, magSize + 38);
            using (var bg = new SolidBrush(Color.FromArgb(235, 22, 26, 36)))
            using (var border = new Pen(Color.White, 1.5f))
            {
                g.FillRectangle(bg, panelRect);
                g.DrawRectangle(border, panelRect);
            }

            for (int dy = -radius; dy <= radius; dy++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    int sx = Math.Max(0, Math.Min(_screenSnapshot.Width - 1, px + dx));
                    int sy = Math.Max(0, Math.Min(_screenSnapshot.Height - 1, py + dy));
                    Color c = _screenSnapshot.GetPixel(sx, sy);
                    using (var b = new SolidBrush(c))
                    {
                        g.FillRectangle(b, boxX + (dx + radius) * cellSize, boxY + (dy + radius) * cellSize, cellSize, cellSize);
                    }
                }
            }

            using (var centerPen = new Pen(Color.Red, 2f))
            {
                g.DrawRectangle(centerPen, boxX + radius * cellSize, boxY + radius * cellSize, cellSize, cellSize);
            }

            var swatchRect = new Rectangle(boxX, boxY + magSize + 6, 22, 22);
            using (var b = new SolidBrush(hoverColor))
            {
                g.FillRectangle(b, swatchRect);
                g.DrawRectangle(Pens.White, swatchRect);
            }

            string hex = string.Format("RGB({0},{1},{2})", hoverColor.R, hoverColor.G, hoverColor.B);
            using (var font = new Font("Consolas", 8.5f, FontStyle.Bold))
            {
                TextRenderer.DrawText(
                    g,
                    hex,
                    font,
                    new Rectangle(boxX + 26, boxY + magSize + 6, magSize - 24, 22),
                    Color.White,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _screenSnapshot != null)
            {
                _screenSnapshot.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
