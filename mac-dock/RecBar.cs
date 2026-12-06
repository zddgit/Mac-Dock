// The menu bar's recording indicator: pause / resume, and a red pill with the elapsed time that stops.

using System.Drawing;
using System.Drawing.Drawing2D;

namespace MacDock
{
    sealed partial class TopBar
    {
        void DrawRecordingItem(Graphics g, ref float right)
        {
            string time = ScreenCapture.RecClock;
            bool held = ScreenCapture.RecPaused;
            float w = g.MeasureString(time, badgeFont).Width + 45;
            right -= w;
            var pill = new RectangleF(right, 8, w, 28);
            using (GraphicsPath p = Layered.RoundedRect(pill, 14f))
            using (var fill = new SolidBrush(held ? Color.FromArgb(255, 196, 140, 0) : Color.FromArgb(255, 255, 59, 48)))
                g.FillPath(fill, p);
            g.FillRectangle(Brushes.White, right + 12, 16, 10, 10);
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap })
                g.DrawStringAA(time, badgeFont, Brushes.White, new RectangleF(right + 24, pill.Y, w - 27, pill.Height), sf);
            AddHit("screenrecord", right - 4, w + 9, () => { ClosePanel(); ScreenCapture.StopRecording(); Redraw(); });
            right -= 33;
            if (held)
                using (var b = new SolidBrush(Color.White))
                    g.FillPolygon(b, new[] { new PointF(right + 6, 13.5f), new PointF(right + 21, 22), new PointF(right + 6, 30.5f) });
            else { g.FillRectangle(Brushes.White, right + 6, 13.5f, 4.5f, 16.5f); g.FillRectangle(Brushes.White, right + 15, 13.5f, 4.5f, 16.5f); }
            AddHit("screenpause", right - 4, 33, () => { ScreenCapture.PauseRecording(); Redraw(); });
            right -= 12;
        }
    }
}
