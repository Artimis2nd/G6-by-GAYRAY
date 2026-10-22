using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace G6Tool
{
    // Top view of the G6 (front at the top), drawn in code and numbered like the vendor manual.
    // Pressed buttons glow; clicking a part selects it. Parts handled inside the mouse are grey.
    internal sealed class MouseView : Control
    {
        public sealed class Part
        {
            public int Number;
            public G6Button? Button;  // null = handled inside the mouse (DPI / Fire / LED)
            public PointF[] Shape;    // polygon in design units (300 x 460)
            public RectangleF Pill;   // used instead of Shape for round side keys / wheel
            public Color Fill;
            public PointF BadgeAt;
        }

        const float DesignW = 300, DesignH = 460;
        public static readonly Color Accent = Color.FromArgb(39, 195, 255);
        static readonly Color White = Color.FromArgb(236, 239, 244);
        static readonly Color Blue = Color.FromArgb(46, 112, 205);
        static readonly Color Locked = Color.FromArgb(118, 122, 132);

        public readonly List<Part> Parts = new List<Part>
        {
            new Part { Number = 1, Button = G6Button.Left, Fill = White, BadgeAt = new PointF(108, 78),
                Shape = new[] { P(76, 30), P(132, 20), P(136, 22), P(136, 170), P(80, 176), P(72, 110) } },
            new Part { Number = 2, Button = G6Button.Right, Fill = White, BadgeAt = new PointF(196, 66),
                Shape = new[] { P(164, 22), P(168, 20), P(224, 30), P(232, 110), P(224, 176), P(164, 170) } },
            new Part { Number = 3, Button = G6Button.Middle, Fill = Color.FromArgb(222, 224, 230), BadgeAt = new PointF(150, 92),
                Pill = new RectangleF(139, 46, 22, 78) },
            new Part { Number = 7, Fill = Locked, BadgeAt = new PointF(60, 72),
                Shape = new[] { P(48, 54), P(70, 48), P(74, 96), P(50, 100) } },
            new Part { Number = 8, Button = G6Button.Desktop, Fill = Color.FromArgb(168, 172, 180), BadgeAt = new PointF(61, 122),
                Shape = new[] { P(50, 104), P(74, 100), P(76, 142), P(52, 146) } },
            new Part { Number = 9, Button = G6Button.Web, Fill = Color.FromArgb(222, 46, 54), BadgeAt = new PointF(112, 192),
                Shape = new[] { P(88, 180), P(132, 176), P(136, 194), P(130, 206), P(92, 210), P(84, 196) } },
            new Part { Number = 10, Fill = Locked, BadgeAt = new PointF(188, 192),
                Shape = new[] { P(168, 176), P(212, 180), P(216, 196), P(208, 210), P(170, 206), P(164, 194) } },
            new Part { Number = 6, Fill = Locked, BadgeAt = new PointF(150, 228),
                Shape = new[] { P(140, 212), P(160, 212), P(160, 244), P(140, 244) } },
            new Part { Number = 4, Button = G6Button.Forward, Fill = Color.FromArgb(242, 242, 246), BadgeAt = new PointF(31, 232),
                Pill = new RectangleF(22, 208, 18, 46) },
            new Part { Number = 5, Button = G6Button.Back, Fill = Color.FromArgb(242, 242, 246), BadgeAt = new PointF(31, 282),
                Pill = new RectangleF(22, 258, 18, 46) },
        };

        static PointF P(float x, float y) { return new PointF(x, y); }

        readonly Dictionary<G6Button, DateTime> lit = new Dictionary<G6Button, DateTime>();
        readonly HashSet<G6Button> down = new HashSet<G6Button>();
        readonly Timer fade = new Timer { Interval = 60 };
        public G6Button? Selected;
        public event Action<G6Button> PartClicked;

        public MouseView()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            fade.Tick += (s, e) => { Invalidate(); if (down.Count == 0 && !AnyLit()) fade.Stop(); };
        }

        public void Press(G6Button b, bool isDown)
        {
            if (isDown) down.Add(b); else down.Remove(b);
            lit[b] = DateTime.Now;
            fade.Start();
            Invalidate();
        }

        bool AnyLit()
        {
            foreach (var t in lit.Values) if ((DateTime.Now - t).TotalMilliseconds < 500) return true;
            return false;
        }

        float Glow(G6Button b)
        {
            if (down.Contains(b)) return 1f;
            DateTime t;
            if (!lit.TryGetValue(b, out t)) return 0f;
            double ms = (DateTime.Now - t).TotalMilliseconds;
            return ms >= 500 ? 0f : (float)(1 - ms / 500);
        }

        Matrix Transform()
        {
            float s = Math.Min(Width / DesignW, Height / DesignH) * 0.94f;
            var m = new Matrix();
            m.Translate((Width - DesignW * s) / 2, (Height - DesignH * s) / 2);
            m.Scale(s, s);
            return m;
        }

        static GraphicsPath BodyPath()
        {
            var p = new GraphicsPath();
            p.AddClosedCurve(new[]
            {
                P(150, 14), P(226, 22), P(246, 110), P(262, 240), P(256, 360), P(226, 430),
                P(150, 452), P(74, 430), P(44, 360), P(36, 240), P(48, 110), P(74, 22)
            }, 0.4f);
            return p;
        }

        static GraphicsPath PartPath(Part part)
        {
            var p = new GraphicsPath();
            if (part.Shape != null)
            {
                p.AddPolygon(part.Shape);
                return p;
            }
            RectangleF r = part.Pill;
            float d = Math.Min(r.Width, r.Height);
            p.AddArc(r.Left, r.Top, d, d, 180, 180);
            p.AddArc(r.Left, r.Bottom - d, d, d, 0, 180);
            p.CloseFigure();
            return p;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            using (var m = Transform()) g.Transform = m;

            using (var body = BodyPath())
            {
                using (var shadow = new SolidBrush(Color.FromArgb(70, 0, 0, 0)))
                {
                    g.TranslateTransform(6, 8);
                    g.FillPath(shadow, body);
                    g.TranslateTransform(-6, -8);
                }
                using (var br = new LinearGradientBrush(new RectangleF(0, 0, DesignW, DesignH), Color.White, Color.FromArgb(206, 211, 222), 90f))
                    g.FillPath(br, body);
                g.SetClip(body);
                using (var blue = new SolidBrush(Blue))
                {
                    // blue side shells and the thumb rest
                    g.FillPolygon(blue, new[] { P(30, 150), P(56, 150), P(64, 330), P(96, 440), P(30, 440) });
                    g.FillPolygon(blue, new[] { P(270, 120), P(240, 120), P(234, 330), P(204, 440), P(270, 440) });
                }
                g.ResetClip();
                using (var pen = new Pen(Color.FromArgb(120, 130, 145), 1.6f)) g.DrawPath(pen, body);
            }

            Decorations(g);
            foreach (var part in Parts) DrawPart(g, part);
        }

        static void Decorations(Graphics g)
        {
            using (var dark = new SolidBrush(Color.FromArgb(40, 44, 52)))
            using (var pen = new Pen(Color.FromArgb(40, 44, 52), 3f))
            {
                // vents left of the DPI switch
                for (int i = 0; i < 4; i++) g.FillRectangle(dark, 96, 222 + i * 9, 26, 4);
                // chevrons
                g.DrawLines(pen, new[] { P(138, 256), P(150, 266), P(162, 256) });
                g.DrawLines(pen, new[] { P(138, 266), P(150, 276), P(162, 266) });
            }
            // X plate between the red keys
            using (var br = new SolidBrush(Color.FromArgb(232, 234, 238))) g.FillRectangle(br, 140, 180, 20, 22);
            using (var pen = new Pen(Color.FromArgb(120, 124, 132), 1.4f))
            {
                g.DrawRectangle(pen, 140, 180, 20, 22);
                g.DrawLine(pen, 144, 185, 156, 197);
                g.DrawLine(pen, 156, 185, 144, 197);
            }
            using (var f = new Font("Segoe UI", 40, FontStyle.Bold | FontStyle.Italic, GraphicsUnit.Pixel))
            using (var br = new SolidBrush(Color.FromArgb(46, 112, 205)))
            {
                var sf = new StringFormat { Alignment = StringAlignment.Center };
                g.DrawString("G6", f, br, 150, 300, sf);
            }
        }

        void DrawPart(Graphics g, Part part)
        {
            using (var path = PartPath(part))
            {
                bool locked = !part.Button.HasValue;
                float glow = locked ? 0f : Glow(part.Button.Value);
                using (var br = new SolidBrush(part.Fill)) g.FillPath(br, path);
                if (part.Button == G6Button.Middle)
                {
                    float up = Glow(G6Button.WheelUp), dn = Glow(G6Button.WheelDown);
                    glow = Math.Max(glow, Math.Max(up, dn));
                    using (var pen = new Pen(Color.FromArgb(160, 160, 170), 1.2f))
                        for (float y = part.Pill.Top + 8; y < part.Pill.Bottom - 6; y += 5)
                            g.DrawLine(pen, part.Pill.Left + 4, y, part.Pill.Right - 4, y);
                    if (up > 0) Arrow(g, part.Pill, true, up);
                    if (dn > 0) Arrow(g, part.Pill, false, dn);
                }
                if (locked)
                    using (var hatch = new HatchBrush(HatchStyle.WideUpwardDiagonal, Color.FromArgb(80, 0, 0, 0), Color.Transparent))
                        g.FillPath(hatch, path);
                if (glow > 0)
                    using (var br = new SolidBrush(Color.FromArgb((int)(160 * glow), Accent))) g.FillPath(br, path);
                bool selected = !locked && Selected == part.Button;
                using (var pen = new Pen(selected ? Accent : Color.FromArgb(105, 110, 124), selected ? 3f : 1.2f))
                    g.DrawPath(pen, path);
            }
            Badge(g, part);
        }

        static void Arrow(Graphics g, RectangleF r, bool up, float a)
        {
            float cx = r.Left + r.Width / 2, y = up ? r.Top - 6 : r.Bottom + 6, d = up ? -10 : 10;
            using (var br = new SolidBrush(Color.FromArgb((int)(255 * a), Accent)))
                g.FillPolygon(br, new[] { P(cx - 8, y), P(cx + 8, y), P(cx, y + d) });
        }

        static void Badge(Graphics g, Part part)
        {
            PointF c = part.BadgeAt;
            const float rad = 10;
            bool locked = !part.Button.HasValue;
            // hexagon badge like the manual
            var hex = new PointF[6];
            for (int i = 0; i < 6; i++)
            {
                double ang = Math.PI / 3 * i;
                hex[i] = P(c.X + rad * (float)Math.Cos(ang), c.Y + rad * (float)Math.Sin(ang));
            }
            using (var br = new SolidBrush(locked ? Color.FromArgb(92, 96, 106) : Color.FromArgb(22, 26, 34))) g.FillPolygon(br, hex);
            using (var pen = new Pen(locked ? Color.FromArgb(170, 170, 178) : Accent, 1.4f)) g.DrawPolygon(pen, hex);
            using (var f = new Font("Segoe UI", 11, FontStyle.Bold, GraphicsUnit.Pixel))
            {
                var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                g.DrawString(part.Number.ToString(), f, Brushes.White, c, sf);
            }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            using (var m = Transform())
            {
                m.Invert();
                var pts = new[] { new PointF(e.X, e.Y) };
                m.TransformPoints(pts);
                // topmost part first (drawn last)
                for (int i = Parts.Count - 1; i >= 0; i--)
                {
                    var part = Parts[i];
                    using (var path = PartPath(part))
                        if (part.Button.HasValue && path.IsVisible(pts[0]))
                        {
                            Selected = part.Button;
                            Invalidate();
                            var h = PartClicked;
                            if (h != null) h(part.Button.Value);
                            return;
                        }
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) fade.Dispose();
            base.Dispose(disposing);
        }
    }
}
