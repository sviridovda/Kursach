using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Collections.Generic;
using System.Globalization;

namespace RitmFinance
{
    public interface IFinanceRecord { void Validate(); }
    public static class Values
    {
        public const decimal Maximum = 999999999999.99m;
        public static bool Amount(decimal value, bool signed = false) => value <= Maximum && value >= (signed ? -Maximum : 0) && decimal.Round(value, 2) == value;
        public static bool TryAmount(string text, out decimal amount, bool signed = false) => decimal.TryParse(
            text.Replace(" ", "").Replace("\u00a0", "").Replace("\u202f", "").Replace(",", "."),
            NumberStyles.AllowDecimalPoint | (signed ? NumberStyles.AllowLeadingSign : NumberStyles.None), CultureInfo.InvariantCulture, out amount) && Amount(amount, signed);
        public static void Require(bool valid) { if (!valid) throw new InvalidDataException("Проверьте название, сумму и дату. Суммы — до двух знаков после запятой."); }
    }
    public sealed class FinanceAccount : IFinanceRecord
    {
        public string Name { get; set; } = "";
        public decimal OpeningBalance { get; set; }
        public bool IsActive { get; set; } = true;
        public void Validate() => Values.Require(!string.IsNullOrWhiteSpace(Name) && Name == Name.Trim() && Name.Length <= 80 && Values.Amount(OpeningBalance, true));
    }
    public sealed class Budget : IFinanceRecord
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public DateTime Month { get; set; }
        public string Category { get; set; } = "";
        public decimal Limit { get; set; }
        public void Validate() => Values.Require(Id != Guid.Empty && Month != default && Month.Day == 1 && Month.TimeOfDay == TimeSpan.Zero && !string.IsNullOrWhiteSpace(Category) && Category.Length <= 120 && Values.Amount(Limit) && Limit > 0);
    }
    public sealed class SavingsGoal : IFinanceRecord
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string Name { get; set; } = "";
        public decimal TargetAmount { get; set; }
        public decimal CurrentAmount { get; set; }
        public DateTime? Deadline { get; set; }
        public void Validate() => Values.Require(Id != Guid.Empty && !string.IsNullOrWhiteSpace(Name) && Name.Length <= 120 && TargetAmount > 0 && Values.Amount(TargetAmount) && Values.Amount(CurrentAmount) && (!Deadline.HasValue || Deadline.Value != default));
    }
    public sealed class CollectionStore<T> where T : class, IFinanceRecord
    {
        readonly string path;
        readonly Func<T, string> key;
        readonly Func<T, string> identity;
        public bool Exists => File.Exists(path);
        public CollectionStore(string path, Func<T, string> key, Func<T, string> identity = null) { this.path = path; this.key = key; this.identity = identity; }
        void Validate(List<T> items)
        {
            Values.Require(items != null && items.All(x => x != null));
            foreach (var item in items) item.Validate();
            Values.Require(items.Select(key).Distinct(StringComparer.OrdinalIgnoreCase).Count() == items.Count);
            if (identity != null) Values.Require(items.Select(identity).Distinct().Count() == items.Count);
        }
        public List<T> Load()
        {
            if (!Exists) return new List<T>();
            var items = JsonSerializer.Deserialize<List<T>>(File.ReadAllText(path)); Validate(items); return items;
        }
        public void Save(IEnumerable<T> source)
        {
            var items = source.ToList(); Validate(items);
            AtomicFile.Write(path, JsonSerializer.Serialize(items, new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
        }
    }
    public static class AtomicFile
    {
        public static void Write(string path, string text, Encoding encoding)
        {
            path = Path.GetFullPath(path); Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    byte[] preamble = encoding.GetPreamble(), bytes = encoding.GetBytes(text);
                    stream.Write(preamble); stream.Write(bytes); stream.Flush(true);
                }
                File.Move(temporary, path, true);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
    }
    public static class FinanceMath
    {
        public static decimal Balance(FinanceAccount account, IEnumerable<Operation> operations) => account.OpeningBalance + operations.Where(o => o.Account == account.Name).Sum(o => o.IsIncome ? o.Amount : -o.Amount);
        public static decimal Spent(Budget budget, IEnumerable<Operation> operations) => operations.Where(o => !o.IsIncome && o.Category == budget.Category && o.Date.Year == budget.Month.Year && o.Date.Month == budget.Month.Month).Sum(o => o.Amount);
        public static bool Complete(SavingsGoal goal) => goal.CurrentAmount >= goal.TargetAmount;
        public static bool Overdue(SavingsGoal goal, DateTime today) => !Complete(goal) && goal.Deadline.HasValue && goal.Deadline.Value.Date < today.Date;
        public static decimal Remaining(SavingsGoal goal) => Math.Max(0, goal.TargetAmount - goal.CurrentAmount);
        public static double Progress(decimal current, decimal target) => target <= 0 ? 0 : (double)Math.Min(100, Math.Max(0, current / target * 100));
        public static List<Operation> Period(IEnumerable<Operation> operations, DateTime from, DateTime to) => operations.Where(o => o.Date.Date >= from.Date && o.Date.Date <= to.Date).ToList();
    }
}
