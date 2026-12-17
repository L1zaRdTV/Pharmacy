using System.Data;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static Pharmacy.Rules;

namespace Pharmacy;

partial class PharmacyWindow
{
    readonly BitmapSource sheet = new BitmapImage(new Uri("pack://application:,,,/Products.png"));

    ImageSource ProductImage(DataRow row)
    {
        if (row["Thumb"] is BitmapSource uploaded) return uploaded;
        int index = row["Name"] switch
        {
            "Витамин D3 №60" => 0,
            "Парацетамол №10" => 1,
            "Бинт стерильный 5 м" => 2,
            "Витамин C №30" => 3,
            _ => -1
        };
        if (index < 0) return Icon;
        int w = sheet.PixelWidth / 2, h = sheet.PixelHeight / 2;
        return new CroppedBitmap(sheet, new Int32Rect(index % 2 * w, index / 2 * h, w, h));
    }

    void ProductCard(DataRow row, WrapPanel cards)
    {
        int id = (int)row["Id"], stock = (int)row["Stock"], discount = (int)row["Discount"];
        decimal price = (decimal)row["Price"];
        string name = (string)row["Name"];
        var panel = new StackPanel();
        var card = Add(new Border
        {
            Background = Brushes.White, CornerRadius = new CornerRadius(18),
            Padding = new Thickness(13), Margin = new Thickness(5, 9, 5, 5),
            BorderThickness = new Thickness(1), BorderBrush = BrushOf("Line"), Child = panel
        }, cards);
        card.MouseEnter += (_, _) => card.BorderBrush = Brushes.MediumSeaGreen;
        card.MouseLeave += (_, _) => card.BorderBrush = BrushOf("Line");
        var photo = Add(new Grid { Height = 150 }, panel);
        Add(new Image { Source = ProductImage(row), Stretch = Stretch.Uniform }, photo);
        if (discount > 0)
            Add(new Border
            {
                Background = BrushOf("Mint"), CornerRadius = new CornerRadius(9),
                Padding = new Thickness(9, 5, 9, 5), HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Child = new TextBlock { Text = $"−{discount}%", FontWeight = FontWeights.Bold, Foreground = BrushOf("Pine") }
            }, photo);

        Label((string)row["Category"], 13, panel);
        var title = Label(name, 18, panel);
        title.Height = 50;
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        title.ToolTip = name;
        var prices = Add(new WrapPanel(), panel);
        var cost = Label($"{price:N2} ₽", 21, prices);
        if (price > 1000) cost.Foreground = Brushes.DarkOrange;
        if (discount > 0)
        {
            var previous = Label($"{row["OldPrice"]:N2} ₽", 14, prices);
            previous.VerticalAlignment = VerticalAlignment.Center;
            previous.TextDecorations = TextDecorations.Strikethrough;
        }
        Label(stock == 0 ? "Нет в наличии" : $"В наличии   •   {stock} уп.", 13, panel).Foreground =
            stock > 0 ? BrushOf("Pine") : Brushes.Firebrick;
        if (stock == 0) return;
        if (session.UserId == 0)
        {
            Button("Войти для заказа", SignIn, panel).HorizontalAlignment = HorizontalAlignment.Stretch;
            return;
        }

        var actions = Add(new WrapPanel(), panel);
        var count = Add(new TextBox { Text = "1", MinWidth = 0, Width = 64, MaxLength = 12,
            TextAlignment = TextAlignment.Center, ToolTip = "Количество упаковок от 1 до 99" }, actions);
        Button("В корзину", async () =>
        {
            Require(session.UserId > 0, "Войдите для оформления заказа.");
            var old = session.Cart.Find(x => x.Id == id);
            int qty = (int)Number("Qty", count.Text) + (old?.Qty ?? 0);
            Require(qty <= 99 && qty <= stock, "Превышен остаток или лимит 99 упаковок.");
            Require(old != null || session.Cart.Count < 50, "Лимит 50 позиций.");
            requestKey = Guid.NewGuid();
            session.Cart.Remove(old);
            session.Cart.Add(new(id, name, price, qty));
            await Cart();
        }, actions);
    }
}
