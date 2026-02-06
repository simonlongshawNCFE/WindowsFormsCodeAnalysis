using Dapper;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;


namespace WindowsFormsCodeAnalysis
{

    public class CodeAnalysisRepository
    {
        private readonly string _connectionString;

        public CodeAnalysisRepository(string connectionString)
        {
            _connectionString = connectionString;
        }

        public void SaveAnalysis(RunContext context, List<Node> nodes, List<Edge> edges)
        {
            using (var conn = new SqlConnection(_connectionString))
            {
               // await conn.OpenAsync();
                conn.Open();
                using (var trans = conn.BeginTransaction())
                {
                    try
                    {
                        // 1. Save the Run Context
                        string runSql = @"
                        IF NOT EXISTS (SELECT 1 FROM AnalysisRuns WHERE Branch = @Branch AND CommitHash = @CommitHash)
                        INSERT INTO AnalysisRuns (Branch, CommitHash,SolutionPath, ScanDate) VALUES (@Branch, @CommitHash, @SolutionPath, GETDATE())";
                        ////await conn.ExecuteAsync(runSql, context, trans);
                        conn.Execute(runSql, context, trans);

                        // 2. Save Classes
                        var classes = nodes.Where(n => n.Type == "Class").ToList();
                        string classSql = @"
                        MERGE INTO NodeClasses AS Target
                        USING (SELECT @Branch, @Commit, @Hash, @ID, @Name, @Namespace, @Proj, @Path, @DIT) 
                        AS Source (Branch, CommitHash, ClassHash, ClassID, ClassName, [Namespace], Project, FilePath, DIT)
                        ON Target.Branch = Source.Branch AND Target.CommitHash = Source.CommitHash AND Target.ClassHash = Source.ClassHash
                        WHEN MATCHED THEN UPDATE SET ClassName = Source.ClassName, DIT = Source.DIT
                        WHEN NOT MATCHED THEN INSERT (Branch, CommitHash, ClassHash, ClassID, ClassName, [Namespace], Project, FilePath, DIT)
                        VALUES (Source.Branch, Source.CommitHash, Source.ClassHash, Source.ClassID, Source.ClassName, Source.Namespace, Source.Project, Source.FilePath, Source.DIT);";
                        foreach (var c in classes)
                        {
                            conn.Execute(classSql, new
                            {
                                context.Branch,
                                Commit = context.CommitHash,
                                Hash = GetHash(c.ID),
                                ID = c.ID,
                                Name = c.Name,
                                Namespace = c.Namespace,
                                Proj = c.Project,
                                Path = c.FilePath,
                                DIT = c.DIT
                            }, trans);
                        }

                        // 3. Save Methods
                        var methods = nodes.Where(n => n.Type == "Method").ToList();
                        var validMethods = methods.Where(m => classes.Any(c => c.ID == m.ParentID)).ToList();

                        string methodSql = @"
                        MERGE INTO NodeMethods AS Target
                        USING (SELECT @Branch, @Commit, @Hash, @ParentHash, @ID, @Name, @Cyc, @PathC, @SLOC)
                        AS Source (Branch, CommitHash, MethodHash, ParentClassHash, MethodID, MethodName, CyclomaticComplexity, PathComplexity, SLOC)
                        ON Target.Branch = Source.Branch AND Target.CommitHash = Source.CommitHash AND Target.MethodHash = Source.MethodHash
                        WHEN MATCHED THEN UPDATE SET CyclomaticComplexity = Source.CyclomaticComplexity, SLOC = Source.SLOC
                        WHEN NOT MATCHED THEN INSERT (Branch, CommitHash, MethodHash, ParentClassHash, MethodID, MethodName, CyclomaticComplexity, PathComplexity, SLOC)
                        VALUES (Source.Branch, Source.CommitHash, Source.MethodHash, Source.ParentClassHash, Source.MethodID, Source.MethodName, Source.CyclomaticComplexity, Source.PathComplexity, Source.SLOC);";

                        foreach (var m in validMethods)
                        {
                             conn.Execute(methodSql, new
                            {
                                context.Branch,
                                Commit = context.CommitHash,
                                Hash = GetHash(m.ID),
                                ParentHash = GetHash(m.ParentID),
                                ID = m.ID,
                                Name = m.Name,
                                Cyc = m.CyclomaticComplexity,
                                PathC = m.PathComplexity,
                                SLOC = m.SLOC
                            }, trans);
                        }

                        // 4. Save Edges (Relationships)
                        string edgeSql = @"
                        MERGE INTO Edges AS Target
                        USING (SELECT @Branch, @Commit, @Hash, @Source, @TargetID, @Rel, @SrcProj, @TgtProj)
                        AS Source (Branch, CommitHash, EdgeHash, SourceID, TargetID, Relationship, SourceProject, TargetProject)
                        ON Target.Branch = Source.Branch AND Target.CommitHash = Source.CommitHash AND Target.EdgeHash = Source.EdgeHash
                        WHEN NOT MATCHED THEN 
                            INSERT (Branch, CommitHash, EdgeHash, SourceID, TargetID, Relationship, SourceProject, TargetProject, SourceName, TargetName, SourceType, TargetType)
                            VALUES (Source.Branch, Source.CommitHash, Source.EdgeHash, Source.SourceID, Source.TargetID, Source.Relationship, Source.SourceProject, Source.TargetProject, Source.SourceName, Source.TargetName, Source.SourceType, Source.TargetType);";



                        foreach (var e in edges)
                        {
                            // EdgeHash is a combined hash of Source + Target + Relationship to ensure uniqueness
                            byte[] edgeHash = GetHash(e.SourceID + e.TargetID + e.Relationship);

                            conn.Execute(edgeSql, new
                            {
                                context.Branch,
                                Commit = context.CommitHash,
                                Hash = edgeHash,
                                Source = e.SourceID,
                                TargetID = e.TargetID,
                                Rel = e.Relationship,
                                SrcProj = e.SourceProject,
                                TgtProj = e.TargetProject
                            }, trans);
                        }

                        trans.Commit();
                    }
                    catch
                    {
                        trans.Rollback();
                        throw;
                    }
                }
            }
        }

        private byte[] GetHash(string input)
        {
            if (string.IsNullOrEmpty(input)) return new byte[32];
            using (var sha256 = SHA256.Create())
                return sha256.ComputeHash(Encoding.UTF8.GetBytes(input));
        }
    }
}
