using Microsoft.EntityFrameworkCore;
using Telegram.Bot;
using Telegram.Bot.Types.Enums;
using TelegramBot.Data;
using TelegramBot.Models;

namespace TelegramBot.Services
{
    public class NotificationService
    {
        private readonly ApplicationDbContext _context;
        private readonly ITelegramBotClient _botClient;
        private readonly ILogger<NotificationService> _logger;

        public NotificationService(ApplicationDbContext context, ITelegramBotClient botClient, ILogger<NotificationService> logger)
        {
            _context = context;
            _botClient = botClient;
            _logger = logger;
        }

        // Отправка уведомления о новом занятии
        public async Task NotifyNewScheduleAsync(Schedule schedule)
        {
            try
            {
                var students = await _context.Users
                    .Where(u => u.Role == "Student" && u.IsActive)
                    .ToListAsync();

                var message = $"📅 **Новое занятие добавлено!**\n\n" +
                             $"📖 **Название:** {schedule.Title}\n" +
                             $"🕐 **Время:** {schedule.StartTime:dd.MM.yyyy HH:mm} - {schedule.EndTime:dd.MM.yyyy HH:mm}\n" +
                             $"📚 **Предмет:** {schedule.Subject ?? "Не указан"}\n" +
                             $"📍 **Место:** {schedule.Location ?? "Не указано"}";

                foreach (var student in students)
                {
                    try
                    {
                        await _botClient.SendTextMessageAsync(
                            student.TelegramId,
                            message,
                            parseMode: ParseMode.Markdown);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, $"Ошибка отправки уведомления студенту {student.TelegramId}");
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ошибка отправки уведомлений о новом занятии");
            }
        }

        // Отправка уведомления о новом тесте
        public async Task NotifyNewTestAsync(Test test)
        {
            try
            {
                var students = await _context.Users
                    .Where(u => u.Role == "Student" && u.IsActive)
                    .ToListAsync();

                var message = $"📝 **Новый тест доступен!**\n\n" +
                             $"📖 **Название:** {test.Title}\n" +
                             $"📚 **Предмет:** {test.Subject ?? "Не указан"}\n" +
                             $"❓ **Вопросов:** {test.QuestionCount}\n" +
                             $"⏰ **Время:** {test.TimeLimitMinutes ?? 0} мин\n" +
                             $"🎯 **Проходной балл:** {test.PassingScore}%";

                foreach (var student in students)
                {
                    try
                    {
                        await _botClient.SendTextMessageAsync(
                            student.TelegramId,
                            message,
                            parseMode: ParseMode.Markdown);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, $"Ошибка отправки уведомления студенту {student.TelegramId}");
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ошибка отправки уведомлений о новом тесте");
            }
        }

        // Отправка уведомления о результатах теста
        public async Task NotifyTestResultAsync(TestResult result)
        {
            try
            {
                var test = await _context.Tests.FindAsync(result.TestId);
                var user = await _context.Users.FindAsync(result.UserId);

                if (test == null || user == null) return;

                var status = result.IsPassed ? "✅ **ПРОЙДЕН**" : "❌ **НЕ ПРОЙДЕН**";
                var message = $"📊 **Результат теста**\n\n" +
                             $"📝 **Тест:** {test.Title}\n" +
                             $"👤 **Студент:** {user.FirstName} {user.LastName}\n" +
                             $"📊 **Результат:** {result.Percentage:F1}% ({result.Score}/{result.TotalPoints})\n" +
                             $"🎯 **Статус:** {status}\n" +
                             $"⏰ **Время:** {result.TimeTakenMinutes ?? 0} мин";

                // Отправляем студенту
                try
                {
                    await _botClient.SendTextMessageAsync(
                        user.TelegramId,
                        message,
                        parseMode: ParseMode.Markdown);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, $"Ошибка отправки результата студенту {user.TelegramId}");
                }

                // Отправляем преподавателю
                var teacher = await _context.Users.FindAsync(test.CreatedBy);
                if (teacher != null)
                {
                    try
                    {
                        await _botClient.SendTextMessageAsync(
                            teacher.TelegramId,
                            message,
                            parseMode: ParseMode.Markdown);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, $"Ошибка отправки результата преподавателю {teacher.TelegramId}");
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ошибка отправки уведомления о результате теста");
            }
        }

        // Отправка напоминания о занятии
        public async Task NotifyScheduleReminderAsync(Schedule schedule, int minutesBefore)
        {
            try
            {
                var students = await _context.Users
                    .Where(u => u.Role == "Student" && u.IsActive)
                    .ToListAsync();

                var message = $"⏰ **Напоминание о занятии**\n\n" +
                             $"📖 **Название:** {schedule.Title}\n" +
                             $"🕐 **Время:** {schedule.StartTime:dd.MM.yyyy HH:mm} - {schedule.EndTime:dd.MM.yyyy HH:mm}\n" +
                             $"📚 **Предмет:** {schedule.Subject ?? "Не указан"}\n" +
                             $"📍 **Место:** {schedule.Location ?? "Не указано"}\n\n" +
                             $"⏳ **До начала:** {minutesBefore} мин";

                foreach (var student in students)
                {
                    try
                    {
                        await _botClient.SendTextMessageAsync(
                            student.TelegramId,
                            message,
                            parseMode: ParseMode.Markdown);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, $"Ошибка отправки напоминания студенту {student.TelegramId}");
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ошибка отправки напоминаний о занятии");
            }
        }

        // Отправка системного уведомления
        public async Task SendSystemNotificationAsync(string message, string? targetRole = null)
        {
            try
            {
                var users = _context.Users.Where(u => u.IsActive);
                
                if (!string.IsNullOrEmpty(targetRole))
                {
                    users = users.Where(u => u.Role == targetRole);
                }

                var userList = await users.ToListAsync();

                foreach (var user in userList)
                {
                    try
                    {
                        await _botClient.SendTextMessageAsync(
                            user.TelegramId,
                            $"🔔 **Системное уведомление**\n\n{message}",
                            parseMode: ParseMode.Markdown);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, $"Ошибка отправки системного уведомления пользователю {user.TelegramId}");
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ошибка отправки системного уведомления");
            }
        }

        // Создание напоминания
        public async Task CreateReminderAsync(long userId, string title, string description, DateTime reminderTime, string reminderType = "Custom", int? relatedId = null)
        {
            try
            {
                _logger.LogInformation($"📝 Создание напоминания для пользователя {userId}: {title}, время: {reminderTime}");
                
                var user = await _context.Users.FirstOrDefaultAsync(u => u.TelegramId == userId);
                if (user == null)
                {
                    _logger.LogWarning($"⚠️ Пользователь с TelegramId {userId} не найден");
                    return;
                }

                var reminder = new Reminder
                {
                    UserId = user.Id,
                    Title = title,
                    Description = description,
                    ReminderTime = reminderTime,
                    Type = reminderType,
                    RelatedId = relatedId,
                    IsSent = false,
                    CreatedAt = DateTime.UtcNow
                };

                _context.Reminders.Add(reminder);
                await _context.SaveChangesAsync();
                
                _logger.LogInformation($"✅ Напоминание {reminder.Id} успешно сохранено в базе данных");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ошибка создания напоминания");
            }
        }
    }
}
