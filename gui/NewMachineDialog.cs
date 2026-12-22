// Configuration dialog for a new Radium machine.
//
// Only the fields that the engine supports today: name, memory and a binary
// boot image.

using System;
using System.IO;
using System.Windows.Forms;
using Radium.Engine;

namespace Radium.GUI;

public sealed class NewMachineDialog : Form
{
    private readonly TextBox _name = new() { Dock = DockStyle.Fill, Text = "Radium Machine" };
    private readonly NumericUpDown _memory = new()
    {
        Dock = DockStyle.Fill,
        Minimum = VmConfig.MinMemoryMb,
        Maximum = VmConfig.MaxMemoryMb,
        Value = 64
    };
    private readonly TextBox _bootPath = new() { Dock = DockStyle.Fill };
    private readonly Button _browse = new() { Text = "Browse...", Width = 90 };
    private readonly Button _ok = new() { Text = "Create", Width = 90 };
    private readonly Button _cancel = new() { Text = "Cancel", Width = 90, DialogResult = DialogResult.Cancel };

    public NewMachineDialog()
    {
        Text = "New Radium machine";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        MaximizeBox = false;
        ClientSize = new Size(480, 170);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 4,
            Padding = new Padding(10)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100));
        for (int i = 0; i < 3; i++) layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        layout.Controls.Add(new Label { Text = "Name", TextAlign = ContentAlignment.MiddleLeft, Dock = DockStyle.Fill }, 0, 0);
        layout.Controls.Add(_name, 1, 0);

        layout.Controls.Add(new Label { Text = "Memory (MB)", TextAlign = ContentAlignment.MiddleLeft, Dock = DockStyle.Fill }, 0, 1);
        layout.Controls.Add(_memory, 1, 1);

        layout.Controls.Add(new Label { Text = "Boot image", TextAlign = ContentAlignment.MiddleLeft, Dock = DockStyle.Fill }, 0, 2);
        layout.Controls.Add(_bootPath, 1, 2);
        layout.Controls.Add(_browse, 2, 2);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        buttons.Controls.Add(_cancel);
        buttons.Controls.Add(_ok);
        layout.Controls.Add(buttons, 1, 3);

        _browse.Click += (s, e) => Browse();
        _ok.Click += (s, e) => Accept();
        AcceptButton = _ok;
        CancelButton = _cancel;
        _ok.DialogResult = DialogResult.None;

        Controls.Add(layout);
    }

    public string MachineName => _name.Text.Trim();
    public int MemoryMb => (int)_memory.Value;
    public string BootImagePath => _bootPath.Text.Trim();

    private void Browse()
    {
        using var dlg = new OpenFileDialog
        {
            Filter = "Boot images (*.bin;*.img)|*.bin;*.img|All files (*.*)|*.*",
            Title = "Select a boot image"
        };
        if (dlg.ShowDialog(this) == DialogResult.OK)
            _bootPath.Text = dlg.FileName;
    }

    private void Accept()
    {
        if (MachineName.Length == 0)
        {
            MessageBox.Show(this, "Enter a machine name.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _name.Focus();
            return;
        }

        if (BootImagePath.Length == 0)
        {
            MessageBox.Show(this, "Choose a boot image first.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (!File.Exists(BootImagePath))
        {
            MessageBox.Show(this, "Boot image not found: " + BootImagePath, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        DialogResult = DialogResult.OK;
        Close();
    }
}
