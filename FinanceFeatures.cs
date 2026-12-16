using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace RitmFinance
{
    public sealed partial class FinanceApp
    {
        CollectionStore<FinanceAccount> accountStore;
        CollectionStore<Budget> budgetStore;
        CollectionStore<SavingsGoal> goalStore;
        List<FinanceAccount> accounts;
        List<Budget> budgets;
        List<SavingsGoal> goals;
        readonly Dictionary<string, string> dataErrors = new Dictionary<string, string>();
        List<Operation> visibleOperations = new List<Operation>();
        string currentPage = "operations";
        DateTime budgetMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        DateTime analyticsFrom = new DateTime(DateTime.Today.Year, 1, 1);
        DateTime analyticsTo = new DateTime(DateTime.Today.Year, 12, 31);
        Border formOverlay;
        StackPanel formBody;
        TextBlock formError;
        static readonly string[] ExpenseCategories = { "Продукты", "Кафе и рестораны", "Транспорт", "Покупки", "Подписки", "Другие расходы" };

        static bool DataException(Exception ex) => ex is IOException || ex is UnauthorizedAccessException || ex is JsonException;
        void LoadFinanceData()
        {
            accountStore = new CollectionStore<FinanceAccount>(Path.Combine(store.DirectoryPath, "accounts.json"), a => a.Name);
            budgetStore = new CollectionStore<Budget>(Path.Combine(store.DirectoryPath, "budgets.json"), b => b.Month.ToString("yyyy-MM") + ":" + b.Category, b => b.Id.ToString());
            goalStore = new CollectionStore<SavingsGoal>(Path.Combine(store.DirectoryPath, "goals.json"), g => g.Id.ToString());
            accounts = LoadModule(accountStore, "accounts.json");
            budgets = LoadModule(budgetStore, "budgets.json");
            goals = LoadModule(goalStore, "goals.json");
            if (!dataErrors.ContainsKey("accounts.json"))
            {
                foreach (string name in operations.Select(o => o.Account).Distinct())
                    if (!accounts.Any(a => a.Name == name)) accounts.Add(new FinanceAccount { Name = name });
                if (!accountStore.Exists && accounts.Count == 0)
                {
                    accounts.Add(new FinanceAccount { Name = "Основной счёт" });
                    accounts.Add(new FinanceAccount { Name = "Накопительный счёт" });
                }
                if (!accountStore.Exists) accounts = accounts.OrderBy(a => a.Name == "Основная карта • 4821" ? 0 : a.Name == "Основной счёт" ? 1 : a.Name == "Накопительный счёт" ? 2 : 3).ToList();
            }
        }
        List<T> LoadModule<T>(CollectionStore<T> module, string name) where T : class, IFinanceRecord
        {
            try { return module.Load(); }
            catch (Exception ex) when (DataException(ex)) { dataErrors[name] = "Не удалось прочитать " + name + ". Исходный файл сохранён; запись в него отключена."; return new List<T>(); }
        }
        string DataStatus() => loadError != null ? loadError : dataErrors.Count > 0 ? string.Join(" ", dataErrors.Values) : "Данные хранятся на этом компьютере";
        bool CommitModule<T>(CollectionStore<T> module, string name, List<T> updated, Action<List<T>> accept) where T : class, IFinanceRecord
        {
            if (dataErrors.ContainsKey(name)) { formError.Text = dataErrors[name]; return false; }
            try { module.Save(updated); }
            catch (Exception ex) when (DataException(ex)) { formError.Text = "Не удалось сохранить. Проверьте доступ к папке данных и свободное место."; return false; }
            accept(updated); CloseDialogs(); Navigate(currentPage); Notify("Изменения сохранены"); return true;
        }

        static TextBlock Label(string text, double size = 14, string color = "#19283E") => new TextBlock { Text = text, FontSize = size, Foreground = Brush(color), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) };
        static Button ActionButton(string text, Action action, bool primary = false)
        {
            var button = new Button { Content = text, Style = (Style)Application.Current.FindResource(primary ? "Primary" : "Secondary"), Margin = new Thickness(0, 0, 8, 0), MinWidth = 100 };
            button.Click += delegate { action(); }; return button;
        }
        static Border Card(UIElement content, bool dark = false) => new Border { Background = Brush(dark ? "#223D76" : "White"), BorderBrush = Brush(dark ? "#223D76" : "#E8ECF2"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(16), Padding = new Thickness(22), Margin = new Thickness(0, 0, 0, 16), Child = content };
        T Named<T>(FrameworkElement scope, string name, T element) where T : FrameworkElement { element.Name = name; scope.RegisterName(name, element); return element; }
        void Header(StackPanel content, string caption, params Button[] actions)
        {
            var grid = new Grid { Margin = new Thickness(0, 0, 0, 20) };
            grid.ColumnDefinitions.Add(new ColumnDefinition()); grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.Children.Add(Label(caption, 14, "#7B8798"));
            var buttons = new StackPanel { Orientation = Orientation.Horizontal }; foreach (var b in actions) buttons.Children.Add(b);
            Grid.SetColumn(buttons, 1); grid.Children.Add(buttons); content.Children.Add(grid);
        }
        void Metrics(StackPanel content, params (string caption, decimal amount)[] values)
        {
            var grid = new Grid();
            for (int i = 0; i < values.Length; i++)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition());
                var body = new StackPanel(); bool dark = i == 0;
                body.Children.Add(Label(values[i].caption, 12, dark ? "#C3D0EB" : "#7B8798"));
                body.Children.Add(Label(Money(values[i].amount), 25, dark ? "White" : "#19283E"));
                var card = Card(body, dark); card.Margin = new Thickness(0, 0, i == values.Length - 1 ? 0 : 16, 20);
                Grid.SetColumn(card, i); grid.Children.Add(card);
            }
            content.Children.Add(grid);
        }
        void Progress(StackPanel body, decimal current, decimal target, string color = "#396CF3")
        {
            body.Children.Add(new ProgressBar { Value = FinanceMath.Progress(current, target), Maximum = 100, Height = 8, Foreground = Brush(color), Background = Brush("#EDF1F8"), BorderThickness = new Thickness(0), Margin = new Thickness(0, 8, 0, 12) });
        }
        void BuildFeaturePage(string key)
        {
            var content = (StackPanel)page.FindName("FeatureContent");
            if (loadError != null || dataErrors.Count > 0) content.Children.Add(Card(Label(DataStatus(), 13, "#C63D4B")));
            switch (key)
            {
                case "accounts": BuildAccounts(content); break;
                case "budgets": BuildBudgets(content); break;
                case "goals": BuildGoals(content); break;
                case "analytics": BuildAnalytics(content); break;
                default: content.Children.Add(Card(Label("Раздел готовится к подключению данных."))); break;
            }
        }
        void StartForm(string title)
        {
            CloseDialogs();
            formOverlay = new Border { Background = Brush("#75111D30") }; NameScope.SetNameScope(formOverlay, new NameScope());
            formBody = new StackPanel(); formBody.Children.Add(Label(title, 26));
            var dialog = new Border { Width = 540, MaxHeight = 840, Padding = new Thickness(32), Background = Brushes.White, CornerRadius = new CornerRadius(22), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center,
                Child = new ScrollViewer { Content = formBody, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled } };
            formOverlay.Child = dialog; Grid.SetColumnSpan(formOverlay, 2); ((Grid)shell.Content).Children.Add(formOverlay);
            formError = Named(formOverlay, "FormError", Label("", 13, "#C63D4B"));
        }
        TextBox Input(string name, string caption, string value, int maxLength = 40)
        {
            formBody.Children.Add(new TextBlock { Text = caption, FontSize = 12, Foreground = Brush("#7B8798"), Margin = new Thickness(0, 14, 0, 8) });
            var input = Named(formOverlay, name, new TextBox { Text = value, MaxLength = maxLength, Margin = new Thickness(0, 0, 0, 8) });
            System.Windows.Automation.AutomationProperties.SetName(input, caption); formBody.Children.Add(input); return input;
        }
        ComboBox FormCombo(string name, string caption, string[] items, string selected)
        {
            formBody.Children.Add(Label(caption, 12, "#7B8798"));
            var combo = Named(formOverlay, name, new ComboBox { Style = (Style)Application.Current.FindResource("ModernCombo"), ItemsSource = items, Margin = new Thickness(0, 0, 0, 8) });
            combo.SelectedItem = selected; if (combo.SelectedIndex < 0) combo.SelectedIndex = 0; formBody.Children.Add(combo); return combo;
        }
        void FinishForm(Action save, string caption = "Сохранить")
        {
            formBody.Children.Add(formError);
            var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0) };
            actions.Children.Add(Named(formOverlay, "CancelForm", ActionButton("Отмена", CloseDialogs)));
            actions.Children.Add(Named(formOverlay, "SaveForm", ActionButton(caption, save, true))); formBody.Children.Add(actions);
        }
    }
}
