using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Pharmacy;

public class ModelTests
{
    [Fact]
    public void SqlServerModelUsesSharedConnectionAndVersions()
    {
        using var connection = new SqlConnection(@"Server=(localdb)\MSSQLLocalDB;Database=PharmacyStudy;Integrated Security=true");
        using var db = new PharmacyContext(connection);
        Assert.Same(connection, db.Database.GetDbConnection());
        var types = db.Model.GetEntityTypes().ToList();
        Assert.Equal(12, types.Count);
        Assert.All(types, t => Assert.True(t.FindProperty("Ver").IsConcurrencyToken));
        var keys = types.SelectMany(t => t.GetForeignKeys()).Select(k => k.Properties.Single().Name).Order().ToArray();
        Assert.Equal(new[] { "BranchId", "CategoryId", "CountryId", "FormId", "MakerId", "OrderId", "ProductId", "RoleId", "StatusId", "SupplierId", "UserId" }, keys);
        Assert.Contains("[Products]", db.Products.Where(x => x.Stock > 0).ToQueryString());
        Assert.Contains("[OrderItems]", db.OrderItems.ToQueryString());
    }
}
