using Microsoft.EntityFrameworkCore;
using TelegramBot.Data;
using TelegramBot.Models;

namespace TelegramBot.Services
{
    public class ExportService
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<ExportService> _logger;

        public ExportService(ApplicationDbContext context, ILogger<ExportService> logger)
        {
            _context = context;
            _logger = logger;
        }

        // Экспорт расписания в CSV
        public async Task<string> ExportSchedulesToCsvAsync(int teacherId)
        {
            var schedules = await _context.Schedules
                .Where(s => s.TeacherId == teacherId)
                .OrderBy(s => s.StartTime)
                .ToListAsync();

            var csv = new System.Text.StringBuilder();
            csv.AppendLine("ID,Название,Описание,Время начала,Время окончания,Предмет,Место,Дата создания");

            foreach (var schedule in schedules)
            {
                csv.AppendLine($"{schedule.Id}," +
                              $"\"{schedule.Title}\"," +
                              $"\"{schedule.Description ?? ""}\"," +
                              $"{schedule.StartTime:yyyy-MM-dd HH:mm}," +
                              $"{schedule.EndTime:yyyy-MM-dd HH:mm}," +
                              $"\"{schedule.Subject ?? ""}\"," +
                              $"\"{schedule.Location ?? ""}\"," +
                              $"{schedule.CreatedAt:yyyy-MM-dd HH:mm}");
            }

            return csv.ToString();
        }

        // Экспорт тестов в CSV
        public async Task<string> ExportTestsToCsvAsync(int creatorId)
        {
            var tests = await _context.Tests
                .Where(t => t.CreatedBy == creatorId && t.IsActive)
                .Include(t => t.Questions)
                .ThenInclude(q => q.Answers)
                .OrderBy(t => t.CreatedAt)
                .ToListAsync();

            var csv = new System.Text.StringBuilder();
            csv.AppendLine("ID,Название,Описание,Предмет,Количество вопросов,Лимит времени,Проходной балл,Типы вопросов,Дата создания");

            foreach (var test in tests)
            {
                csv.AppendLine($"{test.Id}," +
                              $"\"{test.Title}\"," +
                              $"\"{test.Description ?? ""}\"," +
                              $"\"{test.Subject ?? ""}\"," +
                              $"{test.QuestionCount}," +
                              $"{test.TimeLimitMinutes ?? 0}," +
                              $"{test.PassingScore}," +
                              $"\"{test.QuestionTypes ?? ""}\"," +
                              $"{test.CreatedAt:yyyy-MM-dd HH:mm}");
            }

            return csv.ToString();
        }

        // Экспорт результатов тестов в CSV
        public async Task<string> ExportTestResultsToCsvAsync(int teacherId)
        {
            var results = await _context.TestResults
                .Include(tr => tr.Test)
                .Include(tr => tr.User)
                .Where(tr => tr.Test.CreatedBy == teacherId)
                .OrderByDescending(tr => tr.CompletedAt)
                .ToListAsync();

            var csv = new System.Text.StringBuilder();
            csv.AppendLine("ID,Тест,Пользователь,Баллы,Всего вопросов,Правильных ответов,Процент,Прошел,Время выполнения,Дата завершения");

            foreach (var result in results)
            {
                csv.AppendLine($"{result.Id}," +
                              $"\"{result.Test.Title}\"," +
                $"\"{result.User.FirstName} {result.User.LastName}\"," +
                $"{result.Score}," +
                $"{result.TotalPoints}," +
                $"{result.TotalPoints}," +
                              $"{result.Percentage:F2}," +
                              $"{(result.IsPassed ? "Да" : "Нет")}," +
                              $"{result.TimeTakenMinutes ?? 0}," +
                              $"{result.CompletedAt:yyyy-MM-dd HH:mm}");
            }

            return csv.ToString();
        }

        // Экспорт всех данных в JSON
        public async Task<string> ExportAllDataToJsonAsync(int teacherId)
        {
            var data = new
            {
                ExportDate = DateTime.UtcNow,
                TeacherId = teacherId,
                Schedules = await _context.Schedules
                    .Where(s => s.TeacherId == teacherId)
                    .Select(s => new
                    {
                        s.Id,
                        s.Title,
                        s.Description,
                        s.StartTime,
                        s.EndTime,
                        s.Subject,
                        s.Location,
                        s.CreatedAt
                    })
                    .ToListAsync(),
                Tests = await _context.Tests
                    .Where(t => t.CreatedBy == teacherId && t.IsActive)
                    .Select(t => new
                    {
                        t.Id,
                        t.Title,
                        t.Description,
                        t.Subject,
                        t.QuestionCount,
                        t.TimeLimitMinutes,
                        t.PassingScore,
                        t.QuestionTypes,
                        t.CreatedAt
                    })
                    .ToListAsync(),
                TestResults = await _context.TestResults
                    .Include(tr => tr.Test)
                    .Include(tr => tr.User)
                    .Where(tr => tr.Test.CreatedBy == teacherId)
                    .Select(tr => new
                    {
                        tr.Id,
                        TestTitle = tr.Test.Title,
                        UserName = $"{tr.User.FirstName} {tr.User.LastName}",
                        tr.Score,
                        tr.TotalPoints,
                        tr.Percentage,
                        tr.IsPassed,
                        tr.TimeTakenMinutes,
                        tr.CompletedAt
                    })
                    .ToListAsync()
            };

            return System.Text.Json.JsonSerializer.Serialize(data, new System.Text.Json.JsonSerializerOptions
            {
                WriteIndented = true,
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            });
        }

        // Создание архива с данными
        public async Task<byte[]> CreateDataArchiveAsync(int teacherId)
        {
            var schedulesCsv = await ExportSchedulesToCsvAsync(teacherId);
            var testsCsv = await ExportTestsToCsvAsync(teacherId);
            var resultsCsv = await ExportTestResultsToCsvAsync(teacherId);
            var allDataJson = await ExportAllDataToJsonAsync(teacherId);

            using var memoryStream = new MemoryStream();
            
            using (var archive = new System.IO.Compression.ZipArchive(memoryStream, System.IO.Compression.ZipArchiveMode.Create, true))
            {
                // Добавляем файлы в архив
                var schedulesEntry = archive.CreateEntry("schedules.csv");
                using (var entryStream = schedulesEntry.Open())
                using (var writer = new StreamWriter(entryStream, System.Text.Encoding.UTF8))
                {
                    await writer.WriteAsync(schedulesCsv);
                }

                var testsEntry = archive.CreateEntry("tests.csv");
                using (var entryStream = testsEntry.Open())
                using (var writer = new StreamWriter(entryStream, System.Text.Encoding.UTF8))
                {
                    await writer.WriteAsync(testsCsv);
                }

                var resultsEntry = archive.CreateEntry("test_results.csv");
                using (var entryStream = resultsEntry.Open())
                using (var writer = new StreamWriter(entryStream, System.Text.Encoding.UTF8))
                {
                    await writer.WriteAsync(resultsCsv);
                }

                var allDataEntry = archive.CreateEntry("all_data.json");
                using (var entryStream = allDataEntry.Open())
                using (var writer = new StreamWriter(entryStream, System.Text.Encoding.UTF8))
                {
                    await writer.WriteAsync(allDataJson);
                }
            }

            return memoryStream.ToArray();
        }
    }
}
