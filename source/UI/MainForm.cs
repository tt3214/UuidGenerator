using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using UuidGenerator.Core;
using WUH.Shared;

namespace UuidGenerator.UI
{
    public sealed class MainForm : UtilityForm
    {
        private static readonly string[] FormatNames =
        {
            "Standard (lowercase)", "UPPERCASE", "No hyphens", "Braces {\u2026}", "URN (urn:uuid:\u2026)", "Base64 (16 bytes)",
        };

        private readonly Action<byte[]> _random = Uuid.SystemRandom();
        private readonly Uuid7Generator _v7;

        private readonly StatusPanel _status;
        private readonly ComboBox _version;
        private readonly NumericUpDown _count;
        private readonly ComboBox _format;
        private readonly TextBox _output;
        private readonly Button _copy;
        private readonly Button _save;
        private readonly TextBox _inspectInput;
        private readonly Label _inspectResult;
        private string[] _lines = new string[0];

        public MainForm() : base("UUID Generator", "Make version 4 and version 7 UUIDs, and look inside any UUID.", 560)
        {
            _v7 = new Uuid7Generator(_random, Uuid.UnixMillisNow);
            var sample = Environment.GetEnvironmentVariable("WUH_SAMPLE");

            _status = NewStatusPanel();
            _status.Visible = false;
            Root.Controls.Add(_status);

            // Options
            _version = Combo(S(190), "Version");
            _version.Items.AddRange(new object[] { "Version 4 (random)", "Version 7 (time-ordered)" });
            _version.SelectedIndex = 0;
            _count = new NumericUpDown { Minimum = 1, Maximum = Uuid.MaxCount, Value = 5, Width = S(72), BackColor = Theme.InputBackground, ForeColor = Theme.Text, Margin = new Padding(0, S(2), 0, 0), AccessibleName = "Count" };
            _format = Combo(S(190), "Format");
            _format.Items.AddRange(FormatNames);
            _format.SelectedIndex = 0;

            var grid = new TableLayoutPanel { ColumnCount = 3, AutoSize = true, Margin = new Padding(0, 0, 0, S(6)) };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(206)));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(130)));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(206)));
            grid.Controls.Add(FieldLabel("Version"), 0, 0);
            grid.Controls.Add(FieldLabel("Count (1 to 1000)"), 1, 0);
            grid.Controls.Add(FieldLabel("Format"), 2, 0);
            grid.Controls.Add(_version, 0, 1);
            grid.Controls.Add(_count, 1, 1);
            grid.Controls.Add(_format, 2, 1);
            Root.Controls.Add(grid);

            _output = NewBox(S(150), true, "Generated UUIDs");
            _output.Margin = new Padding(0, 0, 0, S(8));
            Root.Controls.Add(_output);

            var generate = PrimaryButton("Generate", 112);
            _copy = SecondaryButton("Copy", 90);
            _save = SecondaryButton("Save as TXT\u2026", 124);
            Root.Controls.Add(ButtonRow(generate, _copy, _save));
            AcceptButton = generate;
            ActiveControl = generate;

            Root.Controls.Add(HintLabel("Nil (all zero bits) and Max (all one bits) are special values, shown here for reference:"));
            var constants = new Label
            {
                Text = Uuid.NilText + "\r\n" + Uuid.MaxText,
                AutoSize = true,
                Font = new Font("Consolas", 9.5f),
                ForeColor = Theme.Text,
                Margin = new Padding(0, 0, 0, S(6)),
                UseMnemonic = false,
            };
            Root.Controls.Add(constants);

            // Inspect
            Root.Controls.Add(FieldLabel("Inspect a UUID"));
            _inspectInput = new TextBox
            {
                Width = ContentWidth,
                Font = new Font("Consolas", 10f),
                BackColor = Theme.InputBackground,
                ForeColor = Theme.Text,
                BorderStyle = BorderStyle.FixedSingle,
                Margin = new Padding(0, 0, 0, S(4)),
                AccessibleName = "UUID to inspect",
            };
            Root.Controls.Add(_inspectInput);
            _inspectResult = new Label
            {
                AutoSize = true,
                Font = new Font("Consolas", 9.5f),
                MaximumSize = new Size(ContentWidth, 0),
                ForeColor = Theme.MutedText,
                Margin = new Padding(0, 0, 0, S(4)),
                UseMnemonic = false,
                Text = "Paste a UUID in any format (with or without hyphens, in braces, urn:uuid: or Base64).",
            };
            Root.Controls.Add(_inspectResult);

            Root.Controls.Add(FooterLabel("Version " + Version + "  \u00b7  Made with the Windows secure random number generator. Nothing is saved or sent anywhere."));

            generate.Click += (s, e) => Generate();
            _copy.Click += (s, e) => CopyAll();
            _save.Click += (s, e) => SaveAll();
            _inspectInput.TextChanged += (s, e) => Inspect();

            if (sample != null)
            {
                SetLines(new[]
                {
                    "3f8c1a52-7d4e-4b19-9a6e-2c5d8e0f7b41",
                    "b9e04c7a-12d3-4f68-8e5a-61a7c3d2f094",
                    "5a2d7e91-c0b4-4d3f-a8e6-0f9b13c64d27",
                    "e71b3f08-6a95-4c2d-b4f1-8d02a7e5c936",
                    "0c64d9a3-f1e8-47b5-93d0-b2a8e6f17c5d",
                });
                _inspectInput.Text = "017F22E2-79B0-7CC3-98C4-DC0C0C07398F"; // example value from RFC 9562
            }
            else Generate();
            UpdateButtons();
        }

        private ComboBox Combo(int width, string name) => new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = width,
            FlatStyle = Theme.IsDark ? FlatStyle.Flat : FlatStyle.System,
            BackColor = Theme.InputBackground,
            ForeColor = Theme.Text,
            Margin = new Padding(0, S(2), S(12), 0),
            AccessibleName = name,
        };

        private TextBox NewBox(int height, bool readOnly, string name) => new TextBox
        {
            Multiline = true,
            ScrollBars = ScrollBars.Vertical,
            WordWrap = false,
            ReadOnly = readOnly,
            Font = new Font("Consolas", 10.5f),
            Size = new Size(ContentWidth, height),
            BackColor = Theme.Surface,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.FixedSingle,
            AccessibleName = name,
        };

        private void Generate()
        {
            SetLines(Batch.Make(_version.SelectedIndex == 1 ? UuidVersion.V7 : UuidVersion.V4, (int)_count.Value,
                (UuidFormat)Math.Max(0, _format.SelectedIndex), _random, _v7));
            _status.Visible = false;
        }

        private void SetLines(string[] lines)
        {
            _lines = lines;
            _output.Text = string.Join("\r\n", lines);
            UpdateButtons();
        }

        private void UpdateButtons() => _copy.Enabled = _save.Enabled = _lines.Length > 0;

        private void ShowStatus(StatusKind kind, string message, string detail = null)
        {
            _status.Show(kind, message, detail);
            _status.Visible = true;
        }

        private string AllText => string.Join("\r\n", _lines);

        private void CopyAll()
        {
            if (_lines.Length == 0) return;
            try
            {
                Clipboard.SetText(AllText);
                ShowStatus(StatusKind.Success, _lines.Length == 1 ? "Copied 1 UUID." : "Copied " + _lines.Length + " UUIDs.");
            }
            catch (ExternalException) { ShowStatus(StatusKind.Warning, "Windows would not let this program use the clipboard.", "Try again in a moment, or use Save as TXT."); }
        }

        private void SaveAll()
        {
            if (_lines.Length == 0) return;
            using (var dlg = new SaveFileDialog { Filter = "Text files (*.txt)|*.txt|All files (*.*)|*.*", FileName = "uuids.txt", DefaultExt = "txt", OverwritePrompt = true })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    File.WriteAllText(dlg.FileName, AllText + "\r\n", new UTF8Encoding(false));
                    ShowStatus(StatusKind.Success, "Saved " + _lines.Length + (_lines.Length == 1 ? " UUID." : " UUIDs."), Path.GetFileName(dlg.FileName) + ", one per line, UTF-8");
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    ShowStatus(StatusKind.Error, "The file could not be saved.", ex is UnauthorizedAccessException ? "Windows did not allow writing there. Choose another folder." : "The disk may be full or the file is open in another program.");
                }
            }
        }

        private void Inspect()
        {
            byte[] b;
            string error;
            if (_inspectInput.Text.Trim().Length == 0)
            {
                _inspectResult.ForeColor = Theme.MutedText;
                _inspectResult.Text = "Paste a UUID in any format (with or without hyphens, in braces, urn:uuid: or Base64).";
                return;
            }
            if (!Uuid.TryParse(_inspectInput.Text, out b, out error))
            {
                _inspectResult.ForeColor = Theme.Error;
                _inspectResult.Text = error;
                return;
            }
            var info = Uuid.Inspect(b);
            var sb = new StringBuilder();
            sb.Append("Version:  ").Append(info.VersionName).Append("\r\n");
            sb.Append("Variant:  ").Append(info.VariantName);
            if (info.HasTimestamp)
            {
                sb.Append("\r\nTime (UTC):    ").Append(Uuid.FormatUtc(info.TimestampUtc, info.TimestampDecimals));
                sb.Append("\r\nTime (local):  ").Append(Uuid.FormatLocal(info.TimestampUtc, info.TimestampDecimals));
            }
            else if (info.Version == 4) sb.Append("\r\nRandom: it holds no time.");
            _inspectResult.ForeColor = Theme.Text;
            _inspectResult.Text = sb.ToString();
        }
    }
}
