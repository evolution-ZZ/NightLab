using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace NightLab {
    public sealed class ProcInfo {
        public int Id;
        public string Name;
        public double MiB;
        // A single cutoff for the picker. Reject a PID reused while the dialog was open.
        internal long SnapshotAt;

        // The caller owns the refresh cadence. Do not refresh individual processes.
        public static List<ProcInfo> ListAll() {
            var result = new List<ProcInfo>();
            long cutoff = DateTime.UtcNow.ToFileTimeUtc();
            Process[] snapshot;
            try { snapshot = Process.GetProcesses(); }
            catch (Win32Exception) { return result; }
            catch (InvalidOperationException) { return result; }
            foreach (Process process in snapshot) {
                using (process) {
                    try {
                        int id = process.Id;
                        if (id <= 4) continue; // Windows Idle and System are not applications.
                        string name = process.ProcessName;
                        if (String.IsNullOrWhiteSpace(name)) continue;
                        if (!name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && name!="Registry" && name!="Memory Compression" && name!="Secure System") name += ".exe";
                        result.Add(new ProcInfo { Id = id, Name = name, MiB = process.WorkingSet64 / 1048576.0, SnapshotAt = cutoff });
                    } catch (InvalidOperationException) { }
                      catch (Win32Exception) { }
                      catch (NotSupportedException) { }
                      catch (System.Security.SecurityException) { }
                }
            }
            result.Sort(delegate(ProcInfo a, ProcInfo b) {
                int order = b.MiB.CompareTo(a.MiB);
                return order == 0 ? a.Id.CompareTo(b.Id) : order;
            });
            return result;
        }

        public override string ToString() {
            return Name + "  ·  PID " + Id.ToString(CultureInfo.InvariantCulture);
        }

        public static bool Pick(IWin32Window owner, string taskName, ProcInfo previous, out ProcInfo chosen) {
            using (var dialog = new Picker(taskName, previous)) {
                if (dialog.ShowDialog(owner) == DialogResult.OK) {
                    chosen = dialog.Selection;
                    return true;
                }
                chosen = previous;
                return false;
            }
        }

        sealed class Picker : Form {
            static readonly Color Base = Color.FromArgb(8, 15, 32);
            static readonly Color Tile = Color.FromArgb(16, 30, 53);
            static readonly Color Ink = Color.FromArgb(225, 235, 255);
            static readonly Color Accent = Color.FromArgb(85, 238, 255);
            static readonly Color Muted = Color.FromArgb(163, 178, 184);
            static readonly Color Selected = Color.FromArgb(44, 61, 102);
            readonly Font ui = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Regular);
            readonly Font title = new Font("Microsoft YaHei UI", 11, FontStyle.Bold);
            readonly List<ProcInfo> snapshot = ListAll();
            readonly ListBox rows = new ListBox();
            readonly TextBox filter = new TextBox();
            readonly Panel header = new Panel();
            readonly Button apply;
            readonly Label hint;
            public ProcInfo Selection;

            public Picker(string task, ProcInfo previous) {
                SuspendLayout();
                Text = "关联本机进程";
                Font = ui;
                BackColor = Base;
                ForeColor = Ink;
                ClientSize = new Size(516, 444);
                AutoScaleDimensions = new SizeF(96, 96);
                AutoScaleMode = AutoScaleMode.Dpi;
                FormBorderStyle = FormBorderStyle.FixedDialog;
                MinimizeBox = MaximizeBox = ShowInTaskbar = ShowIcon = false;
                StartPosition = FormStartPosition.CenterParent;
                AddLabel(String.IsNullOrWhiteSpace(task) ? "主任务" : task, 14, 27, title, Ink);
                AddLabel(previous == null ? "跟踪 CPU、内存和进程 I/O。对话结束后继续观察。" :
                    "当前关联    " + previous, 43, 23, ui, Muted);

                var field = new Panel { BackColor = Tile, Bounds = new Rectangle(20, 78, 476, 36) };
                field.Controls.Add(new Label { Text = "搜索", ForeColor = Accent,
                    TextAlign = ContentAlignment.MiddleLeft, Bounds = new Rectangle(12, 0, 46, 36) });
                filter.BorderStyle = BorderStyle.None;
                filter.BackColor = Tile;
                filter.ForeColor = Ink;
                filter.AccessibleName = "搜索进程名或 PID";
                filter.Bounds = new Rectangle(61, 8, 404, 22);
                filter.MaxLength = 128;
                field.Controls.Add(filter);
                Controls.Add(field);
                header.Bounds = new Rectangle(20, 119, 476, 30);
                header.Paint += delegate(object sender, PaintEventArgs e) {
                    PaintCells(e.Graphics, new Rectangle(0, 0, rows.ClientSize.Width, header.Height),
                        "进程名", "PID", "内存 ↓  MiB", Muted, Muted);
                };
                Controls.Add(header);
                rows.AccessibleName = "按工作集内存降序排列的进程";
                rows.BorderStyle = BorderStyle.None;
                rows.DrawMode = DrawMode.OwnerDrawFixed;
                rows.IntegralHeight = false;
                rows.ScrollAlwaysVisible = true;
                rows.BackColor = Tile;
                rows.ForeColor = Ink;
                rows.Bounds = new Rectangle(20, 149, 476, 208);
                rows.DrawItem += DrawRow;
                Controls.Add(rows);
                hint = AddLabel("", 361, 24, ui, Muted);

                var clear = AddButton("解除关联", 20, 98, false);
                clear.Enabled = previous != null;
                clear.Click += delegate { Selection = null; DialogResult = DialogResult.OK; };
                var cancel = AddButton("取消", 300, 88, false);
                cancel.DialogResult = DialogResult.Cancel;
                CancelButton = cancel;
                apply = AddButton("确认关联", 398, 98, true);
                apply.Click += delegate { Confirm(); };
                AcceptButton = apply;
                rows.SelectedIndexChanged += delegate { apply.Enabled = rows.SelectedIndex >= 0; };
                rows.MouseDoubleClick += delegate(object sender, MouseEventArgs e) {
                    if (e.Button == MouseButtons.Left && rows.IndexFromPoint(e.Location) >= 0) Confirm();
                };
                filter.TextChanged += delegate { Rebuild(rows.SelectedItem as ProcInfo); };
                filter.KeyDown += delegate(object sender, KeyEventArgs e) {
                    if (e.KeyCode == Keys.Down && rows.Items.Count > 0) {
                        if (rows.SelectedIndex < 0) rows.SelectedIndex = 0;
                        rows.Focus();
                        e.SuppressKeyPress = true;
                    }
                };
                ResumeLayout(true);
                rows.ItemHeight = Math.Max(1, rows.ClientSize.Height / 8);
                Rebuild(previous);
                Shown += delegate {
                    Rectangle safe = Screen.FromControl(this).WorkingArea;
                    Location = new Point(Math.Max(safe.Left, Math.Min(Left, safe.Right - Width)),
                                         Math.Max(safe.Top, Math.Min(Top, safe.Bottom - Height)));
                    filter.Focus();
                };
            }

            Label AddLabel(string text, int y, int height, Font font, Color color) {
                var label = new Label { Text = text, Font = font, ForeColor = color,
                    AutoEllipsis = true, UseMnemonic = false, TextAlign = ContentAlignment.MiddleLeft,
                    Bounds = new Rectangle(20, y, 476, height) };
                Controls.Add(label);
                return label;
            }

            Button AddButton(string text, int left, int width, bool primary) {
                var button = new Button { FlatStyle = FlatStyle.Flat, Text = text,
                    Bounds = new Rectangle(left, 393, width, 33),
                    BackColor = primary ? Accent : Tile, ForeColor = primary ? Base : Ink };
                button.FlatAppearance.BorderSize = 0;
                button.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(141, 243, 255) : Selected;
                Controls.Add(button);
                return button;
            }

            void Confirm() {
                var p = rows.SelectedItem as ProcInfo;
                if (p == null) return;
                Selection = p;
                DialogResult = DialogResult.OK;
            }

            void Rebuild(ProcInfo keep) {
                string q = filter.Text.Trim();
                int match = -1;
                rows.BeginUpdate();
                try {
                    rows.Items.Clear();
                    foreach (var p in snapshot) {
                        if (q.Length != 0 && p.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0 &&
                            !p.Id.ToString(CultureInfo.InvariantCulture).Contains(q)) continue;
                        int i = rows.Items.Add(p);
                        if (keep != null && p.Id == keep.Id &&
                            String.Equals(p.Name, keep.Name, StringComparison.OrdinalIgnoreCase)) match = i;
                    }
                    if (rows.Items.Count == 1 && q.Length > 0) match = 0;
                    rows.SelectedIndex = match;
                    if (match >= 0) rows.TopIndex = Math.Max(0, match - 3);
                } finally { rows.EndUpdate(); }
                apply.Enabled = match >= 0;
                hint.Text = snapshot.Count == 0 ? "未能读取进程列表，可取消后重试。" :
                    rows.Items.Count == 0 ? "没有匹配的进程，请换个名称或 PID。" :
                    "共 " + rows.Items.Count + " 项    ·    输入名称或 PID 筛选，双击即可关联。";
                header.Invalidate();
            }

            void DrawRow(object sender, DrawItemEventArgs e) {
                if (e.Index < 0 || e.Index >= rows.Items.Count) return;
                var p = (ProcInfo)rows.Items[e.Index];
                bool selected = (e.State & DrawItemState.Selected) != 0;
                using (var brush = new SolidBrush(selected ? Selected : Tile)) e.Graphics.FillRectangle(brush, e.Bounds);
                PaintCells(e.Graphics, e.Bounds, p.Name, p.Id.ToString(CultureInfo.InvariantCulture),
                    p.MiB.ToString("N1", CultureInfo.CurrentCulture), Ink, selected ? Ink : Accent);
                if (selected && rows.Focused) e.DrawFocusRectangle();
            }

            void PaintCells(Graphics g, Rectangle r, string name, string pid, string memory, Color fg, Color value) {
                int pad = r.Width / 45, w1 = r.Width * 56 / 100, w2 = r.Width * 17 / 100;
                var f = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                        TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding;
                TextRenderer.DrawText(g, name, ui, new Rectangle(pad, r.Y, w1 - pad * 2, r.Height), fg, f);
                TextRenderer.DrawText(g, pid, ui, new Rectangle(w1, r.Y, w2, r.Height), fg, f | TextFormatFlags.Right);
                TextRenderer.DrawText(g, memory, ui, new Rectangle(w1 + w2, r.Y, r.Width - w1 - w2 - pad, r.Height), value, f | TextFormatFlags.Right);
            }

            protected override void Dispose(bool disposing) {
                base.Dispose(disposing);
                if (disposing) { ui.Dispose(); title.Dispose(); }
            }
        }
    }
}
