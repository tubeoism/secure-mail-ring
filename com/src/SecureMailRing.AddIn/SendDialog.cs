// The send-time dialog. Warn: "Send anyway" is open. Acknowledge: "Send anyway" opens once every
// confirm item is ticked. Block: only "Don't send". "Don't send" is the default and the Esc key.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using SecureMailRing.Core;

namespace SecureMailRing.AddIn
{
    internal sealed class SendDialog : Form
    {
        private readonly List<CheckBox> _confirms = new List<CheckBox>();
        private readonly Button? _send;
        private readonly Verdict _verdict;

        /// <param name="preview">Opened from the ribbon to check a draft: one Close button, nothing is sent.</param>
        internal SendDialog(EvaluationResult result, IReadOnlyList<Ring> rings, string lang, bool preview)
        {
            _verdict = result.Verdict;
            Text = Messages.Get(lang, "dialog.title");
            Font = SystemFonts.MessageBoxFont;
            AutoScaleMode = AutoScaleMode.Dpi;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            TopMost = true;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(14);

            var layout = new TableLayoutPanel
            {
                ColumnCount = 1,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Fill,
                MaximumSize = new Size(620, 0),
            };
            Controls.Add(layout);

            var ringLine = result.Ring != null
                ? Messages.Get(lang, "dialog.ring", ConfigStore.Params("ring", result.Ring.Name))
                : Messages.Get(lang, "dialog.noRing");
            layout.Controls.Add(Label(ringLine, bold: true));
            if (result.Ring == null && result.SuggestedRingId != null)
            {
                var name = rings.FirstOrDefault(r => r.Id == result.SuggestedRingId)?.Name ?? result.SuggestedRingId;
                layout.Controls.Add(Label(Messages.Get(lang, "dialog.suggest", ConfigStore.Params("ring", name))));
            }

            var intro = result.Verdict == Verdict.Allow ? (lang == "en" ? "No issues found." : "Không thấy điểm nào cần lưu ý.")
                : result.Verdict == Verdict.Block ? Messages.Get(lang, "dialog.intro.block")
                : result.Verdict == Verdict.Acknowledge ? Messages.Get(lang, "dialog.intro.acknowledge")
                : Messages.Get(lang, "dialog.intro.warn");
            layout.Controls.Add(Label(intro, top: 8));

            var list = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                MaximumSize = new Size(620, 360),
                Margin = new Padding(0, 8, 0, 8),
            };
            foreach (var finding in result.Findings.OrderByDescending(f => f.Mode))
            {
                var text = "[" + Messages.Mode(lang, finding.Mode) + "] " + Messages.Describe(lang, finding);
                if (finding.Mode == PolicyMode.Acknowledge && !preview)
                {
                    var box = new CheckBox { Text = text, AutoSize = true, MaximumSize = new Size(600, 0), Margin = new Padding(0, 3, 0, 3) };
                    box.CheckedChanged += (s, e) => UpdateSend();
                    _confirms.Add(box);
                    list.Controls.Add(box);
                }
                else
                {
                    var label = Label(text);
                    if (finding.Mode == PolicyMode.Block) label.ForeColor = Color.Firebrick;
                    list.Controls.Add(label);
                }
            }
            layout.Controls.Add(list);

            var buttons = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.RightToLeft,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Fill,
            };
            var cancel = new Button
            {
                Text = preview ? (lang == "en" ? "Close" : "Đóng") : Messages.Get(lang, "dialog.cancel"),
                DialogResult = DialogResult.Cancel,
                AutoSize = true,
                Padding = new Padding(8, 2, 8, 2),
            };
            buttons.Controls.Add(cancel);
            if (!preview && result.Verdict != Verdict.Block)
            {
                _send = new Button
                {
                    Text = Messages.Get(lang, "dialog.send"),
                    DialogResult = DialogResult.OK,
                    AutoSize = true,
                    Padding = new Padding(8, 2, 8, 2),
                };
                buttons.Controls.Add(_send);
            }
            layout.Controls.Add(buttons);
            AcceptButton = cancel;
            CancelButton = cancel;
            ActiveControl = cancel;
            UpdateSend();
        }

        private void UpdateSend()
        {
            if (_send != null) _send.Enabled = _verdict != Verdict.Block && _confirms.All(c => c.Checked);
        }

        private static Label Label(string text, bool bold = false, int top = 0)
        {
            var label = new Label
            {
                Text = text,
                AutoSize = true,
                MaximumSize = new Size(600, 0),
                Margin = new Padding(0, top + 2, 0, 2),
                UseMnemonic = false,
            };
            if (bold) label.Font = new Font(SystemFonts.MessageBoxFont, FontStyle.Bold);
            return label;
        }

        /// <summary>True when the user chose to send.</summary>
        internal static bool Ask(EvaluationResult result, IReadOnlyList<Ring> rings, string lang, bool preview)
        {
            using (var dialog = new SendDialog(result, rings, lang, preview))
            {
                return dialog.ShowDialog(new OwnerWindow(GetForegroundWindow())) == DialogResult.OK && !preview;
            }
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        private sealed class OwnerWindow : IWin32Window
        {
            internal OwnerWindow(IntPtr handle) => Handle = handle;

            public IntPtr Handle { get; }
        }
    }
}
