-- SSMS: (localdb)\MSSQLLocalDB • Запустите файл целиком (F5).
USE [master];
GO
IF DB_ID(N'PharmacyStudy') IS NULL
    EXEC(N'CREATE DATABASE [PharmacyStudy]');
GO
USE [PharmacyStudy];
GO
-- PharmacyStudy schema
SET XACT_ABORT ON;
IF DB_NAME() <> N'PharmacyStudy'
    THROW 50001, N'Выберите базу PharmacyStudy.', 1;
IF OBJECT_ID(N'dbo.Users', N'U') IS NOT NULL
BEGIN
    PRINT N'Существующая база сохранена без изменений.';
    RETURN;
END;
BEGIN TRANSACTION;
CREATE TABLE dbo.Roles(Id int IDENTITY PRIMARY KEY, Name nvarchar(100) NOT NULL UNIQUE, Ver rowversion);
INSERT dbo.Roles(Name) VALUES (N'Пользователь'),(N'Менеджер'),(N'Администратор');
CREATE TABLE dbo.Countries(Id int IDENTITY PRIMARY KEY, Name nvarchar(100) NOT NULL UNIQUE, Ver rowversion);
INSERT dbo.Countries(Name) VALUES (N'Россия'),(N'Индия');
CREATE TABLE dbo.Categories(Id int IDENTITY PRIMARY KEY, Name nvarchar(100) NOT NULL UNIQUE, Ver rowversion);
INSERT dbo.Categories(Name) VALUES (N'Витамины'),(N'Обезболивающие'),(N'Перевязочные');
CREATE TABLE dbo.Forms(Id int IDENTITY PRIMARY KEY, Name nvarchar(100) NOT NULL UNIQUE, Ver rowversion);
INSERT dbo.Forms(Name) VALUES (N'Таблетки'),(N'Капсулы'),(N'Бинт');
CREATE TABLE dbo.Suppliers(Id int IDENTITY PRIMARY KEY, Name nvarchar(100) NOT NULL UNIQUE, Ver rowversion);
INSERT dbo.Suppliers(Name) VALUES (N'Медснаб'),(N'ФармЛогистика');
CREATE TABLE dbo.Branches(Id int IDENTITY PRIMARY KEY, Name nvarchar(100) NOT NULL UNIQUE, Ver rowversion);
INSERT dbo.Branches(Name) VALUES (N'Центральная'),(N'Северная');
CREATE TABLE dbo.Statuses(Id int IDENTITY PRIMARY KEY, Name nvarchar(100) NOT NULL UNIQUE, Ver rowversion);
INSERT dbo.Statuses(Name) VALUES (N'Принят'),(N'Собирается'),(N'Готов'),(N'Выдан');
CREATE TABLE dbo.Makers(Id int IDENTITY PRIMARY KEY, Name nvarchar(100) NOT NULL UNIQUE,
 CountryId int NOT NULL REFERENCES dbo.Countries, Ver rowversion);
INSERT dbo.Makers(Name,CountryId) VALUES(N'Фарма',1),(N'Вита',2);
CREATE TABLE dbo.Users(Id int IDENTITY PRIMARY KEY, Person nvarchar(100) NOT NULL,
 Email nvarchar(100) NOT NULL UNIQUE, Phone nvarchar(12) NOT NULL UNIQUE,
 Secret char(96) NOT NULL, RoleId int NOT NULL DEFAULT 1 REFERENCES dbo.Roles, Ver rowversion);
CREATE TABLE dbo.Products(Id int IDENTITY PRIMARY KEY, Name nvarchar(100) NOT NULL UNIQUE,
 CategoryId int NOT NULL REFERENCES dbo.Categories, FormId int NOT NULL REFERENCES dbo.Forms,
 MakerId int NOT NULL REFERENCES dbo.Makers, SupplierId int NOT NULL REFERENCES dbo.Suppliers,
 OldPrice decimal(12,2) NOT NULL CHECK(OldPrice BETWEEN 1 AND 999999),
 Discount int NOT NULL DEFAULT 0 CHECK(Discount BETWEEN 0 AND 99),
 Price AS CONVERT(decimal(12,2),ROUND(OldPrice*(100-Discount)/100,2)),
 Stock int NOT NULL CHECK(Stock BETWEEN 0 AND 1000000),
 Picture nvarchar(100) NULL, Ver rowversion);
INSERT dbo.Products(Name,CategoryId,FormId,MakerId,SupplierId,OldPrice,Discount,Stock) VALUES
(N'Витамин D3 №60',1,2,2,1,1500,20,10),(N'Парацетамол №10',2,1,1,2,85,0,40),
(N'Бинт стерильный 5 м',3,3,1,1,50,0,1),(N'Витамин C №30',1,1,2,2,1000,0,0);
CREATE TABLE dbo.Orders(Id int IDENTITY PRIMARY KEY, UserId int NOT NULL REFERENCES dbo.Users,
 BranchId int NOT NULL REFERENCES dbo.Branches, StatusId int NOT NULL DEFAULT 1 REFERENCES dbo.Statuses,
 RequestKey uniqueidentifier NOT NULL DEFAULT NEWID() UNIQUE, Created datetime2 NOT NULL DEFAULT SYSDATETIME(), Ver rowversion);
CREATE INDEX IX_Owner ON dbo.Orders(UserId,Id);
CREATE TABLE dbo.OrderItems(Id int IDENTITY PRIMARY KEY, OrderId int NOT NULL REFERENCES dbo.Orders,
 ProductId int NOT NULL REFERENCES dbo.Products, Qty int NOT NULL CHECK(Qty BETWEEN 1 AND 99),
 Price decimal(12,2) NOT NULL CHECK(Price BETWEEN 0.01 AND 999999),
 Ver rowversion, UNIQUE(OrderId,ProductId));
COMMIT TRANSACTION;
PRINT N'База PharmacyStudy готова. Создайте первый аккаунт в приложении.';
