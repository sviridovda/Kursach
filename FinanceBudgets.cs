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
        void BuildBudgets(StackPanel content)
        {
            Header(content, "Лимиты расходов по категориям", Named(page, "NewBudget", ActionButton("+ Добавить бюджет", () => OpenBudget(), true)));
            var navigation = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 20) };
            var previous = ActionButton("← Предыдущий", () => { budgetMonth = budgetMonth.AddMonths(-1); Navigate("budgets"); }); previous.IsEnabled = budgetMonth > DateTime.MinValue;
            var next = ActionButton("Следующий →", () => { budgetMonth = budgetMonth.AddMonths(1); Navigate("budgets"); }); next.IsEnabled = budgetMonth.Year < 9999 || budgetMonth.Month < 12;
            navigation.Children.Add(Named(page, "PreviousMonth", previous)); navigation.Children.Add(Named(page, "BudgetMonth", Label(budgetMonth.ToString("MMMM yyyy", Russian), 20))); navigation.Children.Add(Named(page, "NextMonth", next)); content.Children.Add(navigation);
            var selected = budgets.Where(b => b.Month == budgetMonth).OrderBy(b => b.Category).ToList();
            Metrics(content, ("Лимиты на месяц", selected.Sum(b => b.Limit)), ("Расходы в выбранных категориях", selected.Sum(b => FinanceMath.Spent(b, operations))));
            foreach (var budget in selected)
            {
                decimal spent = FinanceMath.Spent(budget, operations); bool exceeded = spent > budget.Limit;
                var body = new StackPanel(); Header(body, budget.Category, ActionButton("Изменить лимит", () => OpenBudget(budget)));
                body.Children.Add(Label(Money(spent) + " из " + Money(budget.Limit), 22)); Progress(body, spent, budget.Limit, exceeded ? "#C63D4B" : "#396CF3");
                body.Children.Add(Label(exceeded ? "Превышение: " + Money(spent - budget.Limit) : "Осталось: " + Money(budget.Limit - spent), 13, exceeded ? "#C63D4B" : "#229B78")); content.Children.Add(Card(body));
            }
            if (selected.Count == 0) content.Children.Add(Card(Label("На этот месяц лимиты ещё не заданы. Создайте бюджет для нужной категории.")));
        }
        public void OpenBudget(Budget budget = null)
        {
            StartForm(budget == null ? "Новый бюджет" : "Изменить бюджет");
            var month = Input("BudgetMonthInput", "Месяц — ММ.ГГГГ", (budget?.Month ?? budgetMonth).ToString("MM.yyyy"));
            var category = FormCombo("BudgetCategoryInput", "Категория", ExpenseCategories.Concat(operations.Where(o => !o.IsIncome).Select(o => o.Category)).Concat(budgets.Select(b => b.Category)).Distinct().ToArray(), budget?.Category);
            var limit = Input("BudgetLimitInput", "Лимит расходов, ₽", budget == null ? "" : budget.Limit.ToString("0.00", Russian));
            formBody.Children.Add(Label("Учитываются все расходы категории за указанный месяц. Превышение лимита не блокирует операции.", 12, "#7B8798"));
            FinishForm(() =>
            {
                DateTime date; decimal amount; string selected = category.SelectedItem as string;
                if (!DateTime.TryParseExact("01." + month.Text.Trim(), "dd.MM.yyyy", Russian, DateTimeStyles.None, out date) || !Values.TryAmount(limit.Text, out amount) || amount <= 0 || selected == null) { formError.Text = "Укажите месяц ММ.ГГГГ, категорию и положительный лимит."; return; }
                if (budgets.Any(b => b != budget && b.Month == date && string.Equals(b.Category, selected, StringComparison.OrdinalIgnoreCase))) { formError.Text = "Бюджет этой категории на месяц уже существует. Измените его лимит."; return; }
                var updated = budgets.Where(b => b != budget).ToList(); updated.Add(new Budget { Id = budget?.Id ?? Guid.NewGuid(), Month = date, Category = selected, Limit = amount });
                if (CommitModule(budgetStore, "budgets.json", updated, list => budgets = list)) { budgetMonth = date; Navigate("budgets"); }
            });
        }
    }
}
