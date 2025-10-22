using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using TelegramBot.Data;
using TelegramBot.Models;

namespace TelegramBot.Services
{
    public class ImportService
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<ImportService> _logger;

        public ImportService(ApplicationDbContext context, ILogger<ImportService> logger)
        {
            _context = context;
            _logger = logger;
        }

        // Импорт расписания из CSV
        public async Task<(int success, int errors, List<string> errorMessages)> ImportSchedulesFromCsvAsync(string csvContent, int teacherId)
        {
            var lines = csvContent.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            var successCount = 0;
            var errorCount = 0;
            var errorMessages = new List<string>();

            // Пропускаем заголовок
            for (int i = 1; i < lines.Length; i++)
            {
                try
                {
                    var fields = ParseCsvLine(lines[i]);
                    if (fields.Length < 7) continue;

                    var schedule = new Schedule
                    {
                        Title = fields[1]?.Trim('"') ?? "",
                        Description = fields[2]?.Trim('"') ?? "",
                        StartTime = DateTime.Parse(fields[3]),
                        EndTime = DateTime.Parse(fields[4]),
                        Subject = fields[5]?.Trim('"') ?? "",
                        Location = fields[6]?.Trim('"') ?? "",
                        TeacherId = teacherId,
                        CreatedAt = DateTime.UtcNow
                    };

                    _context.Schedules.Add(schedule);
                    successCount++;
                }
                catch (Exception ex)
                {
                    errorCount++;
                    errorMessages.Add($"Строка {i + 1}: {ex.Message}");
                }
            }

            await _context.SaveChangesAsync();
            return (successCount, errorCount, errorMessages);
        }

        // Импорт тестов из CSV
        public async Task<(int success, int errors, List<string> errorMessages)> ImportTestsFromCsvAsync(string csvContent, int creatorId)
        {
            var lines = csvContent.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            var successCount = 0;
            var errorCount = 0;
            var errorMessages = new List<string>();

            // Пропускаем заголовок
            for (int i = 1; i < lines.Length; i++)
            {
                try
                {
                    var fields = ParseCsvLine(lines[i]);
                    if (fields.Length < 8) continue;

                    var test = new Test
                    {
                        Title = fields[1]?.Trim('"') ?? "",
                        Description = fields[2]?.Trim('"') ?? "",
                        Subject = fields[3]?.Trim('"') ?? "",
                        QuestionCount = int.Parse(fields[4]),
                        TimeLimitMinutes = int.Parse(fields[5]) > 0 ? int.Parse(fields[5]) : null,
                        PassingScore = int.Parse(fields[6]),
                        QuestionTypes = fields[7]?.Trim('"') ?? "",
                        CreatedBy = creatorId,
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow
                    };

                    _context.Tests.Add(test);
                    successCount++;
                }
                catch (Exception ex)
                {
                    errorCount++;
                    errorMessages.Add($"Строка {i + 1}: {ex.Message}");
                }
            }

            await _context.SaveChangesAsync();
            return (successCount, errorCount, errorMessages);
        }

        // Импорт из JSON архива
        public async Task<(int success, int errors, List<string> errorMessages)> ImportFromJsonAsync(string jsonContent, int teacherId)
        {
            var successCount = 0;
            var errorCount = 0;
            var errorMessages = new List<string>();

            try
            {
                var data = System.Text.Json.JsonSerializer.Deserialize<JsonElement>(jsonContent);
                
                // Словари для маппинга ID
                var userMapping = new Dictionary<int, int>(); // JSON ID -> Database ID
                var testMapping = new Dictionary<int, int>(); // JSON ID -> Database ID
                
                // Сначала импортируем пользователей (если есть)
                if (data.TryGetProperty("Users", out var usersElement))
                {
                    var random = new Random();
                    var usedTelegramIds = new HashSet<long>();
                    int jsonIndex = 1; // Начинаем с 1, как в JSON
                    
                    foreach (var userElement in usersElement.EnumerateArray())
                    {
                        try
                        {
                            // Генерируем уникальный отрицательный TelegramId для импортированных пользователей
                            long telegramId;
                            do
                            {
                                telegramId = -random.Next(100000, 999999);
                            } while (usedTelegramIds.Contains(telegramId));
                            
                            usedTelegramIds.Add(telegramId);
                            
                            var user = new User
                            {
                                Username = userElement.GetProperty("Username").GetString() ?? "",
                                FirstName = userElement.GetProperty("FirstName").GetString() ?? "",
                                LastName = userElement.GetProperty("LastName").GetString() ?? "",
                                Role = userElement.GetProperty("Role").GetString() ?? "Student",
                                TelegramId = telegramId, // Уникальный отрицательный ID для импортированных пользователей
                                CreatedAt = DateTime.UtcNow,
                                IsActive = true
                            };

                            _context.Users.Add(user);
                            await _context.SaveChangesAsync(); // Сохраняем сразу, чтобы получить ID
                            
                            // Сохраняем маппинг JSON ID -> Database ID
                            userMapping[jsonIndex] = user.Id;
                            jsonIndex++;
                            successCount++;
                        }
                        catch (Exception ex)
                        {
                            errorCount++;
                            errorMessages.Add($"Пользователь: {ex.Message}");
                        }
                    }
                }

                // Импорт расписания
                if (data.TryGetProperty("Schedules", out var schedulesElement))
                {
                    foreach (var scheduleElement in schedulesElement.EnumerateArray())
                    {
                        try
                        {
                            var schedule = new Schedule
                            {
                                Title = scheduleElement.GetProperty("Title").GetString() ?? "",
                                Description = scheduleElement.GetProperty("Description").GetString() ?? "",
                                StartTime = DateTime.Parse(scheduleElement.GetProperty("StartTime").GetString() ?? ""),
                                EndTime = DateTime.Parse(scheduleElement.GetProperty("EndTime").GetString() ?? ""),
                                Subject = scheduleElement.GetProperty("Subject").GetString() ?? "",
                                Location = scheduleElement.GetProperty("Location").GetString() ?? "",
                                TeacherId = teacherId,
                                CreatedAt = DateTime.UtcNow
                            };

                            _context.Schedules.Add(schedule);
                            successCount++;
                        }
                        catch (Exception ex)
                        {
                            errorCount++;
                            errorMessages.Add($"Расписание: {ex.Message}");
                        }
                    }
                }

                // Импорт тестов
                if (data.TryGetProperty("Tests", out var testsElement))
                {
                    int testJsonIndex = 1; // Начинаем с 1, как в JSON
                    
                    foreach (var testElement in testsElement.EnumerateArray())
                    {
                        try
                        {
                            var test = new Test
                            {
                                Title = testElement.GetProperty("Title").GetString() ?? "",
                                Description = testElement.GetProperty("Description").GetString() ?? "",
                                Subject = testElement.GetProperty("Subject").GetString() ?? "",
                                QuestionCount = testElement.GetProperty("QuestionCount").GetInt32(),
                                TimeLimitMinutes = testElement.TryGetProperty("TimeLimitMinutes", out var timeLimit) ? timeLimit.GetInt32() : null,
                                PassingScore = testElement.GetProperty("PassingScore").GetInt32(),
                                QuestionTypes = testElement.GetProperty("QuestionTypes").GetString() ?? "",
                                CreatedBy = teacherId,
                                IsActive = true,
                                CreatedAt = DateTime.UtcNow
                            };

                            _context.Tests.Add(test);
                            await _context.SaveChangesAsync(); // Сохраняем сразу, чтобы получить ID
                            
                            // Сохраняем маппинг JSON ID -> Database ID
                            testMapping[testJsonIndex] = test.Id;
                            testJsonIndex++;
                            successCount++;
                        }
                        catch (Exception ex)
                        {
                            errorCount++;
                            errorMessages.Add($"Тест: {ex.Message}");
                        }
                    }
                }

                // Импорт материалов
                if (data.TryGetProperty("Materials", out var materialsElement))
                {
                    foreach (var materialElement in materialsElement.EnumerateArray())
                    {
                        try
                        {
                            var material = new Material
                            {
                                Title = materialElement.GetProperty("Title").GetString() ?? "",
                                Description = materialElement.GetProperty("Description").GetString() ?? "",
                                Subject = materialElement.GetProperty("Subject").GetString() ?? "",
                                FileName = materialElement.GetProperty("FileName").GetString() ?? "",
                                FileSize = materialElement.GetProperty("FileSize").GetInt64(),
                                MimeType = materialElement.GetProperty("MimeType").GetString() ?? "",
                                UploadedBy = teacherId,
                                CreatedAt = DateTime.UtcNow,
                                IsActive = true
                            };

                            _context.Materials.Add(material);
                            successCount++;
                        }
                        catch (Exception ex)
                        {
                            errorCount++;
                            errorMessages.Add($"Материал: {ex.Message}");
                        }
                    }
                }

                // Импорт результатов тестов
                if (data.TryGetProperty("TestSessions", out var testSessionsElement))
                {
                    foreach (var sessionElement in testSessionsElement.EnumerateArray())
                    {
                        try
                        {
                            var jsonTestId = sessionElement.GetProperty("TestId").GetInt32();
                            var jsonUserId = sessionElement.GetProperty("UserId").GetInt32();
                            
                            // Используем маппинг для получения реальных ID
                            if (!testMapping.TryGetValue(jsonTestId, out var realTestId))
                            {
                                errorCount++;
                                errorMessages.Add($"Результат теста: Тест с JSON ID {jsonTestId} не найден в маппинге");
                                continue;
                            }
                            
                            if (!userMapping.TryGetValue(jsonUserId, out var realUserId))
                            {
                                errorCount++;
                                errorMessages.Add($"Результат теста: Пользователь с JSON ID {jsonUserId} не найден в маппинге");
                                continue;
                            }

                            var testSession = new TestSession
                            {
                                TestId = realTestId,
                                UserId = realUserId,
                                IsCompleted = sessionElement.GetProperty("Passed").GetBoolean(),
                                CompletedAt = DateTime.Parse(sessionElement.GetProperty("CompletedAt").GetString() ?? ""),
                                StartedAt = DateTime.Parse(sessionElement.GetProperty("CompletedAt").GetString() ?? "").AddHours(-1) // Примерно час назад
                            };

                            _context.TestSessions.Add(testSession);
                            successCount++;
                        }
                        catch (Exception ex)
                        {
                            errorCount++;
                            errorMessages.Add($"Результат теста: {ex.Message}");
                        }
                    }
                }


                // Импорт напоминаний
                if (data.TryGetProperty("Reminders", out var remindersElement))
                {
                    foreach (var reminderElement in remindersElement.EnumerateArray())
                    {
                        try
                        {
                            var jsonUserId = reminderElement.GetProperty("UserId").GetInt32();
                            
                            // Используем маппинг для получения реального ID пользователя
                            if (!userMapping.TryGetValue(jsonUserId, out var realUserId))
                            {
                                errorCount++;
                                errorMessages.Add($"Напоминание: Пользователь с JSON ID {jsonUserId} не найден в маппинге");
                                continue;
                            }

                            var reminder = new Reminder
                            {
                                Title = reminderElement.GetProperty("Title").GetString() ?? "",
                                Description = reminderElement.GetProperty("Description").GetString() ?? "",
                                ReminderTime = DateTime.Parse(reminderElement.GetProperty("ReminderTime").GetString() ?? ""),
                                UserId = realUserId,
                                IsSent = !reminderElement.GetProperty("IsActive").GetBoolean(), // Инвертируем логику
                                CreatedAt = DateTime.UtcNow
                            };

                            _context.Reminders.Add(reminder);
                            successCount++;
                        }
                        catch (Exception ex)
                        {
                            errorCount++;
                            errorMessages.Add($"Напоминание: {ex.Message}");
                        }
                    }
                }

                await _context.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                errorCount++;
                errorMessages.Add($"Общая ошибка: {ex.Message}");
            }

            return (successCount, errorCount, errorMessages);
        }

        // Парсинг CSV строки с учетом кавычек
        private string[] ParseCsvLine(string line)
        {
            var fields = new List<string>();
            var currentField = "";
            var inQuotes = false;

            for (int i = 0; i < line.Length; i++)
            {
                var c = line[i];

                if (c == '"')
                {
                    inQuotes = !inQuotes;
                }
                else if (c == ',' && !inQuotes)
                {
                    fields.Add(currentField);
                    currentField = "";
                }
                else
                {
                    currentField += c;
                }
            }

            fields.Add(currentField);
            return fields.ToArray();
        }

        // Валидация CSV файла
        public (bool isValid, List<string> errors) ValidateCsvFile(string csvContent, string fileType)
        {
            var errors = new List<string>();
            var lines = csvContent.Split('\n', StringSplitOptions.RemoveEmptyEntries);

            if (lines.Length < 2)
            {
                errors.Add("Файл должен содержать заголовок и хотя бы одну строку данных");
                return (false, errors);
            }

            var header = lines[0];
            var expectedHeaders = fileType.ToLower() switch
            {
                "schedules" => "ID,Название,Описание,Время начала,Время окончания,Предмет,Место,Дата создания",
                "tests" => "ID,Название,Описание,Предмет,Количество вопросов,Лимит времени,Проходной балл,Типы вопросов,Дата создания",
                "results" => "ID,Тест,Пользователь,Баллы,Всего вопросов,Правильных ответов,Процент,Прошел,Время выполнения,Дата завершения",
                _ => ""
            };

            if (!string.IsNullOrEmpty(expectedHeaders) && !header.Contains(expectedHeaders.Split(',')[0]))
            {
                errors.Add($"Неверный формат заголовка. Ожидается: {expectedHeaders}");
            }

            return (errors.Count == 0, errors);
        }
    }
}
