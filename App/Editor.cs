using System.Windows.Media;
using System.Data;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using static Pharmacy.Rules;

namespace Pharmacy;

partial class PharmacyWindow
{
    static string TitleFor(string key) => key switch
    {
        "Name" => "Название",
        "Person" => "Имя",
        "Email" => "Почта",
        "Phone" => "Телефон",
        "Secret" => "Пароль",
        "RoleId" => "Роль",
        "CategoryId" => "Категория",
        "FormId" => "Форма",
        "MakerId" => "Производитель",
        "CountryId" => "Страна",
        "SupplierId" => "Поставщик",
        "OldPrice" => "Базовая цена, ₽",
        "Discount" => "Скидка, %",
        "Stock" => "Остаток",
        "Picture" or "Thumb" => "Фото",
        "StatusId" or "Status" => "Статус",
        "UserId" => "Клиент",
        "OrderId" => "Заказ",
        "ProductId" => "Товар",
        "Qty" => "Упаковки",
        "Created" => "Создан",
        "Price" or "Cost" => "Цена, ₽",
        "Total" => "Сумма, ₽",
        "BranchId" or "Branch" => "Аптека",
        _ => key
    };
    async Task Admin(Entity e, int page = 0)
    {
        var (rows, role) = await Query(db => (db.Browse(e, page), db.Role));
        Page("Управление  /  " + e.Caption);
        var menu = Add(new WrapPanel());
        foreach (var table in Store.Tables)
        {
            var tab = Button(table.Caption, () => Admin(table), menu);
            if (table == e) continue;
            tab.Background = BrushOf("Mint");
            tab.Foreground = BrushOf("Pine");
        }
        var grid = GridOf(rows.DefaultView, ["Id", .. e.Columns.Except(["Secret"])]);
        Pager(page, rows.Rows.Count == 50, p => Admin(e, p));
        var actions = Add(new WrapPanel());
        void RequireSelection(Button button)
        {
            button.IsEnabled = grid.SelectedItem is DataRowView;
            grid.SelectionChanged += (_, _) => button.IsEnabled = grid.SelectedItem is DataRowView;
        }
        if (role == 3 || e.Table is not ("Users" or "Roles"))
        {
            Button("Добавить", () => Edit(e, null), actions);
            RequireSelection(Button("Изменить", () => Edit(e, Selected(grid)), actions));
        }
        if (role == 3) RequireSelection(Button("Удалить", async () =>
        {
            var row = Selected(grid);
            if (MessageBox.Show($"Удалить запись №{row["Id"]}?", "Подтверждение", MessageBoxButton.YesNo,
                MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            if (!await TrySave(e, row, new(), delete: true)) return;
            await Admin(e);
        }, actions));
    }

    async Task<bool> TrySave(Entity entity, DataRow row, Dictionary<string, object> values,
        bool personal = false, bool delete = false)
    {
        int userId = session.UserId;
        // Handle failures on the worker before crossing the Task.Run boundary.
        var error = await Task.Run<Exception>(() =>
        {
            try
            {
                using var db = new Store(userId);
                db.Save(entity, row, values, personal, delete);
                return null;
            }
            catch (Exception ex) { return ex; }
        });
        if (error == null) return true;
        App.Report(error);
        return false;
    }

    async Task Edit(Entity e, DataRow row, bool personal = false)
    {
        var fields = e.Columns.Where(k => !personal || k != "RoleId").ToList();
        var choices = await Query(db =>
        {
            var result = new Dictionary<string, DataTable>();
            foreach (var k in fields.Where(f => f.EndsWith("Id")))
            {
                result[k] = db.Read(AdminCommands.Lookup(k));
            }
            return result;
        });
        Page(personal ? (row == null ? "Создание аккаунта" : "Личный кабинет") : e.Caption);
        surface.MaxWidth = 620;
        if (personal && row == null && firstAccount) Label("Первый аккаунт получает права администратора. Остальные — права пользователя.");
        if (e.Table == "Roles") Label("Роли 1–3 системные. Дополнительные роли имеют права пользователя.");
        var controls = new Dictionary<string, Control>();
        string picture = "";
        TextBlock passwordHint = null;
        foreach (var key in fields)
        {
            string value = row == null || key == "Secret" ? "" : row[key].ToString();
            Label(TitleFor(key) + (key == "Secret" ? (row == null ? " • 8–128 символов, буквы и цифры, без пробелов" : " • оставьте пустым для сохранения") : ""));
            if (key == "Picture")
            {
                picture = value;
                var status = Add(new TextBlock { Text = value });
                Button("Выбрать PNG или JPEG", async () =>
                {
                    var dialog = new OpenFileDialog { Filter = "Изображение|*.png;*.jpg;*.jpeg" };
                    if (dialog.ShowDialog() != true) return;
                    string path = dialog.FileName;
                    picture = await Task.Run(() => Import(path));
                    status.Text = picture;
                });
                Button("Убрать фото", () => { picture = status.Text = ""; return Task.CompletedTask; });
            }
            else if (choices.TryGetValue(key, out var data))
            {
                var box = Add(new ComboBox { ItemsSource = data.DefaultView, DisplayMemberPath = "Caption", SelectedValuePath = "Id" });
                if (row != null) box.SelectedValue = row[key];
                else if (key is "RoleId" or "StatusId") box.SelectedValue = 1;
                controls[key] = box;
            }
            else if (key == "Secret")
            {
                var input = Add(new PasswordBox { MaxLength = 128 });
                controls[key] = input;
                passwordHint = PasswordHint(input);
            }
            else controls[key] = Add(new TextBox { Text = value, MaxLength = 100 });
        }
        var warning = Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Foreground = Brushes.Firebrick });
        void Warn(string message)
        {
            warning.Text = message;
            warning.BringIntoView();
        }
        Button("Сохранить", async () =>
        {
            warning.Text = "";
            var data = new Dictionary<string, object>();
            foreach (var (key, control) in controls)
            {
                if (control is ComboBox box)
                {
                    if (box.SelectedValue is not int selected)
                    {
                        Warn("Выберите значение поля «" + TitleFor(key) + "».");
                        return;
                    }
                    data[key] = selected;
                }
                else if (control is PasswordBox secret)
                {
                    var password = secret.Password;
                    if (row != null && password.Length == 0) continue;
                    passwordHint.Text = PasswordError(password);
                    if (passwordHint.Text.Length > 0)
                    {
                        passwordHint.BringIntoView();
                        return;
                    }
                    data[key] = await Task.Run(() => Hash(password));
                }
                else
                {
                    var s = ((TextBox)control).Text;
                    try
                    {
                        data[key] = key switch
                        {
                            "Qty" or "Stock" or "Discount" => (int)Number(key, s),
                            "Price" or "OldPrice" => Number(key, s),
                            _ => Validate(key, s)
                        };
                    }
                    catch (Notice ex) { Warn(TitleFor(key) + ". " + ex.Message); return; }
                }
            }
            if (e.Table == "Products") data["Picture"] = string.IsNullOrEmpty(picture) ? DBNull.Value : picture;
            if (!await TrySave(e, row, data, personal)) return;
            Page("Изменения сохранены");
            if (!personal) await Admin(e);
            else if (row == null) await Start();
            else await Profile();
        });
        Button("Отмена", () => !personal ? Admin(e) : row == null ? SignIn() : Catalog());
    }

    static string ImageRoot => Path.Combine(AppContext.BaseDirectory, "ProductImages");
    static BitmapSource Decode(Stream stream)
    {
        Require(stream.Length is > 0 and <= 4194304, "Изображение до 4 МБ.");
        var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
        Require(decoder is PngBitmapDecoder or JpegBitmapDecoder, "Нужен PNG или JPEG.");
        var frame = decoder.Frames[0];
        Require(frame.PixelWidth <= 3000 && frame.PixelHeight <= 3000, "Размер до 3000 × 3000.");
        var copy = new WriteableBitmap(frame); copy.Freeze(); return copy;
    }
    static string Import(string path)
    {
        using var input = File.OpenRead(path);
        var source = Decode(input);
        Directory.CreateDirectory(ImageRoot);
        string file = Guid.NewGuid().ToString("N") + ".png";
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(source));
        using var output = new FileStream(Path.Combine(ImageRoot, file), FileMode.CreateNew, FileAccess.Write);
        encoder.Save(output);
        Require(output.Length <= 4194304, "После обработки файл больше 4 МБ. Выберите изображение поменьше.");
        return "ProductImages/" + file;
    }
    static BitmapSource Photo(string relative)
    {
        try
        {
            if (!System.Text.RegularExpressions.Regex.IsMatch(relative, @"^ProductImages/[a-f0-9]{32}\.png$")) return null;
            using var input = File.OpenRead(Path.Combine(AppContext.BaseDirectory, relative));
            var photo = new BitmapImage(); photo.BeginInit(); photo.StreamSource = input;
            photo.CacheOption = BitmapCacheOption.OnLoad; photo.DecodePixelWidth = 240; photo.DecodePixelHeight = 240;
            photo.EndInit(); photo.Freeze(); return photo;
        }
        catch { return null; }
    }
}
