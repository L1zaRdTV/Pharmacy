using System.Data;
using Microsoft.Data.SqlClient;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static Pharmacy.Rules;

namespace Pharmacy;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += (_, a) => { a.Handled = true; Report(a.Exception); };
        TaskScheduler.UnobservedTaskException += (_, a) => a.SetObserved();
        new PharmacyWindow().Show();
    }
    internal static void Report(Exception error)
    {
        if (error is Microsoft.EntityFrameworkCore.DbUpdateException) error = error.GetBaseException();
        MessageBox.Show(error switch
        {
            Notice n => n.Message,
            SqlException { Number: 2627 or 2601 } => "Такая запись уже есть. Проверьте уникальные поля.",
            SqlException { Number: 547 } => "Запись связана с другими данными или значение вне диапазона.",
            SqlException { Number: -2 or 1205 } => "Сервер занят. Обновите данные и проверьте историю перед повтором.",
            SqlException sql => $"Ошибка SQL Server № {sql.Number}. Проверьте доступ к PharmacyStudy. Перед повтором проверьте данные.",
            _ => $"Не удалось выполнить действие. Код ошибки — {error.GetType().Name}."
        }, "Аптека • Проверка", MessageBoxButton.OK, MessageBoxImage.Information);
    }
}

sealed class SessionViewModel
{
    public int UserId { get; set; }
    public List<Line> Cart { get; } = [];
    public decimal Total => Cart.Sum(x => x.Total);
}

partial class PharmacyWindow : Window
{
    readonly SessionViewModel session = new();
    Guid requestKey = Guid.NewGuid();
    readonly StackPanel body = new() { Margin = new Thickness(24) };
    readonly WrapPanel nav = new() { VerticalAlignment = VerticalAlignment.Center };
    readonly ScrollViewer scroll = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    readonly Border surface = new() { CornerRadius = new CornerRadius(22), Margin = new Thickness(22,18,22,26) };
    Func<Task> resumeCatalog;
    bool firstAccount;
    bool busy;
    public PharmacyWindow()
    {
        Title = "Мята  /  Аптека"; Width = 1220; Height = 850; MinWidth = 540; MinHeight = 440;
        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        UseLayoutRounding = true;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Icon = new BitmapImage(new Uri("pack://application:,,,/logo.ico"));
        FontFamily = new FontFamily("Segoe UI"); FontSize = 15;
        Background = new SolidColorBrush(Color.FromRgb(241, 247, 246));
        Foreground = new SolidColorBrush(Color.FromRgb(20, 52, 60));
        DataContext = session;
        var layout = new DockPanel();
        var header = new WrapPanel { Background = Brushes.White, MaxWidth = 1280 };
        header.Children.Add(new Image { Source = Icon, Width = 36, Margin = new Thickness(18, 8, 8, 8) });
        header.Children.Add(new TextBlock { Text = "Мята", FontSize = 24, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 8, 26, 8) });
        header.Children.Add(nav);
        var band = new Border { Child = header, Background = Brushes.White, Padding = new Thickness(12,9,12,9),
            BorderBrush = BrushOf("Line"), BorderThickness = new Thickness(0,0,0,1) };
        DockPanel.SetDock(band, Dock.Top); layout.Children.Add(band);
        surface.Child = body;
        scroll.Content = surface;
        layout.Children.Add(scroll);
        Content = layout;
        Loaded += async (_, _) => await Run(Start);
        Closing += (_, e) => e.Cancel = busy;
    }
    async Task Run(Func<Task> action)
    {
        if (busy) return;
        busy = true; IsEnabled = false; Title = "Мята  /  Выполняется…";
        try { await action(); }
        catch (Exception ex) { App.Report(ex); }
        finally { busy = false; IsEnabled = true; Title = "Мята  /  Аптека"; }
    }
    Task<T> Query<T>(Func<Store, T> query)
    {
        int user = session.UserId;
        return Task.Run(() => { using var db = new Store(user); return query(db); });
    }
    T Add<T>(T element, Panel parent = null) where T : UIElement
    {
        (parent ?? body).Children.Add(element); return element;
    }
    Button Button(string caption, Func<Task> action, Panel parent = null)
    {
        var b = Add(new Button { Content = caption, HorizontalAlignment = HorizontalAlignment.Left }, parent);
        if (parent == nav)
        {
            var glyph = caption switch
            {
                "Каталог" => "\uE80A", "Корзина" => "\uE7BF", "Мои заказы" => "\uE81C",
                "Профиль" => "\uE77B", "Управление" => "\uE713", "Выход" => "\uE8AC",
                "Войти" => "\uE8D7", _ => "\uE710"
            };
            var content = new StackPanel { Orientation = Orientation.Horizontal };
            Add(new TextBlock { Text = glyph, FontFamily = new FontFamily("Segoe MDL2 Assets"),
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0,0,8,0) }, content);
            Add(new TextBlock { Text = caption }, content);
            b.Content = content;
            System.Windows.Automation.AutomationProperties.SetName(b, caption);
        }
        if (parent == nav || caption is "Сброс" or "Отмена" or "Создать аккаунт" or "Назад" or "Далее")
        {
            b.Background = BrushOf("Mint");
            b.Foreground = BrushOf("Pine");
        }
        if (caption is "Удалить" or "Убрать позицию") b.Background = Brushes.Firebrick;
        b.Click += async (_, _) => await Run(action);
        return b;
    }
    Brush BrushOf(string name) => (Brush)FindResource(name);
    TextBlock Label(string text, int size = 15, Panel parent = null) => Add(new TextBlock
    {
        Text = text, TextWrapping = TextWrapping.Wrap, FontSize = size,
        Foreground = BrushOf(size >= 18 ? "Ink" : "Muted"),
        FontWeight = size >= 18 ? FontWeights.Bold : FontWeights.Normal,
        Margin = new Thickness(4, 6, 4, 5)
    }, parent);

    void Page(string title, string subtitle = null, double width = 1280)
    {
        body.Children.Clear();
        surface.MaxWidth = width;
        surface.Background = Brushes.White;
        scroll.ScrollToTop();
        var hero = new Grid();
        Add(new Border { Background = new LinearGradientBrush(Color.FromRgb(14,59,58),
            Color.FromRgb(0,114,93), 18), CornerRadius = new CornerRadius(16),
            Child = hero, Margin = new Thickness(0,0,0,16), ClipToBounds = true });
        var emblem = Add(new TextBlock { Text = "✚", FontSize = 118, Foreground = Brushes.White,
            Opacity = 0.09, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
            RenderTransform = new RotateTransform(15), RenderTransformOrigin = new Point(.5,.5) }, hero);
        emblem.Height = 100;
        var text = Add(new StackPanel { Margin = new Thickness(19,13,20,15) }, hero);
        Label("М Я Т А    /    А П Т Е К А", 11, text).Foreground = BrushOf("Mint");
        Label(title, 27, text).Foreground = Brushes.White;
        if (subtitle != null) Label(subtitle, 14, text).Foreground = BrushOf("Mint");
    }
    TextBlock PasswordHint(PasswordBox input)
    {
        var hint = Add(new TextBlock { Foreground = Brushes.Firebrick, TextWrapping = TextWrapping.Wrap });
        input.PasswordChanged += (_, _) => hint.Text = string.Empty;
        return hint;
    }

    async Task Start()
    {
        nav.Children.Clear(); session.UserId = 0; session.Cart.Clear();
        Page("Подключение к аптеке");
        Button("Повторить подключение", Start);
        firstAccount = await Task.Run(Store.Initialize);
        resumeCatalog = () => Catalog();
        await SignIn();
    }

    async Task Guest()
    {
        nav.Children.Clear();
        Button("Войти", SignIn, nav);
        Button("Создать аккаунт", Register, nav);
        await resumeCatalog();
    }

    Task Register() => Edit(Store.Tables[1], null, true);

    Task SignIn()
    {
        nav.Children.Clear();
        Page("Добро пожаловать", "Войдите для заказа или откройте каталог без регистрации.", 530);
        if (firstAccount) Label("Первый зарегистрированный аккаунт станет администратором.");

        Label("Электронная почта или телефон"); var login = Add(new TextBox { MaxLength = 100 });
        Label("Пароль"); var password = Add(new PasswordBox { MaxLength = 128 });
        var hint = PasswordHint(password);
        Button("Войти", async () =>
        {
            var name = login.Text; var pass = password.Password;
            hint.Text = PasswordError(pass);
            if (hint.Text.Length > 0) return;
            var userId = await Task.Run(() => Store.Login(name, pass));
            if (userId == 0)
            {
                hint.Text = "Проверьте логин и пароль.";
                return;
            }
            var role = await Task.Run(() => { using var db = new Store(userId); return db.Role; });
            session.UserId = userId;
            nav.Children.Clear();
            Button("Каталог", () => Catalog(), nav); Button("Корзина", Cart, nav); Button("Мои заказы", () => History(), nav);
            Button("Профиль", Profile, nav);
            if (role >= 2) Button("Управление", () => Admin(Store.Tables[0]), nav);
            Button("Выход", Start, nav);
            Page("Загрузка каталога"); await resumeCatalog();
        }).HorizontalAlignment = HorizontalAlignment.Stretch;
        Button("Создать аккаунт", Register).HorizontalAlignment = HorizontalAlignment.Stretch;
        Button("Продолжить как гость   →", Guest).HorizontalAlignment = HorizontalAlignment.Stretch;
        return Task.CompletedTask;
    }
    async Task Profile()
    {
        var user = await Query(db => db.Read("SELECT Id,Person,Phone,Email,Ver FROM Users WHERE Id=@p0", db.User));
        await Edit(Store.Tables[1], user.Rows[0], true);
    }
    DataGrid GridOf(object rows, params string[] fields)
    {
        var grid = Add(new DataGrid
        {
            ItemsSource = (System.Collections.IEnumerable)rows,
            IsReadOnly = true,
            SelectionMode = DataGridSelectionMode.Single,
            AutoGenerateColumns = false,
            MaxHeight = 390,
            MinHeight = 100,
            HeadersVisibility = DataGridHeadersVisibility.Column,
            GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
            RowHeight = 56,
            ColumnHeaderHeight = 44,
            AlternatingRowBackground = Background
        });
        foreach (var key in fields)
        {
            var binding = new Binding(key);
            if (key is "Price" or "Total" or "OldPrice") binding.StringFormat = "{0:N2} ₽";
            if (key == "Created") binding.StringFormat = "{0:dd.MM.yyyy HH:mm}";
            var col = new DataGridTextColumn { Binding = binding, Header = TitleFor(key), MinWidth = 92 };
            grid.Columns.Add(col);
        }
        return grid;
    }
    static DataRow Selected(DataGrid grid) => (grid.SelectedItem as DataRowView)?.Row ?? throw new Notice("Выберите строку.");
    async Task Catalog(string search = "", int category = 0, int sort = 0, int page = 0)
    {
        search = search.Trim();
        string[] orders = ["Name", "Price", "Price DESC", "Stock DESC"];
        var (rows, categories) = await Query(db =>
        {
            var result = db.Read($@"SELECT Id,Name,Price,OldPrice,Discount,Stock,Picture, (SELECT Name FROM dbo.Categories WHERE Id=Products.CategoryId) Category
                FROM dbo.Products WHERE (@p0=N'' OR CHARINDEX(@p0,Name)>0) AND (@p1=0 OR CategoryId=@p1)
                ORDER BY {orders[sort]},Id OFFSET @p2 ROWS FETCH NEXT 31 ROWS ONLY", search, category, page * 30);
            result.Columns.Add("Thumb", typeof(BitmapSource));
            foreach (DataRow r in result.Rows) r["Thumb"] = Photo(r["Picture"].ToString()) ?? (object)DBNull.Value;
            return (result, db.Read("SELECT 0 Id,N'Все категории' Name UNION ALL SELECT Id,Name FROM Categories"));
        });
        resumeCatalog = () => Catalog(search, category, sort, page);
        Page("Каталог препаратов", session.UserId == 0
            ? "Гостевой режим   •   Войдите, чтобы собрать корзину и оформить заказ."
            : "Выберите товары и заберите заказ в удобной аптеке.");
        surface.Background = Brushes.Transparent;
        Label("Поиск по названию");
        var bar = Add(new WrapPanel());
        var input = Add(new TextBox { Text = search, Width = 230, MaxLength = 100, ToolTip = "Часть названия" }, bar);
        var filter = Add(new ComboBox { ItemsSource = categories.DefaultView, DisplayMemberPath = "Name", SelectedValuePath = "Id", SelectedValue = category }, bar);
        var order = Add(new ComboBox { ItemsSource = new[] { "По названию", "Сначала дешевле", "Сначала дороже", "По остатку" }, SelectedIndex = sort }, bar);
        Button("Найти", () => Catalog(input.Text.Trim(), (int?)filter.SelectedValue ?? 0, order.SelectedIndex), bar).IsDefault = true;
        Button("Сброс", () => Catalog(), bar);
        if (rows.Rows.Count == 0)
        {
            if (search.Length == 0 && category == 0 && page == 0)
                Label("В базе PharmacyStudy нет товаров. Добавьте их через раздел «Управление» или выполните RestoreProducts.sql в SSMS.");
            else
                Label("Нет совпадений. Измените запрос или нажмите «Сброс».");
        }
        var cards = Add(new WrapPanel());
        cards.SizeChanged += (_, e) =>
        {
            int columns = Math.Clamp((int)(e.NewSize.Width / 258), 1, 4);
            cards.ItemWidth = Math.Floor(e.NewSize.Width / columns);
        };
        foreach (var row in rows.AsEnumerable().Take(30)) ProductCard(row, cards);
        if (page > 0 || rows.Rows.Count > 30)
            Pager(page, rows.Rows.Count > 30, p => Catalog(search, category, sort, p));
    }
    void Pager(int page, bool next, Func<int, Task> load)
    {
        var bar = Add(new WrapPanel());
        if (page > 0) Button("Назад", () => load(page - 1), bar);
        Add(new TextBlock { Text = $"Страница {page + 1}", Margin = new Thickness(10) }, bar);
        if (next) Button("Далее", () => load(page + 1), bar);
    }
    async Task Cart()
    {
        var branches = await Query(db => db.Read("SELECT Id,Name FROM Branches ORDER BY Name"));
        Page("Моя корзина", "Проверьте количество и выберите пункт выдачи.", 860);
        if (session.Cart.Count == 0) { Label("Корзина пуста"); Button("Перейти в каталог", resumeCatalog); return; }
        var grid = GridOf(session.Cart, "Name", "Price", "Qty", "Total");
        Button("Убрать позицию", async () =>
        {
            Require(grid.SelectedItem != null, "Выберите позицию.");
            requestKey = Guid.NewGuid();
            session.Cart.Remove((Line)grid.SelectedItem); await Cart();
        });
        Button("Продолжить покупки", resumeCatalog);
        Label($"Итого   {session.Total:N2} ₽", 22);
        Label("Аптека для самовывоза");
        var branch = Add(new ComboBox { ItemsSource = branches.DefaultView, DisplayMemberPath = "Name", SelectedValuePath = "Id", SelectedIndex = 0 });
        Button("Оформить заказ", async () =>
        {
            var id = (int?)branch.SelectedValue ?? throw new Notice("Выберите аптеку.");
            var lines = session.Cart.ToArray();
            var number = await Query(db => db.Checkout(lines, id, requestKey));
            requestKey = Guid.NewGuid(); session.Cart.Clear(); Page($"Заказ №{number} принят");
            Button("К моим заказам", () => History());
        });
    }
    async Task History(int page = 0)
    {
        var rows = await Query(db => db.Read(@"SELECT o.Id,o.Created,b.Name Branch,s.Name Status,p.Name,i.Qty,i.Price,i.Price*i.Qty Total
            FROM Orders o JOIN Branches b ON b.Id=o.BranchId JOIN Statuses s ON s.Id=o.StatusId
            LEFT JOIN OrderItems i ON i.OrderId=o.Id LEFT JOIN Products p ON p.Id=i.ProductId
            WHERE o.UserId=@p0 ORDER BY o.Id DESC,i.Id OFFSET @p1 ROWS FETCH NEXT 50 ROWS ONLY", db.User, page * 50));
        Page("Мои заказы", "Здесь отображаются позиции заказов и их текущий статус.");
        if (rows.Rows.Count == 0) Label("На этой странице пока нет заказов.");
        GridOf(rows.DefaultView, "Id", "Created", "Branch", "Status", "Name", "Qty", "Price", "Total");
        Pager(page, rows.Rows.Count == 50, p => History(p));
    }
}
