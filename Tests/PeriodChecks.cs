using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using RitmFinance;

public static class PeriodChecks
{
    static int checks;
    static void Check(bool success, string name) { if (!success) throw new Exception(name); checks++; Console.WriteLine("PASS period: " + name); }
    static UserControl Shell(FinanceApp app) => (UserControl)typeof(FinanceApp).GetField("shell", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(app);
    static UserControl Page(FinanceApp app) => (UserControl)((ContentControl)Shell(app).FindName("PageHost")).Content;
    static T Field<T>(FrameworkElement root, string name) => (T)root.FindName(name);
    static void Click(FrameworkElement root, string name) => Field<Button>(root, name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    static Operation[] Rows(FinanceApp app) => Field<StackPanel>(Page(app),"TransactionRows").Children.OfType<Border>().Select(row=>(Operation)row.Tag).ToArray();
    static void Range(FinanceApp app, string from, string to)
    {
        Field<TextBox>(Page(app),"PeriodFromInput").Text=from;
        Field<TextBox>(Page(app),"PeriodToInput").Text=to;
        Click(Page(app),"ApplyPeriod");
    }
    static decimal Total(FinanceApp app, string name) => Decimal.Parse(Field<TextBlock>(Page(app),name).Text.Replace("₽", "").Replace("+", "").Replace("−", "-").Trim(),CultureInfo.GetCultureInfo("ru-RU"));
    static void Capture(FinanceApp app)
    {
        var shell=Shell(app); shell.Measure(new Size(1440,940)); shell.Arrange(new Rect(0,0,1440,940)); shell.UpdateLayout();
        var bitmap=new RenderTargetBitmap(1440,940,96,96,PixelFormats.Pbgra32); bitmap.Render(shell);
        var png=new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(bitmap));
        using(var file=File.Create(Path.Combine(AppContext.BaseDirectory,"period-verified.png"))) png.Save(file);
    }
    public static int Run()
    {
        DateTime first=new DateTime(DateTime.Today.Year,DateTime.Today.Month,1);
        DateTime last=first.AddDays(DateTime.DaysInMonth(first.Year,first.Month)-1);
        string path=Path.Combine(AppContext.BaseDirectory,"results",Guid.NewGuid().ToString("N"),"operations.json");
        var store=new OperationStore(path);
        var leap=new Operation {Title="Продукты",Amount=100m,Date=new DateTime(2024,2,29,23,59,59),Category="Продукты",Account="Накопительный счёт"};
        store.Save(new[]{
            new Operation {Title="Доход до периода",Amount=1000m,IsIncome=true,Date=new DateTime(2024,2,28),Category="Зарплата",Account="Основная карта • 4821"},
            leap,
            new Operation {Title="Доход в периоде",Amount=500m,IsIncome=true,Date=new DateTime(2024,3,1),Category="Подработка",Account="Основная карта • 4821"},
            new Operation {Title="Расход после периода",Amount=50m,Date=new DateTime(2024,3,2),Category="Покупки",Account="Накопительный счёт"},
            new Operation {Title="Первый день месяца",Amount=10m,Date=first,Category="Продукты",Account="Основная карта • 4821"},
            new Operation {Title="Последний день месяца",Amount=40m,IsIncome=true,Date=last.AddHours(23).AddMinutes(59),Category="Подработка",Account="Основная карта • 4821"},
            new Operation {Title="Предыдущий месяц",Amount=900m,IsIncome=true,Date=first.AddDays(-1),Category="Зарплата",Account="Основная карта • 4821"},
            new Operation {Title="Следующий месяц",Amount=10m,Date=last.AddDays(1),Category="Продукты",Account="Основная карта • 4821"}
        });
        string original=File.ReadAllText(path);
        var app=new FinanceApp(store); var page=Page(app);
        Check(Rows(app).Length==8 && Field<TextBlock>(page,"NetLabel").Text=="Итог за всё время", "default shows entire history");
        Range(app,"29.02.2024","01.03.2024");
        Check(Rows(app).Length==2 && Rows(app).Any(item=>item.Id==leap.Id), "both date boundaries inclusive, leap day accepted");
        Check(Total(app,"IncomeTotal")==500m && Total(app,"ExpenseTotal")==-100m && Total(app,"NetTotal")==400m, "summaries only include selected dates");
        Check(Field<TextBlock>(page,"NetLabel").Text=="Итог за период" && Field<TextBlock>(page,"PeriodStatus").Text.Contains("29.02.2024 — 01.03.2024"), "applied period clearly labelled");
        Capture(app);
        Range(app,"29.02.2024","29.02.2024"); Check(Rows(app).Length==1 && Rows(app)[0].Id==leap.Id, "one-day period includes time at end of day");
        Range(app,"","29.02.2024"); Check(Rows(app).Length==2, "open start boundary");
        Range(app,"01.03.2024",""); Check(Rows(app).Length==6, "open end boundary");
        Range(app,"29.02.2024","01.03.2024");
        Field<TextBox>(page,"SearchInput").Text="Продукты"; Check(Rows(app).Length==1 && Total(app,"NetTotal")==400m, "search combines with period without changing period summaries");
        Field<ComboBox>(page,"FilterType").SelectedIndex=2;
        Check(Rows(app).Length==0 && Field<StackPanel>(page,"TransactionRows").Children.OfType<TextBlock>().Any(), "combined date, type and search empty state");
        Field<TextBox>(page,"SearchInput").Clear(); Check(Rows(app).Length==1 && Rows(app)[0].IsIncome, "income filter within period");
        Field<ComboBox>(page,"FilterType").SelectedIndex=0;
        foreach(var invalid in new[]{new[]{"31.02.2024","01.03.2024"},new[]{"02.03.2024","01.03.2024"},new[]{"abc",""},new[]{"","29.02.2025"}})
        {
            Range(app,invalid[0],invalid[1]);
            Check(Rows(app).Length==2 && Total(app,"NetTotal")==400m && Field<TextBlock>(page,"PeriodStatus").Text.Contains("Период не применён"), "invalid range keeps previous results: "+invalid[0]+" / "+invalid[1]);
        }
        Click(page,"ResetPeriod"); Check(Rows(app).Length==8 && Field<TextBox>(page,"PeriodFromInput").Text=="" && Field<TextBox>(page,"PeriodToInput").Text=="", "reset clears date fields and restores all history");
        Click(page,"CurrentMonth");
        Check(Rows(app).Length==2 && Total(app,"NetTotal")==30m && Field<TextBox>(page,"PeriodFromInput").Text==first.ToString("dd.MM.yyyy")
            && Field<TextBox>(page,"PeriodToInput").Text==last.ToString("dd.MM.yyyy"), "current month covers full month including last-day time");
        Range(app,"01.01.1900","01.01.1900");
        Check(Rows(app).Length==0 && Total(app,"IncomeTotal")==0m && Total(app,"ExpenseTotal")==0m && Total(app,"NetTotal")==0m
            && Field<StackPanel>(page,"TransactionRows").Children.OfType<TextBlock>().Single().Text.Contains("За выбранный период"), "empty period has zero summaries and clear message");
        Check(File.ReadAllText(path)==original, "filtering never changes stored data");
        Range(app,"29.02.2024","01.03.2024");
        var row=Field<StackPanel>(page,"TransactionRows").Children.OfType<Border>().Single(item=>((Operation)item.Tag).Id==leap.Id);
        ((Grid)row.Child).Children.OfType<Button>().Single().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Field<TextBox>(Shell(app),"DateInput").Text="02.03.2024"; Click(Shell(app),"SaveOperation");
        Check(Rows(app).Length==1 && Total(app,"NetTotal")==500m && Field<TextBox>(page,"PeriodFromInput").Text=="29.02.2024", "edit moving date outside period preserves filter and recalculates totals");
        Check(Field<TextBlock>(Shell(app),"ToastText").Text.Contains("вне выбранного периода"), "outside-period save explains why record disappears");
        Click(Shell(app),"AddOperation"); Field<TextBox>(Shell(app),"TitleInput").Text="Обед"; Field<TextBox>(Shell(app),"AmountInput").Text="150";
        Field<TextBox>(Shell(app),"DateInput").Text="01.03.2024"; Click(Shell(app),"SaveOperation");
        Check(Rows(app).Length==2 && Total(app,"NetTotal")==350m && Field<TextBox>(page,"PeriodToInput").Text=="01.03.2024", "add within period retains dates and updates sums");
        var restarted=new FinanceApp(new OperationStore(path));
        Check(Rows(restarted).Length==9 && Rows(restarted).Single(item=>item.Id==leap.Id).Date==new DateTime(2024,3,2), "filter does not hide stored operations after restart");
        return checks;
    }
}
