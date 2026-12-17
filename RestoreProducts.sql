-- Запустите целиком в SSMS на (localdb)\MSSQLLocalDB.
USE [PharmacyStudy];
GO
SET XACT_ABORT ON;
IF DB_NAME() <> N'PharmacyStudy' OR OBJECT_ID(N'dbo.Products', N'U') IS NULL
    THROW 50002, N'Сначала установите базу через App/Schema.sql.', 1;

BEGIN TRANSACTION;
IF NOT EXISTS (SELECT 1 FROM dbo.Products WITH (UPDLOCK,HOLDLOCK))
BEGIN
    INSERT dbo.Categories(Name)
    SELECT v.Name FROM (VALUES(N'Витамины'),(N'Обезболивающие'),(N'Перевязочные')) v(Name)
    WHERE NOT EXISTS (SELECT 1 FROM dbo.Categories c WHERE c.Name=v.Name);
    INSERT dbo.Forms(Name)
    SELECT v.Name FROM (VALUES(N'Таблетки'),(N'Капсулы'),(N'Бинт')) v(Name)
    WHERE NOT EXISTS (SELECT 1 FROM dbo.Forms f WHERE f.Name=v.Name);
    IF NOT EXISTS (SELECT 1 FROM dbo.Countries WHERE Name=N'Россия')
        INSERT dbo.Countries(Name) VALUES(N'Россия');
    IF NOT EXISTS (SELECT 1 FROM dbo.Makers WHERE Name=N'Фарма')
        INSERT dbo.Makers(Name,CountryId) SELECT N'Фарма',Id FROM dbo.Countries WHERE Name=N'Россия';
    IF NOT EXISTS (SELECT 1 FROM dbo.Suppliers WHERE Name=N'Медснаб')
        INSERT dbo.Suppliers(Name) VALUES(N'Медснаб');

    INSERT dbo.Products(Name,CategoryId,FormId,MakerId,SupplierId,OldPrice,Discount,Stock)
    SELECT v.Title,c.Id,f.Id,m.Id,s.Id,v.BasePrice,v.Discount,v.Stock
    FROM (VALUES
        (N'Витамин D3 №60',N'Витамины',N'Капсулы',1500,20,10),
        (N'Парацетамол №10',N'Обезболивающие',N'Таблетки',85,0,40),
        (N'Бинт стерильный 5 м',N'Перевязочные',N'Бинт',50,0,1),
        (N'Витамин C №30',N'Витамины',N'Таблетки',1000,0,0)
    ) v(Title,CategoryName,FormName,BasePrice,Discount,Stock)
    JOIN dbo.Categories c ON c.Name=v.CategoryName
    JOIN dbo.Forms f ON f.Name=v.FormName
    JOIN dbo.Makers m ON m.Name=N'Фарма'
    JOIN dbo.Suppliers s ON s.Name=N'Медснаб';
    IF @@ROWCOUNT <> 4 THROW 50003, N'Проверьте справочники товаров.', 1;
END;
COMMIT TRANSACTION;
SELECT Id,Name,Price,Stock FROM dbo.Products ORDER BY Id;
