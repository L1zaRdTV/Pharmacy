using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Pharmacy;

public class AdminTests
{
    [Fact]
    public void EveryLookupUsesItsMappedTable()
    {
        using var connection = new SqlConnection();
        using var context = new PharmacyContext(connection);
        foreach (var table in Store.Tables)
        {
            var model = context.Model.GetEntityTypes().Single(e => e.GetTableName() == table.Table);
            foreach (var field in table.Columns.Where(c => c.EndsWith("Id")))
            {
                var fk = model.GetForeignKeys().Single(k => k.Properties.Single().Name == field);
                Assert.Contains($"dbo.[{fk.PrincipalEntityType.GetTableName()}]", AdminCommands.Lookup(field));
            }
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ChangesCheckOriginalVersionAndBindOnlyEditableFields(bool delete)
    {
        using var table = new DataTable();
        table.Columns.Add("Id", typeof(int));
        table.Columns.Add("Ver", typeof(byte[]));
        var version = new byte[8];
        var row = table.Rows.Add(42, version);
        foreach (var entity in Store.Tables)
        {
            var values = new Dictionary<string, object> { [entity.Columns[0]] = "тест", ["Extra"] = "лишнее" };
            using var sql = AdminCommands.Modify(entity, row, values, delete);
            Assert.Contains($"dbo.[{entity.Table}]", sql.CommandText);
            Assert.Contains("WHERE [Id]=@id AND [Ver]=@version", sql.CommandText);
            Assert.Equal(42, sql.Parameters["@id"].Value);
            Assert.Equal(version, sql.Parameters["@version"].Value);
            Assert.Equal(delete ? 2 : 3, sql.Parameters.Count);
            Assert.DoesNotContain("Extra", sql.CommandText);
            Assert.DoesNotContain("тест", sql.CommandText);
        }
    }
}
