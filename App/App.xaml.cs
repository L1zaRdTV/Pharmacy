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
            SqlException => "Проверьте запуск SQL Server LocalDB и доступ к PharmacyStudy. Перед повтором проверьте историю.",
            _ => "Не удалось выполнить действие. Проверьте данные и доступ к файлам."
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
    readonly WrapPanel nav = new();
    bool busy;
    public PharmacyWindow()
    {
        Title = "Мята  /  Аптека"; Width = 1060; Height = 760; MinWidth = 540; MinHeight = 440;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Icon = new BitmapImage(new Uri("pack://application:,,,/logo.ico"));
        FontFamily = new FontFamily("Segoe UI"); FontSize = 15;
        Background = new SolidColorBrush(Color.FromRgb(241, 247, 246));
        Foreground = new SolidColorBrush(Color.FromRgb(20, 52, 60));
        DataContext = session;
        var layout = new DockPanel();
        var header = new WrapPanel { Background = Brushes.White };
        header.Children.Add(new Image { Source = Icon, Width = 36, Margin = new Thickness(18, 8, 8, 8) });
        header.Children.Add(new TextBlock { Text = "Мята", FontSize = 24, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 8, 26, 8) });
        header.Children.Add(nav);
        DockPanel.SetDock(header, Dock.Top); layout.Children.Add(header);
        layout.Children.Add(new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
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
    void Button(string caption, Func<Task> action, Panel parent = null)
    {
        var b = Add(new Button { Content = caption, HorizontalAlignment = HorizontalAlignment.Left }, parent);
        b.Click += async (_, _) => await Run(action);
    }
    void Label(string text, int size = 15) => Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontSize = size, Margin = new Thickness(4, 6, 4, 5) });
    void Page(string title)
    {
        body.Children.Clear(); body.MaxWidth = double.PositiveInfinity;
        Label(title, 27);
        if (body.Parent is ScrollViewer sc) sc.ScrollToTop();
        body.BringIntoView();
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
        if (await Task.Run(Store.Initialize)) { await Edit(Store.Tables[1], null, true); return; }
        Page("Вход в аптеку"); body.MaxWidth = 430;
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
            session.UserId = userId;
            var role = await Query(db => db.Role);
            Button("Каталог", () => Catalog(), nav); Button("Корзина", Cart, nav); Button("Мои заказы", () => History(), nav);
            Button("Профиль", Profile, nav);
            if (role >= 2) Button("Управление", () => Admin(Store.Tables[0]), nav);
            Button("Выход", Start, nav);
            Page("Загрузка каталога"); await Catalog();
        });
        Button("Создать аккаунт", () => Edit(Store.Tables[1], null, true));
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
            ColumnHeaderHeight = 36,
            AlternatingRowBackground = Brushes.WhiteSmoke
        });
        foreach (var key in fields)
        {
            DataGridColumn col = key switch
            {
                "Thumb" or "Cost" => new DataGridTemplateColumn { CellTemplate = (DataTemplate)FindResource(key) },
                _ => new DataGridTextColumn { Binding = new Binding(key) }
            };
            col.Header = TitleFor(key); col.MinWidth = 80; col.SortMemberPath = key == "Cost" ? "Price" : key;
            grid.Columns.Add(col);
        }
        return grid;
    }
    static DataRow Selected(DataGrid grid) => (grid.SelectedItem as DataRowView)?.Row ?? throw new Notice("Выберите строку.");
    async Task Catalog(string search = "", int category = 0, int sort = 0, int page = 0)
    {
        string[] orders = ["Name", "Price", "Price DESC", "Stock DESC"];
        var (rows, categories) = await Query(db =>
        {
            var result = db.Read($@"SELECT Id,Name,Price,OldPrice,Discount,Stock,Picture,CONVERT(int,CASE WHEN Price>1000 THEN 1 ELSE 0 END) Premium
                FROM Products WHERE CHARINDEX(@p0,Name)>0 AND (@p1=0 OR CategoryId=@p1)
                ORDER BY {orders[sort]},Id OFFSET @p2 ROWS FETCH NEXT 30 ROWS ONLY", search, category, page * 30);
            result.Columns.Add("Thumb", typeof(BitmapSource));
            foreach (DataRow r in result.Rows) r["Thumb"] = Photo(r["Picture"].ToString()) ?? (object)DBNull.Value;
            return (result, db.Read("SELECT 0 Id,N'Все категории' Name UNION ALL SELECT Id,Name FROM Categories"));
        });
        Page("Каталог препаратов");
        var bar = Add(new WrapPanel());
        var input = Add(new TextBox { Text = search, MaxLength = 100, ToolTip = "Часть названия" }, bar);
        var filter = Add(new ComboBox { ItemsSource = categories.DefaultView, DisplayMemberPath = "Name", SelectedValuePath = "Id", SelectedValue = category }, bar);
        var order = Add(new ComboBox { ItemsSource = new[] { "По названию", "Сначала дешевле", "Сначала дороже", "По остатку" }, SelectedIndex = sort }, bar);
        Button("Найти", () => Catalog(input.Text.Trim(), (int?)filter.SelectedValue ?? 0, order.SelectedIndex), bar);
        Button("Сброс", () => Catalog(), bar);
        var grid = GridOf(rows.DefaultView, "Thumb", "Name", "Cost", "Discount", "Stock");
        grid.LoadingRow += (_, a) =>
        {
            if (a.Row.Item is DataRowView item)
                a.Row.Background = (int)item["Premium"] == 1 ? Brushes.PeachPuff : Brushes.White;
        };
        if (rows.Rows.Count == 0) Label("Ничего не найдено.");
        Pager(page, rows.Rows.Count == 30, p => Catalog(search, category, sort, p));
        Label("Выберите препарат и укажите количество упаковок (1–99)");
        var line = Add(new WrapPanel());
        var count = Add(new TextBox { Text = "1", MaxLength = 12 }, line);
        Button("В корзину", async () =>
        {
            var row = Selected(grid); var id = (int)row["Id"];
            var old = session.Cart.Find(x => x.Id == id);
            int qty = (int)Number("Qty", count.Text) + (old?.Qty ?? 0);
            Require(qty <= 99 && qty <= (int)row["Stock"], "Превышен остаток или лимит 99 упаковок.");
            Require(old != null || session.Cart.Count < 50, "Лимит 50 позиций.");
            requestKey = Guid.NewGuid();
            session.Cart.Remove(old);
            session.Cart.Add(new(id, (string)row["Name"], (decimal)row["Price"], qty));
            await Cart();
        }, line);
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
        Page("Моя корзина");
        if (session.Cart.Count == 0) { Label("Корзина пуста"); return; }
        var grid = GridOf(session.Cart, "Name", "Price", "Qty", "Total");
        Button("Убрать позицию", async () =>
        {
            Require(grid.SelectedItem != null, "Выберите позицию.");
            requestKey = Guid.NewGuid();
            session.Cart.Remove((Line)grid.SelectedItem); await Cart();
        });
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
        Page("Мои заказы");
        GridOf(rows.DefaultView, "Id", "Created", "Branch", "Status", "Name", "Qty", "Price", "Total");
        Pager(page, rows.Rows.Count == 50, p => History(p));
    }
}
