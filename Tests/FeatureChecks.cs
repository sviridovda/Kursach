using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using RitmFinance;

public static class FeatureChecks
{
    static int checks;
    static void Check(bool success, string name) { if (!success) throw new Exception(name); checks++; Console.WriteLine("PASS features: " + name); }
    static UserControl Shell(FinanceApp app) => Get<UserControl>(app, "shell");
    static UserControl Page(FinanceApp app) => Get<UserControl>(app, "page");
    static Border Form(FinanceApp app) => Get<Border>(app, "formOverlay");
    static T Get<T>(FinanceApp app, string field) => (T)typeof(FinanceApp).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(app);
    static T Field<T>(FrameworkElement root, string name) => (T)root.FindName(name);
    static void Text(FrameworkElement root, string name, string text) => Field<TextBox>(root, name).Text = text;
    static void Click(FrameworkElement root, string name) => Field<Button>(root, name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    static string AllText(DependencyObject root) => (root is TextBlock t ? t.Text + "\n" : "") + string.Join("", LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>().Select(AllText));
    static void Save(FinanceApp app) => Click(Form(app), "SaveForm");
    static void Capture(FinanceApp app, string name)
    {
        var shell = Shell(app); Field<Border>(shell, "Toast").Visibility = Visibility.Collapsed;
        shell.Measure(new Size(1440,940)); shell.Arrange(new Rect(0,0,1440,940)); shell.UpdateLayout();
        var bitmap = new RenderTargetBitmap(1440,940,96,96,PixelFormats.Pbgra32); bitmap.Render(shell);
        var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(bitmap));
        string directory = Path.Combine(AppContext.BaseDirectory, "screenshots"); Directory.CreateDirectory(directory);
        using (var file = File.Create(Path.Combine(directory, name + ".png"))) png.Save(file);
    }
    public static int Run()
    {
        string directory = Path.Combine(AppContext.BaseDirectory, "results", Guid.NewGuid().ToString("N")); Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "operations.json"); var operations = new OperationStore(path);
        DateTime first = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        var data = new List<Operation> {
            new Operation { Title="Зарплата", Account="Карта", Category="Зарплата", Amount=80000, IsIncome=true, Date=first },
            new Operation { Title="Продукты", Account="Карта", Category="Продукты", Amount=12500, Date=first.AddDays(2) },
            new Operation { Title="Проезд", Account="Наличные", Category="Транспорт", Amount=450, Date=first.AddDays(3) },
            new Operation { Title="Ранее", Account="Карта", Category="Продукты", Amount=500, Date=first.AddDays(-1) }
        }; operations.Save(data);
        var app = new FinanceApp(operations);
        Check(Get<List<FinanceAccount>>(app,"accounts").Select(a=>a.Name).OrderBy(n=>n).SequenceEqual(new[]{"Карта","Наличные"}.OrderBy(n=>n)), "legacy accounts discovered without rewriting history");
        Check(FinanceMath.Balance(new FinanceAccount{Name="Карта",OpeningBalance=1000},data)==68000, "balance includes opening and all-time operations");
        app.Navigate("accounts"); app.OpenAccount(); Text(Form(app),"AccountNameInput","Резерв"); Text(Form(app),"OpeningBalanceInput","-250,50"); Save(app);
        var accountStore = new CollectionStore<FinanceAccount>(Path.Combine(directory,"accounts.json"),a=>a.Name);
        Check(accountStore.Load().Single(a=>a.Name=="Резерв").OpeningBalance==-250.50m, "account creation persists signed opening balance");
        app.OpenAccount(); Text(Form(app),"AccountNameInput","резерв"); Save(app);
        Check(Form(app)!=null && Field<TextBlock>(Form(app),"FormError").Text.Contains("уже существует"), "duplicate account name rejected ignoring case");
        Click(Form(app),"CancelForm"); var reserve=Get<List<FinanceAccount>>(app,"accounts").Single(a=>a.Name=="Резерв"); app.OpenAccount(reserve);
        Check(Field<TextBox>(Form(app),"AccountNameInput").IsReadOnly, "account names remain attached to existing operations");
        Field<CheckBox>(Form(app),"AccountActiveInput").IsChecked=false; Save(app); app.OpenOperation();
        Check(!Field<ComboBox>(Shell(app),"AccountInput").Items.OfType<ComboBoxItem>().Any(i=>(string)i.Content=="Резерв"), "disabled account excluded from new operations"); app.CloseDialogs();
        app.Navigate("budgets"); app.OpenBudget(); Text(Form(app),"BudgetLimitInput","10000"); Save(app);
        var budgetStore=new CollectionStore<Budget>(Path.Combine(directory,"budgets.json"),b=>b.Month.ToString("yyyy-MM")+b.Category,b=>b.Id.ToString());
        var budget=budgetStore.Load().Single();
        Check(FinanceMath.Spent(budget,data)==12500 && AllText(Page(app)).Contains("Превышение"), "monthly budget ignores previous month and shows overrun");
        app.OpenBudget(); Text(Form(app),"BudgetLimitInput","20000"); Save(app);
        Check(Form(app)!=null && Field<TextBlock>(Form(app),"FormError").Text.Contains("уже существует"), "duplicate category-month budget rejected"); app.CloseDialogs();
        app.OpenBudget(Get<List<Budget>>(app,"budgets").Single()); Text(Form(app),"BudgetLimitInput","15000"); Save(app);
        Check(budgetStore.Load().Count==1 && budgetStore.Load()[0].Limit==15000 && AllText(Page(app)).Contains("Осталось"), "editing budget retains ID and recalculates remaining");
        app.OpenBudget(); Text(Form(app),"BudgetMonthInput","13.2026"); Text(Form(app),"BudgetLimitInput","1"); Save(app);
        Check(Form(app)!=null && budgetStore.Load().Count==1,"invalid budget month rejected"); app.CloseDialogs();
        app.Navigate("goals"); app.OpenGoalEditor(); Text(Form(app),"GoalNameInput","Ноутбук <покупка>"); Text(Form(app),"GoalTargetInput","60000"); Text(Form(app),"GoalCurrentInput","10000"); Text(Form(app),"GoalDeadlineInput",DateTime.Today.AddDays(-1).ToString("dd.MM.yyyy")); Save(app);
        var goalStore=new CollectionStore<SavingsGoal>(Path.Combine(directory,"goals.json"),g=>g.Id.ToString()); var goal=goalStore.Load().Single();
        Check(FinanceMath.Overdue(goal,DateTime.Today) && AllText(Page(app)).Contains("Срок истёк"),"goal deadline and overdue status persist");
        string history=File.ReadAllText(path); app.OpenGoalTopup(Get<List<SavingsGoal>>(app,"goals").Single()); Text(Form(app),"GoalAmountInput","0"); Save(app);
        Check(Form(app)!=null && goalStore.Load()[0].CurrentAmount==10000,"zero goal top-up rejected");
        Text(Form(app),"GoalAmountInput","50000"); Save(app); goal=goalStore.Load().Single();
        Check(FinanceMath.Complete(goal) && !FinanceMath.Overdue(goal,DateTime.Today) && FinanceMath.Remaining(goal)==0,"top-up completes goal and clears overdue status");
        Check(File.ReadAllText(path)==history,"goal top-up does not create fictitious expenses");
        app.OpenGoalEditor(Get<List<SavingsGoal>>(app,"goals").Single()); Text(Form(app),"GoalTargetInput","65000"); Text(Form(app),"GoalDeadlineInput",""); Save(app);
        Check(goalStore.Load().Single().Id==goal.Id && !goalStore.Load().Single().Deadline.HasValue,"goal editing keeps ID and allows removing deadline");
        app.OpenGoalTopup(Get<List<SavingsGoal>>(app,"goals").Single()); Text(Form(app),"GoalAmountInput","999999999999,99"); Save(app);
        Check(Form(app)!=null && goalStore.Load()[0].CurrentAmount==60000,"top-up overflow blocked"); app.CloseDialogs();
        app.OpenGoalEditor(); Text(Form(app),"GoalNameInput","Отмена"); Click(Form(app),"CancelForm"); Check(goalStore.Load().Count==1,"cancel does not persist draft goal");
        app.Navigate("analytics"); Text(Page(app),"AnalyticsFromInput",first.ToString("dd.MM.yyyy")); Text(Page(app),"AnalyticsToInput",first.AddDays(3).ToString("dd.MM.yyyy")); Click(Page(app),"ApplyAnalytics");
        Check(AllText(Page(app)).Contains("80 000,00") || AllText(Page(app)).Contains("80 000,00"),"analytics shows income for selected period");
        Check(Get<DateTime>(app,"analyticsFrom")==first && Get<DateTime>(app,"analyticsTo")==first.AddDays(3),"analytics applies inclusive date range");
        Text(Page(app),"AnalyticsFromInput","31.02.2026"); Click(Page(app),"ApplyAnalytics"); Check(Get<DateTime>(app,"analyticsFrom")==first && AllText(Page(app)).Contains("Период не изменён"),"invalid analytics range preserves applied period");
        Check(FinanceMath.Period(data,first.AddDays(2),first.AddDays(3)).Count==2,"analytics period includes both boundaries");
        Text(Page(app),"AnalyticsFromInput","01.01.0001"); Text(Page(app),"AnalyticsToInput","31.12.9999"); Click(Page(app),"ApplyAnalytics"); Check(AllText(Page(app)).Contains("последние 60 месяцев"),"extreme dates bound chart length without overflow");
        Text(Page(app),"AnalyticsFromInput","01.01.2000"); Text(Page(app),"AnalyticsToInput","31.12.2000"); Click(Page(app),"ApplyAnalytics"); Check(AllText(Page(app)).Contains("расходов нет"),"empty analytics avoids division by zero");
        app.Navigate("operations"); var filter=Field<ComboBox>(Page(app),"FilterAccount"); filter.SelectedItem=filter.Items.OfType<ComboBoxItem>().Single(i=>(string)i.Content=="Наличные");
        Check(Field<StackPanel>(Page(app),"TransactionRows").Children.OfType<Border>().Count()==1 && Field<TextBlock>(Page(app),"ExpenseTotal").Text.Contains("450,00"),"account filter limits rows and summaries");
        string csv=Path.Combine(directory,"export.csv"); app.ExportOperationsTo(csv); byte[] bytes=File.ReadAllBytes(csv); string exported=File.ReadAllText(csv);
        Check(bytes.Take(3).SequenceEqual(new byte[]{239,187,191}) && exported.Contains("450,00") && !exported.Contains("12500,00"),"CSV uses UTF-8 BOM, decimal comma and current filters");
        try { app.ExportOperationsTo(path); throw new Exception("data overwritten"); } catch(IOException) { Check(File.ReadAllText(path)==history,"CSV cannot overwrite application data"); }
        var dangerous=new Operation{Title=" =HYPERLINK(\"x\")",Category="еда;дом",Account="Счёт",Amount=1,Date=first,Comment="строка\nвторая"}; CsvExport.Save(csv,new[]{dangerous}); exported=File.ReadAllText(csv);
        Check(exported.Contains("\"' =HYPERLINK(\"\"x\"\")\"") && exported.Contains("\"еда;дом\"") && exported.Contains("\"'строка\nвторая\""),"CSV escapes quotes, separators, multiline text and formula injection");
        app=new FinanceApp(new OperationStore(path)); Check(Get<List<SavingsGoal>>(app,"goals").Single().CurrentAmount==60000 && Get<List<Budget>>(app,"budgets").Single().Limit==15000 && !Get<List<FinanceAccount>>(app,"accounts").Single(a=>a.Name=="Резерв").IsActive,"restart restores all finance modules");
        app.Navigate("accounts"); string before=File.ReadAllText(Path.Combine(directory,"accounts.json")); app.OpenAccount(); Text(Form(app),"AccountNameInput","Ошибка записи");
        using(var locked=new FileStream(Path.Combine(directory,"accounts.json"),FileMode.Open,FileAccess.Read,FileShare.Read)) Save(app);
        Check(Form(app)!=null && File.ReadAllText(Path.Combine(directory,"accounts.json"))==before && !Get<List<FinanceAccount>>(app,"accounts").Any(a=>a.Name=="Ошибка записи"),"failed account write preserves file, memory and draft"); app.CloseDialogs();
        foreach(string name in new[]{"accounts.json","budgets.json","goals.json"})
        {
            string file=Path.Combine(directory,name), original=File.ReadAllText(file); File.WriteAllText(file,"{broken"); var broken=new FinanceApp(new OperationStore(path));
            if(name=="accounts.json") { broken.Navigate("accounts"); broken.OpenAccount(); Text(Form(broken),"AccountNameInput","Нельзя"); }
            else if(name=="budgets.json") { broken.Navigate("budgets"); broken.OpenBudget(); Text(Form(broken),"BudgetLimitInput","100"); }
            else { broken.Navigate("goals"); broken.OpenGoalEditor(); Text(Form(broken),"GoalNameInput","Нельзя"); Text(Form(broken),"GoalTargetInput","100"); }
            Save(broken); Check(Form(broken)!=null && File.ReadAllText(file)=="{broken" && Field<TextBlock>(Form(broken),"FormError").Text.Contains("отключена"),"corrupt " + name + " preserved and write blocked"); broken.CloseDialogs(); File.WriteAllText(file,original);
        }
        Check(!Directory.GetFiles(directory,"*.tmp").Any(),"failed saves leave no temporary files");
        app=new FinanceApp(new OperationStore(path));
        foreach(string key in new[]{"overview","operations","accounts","budgets","goals","analytics"}) { app.Navigate(key); Check(!AllText(Page(app)).Contains("макет") && !AllText(Page(app)).Contains("Демонстрационные"),"real data screen: "+key); Capture(app,key); }
        app.Navigate("goals"); app.OpenGoalEditor(Get<List<SavingsGoal>>(app,"goals").Single()); Capture(app,"goal-edit"); app.CloseDialogs();
        app.Navigate("budgets"); app.OpenBudget(Get<List<Budget>>(app,"budgets").Single()); Capture(app,"budget-edit"); app.CloseDialogs();
        decimal amount; Check(Values.TryAmount("1\u202f234,56",out amount) && amount==1234.56m && !Values.TryAmount("1e3",out amount),"money parser handles narrow spaces and rejects exponents");
        Check(FinanceMath.Progress(110,100)==100 && FinanceMath.Progress(0,0)==0,"progress handles completed and empty values");
        var duplicate=new Budget{Id=budget.Id,Month=budget.Month,Category=budget.Category,Limit=1};
        try { budgetStore.Save(new[]{budget,duplicate}); throw new Exception("duplicate accepted"); } catch(InvalidDataException) { Check(budgetStore.Load().Count==1,"duplicate budgets cannot overwrite valid file"); }
        return checks;
    }
}
