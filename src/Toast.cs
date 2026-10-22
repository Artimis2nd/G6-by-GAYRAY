using System;
using System.Drawing;
using System.Windows.Forms;

namespace G6Tool
{
    // Small borderless notice near the bottom of the screen ("Profile 2"); never takes focus.
    internal sealed class Toast : Form
    {
        readonly Timer timer = new Timer { Interval = 1400 };
        readonly Label label = new Label();

        public Toast()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.FromArgb(24, 28, 36);
            Padding = new Padding(2);
            label.Dock = DockStyle.Fill;
            label.ForeColor = MouseView.Accent;
            label.Font = new Font("Leelawadee UI", 13f, FontStyle.Bold);
            label.TextAlign = ContentAlignment.MiddleCenter;
            Controls.Add(label);
            timer.Tick += (s, e) => { timer.Stop(); Hide(); };
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x08000000 | 0x80; // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW
                return cp;
            }
        }

        public void Flash(string text)
        {
            label.Text = text;
            Size = new Size(Math.Max(220, TextRenderer.MeasureText(text, label.Font).Width + 60), 52);
            var wa = Screen.FromPoint(Cursor.Position).WorkingArea;
            Location = new Point(wa.Left + (wa.Width - Width) / 2, wa.Bottom - Height - 60);
            if (!Visible) Show();
            timer.Stop();
            timer.Start();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) timer.Dispose();
            base.Dispose(disposing);
        }
    }
}
