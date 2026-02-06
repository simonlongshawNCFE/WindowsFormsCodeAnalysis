using Microsoft.Build.Locator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.MSBuild;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using static System.Windows.Forms.VisualStyles.VisualStyleElement;

namespace WindowsFormsCodeAnalysis
{
    public partial class Form1 : Form
    {
        SolutionAnalyzer _SolutionAnalyzer = new SolutionAnalyzer(new List<string>(), null);
        readonly string _connString = "Data Source=(localdb)\\MSSQLLocalDB;Initial Catalog=Local;Integrated Security=True;Persist Security Info=False;Connect Timeout=30";

        public Form1()
        {
            InitializeComponent();

            if (!MSBuildLocator.IsRegistered)
            {
                // Queries for the latest installed VS version (e.g., VS 2022)
                var instance = MSBuildLocator.QueryVisualStudioInstances().OrderByDescending(x => x.Version).First();
                MSBuildLocator.RegisterInstance(instance);
                Log($"Using MSBuild from: {instance.MSBuildPath}");
            }
        }

        private async void btnSelectSolution_Click(object sender, EventArgs e)
        {
            txtLog.Clear();
            lblCount.Text = " Nodes: 0 Edges: 0";
            progressBar1.Value = 0;
            var selectedPath = string.Empty;
            using (OpenFileDialog ofd = new OpenFileDialog { Filter = "Solutions|*.sln" })
            {
                if (ofd.ShowDialog() == DialogResult.OK)
                {
                    selectedPath = ofd.FileName;

                }
                else
                {
                    return; // User cancelled
                }

            }
            var ignoreList = txtIgnoreList.Lines
           .Where(line => !string.IsNullOrWhiteSpace(line))
           .Select(line => line.Trim())
           .ToList();

                    _SolutionAnalyzer = new SolutionAnalyzer(ignoreList,this._connString);


            _SolutionAnalyzer.ProgressUpdated += (s, args) =>
                {
                    // Thread-safe UI update
                    this.Invoke(new Action(() =>
                    {
                        Log(args.Message);
                        if (args.Progress.HasValue)
                        {
                            progressBar1.Value = args.Progress.Value; // If you have a progress bar
                        }
                    }));
                };

                await _SolutionAnalyzer.RunAnalysis(selectedPath);
                RefreshGrids(); // Update your new DataGridView tabs
        }

        private void RefreshGrids()
        {
            // Bind Nodes
            dgvNodes.DataSource = _SolutionAnalyzer.Nodes
                .OrderByDescending(n => n.CyclomaticComplexity) // Show most complex first
                .ToList();

            // Bind Edges
            dgvEdges.DataSource = _SolutionAnalyzer.Edges
                .ToList();

            // Bind Coupling (Calculated via LINQ)
            var coupling = _SolutionAnalyzer.CalculateCoupling(); // Method we'll add to analyzer
            dgvCoupling.DataSource = coupling;

            // Bind the new aggregate report to the Hotspots grid
            dgvHotspots.DataSource = _SolutionAnalyzer.GetClassComplexityReport();

            dgvPackageMetrics.DataSource = _SolutionAnalyzer.GetPackageMetricsReport();
        }

        private void Log(string message)
        {
            // Thread-safe update for the multiline TextBox
            if (txtLog.InvokeRequired)
            {
                txtLog.Invoke(new Action(() => Log(message)));
                return;
            }

            txtLog.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}");
            txtLog.SelectionStart = txtLog.Text.Length;
            txtLog.ScrollToCaret();

            lblCount.Text = $" Nodes: {this._SolutionAnalyzer.Nodes.Count} Edges: {this._SolutionAnalyzer.Edges.Count}";
        }

        private void button1_Click(object sender, EventArgs e)
        {
            using (var fbd = new FolderBrowserDialog())
            {
                if (fbd.ShowDialog() == DialogResult.OK)
                {
                    try
                    {
                        _SolutionAnalyzer.ExportToCsv(fbd.SelectedPath);
                        MessageBox.Show($"Exported successfully to {fbd.SelectedPath}", "Success");
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show($"Export failed: {ex.Message}", "Error");
                    }
                }
            }
        }
    }
}
