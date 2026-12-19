using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace MpAutoEnd
{
    public sealed class MpAnalysisResult : IDisposable
    {
        public double Percent { get; set; }
        public int MatchedColumns { get; set; }
        public int TotalColumns { get; set; }
        public int RightmostFilledX { get; set; }
        public Bitmap RawCapture { get; set; }
        public Bitmap OverlayPreview { get; set; }

        public void Dispose()
        {
            if (RawCapture != null)
            {
                RawCapture.Dispose();
                RawCapture = null;
            }
            if (OverlayPreview != null)
            {
                OverlayPreview.Dispose();
                OverlayPreview = null;
            }
        }
    }

    public static class MpDetector
    {
        /// <summary>
        /// 擷取螢幕指定矩形區域
        /// </summary>
        public static Bitmap CaptureRegion(Rectangle region)
        {
            if (region.Width <= 0 || region.Height <= 0)
                throw new ArgumentException("擷取區域尺寸無效。");

            var bmp = new Bitmap(region.Width, region.Height, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.CopyFromScreen(region.Left, region.Top, 0, 0, region.Size, CopyPixelOperation.SourceCopy);
            }
            return bmp;
        }

        /// <summary>
        /// 從框選好的 MP 條擷圖中自動取樣最具代表性的 MP 顏色（取左半段垂直中線附近顏色中位數）
        /// </summary>
        public static Color AutoSampleBarColor(Bitmap barImage)
        {
            if (barImage == null || barImage.Width == 0 || barImage.Height == 0)
                return Color.FromArgb(15, 120, 230);

            int startX = Math.Max(0, (int)(barImage.Width * 0.05));
            int endX = Math.Max(startX + 1, (int)(barImage.Width * 0.30));
            if (endX > barImage.Width) endX = barImage.Width;

            int startY = Math.Max(0, (int)(barImage.Height * 0.25));
            int endY = Math.Max(startY + 1, (int)(barImage.Height * 0.75));
            if (endY > barImage.Height) endY = barImage.Height;

            int count = (endX - startX) * (endY - startY);
            byte[] rs = new byte[count];
            byte[] gs = new byte[count];
            byte[] bs = new byte[count];
            int idx = 0;

            for (int y = startY; y < endY; y++)
            {
                for (int x = startX; x < endX; x++)
                {
                    Color c = barImage.GetPixel(x, y);
                    rs[idx] = c.R;
                    gs[idx] = c.G;
                    bs[idx] = c.B;
                    idx++;
                }
            }

            Array.Sort(rs);
            Array.Sort(gs);
            Array.Sort(bs);

            int mid = count / 2;
            return Color.FromArgb(rs[mid], gs[mid], bs[mid]);
        }

        /// <summary>
        /// 分析 MP 條圖片並計算剩餘百分比
        /// </summary>
        public static MpAnalysisResult AnalyzeBitmap(
            Bitmap source,
            Color targetColor,
            int tolerance,
            DetectionMode mode,
            double thresholdPercent,
            bool buildPreview)
        {
            int width = source.Width;
            int height = source.Height;

            if (width <= 0 || height <= 0)
            {
                return new MpAnalysisResult { Percent = 0, TotalColumns = 0 };
            }

            // 鎖定位元組資料進行高速掃描
            Bitmap workBmp = source.PixelFormat == PixelFormat.Format32bppArgb
                ? source
                : source.Clone(new Rectangle(0, 0, width, height), PixelFormat.Format32bppArgb);

            bool ownsWorkBmp = !ReferenceEquals(workBmp, source);
            bool[] columnMatched = new bool[width];
            byte[] matchMask = buildPreview ? new byte[width * height] : null;

            double tolSq = (double)tolerance * tolerance;
            int tr = targetColor.R;
            int tg = targetColor.G;
            int tb = targetColor.B;

            // 只取垂直中間 70%（避開上下邊框線），高度很小時取全部
            int yMin = height >= 5 ? (int)Math.Floor(height * 0.15) : 0;
            int yMax = height >= 5 ? (int)Math.Ceiling(height * 0.85) : height;
            if (yMax <= yMin) { yMin = 0; yMax = height; }
            int effectiveHeight = yMax - yMin;

            // 單一欄位只要有 >= 25% 像素符合顏色即認定該欄有填色（容許文字遮擋或高光反光）
            int minPixelsPerColumn = Math.Max(1, (int)Math.Ceiling(effectiveHeight * 0.25));

            BitmapData data = workBmp.LockBits(
                new Rectangle(0, 0, width, height),
                ImageLockMode.ReadOnly,
                PixelFormat.Format32bppArgb);

            try
            {
                int stride = data.Stride;
                byte[] buffer = new byte[stride * height];
                Marshal.Copy(data.Scan0, buffer, 0, buffer.Length);

                for (int x = 0; x < width; x++)
                {
                    int hitCount = 0;
                    for (int y = yMin; y < yMax; y++)
                    {
                        int offset = y * stride + x * 4;
                        int b = buffer[offset];
                        int g = buffer[offset + 1];
                        int r = buffer[offset + 2];

                        int dr = r - tr;
                        int dg = g - tg;
                        int db = b - tb;
                        double distSq = (double)(dr * dr + dg * dg + db * db);

                        if (distSq <= tolSq)
                        {
                            hitCount++;
                            if (matchMask != null)
                            {
                                matchMask[y * width + x] = 1;
                            }
                        }
                    }

                    if (hitCount >= minPixelsPerColumn)
                    {
                        columnMatched[x] = true;
                    }
                }
            }
            finally
            {
                workBmp.UnlockBits(data);
                if (ownsWorkBmp) workBmp.Dispose();
            }

            int matchedCols = 0;
            for (int x = 0; x < width; x++)
            {
                if (columnMatched[x]) matchedCols++;
            }

            // 抗雜訊找最右側填色位置：需要局部視窗內至少有 2 欄符合（或寬度極小時 1 欄）
            int rightmost = -1;
            int minRun = width >= 20 ? 2 : 1;
            int consecutive = 0;
            for (int x = width - 1; x >= 0; x--)
            {
                if (columnMatched[x])
                {
                    consecutive++;
                    if (consecutive >= minRun)
                    {
                        rightmost = x + consecutive - 1;
                        break;
                    }
                }
                else
                {
                    consecutive = 0;
                }
            }

            double percent;
            if (mode == DetectionMode.RightmostFill)
            {
                if (rightmost < 0)
                {
                    percent = 0.0;
                }
                else
                {
                    percent = ((rightmost + 1) * 100.0) / width;
                }
            }
            else
            {
                percent = (matchedCols * 100.0) / width;
            }

            if (percent < 0.0) percent = 0.0;
            if (percent > 100.0) percent = 100.0;

            Bitmap preview = null;
            if (buildPreview)
            {
                preview = BuildPreviewBitmap(source, matchMask, columnMatched, rightmost, thresholdPercent, percent);
            }

            return new MpAnalysisResult
            {
                Percent = percent,
                MatchedColumns = matchedCols,
                TotalColumns = width,
                RightmostFilledX = rightmost,
                OverlayPreview = preview
            };
        }

        private static Bitmap BuildPreviewBitmap(
            Bitmap source,
            byte[] matchMask,
            bool[] columnMatched,
            int rightmost,
            double thresholdPercent,
            double detectedPercent)
        {
            int w = source.Width;
            int h = source.Height;
            var preview = new Bitmap(w, h, PixelFormat.Format32bppArgb);

            using (Graphics g = Graphics.FromImage(preview))
            {
                g.DrawImage(source, 0, 0, w, h);

                // 在頂部畫 2px 辨識結果條（亮綠色代表辨識為 MP 顏色）
                using (var matchPen = new Pen(Color.FromArgb(220, 0, 255, 128), 1))
                {
                    int indicatorH = Math.Min(3, Math.Max(1, h / 5));
                    for (int x = 0; x < w; x++)
                    {
                        if (columnMatched[x])
                        {
                            g.DrawLine(matchPen, x, 0, x, indicatorH - 1);
                        }
                    }
                }

                // 繪製閾值參考線（例如 50% 處畫黃色/紅色垂直線）
                int thresholdX = (int)Math.Round((thresholdPercent / 100.0) * (w - 1));
                thresholdX = Math.Max(0, Math.Min(w - 1, thresholdX));
                Color lineColor = detectedPercent < thresholdPercent ? Color.Red : Color.Gold;
                using (var thPen = new Pen(lineColor, 1))
                {
                    g.DrawLine(thPen, thresholdX, 0, thresholdX, h - 1);
                }

                // 繪製目前最右偵測點（白色短線）
                if (rightmost >= 0 && rightmost < w)
                {
                    using (var curPen = new Pen(Color.White, 1))
                    {
                        g.DrawLine(curPen, rightmost, 0, rightmost, h - 1);
                    }
                }
            }

            return preview;
        }
    }
}
