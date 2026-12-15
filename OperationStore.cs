using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace RitmFinance
{
    public sealed class OperationStore
    {
        private readonly string path;
        public string DirectoryPath => Path.GetDirectoryName(path);
        public string FilePath => path;

        public OperationStore(string path)
        {
            this.path = Path.GetFullPath(path);
        }

        public List<Operation> Load()
        {
            if (!File.Exists(path)) return new List<Operation>();
            var operations = JsonSerializer.Deserialize<List<Operation>>(File.ReadAllText(path));
            if (operations == null || operations.Any(item => item == null))
                throw new InvalidDataException("Файл операций повреждён.");
            foreach (var operation in operations) operation.Validate();
            if (operations.Select(item => item.Id).Distinct().Count() != operations.Count)
                throw new InvalidDataException("В файле операций повторяются идентификаторы.");
            return operations;
        }

        public void Save(IEnumerable<Operation> operations)
        {
            var snapshot = operations.ToList();
            foreach (var operation in snapshot) operation.Validate();
            string json = JsonSerializer.Serialize(snapshot, new JsonSerializerOptions { WriteIndented = true });
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    byte[] bytes = System.Text.Encoding.UTF8.GetBytes(json);
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }
                File.Move(temporary, path, true);
            }
            finally
            {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
        }
    }
}
