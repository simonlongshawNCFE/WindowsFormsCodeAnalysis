-- 1. Create the AnalysisRuns table to track context
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'AnalysisRuns')
BEGIN
    CREATE TABLE AnalysisRuns (
        Branch NVARCHAR(255) NOT NULL,
        CommitHash NVARCHAR(50) NOT NULL,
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
        ClassID NVARCHAR(500) NOT NULL, -- Fully qualified name
        ClassName NVARCHAR(255),
        [Namespace] NVARCHAR(500),
        Project NVARCHAR(255),
        FilePath NVARCHAR(MAX),
        DIT INT, -- Depth of Inheritance Tree
        CONSTRAINT PK_NodeClasses PRIMARY KEY (Branch, CommitHash, ClassID),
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
        MethodID NVARCHAR(500) NOT NULL,
        ParentClassID NVARCHAR(500),
        MethodName NVARCHAR(255),
        CyclomaticComplexity INT, -- Decision-based
        PathComplexity INT,       -- Combinatorial
        SLOC INT,                 -- Source Lines of Code
        CONSTRAINT PK_NodeMethods PRIMARY KEY (Branch, CommitHash, MethodID),
        CONSTRAINT FK_NodeMethods_Classes FOREIGN KEY (Branch, CommitHash, ParentClassID) 
            REFERENCES NodeClasses (Branch, CommitHash, ClassID)
    );
END

-- 4. Create the Edges table
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Edges')
BEGIN
    CREATE TABLE Edges (
        Branch NVARCHAR(255) NOT NULL,
        CommitHash NVARCHAR(50) NOT NULL,
        SourceID NVARCHAR(500) NOT NULL,
        TargetID NVARCHAR(500) NOT NULL,
        Relationship NVARCHAR(50) NOT NULL, -- e.g., 'CALLS', 'EXTENDS'
        SourceProject NVARCHAR(255),
        TargetProject NVARCHAR(255),
        CONSTRAINT PK_Edges PRIMARY KEY (Branch, CommitHash, SourceID, TargetID, Relationship),
        CONSTRAINT FK_Edges_Runs FOREIGN KEY (Branch, CommitHash) 
            REFERENCES AnalysisRuns (Branch, CommitHash)
    );
END