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
        void BuildAccounts(StackPanel content)
        {
            Header(content, "Начальный остаток + все доходы − все расходы", Named(page, "NewAccount", ActionButton("+ Добавить счёт", () => OpenAccount(), true)));
            Metrics(content, ("Общий баланс", accounts.Sum(a => FinanceMath.Balance(a, operations))), ("Активные счета", accounts.Where(a => a.IsActive).Sum(a => FinanceMath.Balance(a, operations))));
            foreach (var account in accounts)
            {
                var body = new StackPanel(); Header(body, account.Name + (account.IsActive ? " · активен" : " · отключён"), ActionButton("Изменить", () => OpenAccount(account)));
                body.Children.Add(Label(Money(FinanceMath.Balance(account, operations)), 28, account.IsActive ? "#396CF3" : "#7B8798"));
                body.Children.Add(Label("Начальный остаток: " + Money(account.OpeningBalance) + " · операций: " + operations.Count(o => o.Account == account.Name), 13, "#7B8798"));
                content.Children.Add(Card(body));
            }
            if (accounts.Count == 0) content.Children.Add(Card(Label("Счетов пока нет. Создайте счёт с начальным остатком.")));
        }
        public void OpenAccount(FinanceAccount account = null)
        {
            StartForm(account == null ? "Новый счёт" : "Настройки счёта");
            var name = Input("AccountNameInput", "Название", account?.Name ?? "", 80); name.IsReadOnly = account != null;
            var opening = Input("OpeningBalanceInput", "Начальный остаток, ₽", (account?.OpeningBalance ?? 0).ToString("0.00", Russian));
            var active = Named(formOverlay, "AccountActiveInput", new CheckBox { Content = "Использовать для новых операций", IsChecked = account?.IsActive ?? true, Margin = new Thickness(0, 14, 0, 18) }); formBody.Children.Add(active);
            formBody.Children.Add(Label("Начальный остаток учитывается до всех операций. Отключение сохраняет историю. Название существующего счёта закреплено за его операциями.", 12, "#7B8798"));
            FinishForm(() =>
            {
                string text = name.Text.Trim(); decimal balance;
                if (text.Length == 0 || !Values.TryAmount(opening.Text, out balance, true)) { formError.Text = "Введите название и начальный остаток (до двух знаков после запятой)."; return; }
                if (accounts.Any(a => a != account && string.Equals(a.Name, text, StringComparison.OrdinalIgnoreCase))) { formError.Text = "Счёт с таким названием уже существует."; return; }
                var updated = accounts.Where(a => a != account).ToList(); updated.Add(new FinanceAccount { Name = text, OpeningBalance = balance, IsActive = active.IsChecked == true });
                CommitModule(accountStore, "accounts.json", updated, list => accounts = list);
            });
        }
    }
}
