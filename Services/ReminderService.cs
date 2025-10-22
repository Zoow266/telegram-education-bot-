using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;
using Telegram.Bot;
using Telegram.Bot.Types;
using TelegramBot.Data;
using TelegramBot.Models;

namespace TelegramBot.Services
{
    public class ReminderService : BackgroundService
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly ILogger<ReminderService> _logger;
        private readonly ITelegramBotClient _botClient;

        public ReminderService(
            IServiceProvider serviceProvider,
            ILogger<ReminderService> logger,
            ITelegramBotClient botClient)
        {
            _serviceProvider = serviceProvider;
            _logger = logger;
            _botClient = botClient;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("⏰ Запуск сервиса напоминаний");
            
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    _logger.LogInformation("🔍 Проверка напоминаний...");
                    await ProcessRemindersAsync();
                    _logger.LogInformation("✅ Проверка напоминаний завершена, ожидание 1 минуту...");
                    await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken); // Check every minute
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "❌ Ошибка при обработке напоминаний");
                    await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken);
                }
            }
        }

        private async Task ProcessRemindersAsync()
        {
            using var scope = _serviceProvider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            var now = DateTime.UtcNow;
            _logger.LogInformation($"🕐 Текущее время UTC: {now:yyyy-MM-dd HH:mm:ss}");
            
            // Получаем все активные напоминания для отладки
            var allReminders = await context.Reminders
                .Include(r => r.User)
                .ToListAsync();
                
            _logger.LogInformation($"📋 Всего активных напоминаний: {allReminders.Count}");
            
            foreach (var reminder in allReminders)
            {
                _logger.LogInformation($"📝 Напоминание {reminder.Id}: время={reminder.ReminderTime:yyyy-MM-dd HH:mm:ss}, пользователь={reminder.User?.TelegramId}");
            }
            
            var reminders = await context.Reminders
                .Where(r => r.ReminderTime <= now)
                .Include(r => r.User)
                .ToListAsync();

            _logger.LogInformation($"📋 Найдено {reminders.Count} напоминаний для отправки");

            foreach (var reminder in reminders)
            {
                try
                {
                    // Проверяем, что пользователь существует и имеет валидный TelegramId
                    if (reminder.User == null || reminder.User.TelegramId == 0)
                    {
                        _logger.LogWarning($"⚠️ Пользователь для напоминания {reminder.Id} не найден или не имеет TelegramId, удаляем напоминание");
                        context.Reminders.Remove(reminder);
                        await context.SaveChangesAsync();
                        continue;
                    }

                    _logger.LogInformation($"📤 Отправка напоминания {reminder.Id} пользователю {reminder.User.FirstName} (ID: {reminder.UserId}, Telegram: {reminder.User.TelegramId})");
                    await SendReminderAsync(reminder);
                    
                    // Удаляем напоминание после успешной отправки
                    context.Reminders.Remove(reminder);
                    await context.SaveChangesAsync();
                    _logger.LogInformation($"✅ Напоминание {reminder.Id} успешно отправлено и удалено");
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, $"❌ Ошибка отправки напоминания {reminder.Id} пользователю {reminder.UserId}");
                    // Удаляем напоминание даже при ошибке, чтобы не зацикливаться
                    context.Reminders.Remove(reminder);
                    await context.SaveChangesAsync();
                }
            }
        }

        private async Task SendReminderAsync(Reminder reminder)
        {
            _logger.LogInformation($"📝 Создание сообщения напоминания: {reminder.Title}");
            
            // Дополнительная проверка перед отправкой
            if (reminder.User == null || reminder.User.TelegramId == 0)
            {
                _logger.LogError($"❌ Не удалось отправить напоминание {reminder.Id}: пользователь не найден или не имеет TelegramId");
                throw new InvalidOperationException("Пользователь не найден или не имеет TelegramId");
            }
            
            var message = $"⏰ **Напоминание**\n\n" +
                         $"📝 {reminder.Title}\n";

            if (!string.IsNullOrEmpty(reminder.Description))
            {
                message += $"\n📄 {reminder.Description}";
            }

            // Отправляем текстовое сообщение
            await _botClient.SendTextMessageAsync(
                reminder.User.TelegramId,
                message,
                parseMode: Telegram.Bot.Types.Enums.ParseMode.Markdown);

            // Если есть файл, отправляем его
            if (!string.IsNullOrEmpty(reminder.FilePath) && System.IO.File.Exists(reminder.FilePath))
            {
                try
                {
                    using var fileStream = new FileStream(reminder.FilePath, FileMode.Open, FileAccess.Read);
                    var fileInfo = new FileInfo(reminder.FilePath);
                    
                    var document = new InputFileStream(fileStream, reminder.FileName ?? fileInfo.Name);
                    
                    await _botClient.SendDocumentAsync(
                        reminder.User.TelegramId,
                        document,
                        caption: $"📎 **Файл к напоминанию:** {reminder.Title}");
                        
                    _logger.LogInformation($"📎 Файл {reminder.FileName} отправлен пользователю {reminder.User.TelegramId}");
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, $"❌ Ошибка отправки файла {reminder.FileName}");
                }
            }
                
            _logger.LogInformation($"📨 Напоминание отправлено пользователю {reminder.User.TelegramId}");
        }
    }
}
