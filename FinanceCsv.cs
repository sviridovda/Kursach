using System;
using System.IO;
using System.Text;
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
        public void ExportOperationsTo(string path)
        {
            if (loadError != null) throw new InvalidOperationException("Не удалось прочитать операции. Экспорт недоступен.");
            string fullPath = Path.GetFullPath(path);
            if (new[] { store.FilePath, Path.Combine(store.DirectoryPath, "accounts.json"), Path.Combine(store.DirectoryPath, "budgets.json"), Path.Combine(store.DirectoryPath, "goals.json") }.Any(p => string.Equals(Path.GetFullPath(p), fullPath, StringComparison.OrdinalIgnoreCase))) throw new IOException("Выберите CSV-файл вне файлов данных приложения.");
            CsvExport.Save(path, visibleOperations);
        }
        void ChooseCsv()
        {
            var dialog = new SaveFileDialog { Title = "Экспорт показанных операций", Filter = "CSV (*.csv)|*.csv", DefaultExt = ".csv", AddExtension = true, FileName = "Операции_" + DateTime.Today.ToString("yyyy-MM-dd"), OverwritePrompt = true };
            if (dialog.ShowDialog() != true) return;
            try { ExportOperationsTo(dialog.FileName); Notify("Экспортировано операций: " + visibleOperations.Count); }
            catch (Exception ex) when (DataException(ex) || ex is InvalidOperationException) { Notify("Не удалось сохранить CSV. Проверьте путь и доступ к файлу."); }
        }
    }
    public static class CsvExport
    {
        static string Text(string value)
        {
            value = value ?? "";
            string trimmed = value.TrimStart();
            if (value.Any(c => c == '\t' || c == '\r' || c == '\n') || (trimmed.Length > 0 && "=+-@".Contains(trimmed[0]))) value = "'" + value;
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }
        public static void Save(string path, IEnumerable<Operation> operations)
        {
            var lines = new List<string> { "Дата;Тип;Название;Категория;Счёт;Сумма;Комментарий" };
            foreach (var o in operations)
                lines.Add(string.Join(";", Text(o.Date.ToString("dd.MM.yyyy")), Text(o.IsIncome ? "Доход" : "Расход"), Text(o.Title), Text(o.Category), Text(o.Account), o.Amount.ToString("0.00", CultureInfo.GetCultureInfo("ru-RU")), Text(o.Comment)));
            AtomicFile.Write(path, string.Join("\r\n", lines) + "\r\n", new UTF8Encoding(true));
        }
    }
}
