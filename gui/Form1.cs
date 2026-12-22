using System;
using System.IO;
using System.Windows.Forms;
using Radium.Core;

namespace Radium.GUI;

public partial class Form1 : Form
{
    private string _filePath = "";
    private readonly ComboBox _programBox;
    private readonly Button _openButton;
    private readonly TextBox _fileLabel;
    private readonly Button _runButton;
    private readonly RichTextBox _output;

    public Form1()
    {
        Text = "Radium GUI";
        ClientSize = new Size(720, 480);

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

        Controls.Add(_programBox);
        Controls.Add(_openButton);
        Controls.Add(_fileLabel);
        Controls.Add(_runButton);
        Controls.Add(_output);
    }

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
}
