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
        void BuildAnalytics(StackPanel content)
        {
            Header(content, "Доходы, расходы и категории за выбранный период");
            var range = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            var from = Named(page, "AnalyticsFromInput", new TextBox { Text = analyticsFrom.ToString("dd.MM.yyyy"), Width = 145, MaxLength = 10, ToolTip = "Начало периода: ДД.ММ.ГГГГ", Margin = new Thickness(0, 0, 12, 0) });
            var to = Named(page, "AnalyticsToInput", new TextBox { Text = analyticsTo.ToString("dd.MM.yyyy"), Width = 145, MaxLength = 10, ToolTip = "Конец периода включительно: ДД.ММ.ГГГГ", Margin = new Thickness(12, 0, 12, 0) });
            var error = Named(page, "AnalyticsError", Label("Период включает обе даты", 12, "#7B8798"));
            range.Children.Add(Label("С", 13)); range.Children.Add(from); range.Children.Add(Label("по", 13)); range.Children.Add(to);
            range.Children.Add(Named(page, "ApplyAnalytics", ActionButton("Применить", () =>
            {
                DateTime start, end;
                if (!DateTime.TryParseExact(from.Text.Trim(), "dd.MM.yyyy", Russian, DateTimeStyles.None, out start) || !DateTime.TryParseExact(to.Text.Trim(), "dd.MM.yyyy", Russian, DateTimeStyles.None, out end) || start > end) { error.Text = "Проверьте даты ДД.ММ.ГГГГ: начало не позже конца. Период не изменён."; error.Foreground = Brush("#C63D4B"); return; }
                analyticsFrom = start; analyticsTo = end; Navigate("analytics");
            }, true)));
            range.Children.Add(ActionButton("Этот год", () => { analyticsFrom = new DateTime(DateTime.Today.Year, 1, 1); analyticsTo = new DateTime(DateTime.Today.Year, 12, 31); Navigate("analytics"); }));
            content.Children.Add(range); content.Children.Add(error);
            var selected = FinanceMath.Period(operations, analyticsFrom, analyticsTo);
            decimal incoming = selected.Where(o => o.IsIncome).Sum(o => o.Amount), outgoing = selected.Where(o => !o.IsIncome).Sum(o => o.Amount);
            Metrics(content, ("Доходы за период", incoming), ("Расходы за период", outgoing), ("Итог периода", incoming - outgoing));
            var body = new StackPanel(); body.Children.Add(Label("Структура расходов", 20));
            foreach (var group in selected.Where(o => !o.IsIncome).GroupBy(o => o.Category).Select(g => (name: g.Key, sum: g.Sum(o => o.Amount))).OrderByDescending(g => g.sum))
            {
                body.Children.Add(Label(group.name + " · " + Money(group.sum) + " · " + (outgoing == 0 ? 0 : group.sum / outgoing * 100).ToString("0.0", Russian) + "%", 14)); Progress(body, group.sum, outgoing);
            }
            if (outgoing == 0) body.Children.Add(Label("За выбранный период расходов нет.", 14, "#7B8798")); content.Children.Add(Card(body));
            body = new StackPanel(); body.Children.Add(Label("Динамика по месяцам", 20)); body.Children.Add(Label("Зелёный — доходы · синий — расходы. Значения только в пределах выбранных дат.", 12, "#7B8798"));
            DateTime first = new DateTime(analyticsFrom.Year, analyticsFrom.Month, 1), last = new DateTime(analyticsTo.Year, analyticsTo.Month, 1);
            int months = (last.Year - first.Year) * 12 + last.Month - first.Month + 1;
            if (months > 60) { first = last.AddMonths(-59); months = 60; body.Children.Add(Label("График показывает последние 60 месяцев. Итоги и категории рассчитаны за весь период.", 12, "#C63D4B")); }
            var monthly = Enumerable.Range(0, months).Select(i => { DateTime m = first.AddMonths(i); var items = selected.Where(o => o.Date.Year == m.Year && o.Date.Month == m.Month).ToList(); return (month: m, incoming: items.Where(o => o.IsIncome).Sum(o => o.Amount), outgoing: items.Where(o => !o.IsIncome).Sum(o => o.Amount)); }).ToList();
            decimal maximum = monthly.Max(m => Math.Max(m.incoming, m.outgoing));
            var chart = new System.Windows.Controls.Primitives.UniformGrid { Columns = Math.Min(12, months), Margin = new Thickness(0, 16, 0, 0) };
            foreach (var m in monthly)
            {
                var column = new StackPanel { Margin = new Thickness(4), ToolTip = m.month.ToString("MMMM yyyy", Russian) + "\nДоходы: " + Money(m.incoming) + "\nРасходы: " + Money(m.outgoing) };
                var bars = new Grid { Height = 130, Background = Brush("#F7F9FC") };
                bars.ColumnDefinitions.Add(new ColumnDefinition()); bars.ColumnDefinitions.Add(new ColumnDefinition());
                var incomingBar = new Border { Background = Brush("#229B78"), Height = FinanceMath.Progress(m.incoming, maximum) * 1.3, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(6,0,3,0), CornerRadius = new CornerRadius(4,4,0,0) };
                var outgoingBar = new Border { Background = Brush("#396CF3"), Height = FinanceMath.Progress(m.outgoing, maximum) * 1.3, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(3,0,6,0), CornerRadius = new CornerRadius(4,4,0,0) };
                bars.Children.Add(incomingBar); Grid.SetColumn(outgoingBar,1); bars.Children.Add(outgoingBar); column.Children.Add(bars);
                var monthLabel = Label(m.month.ToString("MM.yy"), 11, "#7B8798"); monthLabel.HorizontalAlignment = HorizontalAlignment.Center; monthLabel.Margin = new Thickness(0,8,0,0); column.Children.Add(monthLabel); chart.Children.Add(column);
            }
            body.Children.Add(chart);
            content.Children.Add(Card(body));
        }
    }
}
