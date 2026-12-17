using Xunit;
using static Pharmacy.Rules;
namespace Pharmacy;
public class RuleTests
{
    [Fact] public void Phone() => Assert.Equal("+79991234567", Validate("Phone", "8 (999) 123-45-67"));
    [Theory]
    [InlineData("Email", "a..b@mail.ru")]
    [InlineData("Email", "' OR 1=1 --")]
    [InlineData("Person", "Иван1")]
    [InlineData("Phone", "8")]
    public void InvalidContact(string key, string s) => Assert.Throws<Notice>(() => Validate(key, s));
    [Theory]
    [InlineData("Qty", "0")]
    [InlineData("Qty", "100")]
    [InlineData("Stock", "-1")]
    [InlineData("Discount", "100")]
    [InlineData("Price", "1e10")]
    [InlineData("Price", "99999999999999999999")]
    public void InvalidNumber(string key, string s) => Assert.Throws<Notice>(() => Number(key, s));
    [Fact] public void Rounding() => Assert.Equal(5.01m, Sale(Number("Price", "10,01"), 50));
    [Fact]
    public void Password()
    {
        var hash = Hash("Example123");
        Assert.True(Verify("Example123", hash));
        Assert.False(Verify("Example124", hash));
        Assert.NotEqual(hash, Hash("Example123"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc1234")]
    [InlineData("12345678")]
    [InlineData("abcdefgh")]
    [InlineData("abc 1234")]
    public void InvalidPasswordReturnsHint(string password)
    {
        Assert.NotEmpty(PasswordError(password));
        Assert.False(Verify(password, new string('0', 96)));
    }

    [Fact]
    public void PasswordLimits()
    {
        Assert.Empty(PasswordError("Аптека12"));
        Assert.Empty(PasswordError(new string('a', 127) + "1"));
        Assert.NotEmpty(PasswordError(new string('a', 128) + "1"));
    }
}
