using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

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
            "Demo (runs examples/demo.mjs)",
            "factorial (examples/factorial.txt)",
            "countdown (examples/countdown.txt)",
            "Custom..."
        });
        _programBox.SelectedIndexChanged += (s, e) => SelectProgram();

        _openButton = new Button { Text = "Open Program...", Width = 120 };
        _openButton.Click += (s, e) => OpenProgram();

        _fileLabel = new TextBox { ReadOnly = true, Dock = DockStyle.Top, Height = 24 };
        _fileLabel.Text = "No program selected";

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

    private void SelectProgram()
    {
        if (_programBox.SelectedIndex < 0) return;
        switch (_programBox.SelectedIndex)
        {
            case 0: // Demo
                _filePath = "";
                break;
            case 1: // factorial
                _filePath = Path.Combine(FindRepoRoot(), "examples", "factorial.txt");
                break;
            case 2: // countdown
                _filePath = Path.Combine(FindRepoRoot(), "examples", "countdown.txt");
                break;
            default: // Custom...
                return;
        }
        _fileLabel.Text = string.IsNullOrEmpty(_filePath)
            ? "No program selected (runs examples/demo.mjs)"
            : Path.GetFileName(_filePath);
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
        }
    }

    private void Run()
    {
        string repoRoot;
        try
        {
            repoRoot = FindRepoRoot();
        }
        catch (Exception ex)
        {
            _output.AppendText("Error finding project root: " + ex.Message + "\n");
            return;
        }

        string runner;
        string program;
        if (string.IsNullOrEmpty(_filePath))
        {
            program = Path.Combine(repoRoot, "examples", "demo.mjs");
            runner = program;
        }
        else
        {
            program = _filePath;
            runner = Path.Combine(repoRoot, "examples", "vm-run.mjs");
        }

        var psi = new ProcessStartInfo
        {
            FileName = "node",
            Arguments = "\"" + runner + "\" \"" + program + "\"",
            UseShellExecute = false,
            RedirectStandardOutput = true,
            CreateNoWindow = true
        };
        _output.Clear();
        try
        {
            using var p = Process.Start(psi);
            if (p == null)
            {
                _output.AppendText("Failed to start node.\n");
                return;
            }
            string text = p.StandardOutput.ReadToEnd();
            p.WaitForExit();
            _output.AppendText(text);
            if (p.ExitCode != 0)
            {
                _output.AppendText($"\n[exit code {p.ExitCode}]\n");
            }
        }
        catch (Exception ex)
        {
            _output.AppendText("Error: " + ex.Message + "\n");
        }
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "package.json")))
        {
            dir = dir.Parent;
        }
        return dir?.FullName ?? AppContext.BaseDirectory;
    }
}
