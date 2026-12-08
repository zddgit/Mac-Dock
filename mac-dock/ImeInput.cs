// IME input for MacDock's hand-drawn text fields. A WinForms form with no TextBox does not turn the
// IME's committed characters into OnKeyPress; the form has to read WM_IME_COMPOSITION/WM_IME_CHAR
// and feed the text to the field it paints itself. This is the bridge used by Launchpad search and
// the Notes editor. It also keeps the candidate window beside the custom caret instead of at 0,0.
using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace MacDock
{
    static class ImeInput
    {
        const int WM_IME_STARTCOMPOSITION = 0x010D;
        const int WM_IME_COMPOSITION = 0x010F;
        const int WM_IME_CHAR = 0x0286;
        const int GCS_COMPSTR = 0x0008, GCS_RESULTSTR = 0x0800;
        const int CFS_POINT = 0x0002, CFS_CANDIDATEPOS = 0x0040;

        [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] struct COMPOSITIONFORM { public int dwStyle; public POINT ptCurrentPos; public RECT rcArea; }
        [StructLayout(LayoutKind.Sequential)] struct CANDIDATEFORM { public int dwIndex, dwStyle; public POINT ptCurrentPos; public RECT rcArea; }

        [DllImport("imm32.dll")] static extern IntPtr ImmGetContext(IntPtr hWnd);
        [DllImport("imm32.dll")] static extern bool ImmReleaseContext(IntPtr hWnd, IntPtr hIMC);
        [DllImport("imm32.dll", CharSet = CharSet.Unicode)] static extern int ImmGetCompositionStringW(IntPtr hIMC, int dwIndex, byte[] lpBuf, int dwBufLen);
        [DllImport("imm32.dll")] static extern bool ImmSetCompositionWindow(IntPtr hIMC, ref COMPOSITIONFORM lpCompForm);
        [DllImport("imm32.dll")] static extern bool ImmSetCandidateWindow(IntPtr hIMC, ref CANDIDATEFORM lpCandidate);

        static string lastResult;
        static int lastResultAt;

        // Returns true when the message was consumed. Otherwise the form's normal WndProc must run
        // so Windows can draw the IME's own composition/candidate windows.
        public static bool Handle(Form form, ref Message m, Action<string> type, Func<Point> caret)
        {
            if (m.Msg == WM_IME_STARTCOMPOSITION || m.Msg == 0x010E || m.Msg == WM_IME_COMPOSITION || m.Msg == WM_IME_CHAR)
                Program.Log("IME form msg " + m.Msg.ToString("X4") + " hwnd=" + m.HWnd.ToString("X") + " wp=" + m.WParam.ToInt64().ToString("X") + " lp=" + m.LParam.ToInt64().ToString("X"));
            if (m.Msg == WM_IME_STARTCOMPOSITION)
            {
                lastResult = null;
                Place(form.Handle, caret);
                return false;
            }
            if (m.Msg == WM_IME_COMPOSITION)
            {
                int flags = unchecked((int)m.LParam.ToInt64());
                if ((flags & GCS_RESULTSTR) != 0)
                {
                    string text = Result(form.Handle);
                    if (text.Length > 0)
                    {
                        lastResult = text;
                        lastResultAt = Environment.TickCount;
                        type(text);
                        m.Result = IntPtr.Zero;
                        return true;
                    }
                }
                if ((flags & GCS_COMPSTR) != 0) Place(form.Handle, caret);
                return false;
            }
            if (m.Msg == WM_IME_CHAR)
            {
                char c = (char)(m.WParam.ToInt64() & 0xFFFF);
                if (c != 0 && !ConsumeResult(c)) type(c.ToString());
                m.Result = IntPtr.Zero;
                return true;
            }
            return false;
        }

        // Some drivers send both GCS_RESULTSTR and WM_IME_CHAR for the same commit. Drop the
        // WM_IME_CHAR copies that belong to the result string we already appended.
        static bool ConsumeResult(char c)
        {
            if (lastResult == null || unchecked(Environment.TickCount - lastResultAt) > 800) { lastResult = null; return false; }
            int i = lastResult.IndexOf(c);
            if (i < 0) { lastResult = null; return false; }
            lastResult = lastResult.Remove(i, 1);
            if (lastResult.Length == 0) lastResult = null;
            return true;
        }

        static string Result(IntPtr hwnd)
        {
            IntPtr himc = ImmGetContext(hwnd);
            if (himc == IntPtr.Zero) return "";
            try
            {
                int n = ImmGetCompositionStringW(himc, GCS_RESULTSTR, null, 0);
                if (n <= 0) return "";
                byte[] buf = new byte[n];
                int got = ImmGetCompositionStringW(himc, GCS_RESULTSTR, buf, n);
                return got > 0 ? Encoding.Unicode.GetString(buf, 0, got) : "";
            }
            finally { ImmReleaseContext(hwnd, himc); }
        }

        static void Place(IntPtr hwnd, Func<Point> caret)
        {
            IntPtr himc = ImmGetContext(hwnd);
            if (himc == IntPtr.Zero) return;
            try
            {
                Point p = caret == null ? Point.Empty : caret();
                COMPOSITIONFORM cf = new COMPOSITIONFORM { dwStyle = CFS_POINT, ptCurrentPos = new POINT { X = p.X, Y = p.Y } };
                ImmSetCompositionWindow(himc, ref cf);
                CANDIDATEFORM cd = new CANDIDATEFORM { dwIndex = 0, dwStyle = CFS_CANDIDATEPOS, ptCurrentPos = new POINT { X = p.X, Y = p.Y + 24 } };
                ImmSetCandidateWindow(himc, ref cd);
            }
            finally { ImmReleaseContext(hwnd, himc); }
        }
    }
}