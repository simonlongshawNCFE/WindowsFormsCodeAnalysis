using Esprima;
using Esprima;
using Esprima.Ast;
using Esprima.Ast;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace WindowsFormsCodeAnalysis
{
    public class AnalysisEventArgs : EventArgs
    {
        public string Message { get; set; }
        public int? Progress { get; set; }
    }
    public class RunContext
    {
        public string Branch { get; set; }
        public string CommitHash { get; set; }
        public string SolutionPath { get; set; }
    }

    public class SolutionAnalyzer
    {
        public string ConnectionString { get; private set; }
        CodeAnalysisRepository _repository;
        public SolutionAnalyzer(List<string> ignoreList, string connectionString)
        {
            this.IgnoreList = ignoreList;
            this.ConnectionString = connectionString;
            this._repository = new CodeAnalysisRepository(connectionString);
        }
        // Define the event
        public event EventHandler<AnalysisEventArgs> ProgressUpdated;

        public List<Node> Nodes { get; } = new List<Node>();
        public List<Edge> Edges { get; } = new List<Edge>();

        public List<string> IgnoreList { get; private set; } = new List<string>();

        // Helper to trigger the event safely
        private void OnProgress(string message, int? progress = null)
        {
            ProgressUpdated?.Invoke(this, new AnalysisEventArgs { Message = message, Progress = progress });
        }
        public void RunAnalysis(string solutionPath)
        {
            // Pass 1: Standard Roslyn Analysis for C# Projects
         //   await AnalyzeDotNetProjects(solutionPath);

            // Pass 2: Directory Crawl for JS/TS Files
            string rootFolder = Path.GetDirectoryName(solutionPath);
            AnalyzeFrontendFiles(rootFolder);
        }

        private void AnalyzeFrontendFiles(string rootFolder)
        {
            var extensions = new[] { ".js", ".ts", ".jsx", ".tsx" };
            var excludedFolders = new[] { "node_modules", "bin", "obj", "dist", "build", "packages" };
            var thirdPartyKeywords = new[] { "jquery", "angular", "bootstrap", "moment", "select2", "modernizr", "bloodhound" , "knockout", "Microsoft", "popper" };
            var files = Directory.EnumerateFiles(rootFolder, "*.*", SearchOption.AllDirectories)
                        .Where(f => extensions.Contains(Path.GetExtension(f).ToLower()))
                        .Where(f => !excludedFolders.Any(folder => f.Contains(Path.DirectorySeparatorChar + folder + Path.DirectorySeparatorChar)));

            foreach (var file in files)
            {
                string fileName = Path.GetFileName(file).ToLower();

                // 1. Skip minified files (they are unreadable by parsers anyway)
                if (fileName.Contains(".min.js")) continue;

                // 2. Skip files that match our third-party keyword list
                if (thirdPartyKeywords.Any(k => fileName.Contains(k))) continue;

                // 3. Optional: Skip very large files that are likely bundles (e.g., > 500KB)
               // if (new FileInfo(file).Length > 500 * 1024) continue;

                ProcessFrontendFile(file, rootFolder);
            }
        }

        private void ProcessFrontendFile(string filePath, string rootFolder)
        {
            string code = File.ReadAllText(filePath);
            string projectName = GetProjectNameFromFilePath(filePath, rootFolder);
            string extension = Path.GetExtension(filePath).ToLower();

            // 1. Basic Node Creation (Always works regardless of parser)
            var node = new Node
            {
                ID = filePath,
                Type = "FrontendFile",
                Name = Path.GetFileName(filePath),
                Language = extension.Replace(".", "").ToUpper(),
                Project = projectName,
                FilePath = filePath,
                SLOC = File.ReadLines(filePath).Count()
            };

            try
            {

                var parser = new JavaScriptParser();
                var program = parser.ParseScript(code);
                node.CyclomaticComplexity = CalculateJsComplexity(program);

                ExtractApiEdgesFromAst(program, filePath, projectName);

            }
            catch (ParserException)
            {
                // Fallback for heavy TypeScript: Regex Scraper
                node.CyclomaticComplexity = EstimateJsComplexity(code);
                ExtractApiEdgesViaRegex(code, filePath, projectName);
            }

            Nodes.Add(node);
        }

        private void ExtractApiEdgesFromAst(Script program, string filePath, string projectName)
        {

            // 2. Discover API Calls using 'Contains'
            var allStrings = program.DescendantNodes()
                .OfType<Literal>()
                .Where(l => l.Value is string)
                .Select(l => l.Value.ToString())
                .Concat(program.DescendantNodes()
                    .OfType<TemplateLiteral>()
                    .SelectMany(tl => tl.Quasis.Select(q => q.Value.Cooked)));

            foreach (var str in allStrings)
            {
                // Using Contains to catch dynamic or relative routes
                if (str.Contains("/api/"))
                {
                    Edges.Add(new Edge
                    {
                        SourceID = filePath,
                        TargetID = str, // This is the 'Route' string
                        Relationship = "API_INVOCATION",
                        SourceProject = projectName,
                        SourceType = "FrontendFile",
                        TargetType = "Endpoint",
                        SourceName = Path.GetFileName(filePath),
                        TargetName = str
                    });
                }
            }
        }

        private void ExtractApiEdgesViaRegex(string code, string filePath, string projectName)
        {
            // Matches strings containing /api/ that don't have spaces
            var apiRegex = new Regex(@"['""`]([^'""`\s]*\/api\/[^'""`\s]*)['""`]");
            var matches = apiRegex.Matches(code);

            foreach (Match match in matches)
            {
                string route = match.Groups[1].Value;

                Edges.Add(new Edge
                {
                    SourceID = filePath,
                    TargetID = route,
                    Relationship = "API_CALL_TS",
                    SourceProject = projectName,
                    SourceType = "FrontendFile",
                    TargetType = "Endpoint"
                });
            }
        }

        private int CalculateJsComplexity(Esprima.Ast.Program program)
        {
            int complexity = 1;

            foreach (var node in program.DescendantNodes())
            {
                // 1. Standard branching
                if (node is IfStatement || node is ForStatement ||
                    node is WhileStatement || node is DoWhileStatement ||
                    node is ConditionalExpression)
                {
                    complexity++;
                }
                // 2. Switch statements
                else if (node is SwitchCase sc && sc.Test != null)
                {
                    complexity++;
                }
                // 3. Logical Operators (The "Safe" Way)
                else if (node is LogicalExpression)
                {
                    // Simply increment for every logical expression found in a path
                    complexity++;
                }
            }
            return complexity;
        }

        private int EstimateJsComplexity(string code)
        {
            // A quick way to estimate complexity without a full AST parser:
            // Count keywords that create branches
            var keywords = new[] { "if ", "else ", "for ", "while ", "case ", "&&", "||", "?" };
            int count = 1;
            foreach (var word in keywords)
            {
                count += (code.Length - code.Replace(word, "").Length) / word.Length;
            }
            return count;
        }



        private string GetProjectNameFromFilePath(string filePath, string rootFolder)
        {
            var directory = Path.GetDirectoryName(filePath);

            // Walk up the tree until we find a .csproj or hit the solution root
            while (directory != null && directory.Length >= rootFolder.Length)
            {
                var projectFile = Directory.EnumerateFiles(directory, "*.csproj").FirstOrDefault();
                if (projectFile != null)
                {
                    return Path.GetFileNameWithoutExtension(projectFile);
                }
                directory = Directory.GetParent(directory)?.FullName;
            }

            return "Global_Frontend"; // Fallback if no project is found
        }


        public async Task AnalyzeDotNetProjects(string solutionPath)
        {

            var gitInfo = GetGitContext(solutionPath);
            OnProgress($"Branch: {gitInfo.Branch} ");
            OnProgress($"CommitHash: {gitInfo.CommitHash} ");

            OnProgress("Initializing Workspace...");

            var properties = new Dictionary<string, string>
            {
                // Tells MSBuild to skip the BCL Build check during analysis
                { "SkipMicrosoftBclBuildImportCheck", "true" },
                { "Configuration", "Debug" },
                { "Platform", "AnyCPU" }
            };

            using (var workspace = Microsoft.CodeAnalysis.MSBuild.MSBuildWorkspace.Create(properties))
            {
                workspace.WorkspaceFailed += (s, e) => OnProgress($"[MSBuild Warning] {e.Diagnostic.Message}");

                OnProgress("Opening Solution (this may take a few minutes)...");

                var solution = await workspace.OpenSolutionAsync(solutionPath);

                var projects = solution.Projects.ToList();
                OnProgress($"Solution loaded with {projects.Count} projects. Starting analysis...");

                for (int i = 0; i < projects.Count; i++)
                {
                    var project = projects[i];
                    int percentage = (int)((double)(i + 1) / projects.Count * 100);

                    if (IsTestProject(project))
                    {
                        OnProgress($"[Skipping] {project.Name} - Identified as a Test Project.");
                        continue;
                    }

                    OnProgress($"Analyzing Project: {project.Name}", percentage);

                    var compilation = await project.GetCompilationAsync();
                    if (compilation == null) continue;

                    foreach (var document in project.Documents)
                    {
                        var model = await document.GetSemanticModelAsync();
                        var root = await document.GetSyntaxRootAsync();
                        if (model == null || root == null) continue;

                        string filePath = document.FilePath;

                        foreach (var syntaxNode in root.DescendantNodes())
                        {
                            if (syntaxNode is ClassDeclarationSyntax classDecl)
                            {
                                ProcessClassDeclaration(classDecl, model, project.Name, filePath);
                            }
                            else if (syntaxNode is MethodDeclarationSyntax methodDecl)
                            {
                                ProcessMethodDeclaration(methodDecl, model, project.Name, filePath);
                            }
                            else if (syntaxNode is InvocationExpressionSyntax invocation)
                            {
                                ProcessInvocationExpression(invocation, model, project.Name);
                            }
                        }
                    }
                }

                OnProgress("Analysis Complete.", 100);
               // OnProgress("Saving to DB.");
               // _repository.SaveAnalysis(gitInfo, Nodes, Edges);
               // OnProgress("Saving to DB Complete.");
            }
        }

        public static RunContext GetGitContext(string solutionPath)
        {
            // Start at the folder containing the solution file
            string currentPath = Path.GetDirectoryName(solutionPath);

            while (currentPath != null)
            {
                try
                {
                    // LibGit2Sharp will throw a RepositoryNotFoundException if .git isn't here
                    using (var repo = new LibGit2Sharp.Repository(currentPath))
                    {
                        return new RunContext
                        {
                            Branch = repo.Head.FriendlyName,
                            SolutionPath = solutionPath,
                            CommitHash = repo.Head.Tip.Sha.Substring(0, 8)
                        };
                    }
                }
                catch (LibGit2Sharp.RepositoryNotFoundException)
                {
                    // Go up one level and try again
                    var parent = Directory.GetParent(currentPath);
                    currentPath = parent?.FullName;
                }
                catch (Exception)
                {
                    // If something else goes wrong, break the loop and fall back
                    break;
                }
            }

            // Fallback if no .git folder is found in the entire tree
            return new RunContext
            {
                Branch = "Unknown",
                CommitHash = DateTime.Now.ToString("yyyyMMdd")
            };
        }

        private bool IsTestProject(Project project)
        {
            // Define the "red flags" for testing frameworks
            var testFrameworks = new[]
            {
        "nunit.framework",
        "xunit.core",
        "Microsoft.VisualStudio.QualityTools",
        "Microsoft.VisualStudio.TestPlatform"
    };

            // Check if any of these exist in the project's metadata references
            return project.MetadataReferences.Any(reference =>
                testFrameworks.Any(framework =>
                    reference.Display.Contains(framework)));
        }

        public object CalculateCoupling()
        {
            // Calculate Ca, Ce and Instability per project
            return Nodes.Select(n => n.Project).Distinct()
                .Select(proj =>
                {
                    int ca = Edges.Count(e => e.TargetProject == proj && e.SourceProject != proj);
                    int ce = Edges.Count(e => e.SourceProject == proj && e.TargetProject != proj);
                    double instability = (ca + ce == 0) ? 0 : Math.Round((double)ce / (ca + ce), 2);
                    return new { Project = proj, Afferent = ca, Efferent = ce, Instability = instability };
                })
                .OrderByDescending(x => x.Efferent)
                .ToList();
        }

        public object GetClassComplexityReport()
        {
            return Nodes
                .Where(n => n.Type == "Method" && !string.IsNullOrEmpty(n.ParentID))
                .GroupBy(n => n.ParentID)
                .Select(g =>
                {
                    // Get the class node to retrieve its project name
                    var classNode = Nodes.FirstOrDefault(n => n.ID == g.Key);

                    return new
                    {
                        Project = classNode?.Project ?? "Unknown",
                        ClassName = g.Key,
                        Methods = g.Count(),
                        TotalComplexity = g.Sum(m => m.CyclomaticComplexity),
                        MaxMethodComplexity = g.Max(m => m.CyclomaticComplexity) // NEW: Find the single hardest method
                    };
                })
                .OrderByDescending(x => x.TotalComplexity)
                .ToList();
        }

        private void ProcessClassDeclaration(ClassDeclarationSyntax node, SemanticModel model, string projectName, string filePath)
        {

            var symbol = model.GetDeclaredSymbol(node) as INamedTypeSymbol;
            if (ShouldIgnore(symbol)) return;

            Nodes.Add(new Node
            {
                ID = symbol.ToDisplayString(),
                Type = "Class",
                Name = symbol.Name,
                Namespace = GetFullNamespace(symbol),
                Project = projectName,
                FilePath = filePath,
                SLOC = CalculateSLOC(node),
                DIT = CalculateDIT(symbol)
            });

            if (symbol.BaseType != null && symbol.BaseType.SpecialType != SpecialType.None && !ShouldIgnore(symbol.BaseType))
            {
                Edges.Add(
                    new Edge 
                    { 
                        SourceID = symbol.ToDisplayString(), 
                        TargetID = symbol.BaseType.ToDisplayString(), 
                        Relationship = "EXTENDS", 
                        SourceProject = projectName, 
                        TargetProject = symbol.BaseType.ContainingAssembly.Name 
                    });
            }

        }

        private void ProcessInvocationExpression(InvocationExpressionSyntax node, SemanticModel model, string projectName)
        {
            var target = model.GetSymbolInfo(node).Symbol as IMethodSymbol;
            if (ShouldIgnore(target)) return;

            var caller = node.Ancestors().OfType<MethodDeclarationSyntax>().FirstOrDefault();
            var callerSymbol = caller != null ? model.GetDeclaredSymbol(caller) : null;

            if (target != null && callerSymbol != null)
            {
                string targetProject = target.ContainingAssembly?.Name ?? "Unknown";
                string relationship = (targetProject != projectName) ? "EXTERNAL_CALL" : "INTERNAL_CALL";

                if (!ShouldIgnore(targetProject) && !ShouldIgnore(projectName))
                {
                    Edges.Add(new Edge
                    {
                        SourceID = callerSymbol.ToDisplayString(),
                        TargetID = target.ToDisplayString(),
                        Relationship = relationship,
                        SourceProject = projectName,
                        SourceName = callerSymbol.Name,
                        TargetName = target.Name,
                        TargetProject = targetProject,
                        SourceType = callerSymbol.Kind.ToString(),
                        TargetType = target.Kind.ToString()
                    });
                }
            }
        }

        //private void ProcessMethodDeclaration(MethodDeclarationSyntax node, SemanticModel model, string projectName, string filePath)
        //{
        //    var symbol = model.GetDeclaredSymbol(node) as IMethodSymbol;
        //    if (ShouldIgnore(symbol)) return;

        //    // Find the containing class symbol
        //    var classNode = node.Ancestors().OfType<ClassDeclarationSyntax>().FirstOrDefault();
        //    var classSymbol = classNode != null ? model.GetDeclaredSymbol(classNode) : null;
        //    // Enhanced Cyclomatic Complexity
        //    var (cyc, path) = CalculateComplexity(node);

        //    // Determine if this is an API Endpoint
        //    var routeAttr = symbol.GetAttributes().FirstOrDefault(a =>
        //        a.AttributeClass.Name.Contains("Route") ||
        //        a.AttributeClass.Name.Contains("Http"));

        //    string nodeType = (routeAttr != null) ? "Endpoint" : "Method";
        //    string route = null;
        //    string httpVerb = null;

        //    if (routeAttr != null)
        //    {
        //        route = routeAttr.ConstructorArguments.FirstOrDefault().Value?.ToString() ?? "/";
        //        httpVerb = routeAttr.AttributeClass.Name.Replace("Attribute", "").Replace("Http", "").ToUpper();
        //        if (httpVerb == "ROUTE") httpVerb = "GET"; // Default to GET if only [Route] is used
        //    }


        //    Nodes.Add(new Node
        //    {
        //        ID = symbol.ToDisplayString(),
        //        Type = "Method",
        //        Name = symbol.Name,
        //        Project = projectName,
        //        CyclomaticComplexity = cyc,
        //        PathComplexity = path,
        //        SLOC = CalculateSLOC(node),
        //        DIT = CalculateDIT(classSymbol),
        //        ParentID = classSymbol?.ToDisplayString(), // Link created here
        //        FilePath = filePath,
        //        Route = route,      
        //        HttpMethod = httpVerb
        //    });
        //}

        private void ProcessMethodDeclaration(MethodDeclarationSyntax node, SemanticModel model, string projectName, string filePath)
        {
            var symbol = model.GetDeclaredSymbol(node) as IMethodSymbol;
            if (ShouldIgnore(symbol)) return;

            // Find the containing class symbol
            var classNode = node.Ancestors().OfType<ClassDeclarationSyntax>().FirstOrDefault();
            var classSymbol = classNode != null ? model.GetDeclaredSymbol(classNode) : null;

            // Enhanced Cyclomatic Complexity
            var (cyc, path) = CalculateComplexity(node);

            // Determine if this is an API Endpoint
            var routeAttr = symbol.GetAttributes().FirstOrDefault(a =>
                a.AttributeClass.Name.Contains("Route") ||
                a.AttributeClass.Name.Contains("Http"));

            string nodeType = (routeAttr != null) ? "Endpoint" : "Method";
            string route = null;
            string httpVerb = null;

            if (routeAttr != null)
            {
                route = routeAttr.ConstructorArguments.FirstOrDefault().Value?.ToString() ?? "/";
                httpVerb = routeAttr.AttributeClass.Name.Replace("Attribute", "").Replace("Http", "").ToUpper();
                if (httpVerb == "ROUTE") httpVerb = "GET";
            }

            // Create the Node object
            var methodNode = new Node
            {
                ID = symbol.ToDisplayString(),
                Type = nodeType, // Use the detected type (Method vs Endpoint)
                Name = symbol.Name,
                Project = projectName,
                CyclomaticComplexity = cyc,
                PathComplexity = path,
                SLOC = CalculateSLOC(node),
                DIT = CalculateDIT(classSymbol),
                ParentID = classSymbol?.ToDisplayString(),
                FilePath = filePath,
                Route = route,
                HttpMethod = httpVerb
            };

            // If it's an endpoint, extract the parameter/return interface
            if (nodeType == "Endpoint")
            {
                ExtractApiInterface(node, model, methodNode);
            }

            Nodes.Add(methodNode);
        }

        private void ExtractApiInterface(MethodDeclarationSyntax node, SemanticModel model, Node methodNode)
        {
            var symbol = model.GetDeclaredSymbol(node) as IMethodSymbol;
            if (symbol == null) return;

            // 1. Capture the Return Type
            methodNode.ReturnType = symbol.ReturnType.ToDisplayString();

            // 2. Capture Parameters
            foreach (var parameter in symbol.Parameters)
            {
                var sourceAttr = parameter.GetAttributes().FirstOrDefault(a =>
                    a.AttributeClass.Name.StartsWith("From")); // [FromQuery], [FromBody], etc.

                methodNode.Parameters.Add(new ApiParameter
                {
                    Name = parameter.Name,
                    Type = parameter.Type.ToDisplayString(),
                    IsOptional = parameter.IsOptional,
                    Source = sourceAttr?.AttributeClass.Name.Replace("Attribute", "") ?? "Default"
                });
            }
        }

        private (int Cyclomatic, int Path) CalculateComplexity(MethodDeclarationSyntax node)
        {
            var descendantNodes = node.DescendantNodes().ToList();

            // 1. Cyclomatic: 1 + number of decision points
            int decisionPoints = descendantNodes.Count(n =>
                n is IfStatementSyntax ||
                n is WhileStatementSyntax ||
                n is ForStatementSyntax ||
                n is ForEachStatementSyntax ||
                n is CaseSwitchLabelSyntax ||
                n is ConditionalExpressionSyntax || // The '?' ternary
                n is CatchClauseSyntax);

            int cyclomatic = decisionPoints + 1;

            // 2. Path-based: Simplified approximation of independent paths
            // Each 'if', 'else', or 'switch' branch adds a path option
            int pathPoints = descendantNodes.Count(n =>
                n is IfStatementSyntax ||
                n is ElseClauseSyntax ||
                n is CaseSwitchLabelSyntax ||
                n is CatchClauseSyntax ||
                n is ConditionalExpressionSyntax);

            int pathBased = pathPoints + 1;

            return (cyclomatic, pathBased);
        }

        bool ShouldIgnore(ISymbol symbol)
        {
            if (symbol == null) return true;
            string fullName = symbol.ToDisplayString();
            return this.ShouldIgnore(fullName);
        }

        bool ShouldIgnore(string fullName)
        {
            return this.IgnoreList.Any(ignore => fullName.StartsWith(ignore, StringComparison.OrdinalIgnoreCase));
        }
        private string GetFullNamespace(ISymbol symbol)
        {
            if (symbol?.ContainingNamespace == null || symbol.ContainingNamespace.IsGlobalNamespace)
                return "Global";

            return symbol.ContainingNamespace.ToDisplayString();
        }

        public object GetNamespaceReport()
        {
            return Nodes
                .Where(n => n.Type == "Class")
                .GroupBy(n => n.Namespace)
                .Select(g => new
                {
                    Namespace = g.Key,
                    ClassCount = g.Count(),
                    Project = g.First().Project // Shows which project primarily owns this namespace
                })
                .OrderBy(x => x.Namespace)
                .ToList();
        }

        public void ExportToCsv(string targetFolder)
        {
            if (!Directory.Exists(targetFolder)) Directory.CreateDirectory(targetFolder);

            // 1. Export Nodes (Classes and Methods)
            var nodeLines = new List<string> { "\"ID\",\"Type\",\"Name\",\"Namespace\",\"Project\",\"Complexity\",\"FilePath\"" };
            nodeLines.AddRange(Nodes.Select(n =>
                $"\"{Escape(n.ID)}\",\"{n.Type}\",\"{Escape(n.Name)}\",\"{Escape(n.Namespace)}\",\"{Escape(n.Project)}\",\"{n.CyclomaticComplexity}\",\"{Escape(n.FilePath)}\""));
            File.WriteAllLines(Path.Combine(targetFolder, "nodes.csv"), nodeLines, Encoding.UTF8);

            // 2. Export Edges (Relationships)
            var edgeLines = new List<string> { "\"Source\",\"Target\",\"Relationship\",\"SourceProject\",\"TargetProject\"" };
            edgeLines.AddRange(Edges.Select(e =>
                $"\"{Escape(e.SourceID)}\",\"{Escape(e.TargetID)}\",\"{e.Relationship}\",\"{Escape(e.SourceProject)}\",\"{Escape(e.TargetProject)}\""));
            File.WriteAllLines(Path.Combine(targetFolder, "edges.csv"), edgeLines, Encoding.UTF8);

            // 3. Export Project Coupling Metrics
            ExportCouplingMetrics(targetFolder);
        }

        private void ExportCouplingMetrics(string targetFolder)
        {
            var projectList = Nodes.Select(n => n.Project).Distinct().ToList();
            var metricsLines = new List<string> { "\"Project\",\"Afferent (Incoming)\",\"Efferent (Outgoing)\",\"Instability Index\"" };

            foreach (var proj in projectList)
            {
                // Ca: Number of external projects that depend on THIS project
                int ca = Edges.Count(e => e.TargetProject == proj && e.SourceProject != proj);
                // Ce: Number of external projects THIS project depends on
                int ce = Edges.Count(e => e.SourceProject == proj && e.TargetProject != proj);

                double instability = (ca + ce == 0) ? 0 : Math.Round((double)ce / (ca + ce), 2);

                metricsLines.Add($"\"{Escape(proj)}\",\"{ca}\",\"{ce}\",\"{instability}\"");
            }
            File.WriteAllLines(Path.Combine(targetFolder, "project_metrics.csv"), metricsLines, Encoding.UTF8);
        }

        // Helper to handle double quotes inside strings (CSV standard)
        private string Escape(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("\"", "\"\"");
        }

        private int CalculateSLOC(SyntaxNode node)
        {
            var lineSpan = node.SyntaxTree.GetLineSpan(node.Span);
            return lineSpan.EndLinePosition.Line - lineSpan.StartLinePosition.Line + 1;
        }

        private int CalculateDIT(INamedTypeSymbol symbol)
        {
            if (symbol == null) return 0;
            int depth = 0;
            var current = symbol.BaseType;
            while (current != null && current.SpecialType != SpecialType.System_Object)
            {
                depth++;
                current = current.BaseType;
            }
            return depth;
        }



        public object GetPackageMetricsReport()
        {
            return Nodes
                .GroupBy(n => n.Namespace)
                .Select(g => new
                {
                    Package = g.Key,
                    ClassCount = g.Count(n => n.Type == "Class"),               // Metric #1
                    TotalSLOC = g.Sum(n => n.SLOC),                            // Metric #2
                    AvgCyclomaticComplexity = Math.Round(g.Average(n => n.CyclomaticComplexity), 2), // Metric #3
                    AvgPathComplexity = Math.Round(g.Average(n => n.PathComplexity), 2), // Metric #3
                    MaxDIT = g.Max(n => n.DIT),                                 // Metric #4
                    Afferent = Edges.Count(e => e.TargetProject == g.First().Project && e.SourceProject != g.First().Project), // Metric #6
                    Efferent = Edges.Count(e => e.SourceProject == g.First().Project && e.TargetProject != g.First().Project)  // Metric #7
                })
                .OrderByDescending(x => x.TotalSLOC)
                .ToList();
        }

    }
}
