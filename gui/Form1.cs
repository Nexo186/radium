using System;
using System.IO;
using System.Text;
using System.Windows.Forms;
using Radium.Core;
using Radium.Engine;

namespace Radium.GUI;

public partial class Form1 : Form
{
    // ---- Bytecode VM tab (unchanged behaviour) ----
    private string _filePath = "";
    private readonly ComboBox _programBox;
    private readonly Button _openButton;
    private readonly TextBox _fileLabel;
    private readonly Button _runButton;
    private readonly RichTextBox _output;

    // ---- Machines tab ----
    private readonly VmManager _manager;
    private readonly ListBox _machineList = new() { Dock = DockStyle.Fill, IntegralHeight = false };
    private readonly TextBox _machineDetails = new()
    {
        Dock = DockStyle.Fill,
        Multiline = true,
        ReadOnly = true,
        ScrollBars = ScrollBars.Vertical,
        BackColor = SystemColors.Window
    };
    private readonly RichTextBox _machineLog = new()
    {
        Dock = DockStyle.Fill,
        ReadOnly = true,
        ScrollBars = RichTextBoxScrollBars.Vertical
    };
    private readonly Button _newButton = new() { Text = "New...", Width = 70 };
    private readonly Button _deleteButton = new() { Text = "Delete", Width = 70 };
    private readonly Button _refreshButton = new() { Text = "Refresh", Width = 70 };
    private readonly Button _startButton = new() { Text = "Start", Width = 70 };
    private readonly Button _stopButton = new() { Text = "Stop", Width = 70 };

    public Form1()
    {
        Text = "Radium Manager";
        ClientSize = new Size(880, 570);

        _manager = new VmManager(new VmStore(VmStore.DefaultFolder));
        _manager.StatusChanged += OnManagerStatusChanged;

        _programBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Top, Height = 28 };
        _programBox.Items.AddRange(new object[]
        {
            "Demo (factorial + countdown)",
            "factorial (Programs/factorial.txt)",
            "countdown (Programs/countdown.txt)",
            "Custom...",
            "WHP tiny guest (real x86 code)"
        });
        _programBox.SelectedIndex = 0;

        _openButton = new Button { Text = "Open Program...", Width = 120 };
        _openButton.Click += (s, e) => OpenProgram();

        _fileLabel = new TextBox { ReadOnly = true, Dock = DockStyle.Top, Height = 24 };
        _fileLabel.Text = "Built-in demo";

        _runButton = new Button { Text = "Run", Width = 80 };
        _runButton.Click += (s, e) => Run();

        _output = new RichTextBox { Dock = DockStyle.Fill };
        _output.ScrollBars = RichTextBoxScrollBars.Vertical;

        var tabs = new TabControl { Dock = DockStyle.Fill };
        tabs.TabPages.Add(BuildProgramTab());
        tabs.TabPages.Add(BuildMachineTab());
        Controls.Add(tabs);

        RefreshMachineList();
        UpdateMachineUi();
    }

    private TabPage BuildProgramTab()
    {
        var page = new TabPage("Bytecode VM");
        page.Padding = new Padding(6);

        // A table keeps every control visible. With plain Dock=Top on the old
        // form the output box covered the file label and the Run button.
        _programBox.Dock = DockStyle.Fill;
        _fileLabel.Dock = DockStyle.Fill;
        _openButton.Dock = DockStyle.Fill;
        _runButton.Dock = DockStyle.Left;
        _runButton.Width = 120;

        var top = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3 };
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        top.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        top.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        top.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        top.Controls.Add(_programBox, 0, 0);
        top.SetColumnSpan(_programBox, 2);
        top.Controls.Add(_fileLabel, 0, 1);
        top.Controls.Add(_openButton, 1, 1);
        top.Controls.Add(_runButton, 0, 2);
        top.SetColumnSpan(_runButton, 2);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 96));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.Controls.Add(top, 0, 0);
        root.Controls.Add(_output, 0, 1);

        page.Controls.Add(root);
        return page;
    }

    private TabPage BuildMachineTab()
    {
        var page = new TabPage("Machines");
        page.Padding = new Padding(6);

        _machineList.SelectedIndexChanged += (s, e) => UpdateMachineUi();
        _newButton.Click += (s, e) => NewMachine();
        _deleteButton.Click += (s, e) => DeleteMachine();
        _refreshButton.Click += (s, e) => RefreshMachineList();

        var listButtons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 34,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false
        };
        listButtons.Controls.Add(_newButton);
        listButtons.Controls.Add(_deleteButton);
        listButtons.Controls.Add(_refreshButton);

        var left = new Panel { Dock = DockStyle.Fill };
        left.Controls.Add(_machineList);
        left.Controls.Add(listButtons);

        _startButton.Click += (s, e) => StartMachine();
        _stopButton.Click += (s, e) => StopMachine();

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false
        };
        actions.Controls.Add(_startButton);
        actions.Controls.Add(_stopButton);

        var right = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        right.RowStyles.Add(new RowStyle(SizeType.Absolute, 150));
        right.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        right.Controls.Add(_machineDetails, 0, 0);
        right.Controls.Add(actions, 0, 1);
        right.Controls.Add(_machineLog, 0, 2);

        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            FixedPanel = FixedPanel.Panel1,
            Panel1MinSize = 140
        };
        split.Panel1.Controls.Add(left);
        split.Panel2.Controls.Add(right);
        page.Controls.Add(split);

        // Set after the split has a size, so the value is valid.
        page.HandleCreated += (s, e) => split.SplitterDistance = 230;

        return page;
    }

    // ------------------------- bytecode VM -------------------------

    private void OpenProgram()
    {
        using var dlg = new OpenFileDialog
        {
            Filter = "Assembly files (*.txt)|*.txt",
            Title = "Select a Radium VM program (.txt)"
        };
        if (dlg.ShowDialog() == DialogResult.OK)
        {
            _filePath = dlg.FileName;
            _fileLabel.Text = Path.GetFileName(_filePath);
            _programBox.SelectedIndex = 3;
        }
    }

    private static string ProgramPath(string name) => Path.Combine(AppContext.BaseDirectory, "Programs", name + ".txt");

    private void RunProgram(string heading, string source)
    {
        _output.AppendText("== " + heading + " ==\r\n");
        try
        {
            var vm = RadiumVm.FromSource(source);
            var outputs = vm.CreateVcpu().Run();
            foreach (string line in outputs) _output.AppendText(line + "\r\n");
        }
        catch (Exception ex)
        {
            _output.AppendText("Error: " + ex.Message + "\r\n");
        }
    }

    private void Run()
    {
        _output.Clear();
        switch (_programBox.SelectedIndex)
        {
            case 0: // Demo
                RunProgram("factorial", SafeReadProgram("factorial"));
                RunProgram("countdown", SafeReadProgram("countdown"));
                break;
            case 1:
                RunProgram("factorial", SafeReadProgram("factorial"));
                break;
            case 2:
                RunProgram("countdown", SafeReadProgram("countdown"));
                break;
            case 4: // WHP tiny guest — runs real x86 code on the Windows hypervisor
                RunWhpGuest();
                break;
            default:
                if (string.IsNullOrEmpty(_filePath))
                {
                    _output.AppendText("Select a program with Open Program...\r\n");
                    return;
                }
                try
                {
                    RunProgram(Path.GetFileName(_filePath), File.ReadAllText(_filePath));
                }
                catch (Exception ex)
                {
                    _output.AppendText("Error: " + ex.Message + "\r\n");
                }
                break;
        }
    }

    private void RunWhpGuest()
    {
        const string message = "Hello from Radium guest!";
        _output.AppendText("== WHP tiny guest ==\r\n");
        if (!Engine.TinyGuest.IsHypervisorPresent(out string detail))
        {
            _output.AppendText("WHP unavailable: " + detail + "\r\n");
            return;
        }
        try
        {
            _output.AppendText("Guest output: " + Engine.TinyGuest.RunMessage(message) + "\r\n");
        }
        catch (Exception ex)
        {
            _output.AppendText("Error: " + ex.Message + "\r\n");
        }
    }

    private static string SafeReadProgram(string name)
    {
        string path = ProgramPath(name);
        return File.Exists(path) ? File.ReadAllText(path) : throw new FileNotFoundException("Program not found: " + path);
    }

    // ------------------------- machines -------------------------

    private string SelectedMachineName => _machineList.SelectedItem as string;

    private void RefreshMachineList()
    {
        string selected = SelectedMachineName;
        _machineList.Items.Clear();
        foreach (VmConfig config in _manager.List())
            _machineList.Items.Add(config.Name);

        int index = selected == null ? -1 : _machineList.Items.IndexOf(selected);
        if (index >= 0) _machineList.SelectedIndex = index;
        else if (_machineList.Items.Count > 0) _machineList.SelectedIndex = 0;

        UpdateMachineUi();
    }

    private VmConfig SelectedMachine(bool quiet = false)
    {
        string name = SelectedMachineName;
        if (name == null) return null;
        try
        {
            return _manager.Store.Load(name);
        }
        catch (Exception ex)
        {
            if (!quiet) AppendMachineLog("Error: " + ex.Message + "\r\n");
            return null;
        }
    }

    private void NewMachine()
    {
        using var dlg = new NewMachineDialog();
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            VmConfig config = _manager.Create(dlg.MachineName, dlg.MemoryMb, dlg.BootImagePath);
            RefreshMachineList();
            int index = _machineList.Items.IndexOf(config.Name);
            if (index >= 0) _machineList.SelectedIndex = index;
            AppendMachineLog("Created machine '" + config.Name + "'.\r\n");
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Cannot create machine", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void DeleteMachine()
    {
        string name = SelectedMachineName;
        if (name == null)
        {
            AppendMachineLog("Select a machine first.\r\n");
            return;
        }

        DialogResult answer = MessageBox.Show(
            this,
            "Delete the machine '" + name + "'?\r\n\r\nThis removes the configuration file. The boot image stays.",
            "Delete machine",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning);
        if (answer != DialogResult.Yes) return;

        try
        {
            _manager.Delete(name);
            AppendMachineLog("Deleted machine '" + name + "'.\r\n");
            RefreshMachineList();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Cannot delete machine", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void StartMachine()
    {
        VmConfig config = SelectedMachine();
        if (config == null)
        {
            AppendMachineLog("Select a machine first.\r\n");
            return;
        }

        _machineLog.Clear();
        AppendMachineLog("== " + config.Name + " ==\r\n");
        try
        {
            _manager.Start(config);
        }
        catch (Exception ex)
        {
            AppendMachineLog("Error: " + ex.Message + "\r\n");
        }
        UpdateMachineUi();
    }

    private void StopMachine()
    {
        try
        {
            _manager.Stop();
            AppendMachineLog("Stop requested.\r\n");
        }
        catch (Exception ex)
        {
            AppendMachineLog("Error: " + ex.Message + "\r\n");
        }
        UpdateMachineUi();
    }

    private void OnManagerStatusChanged(VmManagerStatus status)
    {
        if (IsDisposed) return;
        if (InvokeRequired)
        {
            try
            {
                BeginInvoke(new Action(() => OnManagerStatusChanged(status)));
            }
            catch (InvalidOperationException)
            {
                // The window is closing; nothing left to update.
            }
            return;
        }

        if (status.State == VmState.Running)
        {
            AppendMachineLog("Running '" + status.MachineName + "'.\r\n");
        }
        else
        {
            if (status.Output.Length > 0)
                AppendMachineLog("Guest output: " + status.Output + "\r\n");
            if (status.Error.Length > 0)
                AppendMachineLog("Error: " + status.Error + "\r\n");
            AppendMachineLog("Machine " + (status.State == VmState.Faulted ? "faulted" : "stopped") + ".\r\n");
        }

        UpdateMachineUi();
    }

    private void UpdateMachineUi()
    {
        bool running = _manager.IsRunning;
        bool selected = _machineList.SelectedItem != null;

        _startButton.Enabled = !running && selected;
        _stopButton.Enabled = running;
        _newButton.Enabled = !running;
        _deleteButton.Enabled = !running && selected;
        _refreshButton.Enabled = !running;

        _machineDetails.Text = DescribeMachine(SelectedMachine(quiet: true));
    }

    private string DescribeMachine(VmConfig config)
    {
        var text = new StringBuilder();
        text.AppendLine("Machine folder: " + _manager.Store.Folder);
        text.AppendLine();
        if (config == null)
        {
            text.AppendLine("No machine selected.");
            text.AppendLine();
            text.AppendLine("Use New... to create one.");
            return text.ToString();
        }

        text.AppendLine("Name: " + config.Name);
        text.AppendLine("Architecture: " + config.Architecture);
        text.AppendLine("Memory: " + config.MemoryMb + " MB");
        text.AppendLine("Processors: " + config.Processors);
        text.AppendLine("Backend: " + config.Backend);
        text.AppendLine("Boot: " + config.Boot.Type);
        text.AppendLine("Boot image: " + (config.ResolveBootPath() is { Length: > 0 } path ? path : "(not set)"));
        text.AppendLine("State: " + _manager.Status.State);
        if (_manager.Status.Error.Length > 0)
            text.AppendLine("Last error: " + _manager.Status.Error);

        text.AppendLine();
        text.AppendLine("Guest output is the text at guest address 0x"
            + VmManager.GuestOutputGpa.ToString("X") + ", read after a run.");
        return text.ToString();
    }

    private void AppendMachineLog(string text) => _machineLog.AppendText(text);
}
