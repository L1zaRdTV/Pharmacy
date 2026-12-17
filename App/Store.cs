using Microsoft.EntityFrameworkCore;
using System.Data;
using Microsoft.Data.SqlClient;
using System.IO;
using static Pharmacy.Rules;

namespace Pharmacy;

record Entity(string Table, string Caption, string Fields)
{
    public string[] Columns => Fields.Split(' ');
    public override string ToString() => Caption;
}
record Line(int Id, string Name, decimal Price, int Qty)
{
    public decimal Total => Price * Qty;
}

sealed class Store : IDisposable
{
    public static readonly Entity[] Tables = [
        new("Products","Препараты","Name CategoryId FormId MakerId SupplierId OldPrice Discount Stock Picture"),
        new("Users","Пользователи","Person Email Phone RoleId Secret"),
        new("Orders","Заказы","UserId BranchId StatusId"),
        new("OrderItems","Позиции","OrderId ProductId Qty Price"),
        new("Categories","Категории","Name"),new("Forms","Формы выпуска","Name"),
        new("Makers","Производители","Name CountryId"),new("Countries","Страны","Name"),
        new("Suppliers","Поставщики","Name"),new("Branches","Аптеки","Name"),
        new("Statuses","Статусы","Name"),new("Roles","Роли","Name")];

    readonly PharmacyContext context;
    readonly SqlConnection connection;
    readonly SqlTransaction transaction;
    public int Role { get; }
    public int User { get; }
    const string Base = @"Server=(localdb)\MSSQLLocalDB;Integrated Security=true;Encrypt=Optional;Connect Timeout=10;Initial Catalog=";
    public Store(int user = 0)
    {
        connection = new(Base + "PharmacyStudy");
        try
        {
            connection.Open();
            transaction = connection.BeginTransaction(IsolationLevel.Serializable);
            context = new PharmacyContext(connection);
            context.Database.UseTransaction(transaction);
            User = user;
            if (user > 0) Role = context.Users.Where(x => x.Id == user).Select(x => x.RoleId > 3 ? 1 : x.RoleId).SingleOrDefault();
            Require(user == 0 || Role > 0, "Войдите заново.");
        }
        catch { Dispose(); throw; }
    }
    public void Dispose() { context?.Dispose(); transaction?.Dispose(); connection.Dispose(); }
    public void Commit() => transaction.Commit();
    // SQL identifiers come exclusively from the fixed entity definitions.
    SqlCommand Command(string sql, params object[] values)
    {
        var cmd = new SqlCommand(sql, connection, transaction) { CommandTimeout = 8 };
        for (int i = 0; i < values.Length; i++) cmd.Parameters.AddWithValue("@p" + i, values[i] ?? DBNull.Value);
        return cmd;
    }
    public object Scalar(string sql, params object[] values)
    {
        using var cmd = Command(sql, values);
        return cmd.ExecuteScalar();
    }
    public DataTable Read(string sql, params object[] values)
    {
        using var cmd = Command(sql, values);
        using var reader = cmd.ExecuteReader();
        var data = new DataTable();
        data.Load(reader);
        return data;
    }
    void Change(string sql, params object[] values)
    {
        using var cmd = Command(sql, values);
        Require(cmd.ExecuteNonQuery() == 1, "Данные изменились. Обновите страницу и повторите.");
    }
    public static bool Initialize()
    {
        using var master = new SqlConnection(Base + "master");
        master.Open();
        using var create = new SqlCommand("IF DB_ID('PharmacyStudy') IS NULL CREATE DATABASE PharmacyStudy", master);
        create.ExecuteNonQuery();
        using var db = new Store();
        if (db.Scalar("SELECT OBJECT_ID('dbo.Users')") is DBNull)
        {
            using var stream = typeof(Store).Assembly.GetManifestResourceStream("Pharmacy.Schema.sql");
            using var reader = new StreamReader(stream);
            var script = reader.ReadToEnd();
            const string marker = "-- PharmacyStudy schema";
            db.Scalar(script[script.IndexOf(marker, StringComparison.Ordinal)..]);
        }
        var empty = db.Scalar("SELECT TOP 1 Id FROM Users") == null;
        db.Commit();
        return empty;
    }
    public static int Login(string login, string password)
    {
        var field = login.Contains('@') ? "Email" : "Phone";
        using var db = new Store();
        var value = Validate(field, login);
        var account = db.context.Users.AsNoTracking().SingleOrDefault(x =>
            field == "Email" ? x.Email == value : x.Phone == value);
        return account != null && Verify(password, account.Secret) ? account.Id : 0;
    }
    public DataTable Browse(Entity e, int page)
    {
        Require(Role >= 2, "Нет доступа.");
        var columns = string.Join(",", e.Columns.Except(["Secret"]));
        return Read($"SELECT Id,{columns},Ver FROM {e.Table} ORDER BY Id DESC OFFSET @p0 ROWS FETCH NEXT 50 ROWS ONLY", page * 50);
    }
    public void Save(Entity e, DataRow row, Dictionary<string, object> input, bool personal = false, bool delete = false)
    {
        var table = e.Table;
        int id = row == null ? 0 : (int)row["Id"];
        var data = e.Columns.Where(input.ContainsKey).ToDictionary(k => k, k => input[k]);
        if (personal)
        {
            Require(table == "Users" && id == User && !delete, "Нет доступа.");
            data.Remove("RoleId");
            if (User == 0) data["RoleId"] = (int)Scalar("SELECT COUNT(*) FROM Users WITH(UPDLOCK,HOLDLOCK)") == 0 ? 3 : 1;
        }
        else
        {
            Require(Tables.Contains(e) && Role >= (delete || table == "Users" || table == "Roles" ? 3 : 2), "Нет доступа.");
            if (table == "Users" && id == User)
                Require(!delete && (int)data["RoleId"] == Role, "Нельзя удалить себя или сменить свою роль.");
            if (table == "Roles" && id is > 0 and <= 3) throw new Notice("Системные роли защищены.");
            if (delete && table == "Products")
                Require(Scalar("SELECT TOP 1 Id FROM OrderItems WHERE ProductId=@p0", id) == null,
                    "Невозможно удалить товар, так как он присутствует в одном или нескольких заказах.");
            if (table == "OrderItems") AdjustStock(row, data, delete);
        }
        var type = context.Model.GetEntityTypes().Single(x => x.GetTableName() == table).ClrType;
        var item = id == 0 ? Activator.CreateInstance(type) : context.Find(type, id);
        Require(item != null, "Запись уже удалена. Обновите страницу.");
        var entry = context.Entry(item);
        if (id == 0) context.Add(item);
        else
        {
            var version = entry.Property("Ver");
            Require(((byte[])version.CurrentValue).SequenceEqual((byte[])row["Ver"]),
                "Запись изменена. Обновите страницу.");
        }
        if (delete) context.Remove(item);
        else foreach (var (name, value) in data)
            entry.Property(name).CurrentValue = value is DBNull ? null : value;
        context.SaveChanges();
        Commit();
    }
    void AdjustStock(DataRow old, Dictionary<string, object> data, bool delete)
    {
        if (old != null) Change("UPDATE Products SET Stock=Stock+@p0 WHERE Id=@p1", old["Qty"], old["ProductId"]);
        if (!delete) Reserve((int)data["ProductId"], Convert.ToInt32(data["Qty"]));
    }
    void Reserve(int id, int qty)
    {
        using var cmd = Command("UPDATE Products SET Stock=Stock-@p0 WHERE Id=@p1 AND Stock>=@p0", qty, id);
        Require(cmd.ExecuteNonQuery() == 1, "Недостаточно упаковок. Проверьте остатки в каталоге.");
    }
    public int Checkout(Line[] cart, int branch, Guid key)
    {
        Require(User > 0 && cart.Length is > 0 and <= 50, "Корзина должна содержать от 1 до 50 позиций.");
        if (Scalar("SELECT Id FROM Orders WITH(UPDLOCK,HOLDLOCK) WHERE RequestKey=@p0 AND UserId=@p1", key, User) is int existing) return existing;
        var order = new Order { UserId = User, BranchId = branch, RequestKey = key, StatusId = 1 };
        context.Orders.Add(order);
        context.SaveChanges();
        foreach (var line in cart.OrderBy(l => l.Id))
        {
            Require(line.Qty is >= 1 and <= 99, "Проверьте количество.");
            Reserve(line.Id, line.Qty);
            Require(context.Products.Where(x => x.Id == line.Id).Select(x => x.Price).Single() == line.Price,
                "Цена изменилась. Удалите позицию и добавьте её заново.");
            context.OrderItems.Add(new OrderItem { OrderId = order.Id, ProductId = line.Id, Qty = line.Qty, Price = line.Price });
        }
        context.SaveChanges();
        Commit();
        return order.Id;
    }
}
