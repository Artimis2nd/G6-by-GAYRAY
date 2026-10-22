using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;

namespace G6Tool
{
    // "copy this profile to…": tick the target profiles; returns null when cancelled
    internal static class CopyDialog
    {
        public static List<int> Pick(IWin32Window owner, int from)
        {
            var text = Color.FromArgb(228, 232, 240);
            using (var f = new Form
            {
                Text = L.T("คัดลอก Profile ", "Copy profile ") + (from + 1), ClientSize = new Size(340, 120 + AppConfig.ProfileCount * 28),
                FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false,
                StartPosition = FormStartPosition.CenterParent, BackColor = Color.FromArgb(30, 33, 40), ForeColor = text,
                Font = new Font("Leelawadee UI", 10f)
            })
            {
                f.Controls.Add(new Label { Text = L.T("คัดลอกการตั้งปุ่มทั้งหมดไปทับ:", "Copy all button settings over:"), AutoSize = true, Location = new Point(14, 12) });
                var boxes = new List<CheckBox>();
                for (int i = 0; i < AppConfig.ProfileCount; i++)
                {
                    if (i == from) continue;
                    var cb = new CheckBox { Text = "Profile " + (i + 1), Tag = i, AutoSize = true, Location = new Point(24, 40 + boxes.Count * 28) };
                    boxes.Add(cb);
                    f.Controls.Add(cb);
                }
                int y = 52 + boxes.Count * 28;
                var ok = Button(L.T("คัดลอก", "Copy"), new Point(130, y));
                var cancel = Button(L.T("ยกเลิก", "Cancel"), new Point(234, y));
                ok.DialogResult = DialogResult.OK;
                cancel.DialogResult = DialogResult.Cancel;
                f.AcceptButton = ok;
                f.CancelButton = cancel;
                f.Controls.Add(ok);
                f.Controls.Add(cancel);
                if (f.ShowDialog(owner) != DialogResult.OK) return null;
                var result = new List<int>();
                foreach (var cb in boxes) if (cb.Checked) result.Add((int)cb.Tag);
                return result;
            }
        }

        internal static Button Button(string label, Point at)
        {
            var b = new Button { Text = label, Location = at, Size = new Size(94, 30), FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(44, 48, 58), ForeColor = Color.FromArgb(228, 232, 240) };
            b.FlatAppearance.BorderColor = Color.FromArgb(70, 76, 90);
            return b;
        }
    }

    // About / credits: the GAYRAY picture, name and version
    internal static class AboutDialog
    {
        public static void Show(IWin32Window owner)
        {
            var text = Color.FromArgb(228, 232, 240);
            var muted = Color.FromArgb(140, 148, 162);
            using (var f = new Form
            {
                Text = L.T("เกี่ยวกับ ", "About ") + L.AppName, ClientSize = new Size(380, 500),
                FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = owner == null,
                StartPosition = owner == null ? FormStartPosition.CenterScreen : FormStartPosition.CenterParent,
                BackColor = Color.FromArgb(30, 33, 40), ForeColor = text, Font = new Font("Leelawadee UI", 10f), Icon = AppIcon.Make()
            })
            {
                var pic = new PictureBox { Image = AppIcon.Avatar(), SizeMode = PictureBoxSizeMode.Zoom, Size = new Size(300, 300), Location = new Point(40, 20) };
                var name = new Label
                {
                    Text = L.AppName, Font = new Font("Segoe UI", 18f, FontStyle.Bold), AutoSize = false,
                    TextAlign = ContentAlignment.MiddleCenter, Bounds = new Rectangle(0, 330, 380, 40)
                };
                var by = new Label
                {
                    Text = L.T("โปรแกรมตั้งปุ่มเมาส์ ATTACK SHARK G6 แบบพกพา\nสร้างโดย GAYRAY", "Portable button tool for the ATTACK SHARK G6 mouse\nMade by GAYRAY"),
                    AutoSize = false, TextAlign = ContentAlignment.MiddleCenter, Bounds = new Rectangle(0, 372, 380, 48)
                };
                var ver = new Label
                {
                    Text = L.T("เวอร์ชัน ", "Version ") + typeof(AboutDialog).Assembly.GetName().Version.ToString(3),
                    ForeColor = muted, AutoSize = false, TextAlign = ContentAlignment.MiddleCenter, Bounds = new Rectangle(0, 420, 380, 24)
                };
                var ok = CopyDialog.Button(L.T("ปิด", "Close"), new Point(143, 452));
                ok.DialogResult = DialogResult.OK;
                f.AcceptButton = ok;
                f.CancelButton = ok;
                f.Controls.AddRange(new Control[] { pic, name, by, ver, ok });
                f.ShowDialog(owner);
                pic.Image.Dispose();
            }
        }
    }

    // pick a program for profile 5: one with an open window, or an .exe file; returns its file name or null
    internal static class ProgramPicker
    {
        public static string Pick(IWin32Window owner)
        {
            var text = Color.FromArgb(228, 232, 240);
            var field = Color.FromArgb(21, 23, 28);
            using (var f = new Form
            {
                Text = L.T("เพิ่มโปรแกรมใน Profile 5", "Add a program to profile 5"), ClientSize = new Size(560, 420),
                FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false,
                StartPosition = FormStartPosition.CenterParent, BackColor = Color.FromArgb(30, 33, 40), ForeColor = text,
                Font = new Font("Leelawadee UI", 10f)
            })
            {
                f.Controls.Add(new Label { Text = L.T("เลือกจากโปรแกรมที่เปิดอยู่ (ผูกด้วยชื่อไฟล์ .exe):", "Pick an open program (matched by its .exe name):"), AutoSize = true, Location = new Point(14, 12) });
                var list = new ListBox
                {
                    Location = new Point(14, 40), Size = new Size(532, 306), BackColor = field, ForeColor = text,
                    BorderStyle = BorderStyle.FixedSingle, IntegralHeight = false
                };
                foreach (var item in OpenPrograms()) list.Items.Add(item);
                string picked = null;
                var browse = CopyDialog.Button(L.T("เลือกไฟล์ .exe…", "Choose .exe file…"), new Point(14, 368));
                browse.Width = 140;
                var ok = CopyDialog.Button(L.T("เพิ่ม", "Add"), new Point(348, 368));
                var cancel = CopyDialog.Button(L.T("ยกเลิก", "Cancel"), new Point(452, 368));
                cancel.DialogResult = DialogResult.Cancel;
                f.CancelButton = cancel;
                ok.Click += (s, e) =>
                {
                    var it = list.SelectedItem as ProgramItem;
                    if (it == null) return;
                    picked = it.Exe;
                    f.DialogResult = DialogResult.OK;
                };
                list.DoubleClick += (s, e) => ok.PerformClick();
                browse.Click += (s, e) =>
                {
                    using (var d = new OpenFileDialog { Title = L.T("เลือกไฟล์โปรแกรม", "Choose a program file"), Filter = L.T("โปรแกรม (*.exe)|*.exe", "Programs (*.exe)|*.exe") })
                        if (d.ShowDialog(f) == DialogResult.OK)
                        {
                            picked = System.IO.Path.GetFileName(d.FileName);
                            f.DialogResult = DialogResult.OK;
                        }
                };
                f.AcceptButton = ok;
                f.Controls.AddRange(new Control[] { list, browse, ok, cancel });
                return f.ShowDialog(owner) == DialogResult.OK ? picked : null;
            }
        }

        sealed class ProgramItem
        {
            public string Exe, Title;
            public override string ToString() { return Exe + "  —  " + Title; }
        }

        // one entry per exe that has a visible titled window, ours excluded
        static List<ProgramItem> OpenPrograms()
        {
            var result = new List<ProgramItem>();
            int self = System.Diagnostics.Process.GetCurrentProcess().Id;
            foreach (var p in System.Diagnostics.Process.GetProcesses())
            {
                try
                {
                    if (p.Id == self || p.MainWindowHandle == IntPtr.Zero || string.IsNullOrWhiteSpace(p.MainWindowTitle)) continue;
                    string exe = ForegroundApp.ExeName((uint)p.Id);
                    if (exe == null || result.Any(r => string.Equals(r.Exe, exe, StringComparison.OrdinalIgnoreCase))) continue;
                    result.Add(new ProgramItem { Exe = exe, Title = p.MainWindowTitle });
                }
                catch { }
                finally { p.Dispose(); }
            }
            return result.OrderBy(r => r.Exe, StringComparer.OrdinalIgnoreCase).ToList();
        }
    }

    // macro editor: play mode + list of steps; returns the edited copy, or null when cancelled
    internal static class MacroDialog
    {
        public static ButtonAction Edit(IWin32Window owner, string buttonName, bool canHold, ButtonAction source)
        {
            var text = Color.FromArgb(228, 232, 240);
            var field = Color.FromArgb(21, 23, 28);
            var warn = Color.FromArgb(255, 196, 92);
            var steps = source.Steps == null ? new List<MacroStep>() : source.Steps.Select(s => new MacroStep(s.Kind, s.Value)).ToList();
            using (var f = new Form
            {
                Text = L.T("มาโคร: ", "Macro: ") + buttonName, ClientSize = new Size(620, 524),
                FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false,
                StartPosition = FormStartPosition.CenterParent, BackColor = Color.FromArgb(30, 33, 40), ForeColor = text,
                Font = new Font("Leelawadee UI", 10f)
            })
            {
                var rbOnce = new RadioButton { Text = L.T("กด 1 ครั้ง = เล่น 1 รอบ (กดซ้ำระหว่างเล่น = หยุด)", "Press once = play once (press again while playing = stop)"), AutoSize = true, Location = new Point(14, 12) };
                var rbHold = new RadioButton
                {
                    Text = L.T("กดค้าง = เล่นวนซ้ำจนกว่าจะปล่อย (กดค้างใหม่ = เริ่มจากขั้นแรก)", "Hold = repeat until released (hold again = start from step 1)") + (canHold ? "" : L.T(" · ปุ่มนี้จะเล่น 1 รอบ", " · this button plays once")),
                    AutoSize = true, Location = new Point(14, 40)
                };
                rbOnce.Checked = !source.RepeatWhileHeld;
                rbHold.Checked = source.RepeatWhileHeld;

                var list = new ListBox
                {
                    Location = new Point(14, 76), Size = new Size(470, 244), BackColor = field, ForeColor = text,
                    BorderStyle = BorderStyle.FixedSingle, IntegralHeight = false
                };
                var btnUp = CopyDialog.Button(L.T("ขึ้น", "Up"), new Point(496, 76));
                var btnDown = CopyDialog.Button(L.T("ลง", "Down"), new Point(496, 112));
                var btnDel = CopyDialog.Button(L.T("ลบ", "Delete"), new Point(496, 148));

                var cboStep = new ComboBox
                {
                    DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = field, ForeColor = text,
                    Location = new Point(14, 334), Width = 160
                };
                foreach (StepKind k in Enum.GetValues(typeof(StepKind))) cboStep.Items.Add(MacroStep.StepName(k));
                cboStep.SelectedIndex = 0;
                var txtValue = new TextBox { Location = new Point(182, 334), Width = 302, BackColor = field, ForeColor = text, BorderStyle = BorderStyle.FixedSingle };
                var btnAdd = CopyDialog.Button(L.T("เพิ่มขั้น", "Add step"), new Point(14, 370));
                var btnReplace = CopyDialog.Button(L.T("แทนขั้นที่เลือก", "Replace selected"), new Point(116, 370));
                btnReplace.Width = 130;
                var lblHint = new Label { Location = new Point(14, 408), Size = new Size(592, 66), ForeColor = warn };

                var ok = CopyDialog.Button(L.T("บันทึก", "Save"), new Point(402, 482));
                var cancel = CopyDialog.Button(L.T("ยกเลิก", "Cancel"), new Point(506, 482));
                ok.DialogResult = DialogResult.OK;
                cancel.DialogResult = DialogResult.Cancel;
                f.CancelButton = cancel;

                Action refill = () =>
                {
                    int sel = list.SelectedIndex;
                    list.BeginUpdate();
                    list.Items.Clear();
                    for (int i = 0; i < steps.Count; i++) list.Items.Add((i + 1) + ". " + steps[i]);
                    list.EndUpdate();
                    if (steps.Count > 0) list.SelectedIndex = Math.Max(0, Math.Min(sel, steps.Count - 1));
                };
                Action showKindHint = () =>
                {
                    switch ((StepKind)cboStep.SelectedIndex)
                    {
                        case StepKind.Keys: lblHint.Text = L.T("กดแล้วปล่อยทันที · พิมพ์คั่นด้วย + เช่น Ctrl+C\nชื่อคีย์: ", "Press and release at once · separate with +, e.g. Ctrl+C\nKey names: ") + KeyCombo.Names; break;
                        case StepKind.KeyDown: lblHint.Text = L.T("กดค้างไว้จนถึงขั้น \"ปล่อยคีย์\" · ถ้ามาโครหยุดกลางทาง คีย์ที่ค้างจะถูกปล่อยให้เอง\nชื่อคีย์: ", "Held until a \"Release keys\" step · if the macro stops early, held keys are released for you\nKey names: ") + KeyCombo.Names; break;
                        case StepKind.KeyUp: lblHint.Text = L.T("ปล่อยคีย์ที่กดค้างไว้ก่อนหน้า\nชื่อคีย์: ", "Release keys held by an earlier step\nKey names: ") + KeyCombo.Names; break;
                        case StepKind.Text: lblHint.Text = L.T("พิมพ์ข้อความตามนี้ (ภาษาไทยได้)", "Types this text (any language)"); break;
                        case StepKind.Wait: lblHint.Text = L.T("รอเป็นมิลลิวินาที: 1000 = 1 วินาที", "Wait in milliseconds: 1000 = 1 second"); break;
                    }
                };
                Func<MacroStep> fromInput = () =>
                {
                    var kind = (StepKind)cboStep.SelectedIndex;
                    var s = new MacroStep(kind, kind == StepKind.Text ? txtValue.Text : txtValue.Text.Trim());
                    string problem = s.Problem();
                    if (problem == null) return s;
                    lblHint.Text = problem + (kind == StepKind.Keys || kind == StepKind.KeyDown || kind == StepKind.KeyUp ? L.T("\nชื่อคีย์: ", "\nKey names: ") + KeyCombo.Names : "");
                    return null;
                };

                cboStep.SelectedIndexChanged += (s, e) => showKindHint();
                list.SelectedIndexChanged += (s, e) =>
                {
                    if (list.SelectedIndex < 0) return;
                    var st = steps[list.SelectedIndex];
                    cboStep.SelectedIndex = (int)st.Kind;
                    txtValue.Text = st.Value ?? "";
                };
                btnAdd.Click += (s, e) =>
                {
                    var st = fromInput();
                    if (st == null) return;
                    // goes after the selected step, so steps can be inserted in the middle
                    int at = list.SelectedIndex >= 0 ? list.SelectedIndex + 1 : steps.Count;
                    steps.Insert(at, st);
                    list.SelectedIndex = -1;
                    refill();
                    list.SelectedIndex = at;
                    showKindHint();
                };
                btnReplace.Click += (s, e) =>
                {
                    if (list.SelectedIndex < 0) { lblHint.Text = L.T("เลือกขั้นในรายการก่อน", "Select a step in the list first"); return; }
                    var st = fromInput();
                    if (st == null) return;
                    steps[list.SelectedIndex] = st;
                    refill();
                };
                btnDel.Click += (s, e) =>
                {
                    if (list.SelectedIndex < 0) return;
                    steps.RemoveAt(list.SelectedIndex);
                    refill();
                };
                btnUp.Click += (s, e) => Move(steps, list, -1, refill);
                btnDown.Click += (s, e) => Move(steps, list, +1, refill);
                ok.Click += (s, e) =>
                {
                    if (steps.Count > 0) return;
                    lblHint.Text = L.T("ยังไม่มีขั้นในมาโคร — ใส่อย่างน้อย 1 ขั้น", "The macro has no steps — add at least one");
                    f.DialogResult = DialogResult.None;
                };

                f.Controls.AddRange(new Control[] { rbOnce, rbHold, list, btnUp, btnDown, btnDel, cboStep, txtValue, btnAdd, btnReplace, lblHint, ok, cancel });
                refill();
                showKindHint();
                if (f.ShowDialog(owner) != DialogResult.OK) return null;
                return new ButtonAction(ActionKind.Macro) { Steps = steps, RepeatWhileHeld = rbHold.Checked };
            }
        }

        // swap the selected step with the one above (-1) or below (+1)
        static void Move(List<MacroStep> steps, ListBox list, int by, Action refill)
        {
            int i = list.SelectedIndex, j = i + by;
            if (i < 0 || j < 0 || j >= steps.Count) return;
            var t = steps[i];
            steps[i] = steps[j];
            steps[j] = t;
            list.SelectedIndex = -1;
            refill();
            list.SelectedIndex = j;
        }
    }
}
