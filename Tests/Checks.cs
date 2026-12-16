using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using RitmFinance;

public static class Verification
{
    static int checks;
    static void Check(bool success, string name) { if (!success) throw new Exception(name); checks++; Console.WriteLine("PASS " + name); }
    static UserControl Shell(FinanceApp app) => (UserControl)typeof(FinanceApp).GetField("shell", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(app);
    static UserControl Page(FinanceApp app) => (UserControl)((ContentControl)Shell(app).FindName("PageHost")).Content;
    static T Field<T>(FrameworkElement root, string name) => (T)root.FindName(name);
    static void Click(FrameworkElement root, string name) => Field<Button>(root, name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    static void Fill(FinanceApp app, string title, string amount, string date)
    {
        app.OpenOperation(); var shell = Shell(app);
        Field<TextBox>(shell,"TitleInput").Text = title;
        Field<TextBox>(shell,"AmountInput").Text = amount;
        Field<TextBox>(shell,"DateInput").Text = date;
    }
    [STAThread] public static int Main()
    {
        try
        {
            string directory = Path.Combine(AppContext.BaseDirectory, "results", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory,"operations.json");
            var store = new OperationStore(path);
            Check(store.Load().Count == 0, "first launch has empty history");
            new Application();
            var app = new FinanceApp(store);
            Check(Field<StackPanel>(Page(app),"TransactionRows").Children.OfType<TextBlock>().Any(), "empty history message");
            foreach (string amount in new[] {"0", "-1", "1,234", "abc", "1000000000000", "1e3"})
            {
                Fill(app,"Покупка",amount,"08.12.2026"); Click(Shell(app),"SaveOperation");
                Check(!File.Exists(path) && Field<Border>(Shell(app),"ModalLayer").Visibility == Visibility.Visible, "invalid amount rejected: " + amount);
            }
            Fill(app," ","10","08.12.2026"); Click(Shell(app),"SaveOperation");
            Check(!File.Exists(path), "blank title rejected");
            Fill(app,"Покупка","10","31.02.2026"); Click(Shell(app),"SaveOperation");
            Check(!File.Exists(path), "invalid date rejected");
            Fill(app,"Продукты <магазин>","2 850,75","08.12.2026");
            Field<TextBox>(Shell(app),"CommentInput").Text="Молоко и хлеб";
            Field<ComboBox>(Shell(app),"AccountInput").SelectedIndex=1;
            Click(Shell(app),"SaveOperation");
            var loaded=store.Load();
            Check(loaded.Count==1 && loaded[0].Amount==2850.75m && loaded[0].Title=="Продукты <магазин>" && loaded[0].Comment=="Молоко и хлеб" && loaded[0].Account=="Накопительный счёт" && loaded[0].Date==new DateTime(2026,12,8), "expense persists all form fields");
            Fill(app,"Зарплата","40 000","07.12.2026"); Click(Shell(app),"TypeIncome"); Click(Shell(app),"SaveOperation");
            loaded=store.Load(); Check(loaded.Count==2 && loaded[1].IsIncome && loaded[1].Category=="Зарплата", "income uses income category and persists");
            app=new FinanceApp(new OperationStore(path));
            var page=Page(app);
            Check(Field<StackPanel>(page,"TransactionRows").Children.OfType<Border>().Count()==2, "restart restores both operations");
            Check(Field<TextBlock>(page,"NetTotal").Text.Contains("37") && Field<TextBlock>(page,"NetTotal").Text.Contains("149,25"), "totals calculated from saved amounts");
            var rows=Field<StackPanel>(page,"TransactionRows");
            Check(((Operation)((Border)rows.Children[0]).Tag).Date==new DateTime(2026,12,8), "history ordered by date");
            Field<TextBox>(page,"SearchInput").Text="хлеб";
            Check(rows.Children.OfType<Border>().Count()==1, "search includes comment");
            Field<ComboBox>(page,"FilterType").SelectedIndex=2;
            Check(rows.Children.OfType<Border>().Count()==0 && rows.Children.OfType<TextBlock>().Any(), "combined filter empty state");
            Field<TextBox>(page,"SearchInput").Clear();
            Check(rows.Children.OfType<Border>().Count()==1 && ((Operation)((Border)rows.Children[0]).Tag).IsIncome, "income filter");
            Field<ComboBox>(page,"FilterType").SelectedIndex=1;
            Check(rows.Children.OfType<Border>().Count()==1 && !((Operation)((Border)rows.Children[0]).Tag).IsIncome, "expense filter");
            string before=File.ReadAllText(path);
            using (var locked=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
            {
                Fill(app,"Не сохранить","20","08.12.2026"); Click(Shell(app),"SaveOperation");
                Check(Field<Border>(Shell(app),"ModalLayer").Visibility==Visibility.Visible && rows.Children.OfType<Border>().Count()==1, "write failure keeps form open and history unchanged");
            }
            Check(File.ReadAllText(path)==before, "write failure preserves original file");
            Check(!Directory.GetFiles(directory,"*.tmp").Any(), "temporary files cleaned after failed save");
            string corrupt=Path.Combine(directory,"corrupt.json"); File.WriteAllText(corrupt,"{broken");
            try { new OperationStore(corrupt).Load(); throw new Exception("corruption not detected"); }
            catch (System.Text.Json.JsonException) { Check(File.ReadAllText(corrupt)=="{broken", "corrupt file is reported and preserved"); }
            checks += EditChecks.Run();
            checks += PeriodChecks.Run();
            checks += FeatureChecks.Run();
            foreach(var key in new[]{"overview","operations","budgets","goals","accounts","analytics"}) {app.Navigate(key); Check(Page(app)!=null,"screen loads: "+key);}
            app.Navigate("operations"); app.CloseDialogs();
            var shell=Shell(app); shell.Measure(new Size(1440,940)); shell.Arrange(new Rect(0,0,1440,940)); shell.UpdateLayout();
            var bitmap=new RenderTargetBitmap(1440,940,96,96,PixelFormats.Pbgra32); bitmap.Render(shell);
            var png=new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(bitmap));
            string image=Path.Combine(AppContext.BaseDirectory,"operations-verified.png"); using(var file=File.Create(image)) png.Save(file);
            Console.WriteLine("PASS " + checks + " checks; screenshot: " + image);
            return 0;
        }
        catch(Exception ex) {Console.WriteLine(ex); return 1;}
    }
}
