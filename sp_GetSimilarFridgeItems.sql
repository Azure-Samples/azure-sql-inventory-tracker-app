CREATE PROCEDURE sp_GetSimilarFridgeItems
    @Input VARCHAR(100),
    @Threshold TINYINT = 80
AS
BEGIN
    SET NOCOUNT ON;

    SELECT 
        item,
        @Input AS input,
        EDIT_DISTANCE_SIMILARITY(LOWER(item), LOWER(@Input)) AS Similarity
    FROM 
        fridge_items_lexicon
    WHERE 
        EDIT_DISTANCE_SIMILARITY(LOWER(item), LOWER(@Input)) >= @Threshold
    ORDER BY 
        Similarity DESC;
END;
