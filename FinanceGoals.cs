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
        void BuildGoals(StackPanel content)
        {
            Header(content, "Накопления на то, что важно", Named(page, "NewGoal", ActionButton("+ Создать цель", () => OpenGoalEditor(), true)));
            Metrics(content, ("Накоплено по целям", goals.Sum(g => g.CurrentAmount)), ("Осталось накопить", goals.Sum(FinanceMath.Remaining)));
            foreach (var goal in goals.OrderBy(FinanceMath.Complete).ThenBy(g => g.Deadline ?? DateTime.MaxValue))
            {
                bool complete = FinanceMath.Complete(goal), overdue = FinanceMath.Overdue(goal, DateTime.Today);
                var body = new StackPanel(); Header(body, goal.Name, ActionButton("Изменить", () => OpenGoalEditor(goal)), ActionButton("+ Пополнить", () => OpenGoalTopup(goal), true));
                body.Children.Add(Label(Money(goal.CurrentAmount) + " / " + Money(goal.TargetAmount), 24)); Progress(body, goal.CurrentAmount, goal.TargetAmount, complete ? "#229B78" : "#396CF3");
                body.Children.Add(Label(complete ? "Цель достигнута" : (overdue ? "Срок истёк · " : "Осталось: ") + Money(FinanceMath.Remaining(goal)), 14, complete ? "#229B78" : overdue ? "#C63D4B" : "#19283E"));
                body.Children.Add(Label(goal.Deadline.HasValue ? "Срок: " + goal.Deadline.Value.ToString("dd.MM.yyyy") : "Без срока", 12, "#7B8798")); content.Children.Add(Card(body));
            }
            if (goals.Count == 0) content.Children.Add(Card(Label("Целей пока нет. Задайте сумму и начните отмечать накопления.")));
            content.Children.Add(Label("Цели учитываются отдельно: пополнение не списывает деньги со счёта и не создаёт расход.", 12, "#7B8798"));
        }
        public void OpenGoalEditor(SavingsGoal goal = null)
        {
            StartForm(goal == null ? "Новая цель" : "Изменить цель");
            var name = Input("GoalNameInput", "Название", goal?.Name ?? "", 120);
            var target = Input("GoalTargetInput", "Нужно накопить, ₽", goal?.TargetAmount.ToString("0.00", Russian) ?? "");
            var current = Input("GoalCurrentInput", "Уже накоплено, ₽", (goal?.CurrentAmount ?? 0).ToString("0.00", Russian));
            var deadline = Input("GoalDeadlineInput", "Срок — ДД.ММ.ГГГГ (необязательно)", goal?.Deadline?.ToString("dd.MM.yyyy") ?? "");
            FinishForm(() =>
            {
                decimal targetValue, currentValue; DateTime date = default;
                if (name.Text.Trim().Length == 0 || !Values.TryAmount(target.Text, out targetValue) || targetValue <= 0 || !Values.TryAmount(current.Text, out currentValue)
                    || (deadline.Text.Trim().Length > 0 && !DateTime.TryParseExact(deadline.Text.Trim(), "dd.MM.yyyy", Russian, DateTimeStyles.None, out date))) { formError.Text = "Проверьте название, положительную цель, накопленную сумму и дату."; return; }
                var updated = goals.Where(g => g != goal).ToList(); updated.Add(new SavingsGoal { Id = goal?.Id ?? Guid.NewGuid(), Name = name.Text.Trim(), TargetAmount = targetValue, CurrentAmount = currentValue, Deadline = date == default ? (DateTime?)null : date });
                CommitModule(goalStore, "goals.json", updated, list => goals = list);
            });
        }
        public void OpenGoalTopup(SavingsGoal goal)
        {
            StartForm("Пополнить цель"); formBody.Children.Add(Label(goal.Name, 18));
            formBody.Children.Add(Label("Накоплено: " + Money(goal.CurrentAmount) + " · осталось: " + Money(FinanceMath.Remaining(goal)), 13, "#7B8798"));
            var amount = Input("GoalAmountInput", "Сумма пополнения, ₽", "");
            formBody.Children.Add(Label("Учёт накоплений без автоматического списания со счёта.", 12, "#7B8798"));
            FinishForm(() =>
            {
                decimal value;
                if (!Values.TryAmount(amount.Text, out value) || value <= 0 || value > Values.Maximum - goal.CurrentAmount) { formError.Text = "Введите положительную сумму. Итог не должен превышать 999 999 999 999,99 ₽."; return; }
                var updated = goals.Select(g => g.Id != goal.Id ? g : new SavingsGoal { Id = g.Id, Name = g.Name, TargetAmount = g.TargetAmount, CurrentAmount = g.CurrentAmount + value, Deadline = g.Deadline }).ToList();
                CommitModule(goalStore, "goals.json", updated, list => goals = list);
            }, "Пополнить");
        }

    }
}
