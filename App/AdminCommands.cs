using Microsoft.Data.SqlClient;
using System.Data;
using static Pharmacy.Rules;

namespace Pharmacy;

static class AdminCommands
{
    public static string Lookup(string key)
    {
        var table = key switch
        {
            "CategoryId" => "Categories",
            "CountryId" => "Countries",
            "StatusId" => "Statuses",
            "BranchId" => "Branches",
            "MakerId" => "Makers",
            "FormId" => "Forms",
            "SupplierId" => "Suppliers",
            "RoleId" => "Roles",
            "OrderId" => "Orders",
            "UserId" => "Users",
            "ProductId" => "Products",
            _ => throw new ArgumentException("Неизвестная связь.", nameof(key))
        };
        var label = table switch
        {
            "Users" => "Email",
            "Orders" => "CONVERT(nvarchar(30),Created,120)",
            _ => "Name"
        };
        return $"SELECT Id,CONCAT(Id,N' · ',{label}) Caption FROM dbo.[{table}] ORDER BY Id DESC";
    }

    // Only use identifiers from the application's list of editable columns.
    public static SqlCommand Modify(Entity entity, DataRow row, Dictionary<string, object> values, bool delete)
    {
        var definition = Store.Tables.Single(x => x.Table == entity.Table);
        var cmd = new SqlCommand { CommandTimeout = 8 };
        var columns = definition.Columns.Where(values.ContainsKey).ToArray();
        Require(delete || columns.Length > 0, "Нет полей для изменения.");
        var operation = delete ? $"DELETE FROM dbo.[{definition.Table}]" :
            $"UPDATE dbo.[{definition.Table}] SET " + string.Join(", ", columns.Select(c => $"[{c}]=@{c}"));
        cmd.CommandText = operation + " WHERE [Id]=@id AND [Ver]=@version";
        cmd.Parameters.Add("@id", SqlDbType.Int).Value = row["Id"];
        cmd.Parameters.Add("@version", SqlDbType.Binary, 8).Value = row["Ver"];
        if (!delete)
            foreach (var key in columns)
                cmd.Parameters.AddWithValue("@" + key, values[key] ?? DBNull.Value);
        return cmd;
    }
}
