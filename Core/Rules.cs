using System.Globalization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace Pharmacy;

public class Notice(string message) : Exception(message);

public static class Rules
{
    public static void Require(bool ok, string message)
    {
        if (!ok) throw new Notice(message);
    }

    public static string Validate(string key, string value)
    {
        var s = value.Trim();
        Require(s.Length is > 0 and <= 100 && !s.Any(char.IsControl), "Введите от 1 до 100 печатных символов.");
        bool Matches(string pattern) => Regex.IsMatch(s, pattern, RegexOptions.NonBacktracking);
        switch (key)
        {
            case "Email":
                Require(Matches(@"^[a-zA-Z0-9_+%-]+(\.[a-zA-Z0-9_+%-]+)*@([a-zA-Z0-9]([a-zA-Z0-9-]*[a-zA-Z0-9])?\.)+[a-zA-Z]{2,}$"), "Проверьте адрес электронной почты.");
                return s.ToLowerInvariant();
            case "Phone":
                s = Regex.Replace(s, @"[ ()-]", "");
                Require(Matches(@"^(\+7|8)[0-9]{10}$"), "Телефон в формате +79991234567 или 89991234567.");
                return "+7" + s[^10..];
            case "Person":
                Require(Matches(@"^\p{L}+([ '-]\p{L}+)*$") && s.Length >= 2, "Введите имя буквами, минимум две буквы.");
                break;
            default: Require(s.Any(char.IsLetterOrDigit), "Укажите название."); break;
        }
        return s;
    }

    public static decimal Number(string key, string input)
    {
        var s = input.Trim().Replace(',', '.');
        var (min, max) = key switch
        {
            "Discount" => (0m, 99m),
            "Stock" => (0m, 1000000m),
            "Qty" => (1m, 99m),
            "Price" => (0.01m, 999999m),
            _ => (1m, 999999m)
        };
        var price = key is "Price" or "OldPrice";
        Require(s.Length <= 12 && Regex.IsMatch(s, price ? @"^[0-9]+(\.[0-9]{1,2})?$" : @"^[0-9]+$"), "Неверный формат числа.");
        var n = decimal.Parse(s, CultureInfo.InvariantCulture);
        Require(n >= min && n <= max, $"Допустимо от {min} до {max}.");
        return n;
    }

    public static decimal Sale(decimal price, int discount) =>
        Math.Round(price * (100 - discount) / 100, 2, MidpointRounding.AwayFromZero);

    public static string PasswordError(string password)
    {
        if (string.IsNullOrEmpty(password)) return "Введите пароль.";
        if (password.Length is < 8 or > 128) return "Введите от 8 до 128 символов.";
        if (password.Any(char.IsWhiteSpace)) return "Уберите пробелы из пароля.";
        if (!password.Any(char.IsLetter)) return "Добавьте хотя бы одну букву.";
        if (!password.Any(char.IsDigit)) return "Добавьте хотя бы одну цифру.";
        return string.Empty;
    }

    public static string Hash(string password, byte[] salt = null)
    {
        var error = PasswordError(password);
        Require(error.Length == 0, error);
        salt ??= RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, 600000, HashAlgorithmName.SHA256, 32);
        return Convert.ToHexString(salt.Concat(hash).ToArray());
    }

    public static bool Verify(string password, string stored) =>
        PasswordError(password).Length == 0 &&
        CryptographicOperations.FixedTimeEquals(Convert.FromHexString(stored),
            Convert.FromHexString(Hash(password, Convert.FromHexString(stored[..32]))));
}
