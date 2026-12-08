using System;
using System.IO;

namespace RitmFinance
{
    public sealed class Operation
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string Title { get; set; } = "";
        public decimal Amount { get; set; }
        public bool IsIncome { get; set; }
        public DateTime Date { get; set; }
        public string Category { get; set; } = "";
        public string Account { get; set; } = "";
        public string Comment { get; set; } = "";

        public void Validate()
        {
            if (Id == Guid.Empty || String.IsNullOrWhiteSpace(Title) || Title.Length > 120
                || Amount <= 0 || Amount > 999999999999.99m || Decimal.Round(Amount, 2) != Amount
                || Date == default(DateTime) || String.IsNullOrWhiteSpace(Category)
                || String.IsNullOrWhiteSpace(Account) || Comment == null || Comment.Length > 500)
                throw new InvalidDataException("Проверьте поля операции: название, сумму, дату, категорию и счёт.");
        }
    }
}
