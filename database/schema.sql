-- InventoryTrackerApp database schema bootstrap
-- Run this script against your Azure SQL Database (or local SQL Server)
-- to recreate the tables, indexes, seed data, and stored procedures
-- referenced by the application.

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/*
    Database objects summary
    ------------------------
    - InventoryItems table: stores user inventory with optional categories/expiration dates
    - fridge_items_lexicon table: source list for fuzzy matching incoming products
    - sp_GetSimilarFridgeItems      stored procedure (single item lookup)
    - sp_GetSimilarFridgeItemsBatch stored procedure (batch lookup)
*/

IF OBJECT_ID(N'dbo.sp_GetSimilarFridgeItemsBatch', N'P') IS NOT NULL
    DROP PROCEDURE dbo.sp_GetSimilarFridgeItemsBatch;
GO

IF OBJECT_ID(N'dbo.sp_GetSimilarFridgeItems', N'P') IS NOT NULL
    DROP PROCEDURE dbo.sp_GetSimilarFridgeItems;
GO

IF OBJECT_ID(N'dbo.InventoryItems', N'U') IS NOT NULL
    DROP TABLE dbo.InventoryItems;
GO

IF OBJECT_ID(N'dbo.fridge_items_lexicon', N'U') IS NOT NULL
    DROP TABLE dbo.fridge_items_lexicon;
GO

CREATE TABLE dbo.InventoryItems
(
    Id              INT             IDENTITY(1,1) PRIMARY KEY,
    Name            NVARCHAR(200)   NOT NULL,
    Created         DATETIME2(0)    NOT NULL CONSTRAINT DF_InventoryItems_Created DEFAULT (SYSUTCDATETIME()),
    Category        NVARCHAR(100)   NULL,
    ExpirationDate  DATETIME2(0)    NULL
);
GO

CREATE TABLE dbo.fridge_items_lexicon
(
    Id          INT            IDENTITY(1,1) PRIMARY KEY,
    Item        NVARCHAR(200)  NOT NULL,
    Category    NVARCHAR(100)  NULL
);
GO

CREATE UNIQUE INDEX UX_fridge_items_lexicon_Item
    ON dbo.fridge_items_lexicon(Item);
GO

-- Optional seed data for the lexicon table. Adjust as needed.
INSERT INTO dbo.fridge_items_lexicon (Item, Category)
VALUES
    (N'Milk',           N'Dairy'),
    (N'Butter',         N'Dairy'),
    (N'Yogurt',         N'Dairy'),
    (N'Cheese',         N'Dairy'),
    (N'Orange Juice',   N'Beverage'),
    (N'Soft Drink',     N'Beverage'),
    (N'Salad Dressing', N'Condiment'),
    (N'Ketchup',        N'Condiment'),
    (N'Mayonnaise',     N'Condiment'),
    (N'Mustard',        N'Condiment'),
    (N'Soy Sauce',      N'Condiment'),
    (N'Pickles',        N'Condiment'),
    (N'Deli Meat',      N'Protein'),
    (N'Hummus',         N'Spread'),
    (N'Sour Cream',     N'Dairy'),
    (N'Cream Cheese',   N'Dairy');
GO

CREATE PROCEDURE dbo.sp_GetSimilarFridgeItems
    @Input NVARCHAR(100)
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @Matches TABLE
    (
        Item        NVARCHAR(200),
        Category    NVARCHAR(100) NULL,
        Similarity  INT,
        RowNum      INT
    );

    INSERT INTO @Matches (Item, Category, Similarity, RowNum)
    SELECT TOP (3)
        l.Item,
        l.Category,
        CAST(EDIT_DISTANCE_SIMILARITY(LOWER(l.Item), LOWER(@Input)) AS INT) AS Similarity,
        ROW_NUMBER() OVER (ORDER BY EDIT_DISTANCE_SIMILARITY(LOWER(l.Item), LOWER(@Input)) DESC) AS RowNum
    FROM dbo.fridge_items_lexicon AS l
    ORDER BY Similarity DESC;

    IF EXISTS (SELECT 1 FROM @Matches WHERE Similarity >= 80)
    BEGIN
        SELECT TOP (1)
            Item,
            Category,
            Similarity,
            'match' AS MatchType
        FROM @Matches
        WHERE Similarity >= 80
        ORDER BY Similarity DESC;
    END
    ELSE IF EXISTS (SELECT 1 FROM @Matches WHERE Similarity BETWEEN 60 AND 79)
    BEGIN
        SELECT
            Item,
            Category,
            Similarity,
            'suggestion' AS MatchType
        FROM @Matches
        WHERE Similarity BETWEEN 60 AND 79
        ORDER BY Similarity DESC, RowNum ASC;
    END
    -- Otherwise return nothing below 0.60
END;
GO

-- Canonical product catalog
CREATE TABLE dbo.KnownItems (
  Id INT IDENTITY(1,1) PRIMARY KEY,
  CanonicalName NVARCHAR(200) NOT NULL UNIQUE,
  Category NVARCHAR(100) NOT NULL,
  -- Optional governance
  IsActive BIT NOT NULL DEFAULT 1,
  CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME()
);
CREATE INDEX IX_KnownItems_Name ON dbo.KnownItems(CanonicalName);

-- Raw-to-canonical synonyms (aliases)
CREATE TABLE dbo.ItemSynonyms (
  Id INT IDENTITY(1,1) PRIMARY KEY,
  Raw NVARCHAR(200) NOT NULL UNIQUE,       -- exact normalized raw text you matched
  CanonicalId INT NOT NULL,                -- FK to KnownItems.Id
  Source NVARCHAR(50) NOT NULL,            -- 'user','ocr','llm','rule'
  Confidence DECIMAL(4,3) NULL,            -- 0–1, if you have it
  CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
  LastSeenAt DATETIME2 NULL,
  CONSTRAINT FK_ItemSynonyms_KnownItems
    FOREIGN KEY (CanonicalId) REFERENCES dbo.KnownItems(Id)
);
CREATE INDEX IX_ItemSynonyms_CanonicalId ON dbo.ItemSynonyms(CanonicalId);


CREATE PROCEDURE dbo.SynonymResolve
  @Raw NVARCHAR(200)
AS
BEGIN
  SET NOCOUNT ON;

  -- touch last-seen (cheap; harmless if no row)
  UPDATE dbo.ItemSynonyms SET LastSeenAt = SYSUTCDATETIME() WHERE Raw = @Raw;

  SELECT TOP(1)
    k.Id            AS CanonicalId,
    k.CanonicalName AS CanonicalName,
    k.Category      AS Category,
    CAST(1.0 AS DECIMAL(4,3)) AS Score,
    CAST(1 AS BIT)            AS FromCache
  FROM dbo.ItemSynonyms s
  JOIN dbo.KnownItems  k ON k.Id = s.CanonicalId
  WHERE s.Raw = @Raw AND k.IsActive = 1;
END

CREATE PROCEDURE dbo.LexiconFuzzyResolve
  @ProductCore NVARCHAR(200)  -- generic label after normalization, e.g., 'greek yogurt'
AS
BEGIN
  SET NOCOUNT ON;

  ;WITH Candidates AS (
    SELECT TOP (20) k.Id, k.CanonicalName, k.Category
    FROM dbo.KnownItems k
    WHERE k.IsActive = 1 AND (
      k.CanonicalName LIKE LEFT(@ProductCore, 3) + '%' OR
      DIFFERENCE(k.CanonicalName, @ProductCore) >= 3
    )
    ORDER BY k.CanonicalName
  )
  SELECT TOP (1)
    c.Id            AS CanonicalId,
    c.CanonicalName AS CanonicalName,
    c.Category      AS Category,
    EDIT_DISTANCE_SIMILARITY(@ProductCore, c.CanonicalName) AS Score,
    CAST(0 AS BIT)  AS FromCache
  FROM Candidates c
  ORDER BY Score DESC;
END

CREATE PROCEDURE dbo.UpsertSynonym
  @Raw NVARCHAR(200),
  @CanonicalId INT,
  @Source NVARCHAR(50),
  @Confidence DECIMAL(4,3)
AS
BEGIN
  SET NOCOUNT ON;

  MERGE dbo.ItemSynonyms AS target
  USING (SELECT @Raw AS Raw, @CanonicalId AS CanonicalId, @Source AS Source, @Confidence AS Confidence) AS src
  ON target.Raw = src.Raw
  WHEN MATCHED THEN
    UPDATE SET CanonicalId = src.CanonicalId, Confidence = src.Confidence, LastSeenAt = SYSUTCDATETIME()
  WHEN NOT MATCHED THEN
    INSERT (Raw, CanonicalId, Source, Confidence, LastSeenAt)
    VALUES (src.Raw, src.CanonicalId, src.Source, src.Confidence, SYSUTCDATETIME());
END

INSERT INTO dbo.KnownItems (CanonicalName, Category) VALUES
 (N'Milk', N'Dairy'),
 (N'Yogurt, Greek, Plain', N'Dairy'),
 (N'Butter', N'Dairy'),
 (N'Cream Cheese', N'Dairy'),
 (N'Ketchup', N'Condiment'),
 (N'Mustard', N'Condiment'),
 (N'Mayonnaise', N'Condiment'),
 (N'Orange Juice', N'Beverage'),
 (N'Hummus', N'Spread');