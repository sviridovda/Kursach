using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace RitmFinance
{
    // UI prototype only. No account connection, persistence or financial calculations.
    public sealed class Prototype
    {
        private readonly UserControl shell;
        private readonly ContentControl host;
        private readonly DispatcherTimer toastTimer = new DispatcherTimer();
        private readonly string[] pages = { "overview", "operations", "budgets", "goals", "accounts", "analytics" };
        private readonly string[] titles = { "Обзор финансов", "История операций", "Месячный бюджет", "Финансовые цели", "Мои счета", "Финансовая аналитика" };
        private UserControl page;
        private string currentPage;
        private bool income;

        private static readonly string Folder = AppDomain.CurrentDomain.BaseDirectory;

        public Prototype()
        {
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
            ButtonOf(shell, "SaveOperation").Click += delegate
            {
                decimal amount;
                string raw = ((TextBox)shell.FindName("AmountInput")).Text.Replace(" ", "").Replace(",", ".");
                if (!decimal.TryParse(raw, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out amount) || amount <= 0)
                {
                    Notify("Введите сумму больше нуля");
                    ((TextBox)shell.FindName("AmountInput")).Focus();
                    return;
                }
                if (String.IsNullOrWhiteSpace(((TextBox)shell.FindName("TitleInput")).Text))
                {
                    Notify("Добавьте название операции");
                    ((TextBox)shell.FindName("TitleInput")).Focus();
                    return;
                }
                CloseDialogs();
                Notify("Готово! Операция добавлена в демонстрационном режиме");
            };
            toastTimer.Interval = TimeSpan.FromSeconds(4);
            toastTimer.Tick += delegate { ((Border)shell.FindName("Toast")).Visibility = Visibility.Collapsed; toastTimer.Stop(); };
            Navigate("overview");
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
            currentPage = key;
            host.Content = page;
            ((TextBlock)shell.FindName("PageTitle")).Text = titles[index];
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
                ((TextBox)page.FindName("SearchInput")).TextChanged += delegate { FilterTransactions(); };
                ((ComboBox)page.FindName("FilterType")).SelectionChanged += delegate { FilterTransactions(); };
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

        private void FilterTransactions()
        {
            string query = ((TextBox)page.FindName("SearchInput")).Text.Trim();
            ((TextBlock)page.FindName("SearchPlaceholder")).Visibility = query.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            int kind = ((ComboBox)page.FindName("FilterType")).SelectedIndex;
            int visible = 0;
            for (int i = 0; i < 8; i++)
            {
                Border row = (Border)page.FindName("Tx" + i);
                string data = (string)row.Tag;
                bool isIncome = data.IndexOf("true", StringComparison.OrdinalIgnoreCase) >= 0;
                bool matches = data.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0
                    && (kind == 0 || (kind == 1 && !isIncome) || (kind == 2 && isIncome));
                row.Visibility = matches ? Visibility.Visible : Visibility.Collapsed;
                if (matches) visible++;
            }
            ((TextBlock)page.FindName("EmptySearch")).Visibility = visible == 0 ? Visibility.Visible : Visibility.Collapsed;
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

        public void OpenOperation()
        {
            ((Border)shell.FindName("ModalLayer")).Visibility = Visibility.Visible;
            ((TextBox)shell.FindName("AmountInput")).Text = "0";
            ((TextBox)shell.FindName("TitleInput")).Text = "Покупка продуктов";
            SetType(false);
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
            categories.SelectedIndex = income ? 5 : 0;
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
            ((Border)shell.FindName("ModalLayer")).Visibility = Visibility.Collapsed;
            if (goalOverlay != null) goalOverlay.Visibility = Visibility.Collapsed;
        }

        private void Notify(string message)
        {
            ((TextBlock)shell.FindName("ToastText")).Text = message;
            ((Border)shell.FindName("Toast")).Visibility = Visibility.Visible;
            toastTimer.Stop(); toastTimer.Start();
        }

        private void Layout()
        {
            shell.Measure(new Size(1440, 940));
            shell.Arrange(new Rect(0, 0, 1440, 940));
            shell.UpdateLayout();
        }

        private void Capture(string filename)
        {
            Layout();
            RenderTargetBitmap bitmap = new RenderTargetBitmap(1440, 940, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(shell);
            PngBitmapEncoder encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (FileStream stream = File.Create(Path.Combine(Folder, "Preview", filename))) encoder.Save(stream);
        }

        public void RenderAll()
        {
            Directory.CreateDirectory(Path.Combine(Folder, "Preview"));
            for (int i = 0; i < pages.Length; i++)
            {
                Navigate(pages[i]);
                Capture((i + 1).ToString("00") + "-" + pages[i] + ".png");
            }
            Navigate("overview"); OpenOperation();
            ((TextBox)shell.FindName("AmountInput")).Text = "2 850";
            Capture("07-add-operation.png"); CloseDialogs();
            Navigate("goals"); OpenGoal("Новый ноутбук");
            Capture("08-goal-topup.png"); CloseDialogs();
            // Interaction checks exercise the actual controls used by the demo.
            Navigate("operations");
            ((TextBox)page.FindName("SearchInput")).Text = "Зарплата";
            if (VisibleTransactions() != 2) throw new Exception("Search did not find both salary entries.");
            ((ComboBox)page.FindName("FilterType")).SelectedIndex = 1;
            if (VisibleTransactions() != 0 || ((TextBlock)page.FindName("EmptySearch")).Visibility != Visibility.Visible)
                throw new Exception("Empty filtered state failed.");
            ((TextBox)page.FindName("SearchInput")).Text = "";
            if (VisibleTransactions() != 6) throw new Exception("Expense filter failed.");
            ((ComboBox)page.FindName("FilterType")).SelectedIndex = 2;
            if (VisibleTransactions() != 2) throw new Exception("Income filter failed.");
            OpenOperation(); SetType(true);
            if (((ComboBox)shell.FindName("CategoryInput")).SelectedIndex != 5) throw new Exception("Income category failed.");
            CloseDialogs();
            foreach (string key in pages) { Navigate(key); Layout(); if (host.Content == null) throw new Exception("Screen failed: " + key); }
            File.WriteAllText(Path.Combine(Folder, "Preview", "verification.txt"), "PASS: six screens rendered at 1440x940; operation and goal dialogs rendered; search, income/expense filters, empty state and income category selection verified.\r\n");
        }

        private int VisibleTransactions()
        {
            int count = 0;
            for (int i = 0; i < 8; i++) if (((Border)page.FindName("Tx" + i)).Visibility == Visibility.Visible) count++;
            return count;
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
                Prototype demo = new Prototype();
                if (args.Contains("--render")) { demo.RenderAll(); return 0; }
                demo.Show(); return 0;
            }
            catch (Exception ex)
            {
                File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "prototype-error.txt"), ex.ToString());
                if (!args.Contains("--render")) MessageBox.Show(ex.Message, "Не удалось открыть макет");
                return 1;
            }
        }
    }
}
