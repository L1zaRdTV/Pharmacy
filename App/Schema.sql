CREATE TABLE Roles(Id int IDENTITY PRIMARY KEY, Name nvarchar(100) NOT NULL UNIQUE, Ver rowversion);
INSERT Roles(Name) VALUES (N'Пользователь'),(N'Менеджер'),(N'Администратор');
CREATE TABLE Countries(Id int IDENTITY PRIMARY KEY, Name nvarchar(100) NOT NULL UNIQUE, Ver rowversion);
INSERT Countries(Name) VALUES (N'Россия'),(N'Индия');
CREATE TABLE Categories(Id int IDENTITY PRIMARY KEY, Name nvarchar(100) NOT NULL UNIQUE, Ver rowversion);
INSERT Categories(Name) VALUES (N'Витамины'),(N'Обезболивающие'),(N'Перевязочные');
CREATE TABLE Forms(Id int IDENTITY PRIMARY KEY, Name nvarchar(100) NOT NULL UNIQUE, Ver rowversion);
INSERT Forms(Name) VALUES (N'Таблетки'),(N'Капсулы'),(N'Бинт');
CREATE TABLE Suppliers(Id int IDENTITY PRIMARY KEY, Name nvarchar(100) NOT NULL UNIQUE, Ver rowversion);
INSERT Suppliers(Name) VALUES (N'Медснаб'),(N'ФармЛогистика');
CREATE TABLE Branches(Id int IDENTITY PRIMARY KEY, Name nvarchar(100) NOT NULL UNIQUE, Ver rowversion);
INSERT Branches(Name) VALUES (N'Центральная'),(N'Северная');
CREATE TABLE Statuses(Id int IDENTITY PRIMARY KEY, Name nvarchar(100) NOT NULL UNIQUE, Ver rowversion);
INSERT Statuses(Name) VALUES (N'Принят'),(N'Собирается'),(N'Готов'),(N'Выдан');
CREATE TABLE Makers(Id int IDENTITY PRIMARY KEY, Name nvarchar(100) NOT NULL UNIQUE,
 CountryId int NOT NULL REFERENCES Countries, Ver rowversion);
INSERT Makers(Name,CountryId) VALUES(N'Фарма',1),(N'Вита',2);
CREATE TABLE Users(Id int IDENTITY PRIMARY KEY, Person nvarchar(100) NOT NULL,
 Email nvarchar(100) NOT NULL UNIQUE, Phone nvarchar(12) NOT NULL UNIQUE,
 Secret char(96) NOT NULL, RoleId int NOT NULL DEFAULT 1 REFERENCES Roles, Ver rowversion);
CREATE TABLE Products(Id int IDENTITY PRIMARY KEY, Name nvarchar(100) NOT NULL UNIQUE,
 CategoryId int NOT NULL REFERENCES Categories, FormId int NOT NULL REFERENCES Forms,
 MakerId int NOT NULL REFERENCES Makers, SupplierId int NOT NULL REFERENCES Suppliers,
 OldPrice decimal(12,2) NOT NULL CHECK(OldPrice BETWEEN 1 AND 999999),
 Discount int NOT NULL DEFAULT 0 CHECK(Discount BETWEEN 0 AND 99),
 Price AS CONVERT(decimal(12,2),ROUND(OldPrice*(100-Discount)/100,2)),
 Stock int NOT NULL CHECK(Stock BETWEEN 0 AND 1000000),
 Picture nvarchar(100) NULL, Ver rowversion);
INSERT Products(Name,CategoryId,FormId,MakerId,SupplierId,OldPrice,Discount,Stock) VALUES
(N'Витамин D3 №60',1,2,2,1,1500,20,10),(N'Парацетамол №10',2,1,1,2,85,0,40),
(N'Бинт стерильный 5 м',3,3,1,1,50,0,1),(N'Витамин C №30',1,1,2,2,1000,0,0);
CREATE TABLE Orders(Id int IDENTITY PRIMARY KEY, UserId int NOT NULL REFERENCES Users,
 BranchId int NOT NULL REFERENCES Branches, StatusId int NOT NULL DEFAULT 1 REFERENCES Statuses,
 RequestKey uniqueidentifier NOT NULL DEFAULT NEWID() UNIQUE, Created datetime2 NOT NULL DEFAULT SYSDATETIME(), Ver rowversion);
CREATE INDEX IX_Owner ON Orders(UserId,Id);
CREATE TABLE OrderItems(Id int IDENTITY PRIMARY KEY, OrderId int NOT NULL REFERENCES Orders,
 ProductId int NOT NULL REFERENCES Products, Qty int NOT NULL CHECK(Qty BETWEEN 1 AND 99),
 Price decimal(12,2) NOT NULL CHECK(Price BETWEEN 0.01 AND 999999),
 Ver rowversion, UNIQUE(OrderId,ProductId));
