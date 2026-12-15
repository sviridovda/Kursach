using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;

namespace RitmFinance
{
    public sealed class FinanceApp
    {
        private readonly UserControl shell;
        private readonly ContentControl host;
        private readonly DispatcherTimer toastTimer = new DispatcherTimer();
        private readonly string[] pages = { "overview", "operations", "budgets", "goals", "accounts", "analytics" };
        private readonly string[] titles = { "Обзор финансов", "История операций", "Месячный бюджет", "Финансовые цели", "Мои счета", "Финансовая аналитика" };
        private UserControl page;
        private bool income;
        private Guid? editingId;
        private DateTime? periodFrom;
        private DateTime? periodTo;
        private readonly OperationStore store;
        private List<Operation> operations;
        private string loadError;
        private static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru-RU");

        private static readonly string Folder = AppDomain.CurrentDomain.BaseDirectory;

        public FinanceApp(OperationStore operationStore = null)
        {
            store = operationStore ?? new OperationStore(Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RitmFinance", "operations.json"));
            try { operations = store.Load(); }
            catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException || ex is JsonException)
            {
                operations = new List<Operation>();
                loadError = "Не удалось прочитать файл операций. Исходный файл сохранён. Закройте приложение и проверьте operations.json в папке RitmFinance в LocalAppData.";
            }
            Application.Current.Resources = (ResourceDictionary)Read("Theme.xaml");
            shell = (UserControl)Read("Views/Shell.xaml");
            host = (ContentControl)shell.FindName("PageHost");
            foreach (string key in pages)
            {
                string captured = key;
                Button button = (Button)shell.FindName("Nav_" + key);
                button.Click += delegate { Navigate(captured); };
            }
            ButtonOf(shell, "AddOperation").Click += delegate { OpenOperation(); };
            ButtonOf(shell, "CloseModal").Click += delegate { CloseDialogs(); };
            ButtonOf(shell, "CancelModal").Click += delegate { CloseDialogs(); };
            ButtonOf(shell, "TypeExpense").Click += delegate { SetType(false); };
            ButtonOf(shell, "TypeIncome").Click += delegate { SetType(true); };
            ButtonOf(shell, "SaveOperation").Click += delegate { SaveOperation(); };
            toastTimer.Interval = TimeSpan.FromSeconds(4);
            toastTimer.Tick += delegate { ((Border)shell.FindName("Toast")).Visibility = Visibility.Collapsed; toastTimer.Stop(); };
            Navigate("operations");
            if (loadError != null) MessageBox.Show(loadError, "Не удалось загрузить операции", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        private static object Read(string relative)
        {
            using (FileStream stream = File.OpenRead(Path.Combine(Folder, relative)))
                return XamlReader.Load(stream);
        }

        private static Button ButtonOf(FrameworkElement scope, string name)
        {
            return (Button)scope.FindName(name);
        }

        private static SolidColorBrush Brush(string color)
        {
            return (SolidColorBrush)new BrushConverter().ConvertFromString(color);
        }

        public void Navigate(string key)
        {
            int index = Array.IndexOf(pages, key);
            if (index < 0) throw new ArgumentException("Unknown screen: " + key);
            page = (UserControl)Read("Views/" + key + ".xaml");
            host.Content = page;
            ((TextBlock)shell.FindName("PageTitle")).Text = titles[index] + (key == "operations" ? "" : " · макет");
            ((TextBlock)shell.FindName("DataNotice")).Text = key == "operations" ? "Операции хранятся на этом компьютере" : "Демонстрационные данные";
            foreach (string nav in pages)
            {
                Button navButton = ButtonOf(shell, "Nav_" + nav);
                navButton.Background = Brush(nav == key ? "#2D4572" : "Transparent");
                SetNavColor(navButton.Content as DependencyObject, nav == key ? "#FFFFFF" : "#A5B2C5");
            }
            if (key == "overview")
            {
                ButtonOf(page, "AllOperations").Click += delegate { Navigate("operations"); };
                ButtonOf(page, "AllGoals").Click += delegate { Navigate("goals"); };
            }
            if (key == "operations")
            {
                SetPeriod(null, null);
                ((TextBox)page.FindName("SearchInput")).TextChanged += delegate { FilterTransactions(); };
                ((ComboBox)page.FindName("FilterType")).SelectionChanged += delegate { FilterTransactions(); };
                ButtonOf(page, "ApplyPeriod").Click += delegate { ApplyPeriod(); };
                ButtonOf(page, "ResetPeriod").Click += delegate { SetPeriod(null, null); };
                ButtonOf(page, "CurrentMonth").Click += delegate
                {
                    DateTime today = DateTime.Today;
                    DateTime first = new DateTime(today.Year, today.Month, 1);
                    SetPeriod(first, first.AddDays(DateTime.DaysInMonth(today.Year, today.Month) - 1));
                };
                foreach (string name in new[] { "PeriodFromInput", "PeriodToInput" })
                    ((TextBox)page.FindName(name)).KeyDown += delegate(object sender, KeyEventArgs e)
                    {
                        if (e.Key == Key.Enter) { ApplyPeriod(); e.Handled = true; }
                    };
            }
            if (key == "goals")
            {
                string[] names = { "Новый ноутбук", "Путешествие к морю", "Финансовая подушка" };
                for (int i = 0; i < 3; i++)
                {
                    string selected = names[i];
                    ButtonOf(page, "GoalTopup" + i).Click += delegate { OpenGoal(selected); };
                }
            }
        }

        private static string Money(decimal amount)
        {
            return amount.ToString("N2", Russian) + " ₽";
        }

        private void SaveOperation()
        {
            if (loadError != null) { Notify("Сохранение недоступно: сначала восстановите файл операций"); return; }
            decimal amount;
            string raw = ((TextBox)shell.FindName("AmountInput")).Text.Replace(" ", "").Replace("\u00a0", "").Replace(",", ".");
            if (!Decimal.TryParse(raw, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out amount)
                || amount <= 0 || amount > 999999999999.99m || Decimal.Round(amount, 2) != amount)
            { Notify("Введите сумму от 0,01 до 999 999 999 999,99 ₽ (до двух знаков после запятой)"); return; }
            string title = ((TextBox)shell.FindName("TitleInput")).Text.Trim();
            if (title.Length == 0) { Notify("Добавьте название операции"); return; }
            DateTime date;
            if (!DateTime.TryParseExact(((TextBox)shell.FindName("DateInput")).Text.Trim(), "dd.MM.yyyy", Russian, DateTimeStyles.None, out date))
            { Notify("Укажите дату в формате ДД.ММ.ГГГГ"); return; }
            var operation = new Operation
            {
                Id = editingId ?? Guid.NewGuid(),
                Title = title, Amount = amount, IsIncome = income, Date = date,
                Category = (string)((ComboBoxItem)((ComboBox)shell.FindName("CategoryInput")).SelectedItem).Content,
                Account = (string)((ComboBoxItem)((ComboBox)shell.FindName("AccountInput")).SelectedItem).Content,
                Comment = ((TextBox)shell.FindName("CommentInput")).Text.Trim()
            };
            bool isEditing = editingId.HasValue;
            var updated = new List<Operation>(operations);
            if (isEditing)
            {
                int index = updated.FindIndex(item => item.Id == editingId.Value);
                if (index < 0) { Notify("Операция не найдена. Откройте её заново из истории."); return; }
                updated[index] = operation;
            }
            else updated.Add(operation);
            try { store.Save(updated); }
            catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException)
            { Notify("Не удалось сохранить операцию. Проверьте доступ к папке данных и свободное место."); return; }
            operations = updated;
            CloseDialogs();
            if (page.FindName("TransactionRows") != null) FilterTransactions();
            else Navigate("operations");
            bool outsidePeriod = (periodFrom.HasValue && operation.Date < periodFrom.Value)
                || (periodTo.HasValue && operation.Date > periodTo.Value);
            Notify((isEditing ? "Изменения сохранены" : "Операция сохранена")
                + (outsidePeriod ? ". Дата операции вне выбранного периода." : ""));
        }

        private string PeriodCaption()
        {
            if (!periodFrom.HasValue && !periodTo.HasValue) return "всё время";
            if (!periodFrom.HasValue) return "по " + periodTo.Value.ToString("dd.MM.yyyy", Russian);
            if (!periodTo.HasValue) return "с " + periodFrom.Value.ToString("dd.MM.yyyy", Russian);
            return periodFrom.Value.ToString("dd.MM.yyyy", Russian) + " — " + periodTo.Value.ToString("dd.MM.yyyy", Russian);
        }

        private void ApplyPeriod()
        {
            string start = ((TextBox)page.FindName("PeriodFromInput")).Text.Trim();
            string end = ((TextBox)page.FindName("PeriodToInput")).Text.Trim();
            DateTime from = default(DateTime), to = default(DateTime);
            string error = null;
            if ((start.Length > 0 && !DateTime.TryParseExact(start, "dd.MM.yyyy", Russian, DateTimeStyles.None, out from))
                || (end.Length > 0 && !DateTime.TryParseExact(end, "dd.MM.yyyy", Russian, DateTimeStyles.None, out to)))
                error = "Введите даты в формате ДД.ММ.ГГГГ.";
            else if (start.Length > 0 && end.Length > 0 && from > to)
                error = "Начало периода должно быть не позже окончания.";
            if (error != null)
            {
                var status = (TextBlock)page.FindName("PeriodStatus");
                status.Text = error + " Период не применён. Показано: " + PeriodCaption() + ".";
                status.Foreground = Brush("#C63D4B");
                return;
            }
            SetPeriod(start.Length == 0 ? (DateTime?)null : from, end.Length == 0 ? (DateTime?)null : to);
        }

        private void SetPeriod(DateTime? from, DateTime? to)
        {
            periodFrom = from;
            periodTo = to;
            ((TextBox)page.FindName("PeriodFromInput")).Text = from.HasValue ? from.Value.ToString("dd.MM.yyyy", Russian) : "";
            ((TextBox)page.FindName("PeriodToInput")).Text = to.HasValue ? to.Value.ToString("dd.MM.yyyy", Russian) : "";
            var status = (TextBlock)page.FindName("PeriodStatus");
            status.Text = "Период: " + PeriodCaption() + ". Пустая дата — без ограничения.";
            status.Foreground = Brush("#7B8798");
            FilterTransactions();
        }

        private void FilterTransactions()
        {
            string query = ((TextBox)page.FindName("SearchInput")).Text.Trim();
            ((TextBlock)page.FindName("SearchPlaceholder")).Visibility = query.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            int kind = ((ComboBox)page.FindName("FilterType")).SelectedIndex;
            var periodOperations = operations.Where(item => (!periodFrom.HasValue || item.Date.Date >= periodFrom.Value)
                && (!periodTo.HasValue || item.Date.Date <= periodTo.Value)).ToList();
            var filtered = periodOperations.Where(item => (kind == 0 || (kind == 1 && !item.IsIncome) || (kind == 2 && item.IsIncome))
                && String.Join(" ", item.Title, item.Category, item.Account, item.Comment).IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0)
                .OrderByDescending(item => item.Date).ThenByDescending(item => operations.IndexOf(item)).ToList();
            var rows = (StackPanel)page.FindName("TransactionRows");
            rows.Children.Clear();
            foreach (var operation in filtered) rows.Children.Add(CreateRow(operation));
            if (filtered.Count == 0) rows.Children.Add(new TextBlock
            {
                Text = operations.Count == 0 ? "Пока нет операций. Добавьте первый доход или расход."
                    : periodOperations.Count == 0 ? "За выбранный период операций нет." : "По вашему запросу ничего не найдено",
                Foreground = Brush("#7B8798"), Margin = new Thickness(0, 60, 0, 0), HorizontalAlignment = HorizontalAlignment.Center
            });
            decimal incoming = periodOperations.Where(item => item.IsIncome).Sum(item => item.Amount);
            decimal outgoing = periodOperations.Where(item => !item.IsIncome).Sum(item => item.Amount);
            ((TextBlock)page.FindName("IncomeTotal")).Text = "+" + Money(incoming);
            ((TextBlock)page.FindName("ExpenseTotal")).Text = "−" + Money(outgoing);
            ((TextBlock)page.FindName("NetTotal")).Text = Money(incoming - outgoing);
            ((TextBlock)page.FindName("NetLabel")).Text = periodFrom.HasValue || periodTo.HasValue ? "Итог за период" : "Итог за всё время";
            ((TextBlock)page.FindName("OperationCount")).Text = "Показано: " + filtered.Count + " из " + periodOperations.Count
                + " за период · суммы по всем операциям периода";
        }

        private Border CreateRow(Operation operation)
        {
            var grid = new Grid();
            foreach (double width in new[] { 36.0, -1.0, 175.0, 170.0, 120.0, 42.0 })
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = width < 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(width) });
            string color = operation.IsIncome ? "#229B78" : "#396CF3";
            var badge = new Border { Width = 36, Height = 36, CornerRadius = new CornerRadius(10), Background = Brush(operation.IsIncome ? "#EAF7F1" : "#ECF2FF"),
                Child = new TextBlock { Text = operation.IsIncome ? "+" : "−", FontSize = 23, Foreground = Brush(color), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            grid.Children.Add(badge);
            var name = new StackPanel { Margin = new Thickness(12, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center, ToolTip = operation.Title + "\n" + operation.Comment };
            name.Children.Add(new TextBlock { Text = operation.Title, FontSize = 12, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
            name.Children.Add(new TextBlock { Text = operation.Date.ToString("dd MMMM yyyy", Russian), FontSize = 10, Foreground = Brush("#7B8798"), Margin = new Thickness(0, 4, 0, 0) });
            Grid.SetColumn(name, 1); grid.Children.Add(name);
            string[] values = { operation.Category, operation.Account, (operation.IsIncome ? "+" : "−") + Money(operation.Amount) };
            for (int i = 0; i < values.Length; i++)
            {
                var text = new TextBlock { Text = values[i], ToolTip = values[i], FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center,
                    Foreground = Brush(i == 2 && operation.IsIncome ? "#229B78" : "#19283E"), Margin = new Thickness(0, 0, i == 2 ? 0 : 12, 0),
                    HorizontalAlignment = i == 2 ? HorizontalAlignment.Right : HorizontalAlignment.Stretch };
                Grid.SetColumn(text, i + 2); grid.Children.Add(text);
            }
            var edit = new Button
            {
                Content = "✎", ToolTip = "Редактировать операцию", Width = 30, Height = 30,
                Padding = new Thickness(0), Margin = new Thickness(12, 0, 0, 0), FontSize = 18,
                Style = (Style)Application.Current.FindResource("Secondary")
            };
            System.Windows.Automation.AutomationProperties.SetName(edit, "Редактировать: " + operation.Title);
            edit.Click += delegate { OpenOperation(operation); };
            Grid.SetColumn(edit, 5); grid.Children.Add(edit);
            var row = new Border { Child = grid, Tag = operation, Background = Brushes.Transparent, Cursor = Cursors.Hand,
                BorderBrush = Brush("#F0F2F6"), BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(0, 10, 0, 10) };
            row.MouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e) { OpenOperation(operation); e.Handled = true; };
            return row;
        }

        private static void SetNavColor(DependencyObject item, string color)
        {
            if (item == null) return;
            TextBlock label = item as TextBlock;
            if (label != null) label.Foreground = Brush(color);
            System.Windows.Shapes.Path icon = item as System.Windows.Shapes.Path;
            if (icon != null) icon.Stroke = Brush(color);
            foreach (object child in LogicalTreeHelper.GetChildren(item)) SetNavColor(child as DependencyObject, color);
        }

        public void OpenOperation(Operation operation = null)
        {
            editingId = operation == null ? (Guid?)null : operation.Id;
            ((TextBlock)shell.FindName("OperationDialogTitle")).Text = operation == null ? "Новая операция" : "Редактировать операцию";
            ButtonOf(shell, "SaveOperation").Content = operation == null ? "Сохранить операцию" : "Сохранить изменения";
            ((Border)shell.FindName("ModalLayer")).Visibility = Visibility.Visible;
            ((TextBox)shell.FindName("AmountInput")).Text = operation == null ? "0" : operation.Amount.ToString("0.00", Russian);
            ((TextBox)shell.FindName("TitleInput")).Text = operation == null ? "" : operation.Title;
            ((TextBox)shell.FindName("DateInput")).Text = (operation == null ? DateTime.Today : operation.Date).ToString("dd.MM.yyyy", Russian);
            ((TextBox)shell.FindName("CommentInput")).Text = operation == null ? "" : operation.Comment;
            ((ComboBox)shell.FindName("AccountInput")).SelectedIndex = 0;
            SetType(operation != null && operation.IsIncome);
            if (operation != null)
            {
                SelectItem((ComboBox)shell.FindName("CategoryInput"), operation.Category);
                SelectItem((ComboBox)shell.FindName("AccountInput"), operation.Account);
            }
        }

        private static void SelectItem(ComboBox comboBox, string text)
        {
            var item = comboBox.Items.OfType<ComboBoxItem>().FirstOrDefault(candidate => (string)candidate.Content == text);
            if (item == null) { item = new ComboBoxItem { Content = text }; comboBox.Items.Add(item); }
            comboBox.SelectedItem = item;
        }

        private void SetType(bool value)
        {
            income = value;
            Button expense = ButtonOf(shell, "TypeExpense"), incoming = ButtonOf(shell, "TypeIncome");
            expense.Background = Brush(income ? "#F1F4F9" : "#396CF3");
            expense.Foreground = Brush(income ? "#19283E" : "White");
            incoming.Background = Brush(income ? "#396CF3" : "#F1F4F9");
            incoming.Foreground = Brush(income ? "White" : "#19283E");
            ComboBox categories = (ComboBox)shell.FindName("CategoryInput");
            categories.Items.Clear();
            string[] names = income ? new[] { "Зарплата", "Подработка", "Подарок", "Другой доход" }
                : new[] { "Продукты", "Кафе и рестораны", "Транспорт", "Покупки", "Подписки", "Другие расходы" };
            foreach (string name in names) categories.Items.Add(new ComboBoxItem { Content = name });
            categories.SelectedIndex = 0;
        }

        private Border goalOverlay;
        public void OpenGoal(string name)
        {
            if (goalOverlay != null) ((Grid)shell.Content).Children.Remove(goalOverlay);
            string xaml = "<Border xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' Background='#75111D30'>" +
                "<Border Width='480' Padding='32' CornerRadius='20' Background='White' VerticalAlignment='Center' HorizontalAlignment='Center'><StackPanel>" +
                "<TextBlock Text='Пополнить цель' FontSize='27' FontWeight='SemiBold'/><TextBlock Text='" + name + "' Foreground='#7B8798' Margin='0,9,0,26' FontSize='14'/>" +
                "<TextBlock Text='Сумма пополнения, ₽' FontSize='12' Margin='0,0,0,8' Foreground='#7B8798'/><TextBox Name='GoalAmount' Text='5 000' FontSize='30' Height='66'/>" +
                "<TextBlock Text='Списать со счёта' FontSize='12' Margin='0,22,0,8' Foreground='#7B8798'/><Border Background='#F5F7FB' CornerRadius='9' Padding='16'><StackPanel><TextBlock Text='Основная карта • 4821' FontSize='14' FontWeight='SemiBold'/><TextBlock Text='Доступно 168 450 ₽' Foreground='#7B8798' FontSize='12' Margin='0,6,0,0'/></StackPanel></Border>" +
                "<TextBlock Text='Ещё один шаг к тому, что важно.' FontSize='12' Foreground='#229B78' Margin='0,22,0,27'/>" +
                "<Grid><Grid.ColumnDefinitions><ColumnDefinition/><ColumnDefinition Width='1.5*'/></Grid.ColumnDefinitions><Button Name='CancelGoal' Style='{StaticResource Secondary}' Content='Отмена' Margin='0,0,8,0'/><Button Name='SaveGoal' Style='{StaticResource Primary}' Content='Пополнить' Grid.Column='1' Margin='8,0,0,0'/></Grid>" +
                "</StackPanel></Border></Border>";
            goalOverlay = (Border)XamlReader.Parse(xaml);
            Grid.SetColumnSpan(goalOverlay, 2);
            ((Grid)shell.Content).Children.Add(goalOverlay);
            ButtonOf(goalOverlay, "CancelGoal").Click += delegate { CloseDialogs(); };
            ButtonOf(goalOverlay, "SaveGoal").Click += delegate
            {
                decimal amount;
                string raw = ((TextBox)goalOverlay.FindName("GoalAmount")).Text.Replace(" ", "").Replace(",", ".");
                if (!decimal.TryParse(raw, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out amount) || amount <= 0 || amount > 168450)
                { Notify("Введите сумму от 0,01 до 168 450 ₽"); return; }
                CloseDialogs();
                Notify("Готово! Цель пополнена в демонстрационном режиме");
            };
        }

        public void CloseDialogs()
        {
            editingId = null;
            ((Border)shell.FindName("ModalLayer")).Visibility = Visibility.Collapsed;
            if (goalOverlay != null) goalOverlay.Visibility = Visibility.Collapsed;
        }

        private void Notify(string message)
        {
            ((TextBlock)shell.FindName("ToastText")).Text = message;
            ((Border)shell.FindName("Toast")).Visibility = Visibility.Visible;
            toastTimer.Stop(); toastTimer.Start();
        }

        public void Show()
        {
            Viewbox viewport = new Viewbox { Child = shell, Stretch = Stretch.Uniform };
            Window window = new Window
            {
                Title = "Ритм — персональный финансовый менеджер",
                Width = 1456, Height = 986, MinWidth = 1000, MinHeight = 700,
                Background = Brush("#F5F7FB"), Content = viewport,
                WindowStartupLocation = WindowStartupLocation.CenterScreen
            };
            window.PreviewKeyDown += delegate(object sender, KeyEventArgs e) { if (e.Key == Key.Escape) CloseDialogs(); };
            Application.Current.Run(window);
        }
    }

    public static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            try
            {
                new Application();
                using (var instance = new System.Threading.Mutex(true, "Local\\RitmFinance.Operations", out bool firstInstance))
                {
                    if (!firstInstance) { MessageBox.Show("Приложение уже открыто.", "Ритм"); return 0; }
                    new FinanceApp().Show();
                }
                return 0;
            }
            catch (Exception ex)
            {
                File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "application-error.txt"), ex.ToString());
                MessageBox.Show(ex.Message, "Не удалось открыть приложение");
                return 1;
            }
        }
    }
}
