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