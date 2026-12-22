using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using RitmFinance;

public static class EditChecks
{
    static int checks;
    static void Check(bool success, string name) { if (!success) throw new Exception(name); checks++; Console.WriteLine("PASS edit: " + name); }
    static UserControl Shell(FinanceApp app) => (UserControl)typeof(FinanceApp).GetField("shell", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(app);
    static UserControl Page(FinanceApp app) => (UserControl)((ContentControl)Shell(app).FindName("PageHost")).Content;
    static T Field<T>(FrameworkElement root, string name) => (T)root.FindName(name);
    static void Click(FrameworkElement root, string name) => Field<Button>(root, name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    static void Edit(FinanceApp app, Guid id)
    {
        var row=Field<StackPanel>(Page(app),"TransactionRows").Children.OfType<Border>().Single(item=>((Operation)item.Tag).Id==id);
        ((Grid)row.Child).Children.OfType<Button>().Single().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
    static string Selected(FrameworkElement shell, string name) => (string)((ComboBoxItem)Field<ComboBox>(shell,name).SelectedItem).Content;
    static void Capture(FinanceApp app, string name)
    {
        var shell=Shell(app); shell.Measure(new Size(1440,940)); shell.Arrange(new Rect(0,0,1440,940)); shell.UpdateLayout();
        var bitmap=new RenderTargetBitmap(1440,940,96,96,PixelFormats.Pbgra32); bitmap.Render(shell);
        var png=new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(bitmap));
        using(var file=File.Create(Path.Combine(AppContext.BaseDirectory,name))) png.Save(file);
    }
    public static int Run()
    {
        string directory=Path.Combine(AppContext.BaseDirectory,"results",Guid.NewGuid().ToString("N"));
        string path=Path.Combine(directory,"operations.json"); var store=new OperationStore(path);
        var first=new Operation {Title="Покупка",Amount=1250.90m,Date=new DateTime(2026,12,4),Category="Покупки",Account="Накопительный счёт",Comment="Чек № 4"};
        var second=new Operation {Title="Покупка",Amount=1250.90m,Date=new DateTime(2026,12,3),Category="Продукты",Account="Основная карта • 4821",Comment="Другая запись"};
        var salary=new Operation {Title="Подработка",Amount=600m,IsIncome=true,Date=new DateTime(2026,12,1),Category="Подработка",Account="Основная карта • 4821"};
        store.Save(new[]{first,second,salary});
        var app=new FinanceApp(store); var page=Page(app); var shell=Shell(app);
        Field<TextBox>(page,"SearchInput").Text="Покупка"; Field<ComboBox>(page,"FilterType").SelectedIndex=1;
        Edit(app,first.Id);
        Check(Field<TextBlock>(shell,"OperationDialogTitle").Text=="Редактировать операцию" && (string)Field<Button>(shell,"SaveOperation").Content=="Сохранить изменения", "dialog identifies edit mode");
        Check(Field<TextBox>(shell,"TitleInput").Text==first.Title && Field<TextBox>(shell,"AmountInput").Text=="1250,90"
            && Field<TextBox>(shell,"DateInput").Text=="04.12.2026" && Field<TextBox>(shell,"CommentInput").Text==first.Comment
            && Selected(shell,"CategoryInput")==first.Category && Selected(shell,"AccountInput")==first.Account, "all original values restored into form");
        Capture(app,"edit-dialog-verified.png");
        string before=File.ReadAllText(path);
        Field<TextBox>(shell,"TitleInput").Text="Отменённая правка"; Click(shell,"CancelModal");
        Check(File.ReadAllText(path)==before && Field<Border>(shell,"ModalLayer").Visibility==Visibility.Collapsed, "cancel discards draft without writing");
        Edit(app,first.Id); Field<TextBox>(shell,"AmountInput").Text="0"; Click(shell,"SaveOperation");
        Check(File.ReadAllText(path)==before && Field<Border>(shell,"ModalLayer").Visibility==Visibility.Visible, "invalid edited amount keeps original and draft");
        Field<TextBox>(shell,"AmountInput").Text="2500,50"; Field<TextBox>(shell,"DateInput").Text="31.02.2026"; Click(shell,"SaveOperation");
        Check(File.ReadAllText(path)==before, "invalid edited date rejected");
        Field<TextBox>(shell,"DateInput").Text="10.12.2026"; Field<TextBox>(shell,"TitleInput").Text="Возврат покупки";
        Click(shell,"TypeIncome"); Field<ComboBox>(shell,"CategoryInput").SelectedIndex=2;
        Field<ComboBox>(shell,"AccountInput").SelectedIndex=0; Field<TextBox>(shell,"CommentInput").Text="Часть заказа возвращена";
        Click(shell,"SaveOperation");
        var loaded=store.Load(); var changed=loaded.Single(item=>item.Id==first.Id);
        Check(loaded.Count==3 && changed.Title=="Возврат покупки" && changed.Amount==2500.50m && changed.IsIncome
            && changed.Category=="Подарок" && changed.Account=="Основная карта • 4821" && changed.Comment=="Часть заказа возвращена"
            && changed.Date==new DateTime(2026,12,10), "save replaces original ID with all edited values, without duplicate");
        Check(loaded.Single(item=>item.Id==second.Id).Comment=="Другая запись" && loaded.Single(item=>item.Id==second.Id).Amount==1250.90m,
            "same-title operation remains unchanged");
        Check(Field<TextBox>(page,"SearchInput").Text=="Покупка" && Field<ComboBox>(page,"FilterType").SelectedIndex==1
            && Field<StackPanel>(page,"TransactionRows").Children.OfType<Border>().Count()==1, "search and filter preserved, moved operation disappears from expenses");
        Check(Field<TextBlock>(page,"NetTotal").Text.Contains("849,60") && Field<TextBlock>(page,"IncomeTotal").Text.Contains("100,50"), "totals recalculate after expense becomes income");
        app=new FinanceApp(new OperationStore(path)); shell=Shell(app); page=Page(app);
        Check(((Operation)Field<StackPanel>(page,"TransactionRows").Children.OfType<Border>().First().Tag).Id==first.Id, "restart restores changes and new date order");
        Edit(app,first.Id); Check(Selected(shell,"CategoryInput")=="Подарок" && Field<TextBox>(shell,"CommentInput").Text=="Часть заказа возвращена", "reopened income edit restores selected category");
        before=File.ReadAllText(path); Field<TextBox>(shell,"AmountInput").Text="9000";
        using(var locked=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
        {
            Click(shell,"SaveOperation");
            Check(Field<Border>(shell,"ModalLayer").Visibility==Visibility.Visible, "failed write keeps edit form open");
        }
        Check(File.ReadAllText(path)==before, "failed write preserves original operation");
        Click(shell,"SaveOperation");
        Check(store.Load().Count==3 && store.Load().Single(item=>item.Id==first.Id).Amount==9000m, "retry saves same operation without appending");
        Edit(app,first.Id); Click(shell,"CloseModal"); Click(shell,"AddOperation");
        Check(Field<TextBlock>(shell,"OperationDialogTitle").Text=="Новая операция" && Field<TextBox>(shell,"TitleInput").Text=="", "new operation resets edit mode and fields");
        Check(Field<Button>(shell,"DeleteOperation").Visibility==Visibility.Collapsed, "delete is hidden for a new operation");
        Field<TextBox>(shell,"TitleInput").Text="Новая запись"; Field<TextBox>(shell,"AmountInput").Text="100";
        Click(shell,"SaveOperation");
        Check(store.Load().Count==4 && store.Load().Single(item=>item.Id==first.Id).Amount==9000m, "adding after edit creates separate operation");
        app.CloseDialogs(); Field<Border>(shell,"Toast").Visibility=Visibility.Collapsed; Capture(app,"editable-history-verified.png");

        var search = Field<TextBox>(page, "SearchInput");
        var rows = Field<StackPanel>(page, "TransactionRows");
        search.Text = "Покупк";
        Edit(app, second.Id);
        var confirmation = Field<StackPanel>(shell, "DeleteConfirmation");
        Check(Field<Button>(shell, "DeleteOperation").Visibility == Visibility.Visible, "saved operation can be deleted");
        Field<TextBox>(shell, "AmountInput").Text = "0";
        before = File.ReadAllText(path);
        Click(shell, "DeleteOperation");
        Check(confirmation.Visibility == Visibility.Visible && File.ReadAllText(path) == before, "delete waits for explicit confirmation");
        Click(shell, "CancelDeleteOperation");
        Check(confirmation.Visibility == Visibility.Collapsed && File.ReadAllText(path) == before
            && Field<TextBox>(shell, "AmountInput").Text == "0", "cancel delete keeps the saved operation and draft");

        Click(shell, "DeleteOperation");
        using (var locked = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Click(shell, "ConfirmDeleteOperation");
            Check(confirmation.Visibility == Visibility.Visible && rows.Children.OfType<Border>().Count() == 2,
                "failed delete keeps confirmation open and both operations visible");
        }
        Check(File.ReadAllText(path) == before, "failed delete leaves the saved file intact");
        Click(shell, "ConfirmDeleteOperation");
        loaded = store.Load();
        Check(loaded.Count == 3 && loaded.All(item => item.Id != second.Id) && loaded.Any(item => item.Id == first.Id),
            "confirmed delete persists only the selected ID even with an invalid unsaved amount");
        Check(search.Text == "Покупк" && rows.Children.OfType<Border>().Count() == 1
            && Field<TextBlock>(page, "ExpenseTotal").Text.Contains("100,00")
            && Field<Border>(shell, "ModalLayer").Visibility == Visibility.Collapsed,
            "confirmed delete closes the form and refreshes the filtered history and totals");
        return checks;
    }
}
