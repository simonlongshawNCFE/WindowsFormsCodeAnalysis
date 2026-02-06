  Declare  @delBranch varchar (50) = 'master' 
    Declare  @delCommitHash varchar (50) = '7960f7e2 no' 

delete from [dbo].[Edges] where [Branch] = @delBranch and [CommitHash] = @delCommitHash
delete from [dbo].[NodeMethods] where [Branch] = @delBranch and [CommitHash] = @delCommitHash
delete from dbo.NodeClasses where [Branch] = @delBranch and [CommitHash] = @delCommitHash
delete from dbo.AnalysisRuns where [Branch] = @delBranch and [CommitHash] = @delCommitHash

  Declare  @Branch varchar (50) = 'users/adam/fixing-packages' 
    Declare  @CommitHash varchar (50) = 'e06c941a' 

SELECT case when [Branch] = @Branch and [CommitHash] = @CommitHash then 1 else 0 end as Selected , *   FROM [Local].[dbo].[AnalysisRuns] 
  SELECT  *  FROM [Local].[dbo].[Edges] where [Branch] = @Branch and [CommitHash] = @CommitHash

  SELECT *   FROM [Local].[dbo].[NodeClasses] where [Branch] = @Branch and [CommitHash] = @CommitHash

  SELECT  *  FROM [Local].[dbo].[NodeMethods] where [Branch] = @Branch and [CommitHash] = @CommitHash


  SELECT 
    [Namespace],
    COUNT(DISTINCT ClassHash) AS ClassCount,
    SUM(SLOC) AS TotalLinesOfCode,
    AVG(CyclomaticComplexity) AS AvgCyclomatic,
    MAX(PathComplexity) AS MaxPathComplexity
FROM NodeMethods m
JOIN NodeClasses c ON m.ParentClassHash = c.ClassHash 
    AND m.Branch = c.Branch AND m.CommitHash = c.CommitHash
WHERE m.Branch = @Branch AND m.CommitHash = @CommitHash
GROUP BY [Namespace]
ORDER BY TotalLinesOfCode DESC;



  ;WITH ProjectCoupling AS (
    SELECT 
        TargetProject AS Project,
        COUNT(DISTINCT SourceProject) AS Ca -- Afferent: Who depends on me?
    FROM Edges
    WHERE SourceProject <> TargetProject AND Branch = @Branch AND CommitHash = @CommitHash
    GROUP BY TargetProject
),
EfferentCoupling AS (
    SELECT 
        SourceProject AS Project,
        COUNT(DISTINCT TargetProject) AS Ce -- Efferent: Who do I depend on?
    FROM Edges
    WHERE SourceProject <> TargetProject AND Branch = @Branch AND CommitHash = @CommitHash
    GROUP BY SourceProject
)
SELECT 
    p.Project,
    ISNULL(p.Ca, 0) AS Afferent,
    ISNULL(e.Ce, 0) AS Efferent,
    CAST(ISNULL(e.Ce, 0) AS FLOAT) / NULLIF((ISNULL(p.Ca, 0) + ISNULL(e.Ce, 0)), 0) AS InstabilityIndex
FROM ProjectCoupling p
FULL OUTER JOIN EfferentCoupling e ON p.Project = e.Project;



  SELECT TOP 10
    c.ClassName,
    c.[Namespace],
    SUM(m.CyclomaticComplexity) AS TotalWMC, -- Weighted Methods per Class
    COUNT(e.SourceID) AS IncomingCalls -- How often this class is targeted
FROM NodeClasses c
JOIN NodeMethods m ON c.ClassHash = m.ParentClassHash
LEFT JOIN Edges e ON c.ClassID = e.TargetID
WHERE c.Branch = @Branch AND c.CommitHash = @CommitHash
GROUP BY c.ClassName, c.[Namespace]
ORDER BY TotalWMC DESC, IncomingCalls DESC;



