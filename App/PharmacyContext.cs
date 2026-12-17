using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Pharmacy;

sealed class PharmacyContext(SqlConnection connection) : DbContext
{
    protected override void OnConfiguring(DbContextOptionsBuilder options) =>
        options.UseSqlServer(connection, sql => sql.CommandTimeout(8));

    public DbSet<Role> Roles => Set<Role>();
    public DbSet<Country> Countries => Set<Country>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Form> Forms => Set<Form>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<Status> Statuses => Set<Status>();
    public DbSet<Maker> Makers => Set<Maker>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Order>().Property(x => x.Created).HasDefaultValueSql("SYSDATETIME()");
        model.Entity<Order>().Property(x => x.RequestKey).HasDefaultValueSql("NEWID()");
        model.Entity<Order>().Property(x => x.StatusId).HasDefaultValue(1);
        model.Entity<User>().HasOne<Role>().WithMany().HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.NoAction);
        model.Entity<Order>().HasOne<Status>().WithMany().HasForeignKey(x => x.StatusId).OnDelete(DeleteBehavior.NoAction);
        model.Entity<Maker>().HasOne<Country>().WithMany().HasForeignKey(x => x.CountryId).OnDelete(DeleteBehavior.NoAction);
        model.Entity<Product>().HasOne<Category>().WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.NoAction);
        model.Entity<Product>().HasOne<Form>().WithMany().HasForeignKey(x => x.FormId).OnDelete(DeleteBehavior.NoAction);
        model.Entity<Product>().HasOne<Maker>().WithMany().HasForeignKey(x => x.MakerId).OnDelete(DeleteBehavior.NoAction);
        model.Entity<Product>().HasOne<Supplier>().WithMany().HasForeignKey(x => x.SupplierId).OnDelete(DeleteBehavior.NoAction);
        model.Entity<Order>().HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction);
        model.Entity<Order>().HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.NoAction);
        model.Entity<OrderItem>().HasOne<Order>().WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.NoAction);
        model.Entity<OrderItem>().HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.NoAction);
    }
}

[Table("Roles")]
sealed class Role
{
    public int Id { get; set; }
    [MaxLength(100)]
    public string Name { get; set; }
    [Timestamp]
    public byte[] Ver { get; set; }
}

[Table("Countries")]
sealed class Country
{
    public int Id { get; set; }
    [MaxLength(100)]
    public string Name { get; set; }
    [Timestamp]
    public byte[] Ver { get; set; }
}

[Table("Categories")]
sealed class Category
{
    public int Id { get; set; }
    [MaxLength(100)]
    public string Name { get; set; }
    [Timestamp]
    public byte[] Ver { get; set; }
}

[Table("Forms")]
sealed class Form
{
    public int Id { get; set; }
    [MaxLength(100)]
    public string Name { get; set; }
    [Timestamp]
    public byte[] Ver { get; set; }
}

[Table("Suppliers")]
sealed class Supplier
{
    public int Id { get; set; }
    [MaxLength(100)]
    public string Name { get; set; }
    [Timestamp]
    public byte[] Ver { get; set; }
}

[Table("Branches")]
sealed class Branch
{
    public int Id { get; set; }
    [MaxLength(100)]
    public string Name { get; set; }
    [Timestamp]
    public byte[] Ver { get; set; }
}

[Table("Statuses")]
sealed class Status
{
    public int Id { get; set; }
    [MaxLength(100)]
    public string Name { get; set; }
    [Timestamp]
    public byte[] Ver { get; set; }
}

[Table("Makers")]
sealed class Maker
{
    public int Id { get; set; }
    [MaxLength(100)]
    public string Name { get; set; }
    public int CountryId { get; set; }
    [Timestamp]
    public byte[] Ver { get; set; }
}

[Table("Users")]
sealed class User
{
    public int Id { get; set; }
    [MaxLength(100)]
    public string Person { get; set; }
    [MaxLength(100)]
    public string Email { get; set; }
    [MaxLength(12)]
    public string Phone { get; set; }
    [MaxLength(96)]
    public string Secret { get; set; }
    public int RoleId { get; set; }
    [Timestamp]
    public byte[] Ver { get; set; }
}

[Table("Products")]
sealed class Product
{
    public int Id { get; set; }
    [MaxLength(100)]
    public string Name { get; set; }
    public int CategoryId { get; set; }
    public int FormId { get; set; }
    public int MakerId { get; set; }
    public int SupplierId { get; set; }
    [Precision(12, 2)]
    public decimal OldPrice { get; set; }
    public int Discount { get; set; }
    [DatabaseGenerated(DatabaseGeneratedOption.Computed)]
    [Precision(12, 2)]
    public decimal Price { get; set; }
    public int Stock { get; set; }
    [MaxLength(100)]
    public string Picture { get; set; }
    [Timestamp]
    public byte[] Ver { get; set; }
}

[Table("Orders")]
sealed class Order
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int BranchId { get; set; }
    public int StatusId { get; set; }
    public Guid RequestKey { get; set; }
    public DateTime Created { get; set; }
    [Timestamp]
    public byte[] Ver { get; set; }
}

[Table("OrderItems")]
sealed class OrderItem
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public int ProductId { get; set; }
    public int Qty { get; set; }
    [Precision(12, 2)]
    public decimal Price { get; set; }
    [Timestamp]
    public byte[] Ver { get; set; }
}
