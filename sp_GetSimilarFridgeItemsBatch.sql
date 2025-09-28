CREATE PROCEDURE sp_GetSimilarFridgeItemsBatch
    @InputList VARCHAR(500),
    @Threshold TINYINT = 90
AS
BEGIN
    SET NOCOUNT ON;

    -- Split comma-separated list into a table
    WITH ProductInputs AS (
        SELECT TRIM(value) AS Input
        FROM STRING_SPLIT(@InputList, ',')
        WHERE TRIM(value) <> ''
    )
    SELECT TOP (1)
        s.Input,
        l.item,
        EDIT_DISTANCE_SIMILARITY(LOWER(l.item), LOWER(s.Input)) AS Similarity
    FROM 
        ProductInputs s
    CROSS APPLY 
        fridge_items_lexicon l
    WHERE 
        EDIT_DISTANCE_SIMILARITY(LOWER(l.item), LOWER(s.Input)) >= @Threshold
    ORDER BY 
        s.Input,
        Similarity DESC;
END;
