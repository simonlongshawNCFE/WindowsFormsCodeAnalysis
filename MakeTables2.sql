drop table [dbo].[Edges]
drop table [dbo].[NodeMethods]
drop table dbo.NodeClasses
drop table dbo.AnalysisRuns




-- 1. Create the AnalysisRuns table
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'AnalysisRuns')
BEGIN
    CREATE TABLE AnalysisRuns (
        Branch NVARCHAR(255) NOT NULL,
        CommitHash NVARCHAR(50) NOT NULL,
        SolutionPath NVARCHAR(MAX), -- The new column
        ScanDate DATETIME DEFAULT GETDATE(),
        CONSTRAINT PK_AnalysisRuns PRIMARY KEY (Branch, CommitHash)
    );
END

-- 2. Create the NodeClasses table
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'NodeClasses')
BEGIN
    CREATE TABLE NodeClasses (
        Branch NVARCHAR(255) NOT NULL,
        CommitHash NVARCHAR(50) NOT NULL,
        ClassHash VARBINARY(32) NOT NULL, -- SHA256 Hash of ClassID
        ClassID NVARCHAR(MAX) NOT NULL,    -- Full string stored safely
        ClassName NVARCHAR(255),
        [Namespace] NVARCHAR(500),
        Project NVARCHAR(255),
        FilePath NVARCHAR(MAX),
        DIT INT,
        CONSTRAINT PK_NodeClasses PRIMARY KEY (Branch, CommitHash, ClassHash),
        CONSTRAINT FK_NodeClasses_Runs FOREIGN KEY (Branch, CommitHash) 
            REFERENCES AnalysisRuns (Branch, CommitHash)
    );
END

-- 3. Create the NodeMethods table
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'NodeMethods')
BEGIN
    CREATE TABLE NodeMethods (
        Branch NVARCHAR(255) NOT NULL,
        CommitHash NVARCHAR(50) NOT NULL,
        MethodHash VARBINARY(32) NOT NULL, -- SHA256 Hash of MethodID
        ParentClassHash VARBINARY(32),     -- Link via Hash
        MethodID NVARCHAR(MAX) NOT NULL,
        MethodName NVARCHAR(255),
        CyclomaticComplexity INT,
        PathComplexity INT,
        SLOC INT,
        CONSTRAINT PK_NodeMethods PRIMARY KEY (Branch, CommitHash, MethodHash),
        CONSTRAINT FK_NodeMethods_Classes FOREIGN KEY (Branch, CommitHash, ParentClassHash) 
            REFERENCES NodeClasses (Branch, CommitHash, ClassHash)
    );
END

-- 4. Create the Edges table
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Edges')
BEGIN
    CREATE TABLE Edges (
        Branch NVARCHAR(255) NOT NULL,
        CommitHash NVARCHAR(50) NOT NULL,
        EdgeHash VARBINARY(32) NOT NULL, -- SHA256 of SourceID + TargetID + Relationship
        SourceID NVARCHAR(MAX) NOT NULL,
        TargetID NVARCHAR(MAX) NOT NULL,
        Relationship NVARCHAR(50) NOT NULL,
        SourceProject NVARCHAR(255),
        TargetProject NVARCHAR(255),
        SourceName NVARCHAR(255),
        TargetName NVARCHAR(255),
        SourceType NVARCHAR(255),
        TargetType NVARCHAR(255),
        CONSTRAINT PK_Edges PRIMARY KEY (Branch, CommitHash, EdgeHash),
        CONSTRAINT FK_Edges_Runs FOREIGN KEY (Branch, CommitHash) 
            REFERENCES AnalysisRuns (Branch, CommitHash)
    );
END