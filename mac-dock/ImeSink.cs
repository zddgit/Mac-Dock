// A one-pixel, borderless TextBox used only as a real IME/text target for MacDock's hand-drawn
// fields. A bare WinForms form gets no IME context at all (ImmGetContext returns 0 even with
// ImeMode.On), so Chinese input can never reach it; a real TextBox does get one. The TextBox owns
// the composition and candidate window; the visible field is still drawn by the app. Committed
// characters and editing keys are forwarded, so the TextBox never keeps text.
using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace MacDock
{
    sealed class ImeSink : TextBox
    {
        public Action<string> Committed;
        public Func<Keys, bool> KeyPressed;

        [DllImport("imm32.dll", CharSet = CharSet.Unicode)] static extern int ImmGetCompositionStringW(IntPtr himc, int index, byte[] buf, int len);
        [DllImport("imm32.dll")] static extern IntPtr ImmGetContext(IntPtr hwnd);
        [DllImport("imm32.dll")] static extern bool ImmReleaseContext(IntPtr hwnd, IntPtr himc);

        string lastResult; int lastResultAt;

        public ImeSink()
        {
            BorderStyle = BorderStyle.None;
            Multiline = false;
            TabStop = false;
            ShortcutsEnabled = false;
            ImeMode = ImeMode.On;
            AutoSize = false;
            Width = 1;
            Height = 1;
            BackColor = Color.Black;
            ForeColor = Color.Black;
        }

        public void SetInk(Color c) { BackColor = c; ForeColor = c; }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Program.Log("IME sink ready mode=" + ImeMode + " hwnd=" + Handle.ToString("X"));
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x010D || m.Msg == 0x010E || m.Msg == 0x010F || m.Msg == 0x0286)
                Program.Log("IME sink msg " + m.Msg.ToString("X4") + " wp=" + m.WParam.ToInt64().ToString("X") + " lp=" + m.LParam.ToInt64().ToString("X"));
            if (m.Msg == 0x010F && (m.LParam.ToInt64() & 0x0800) != 0) // WM_IME_COMPOSITION with GCS_RESULTSTR
            {
                string text = Result();
                if (text.Length > 0)
                {
                    lastResult = text; lastResultAt = Environment.TickCount;
                    Program.Log("IME sink result [" + text + "]");
                    if (Committed != null) Committed(text);
                }
                m.Result = IntPtr.Zero;
                return;
            }
            if (m.Msg == 0x0102) // WM_CHAR
            {
                char c = (char)(m.WParam.ToInt64() & 0xFFFF);
                if (c >= ' ' && Committed != null) Committed(c.ToString());
                m.Result = IntPtr.Zero;
                return;
            }
            if (m.Msg == 0x0286) // WM_IME_CHAR
            {
                char c = (char)(m.WParam.ToInt64() & 0xFFFF);
                if (c != 0 && !FromResult(c) && Committed != null) { Program.Log("IME sink commit U+" + ((int)c).ToString("X")); Committed(c.ToString()); }
                m.Result = IntPtr.Zero;
                return;
            }
            if (m.Msg == 0x0302) // WM_PASTE
            {
                if (Committed != null && Clipboard.ContainsText()) Committed(Clipboard.GetText());
                m.Result = IntPtr.Zero;
                return;
            }
            if (m.Msg == 0x0100 || m.Msg == 0x0104) // WM_KEYDOWN / WM_SYSKEYDOWN
            {
                Keys k = (Keys)(m.WParam.ToInt64() & 0xFFFF);
                if (KeyPressed != null && KeyPressed(k)) { m.Result = IntPtr.Zero; return; }
            }
            base.WndProc(ref m);
        }

        // Some drivers send both GCS_RESULTSTR and WM_IME_CHAR for one commit; drop the duplicates.
        bool FromResult(char c)
        {
            if (lastResult == null || unchecked(Environment.TickCount - lastResultAt) > 800) { lastResult = null; return false; }
            int i = lastResult.IndexOf(c);
            if (i < 0) { lastResult = null; return false; }
            lastResult = lastResult.Remove(i, 1);
            if (lastResult.Length == 0) lastResult = null;
            return true;
        }

        string Result()
        {
            IntPtr himc = ImmGetContext(Handle);
            if (himc == IntPtr.Zero) return "";
            try
            {
                int n = ImmGetCompositionStringW(himc, 0x0800, null, 0);
                if (n <= 0) return "";
                byte[] buf = new byte[n];
                int got = ImmGetCompositionStringW(himc, 0x0800, buf, n);
                return got > 0 ? Encoding.Unicode.GetString(buf, 0, got) : "";
            }
            finally { ImmReleaseContext(Handle, himc); }
        }
    }
}