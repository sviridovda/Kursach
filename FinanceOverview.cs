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
        void BuildOverview(StackPanel content)
        {
            var month = operations.Where(o => o.Date.Year == DateTime.Today.Year && o.Date.Month == DateTime.Today.Month).ToList();
            Header(content, DateTime.Today.ToString("MMMM yyyy", Russian) + " · Ваши финансы в одном месте");
            Metrics(content, ("Общий баланс всех счетов", accounts.Sum(a => FinanceMath.Balance(a, operations))), ("Доходы за месяц", month.Where(o => o.IsIncome).Sum(o => o.Amount)), ("Расходы за месяц", month.Where(o => !o.IsIncome).Sum(o => o.Amount)));
            var body = new StackPanel(); Header(body, "Последние операции", Named(page, "AllOperations", ActionButton("Вся история →", () => Navigate("operations"))));
            foreach (var operation in operations.Select((o, i) => (o, i)).OrderByDescending(x => x.o.Date).ThenByDescending(x => x.i).Take(5).Select(x => x.o)) body.Children.Add(CreateRow(operation));
            if (operations.Count == 0) body.Children.Add(Label("Добавьте первую операцию кнопкой в правом верхнем углу.", 14, "#7B8798"));
            content.Children.Add(Card(body));
            DateTime thisMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            var monthBudgets = budgets.Where(b => b.Month == thisMonth).ToList();
            int exceeded = monthBudgets.Count(b => FinanceMath.Spent(b, operations) > b.Limit);
            body = new StackPanel(); Header(body, "Планирование", ActionButton("Бюджеты →", () => Navigate("budgets")), Named(page, "AllGoals", ActionButton("Все цели →", () => Navigate("goals"))));
            body.Children.Add(Label("Бюджеты на " + thisMonth.ToString("MMMM yyyy", Russian) + ": " + monthBudgets.Count + " · превышено: " + exceeded, 15, exceeded > 0 ? "#C63D4B" : "#19283E"));
            body.Children.Add(Label("Целей: " + goals.Count + " · достигнуто: " + goals.Count(FinanceMath.Complete) + " · накоплено: " + Money(goals.Sum(g => g.CurrentAmount)), 15));
            foreach (var goal in goals.Where(g => !FinanceMath.Complete(g)).Take(2)) { body.Children.Add(Label(goal.Name + " · осталось " + Money(FinanceMath.Remaining(goal)), 13, "#7B8798")); Progress(body, goal.CurrentAmount, goal.TargetAmount); }
            content.Children.Add(Card(body));
        }
    }
}
