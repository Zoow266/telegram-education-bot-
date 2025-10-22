using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;
using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using TelegramBot.Services;
using TelegramBot.Data;

namespace TelegramBot.Services
{
    public class TelegramBotService : BackgroundService
    {
        private readonly ITelegramBotClient _botClient;
        private readonly ILogger<TelegramBotService> _logger;
        private readonly IServiceProvider _serviceProvider;

        public TelegramBotService(
            ITelegramBotClient botClient,
            ILogger<TelegramBotService> logger,
            IServiceProvider serviceProvider)
        {
            _botClient = botClient;
            _logger = logger;
            _serviceProvider = serviceProvider;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("🚀 Запуск Telegram Bot Service");

            // Создаем таблицу TestSessions если она не существует
            try
            {
                using var scope = _serviceProvider.CreateScope();
                var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                await context.CreateTestSessionsTableAsync();
                _logger.LogInformation("✅ Таблица TestSessions проверена/создана");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ Ошибка при создании таблицы TestSessions");
            }

            // Пропускаем автоматическое создание тестов - используем данные из SQL скрипта
            _logger.LogInformation("📝 Используем тесты из базы данных (созданные через SQL скрипт)");


            var receiverOptions = new ReceiverOptions
            {
                AllowedUpdates = new[]
                {
                    UpdateType.Message,
                    UpdateType.CallbackQuery,
                    UpdateType.InlineQuery
                }
            };

            _botClient.StartReceiving(
                HandleUpdateAsync,
                HandleErrorAsync,
                receiverOptions,
                stoppingToken);

            try
            {
                var me = await _botClient.GetMeAsync(stoppingToken);
                _logger.LogInformation($"✅ Bot @{me.Username} успешно запущен");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ Ошибка при получении информации о боте");
                throw;
            }

            _logger.LogInformation("📡 Бот начал прослушивание обновлений");
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }

        private async Task HandleUpdateAsync(ITelegramBotClient botClient, Update update, CancellationToken cancellationToken)
        {
            _logger.LogInformation($"📨 Получено обновление типа: {update.Type}");
            
            try
            {
                using var scope = _serviceProvider.CreateScope();
                var messageHandler = scope.ServiceProvider.GetRequiredService<MessageHandlerService>();

                switch (update.Type)
                {
                    case UpdateType.Message:
                        _logger.LogInformation($"💬 Обработка сообщения от пользователя {update.Message?.From?.Id}");
                        await messageHandler.HandleMessageAsync(update.Message!, cancellationToken);
                        break;
                    case UpdateType.CallbackQuery:
                        _logger.LogInformation($"🔘 Обработка callback от пользователя {update.CallbackQuery?.From?.Id}: {update.CallbackQuery?.Data}");
                        await messageHandler.HandleCallbackQueryAsync(update.CallbackQuery!, cancellationToken);
                        break;
                    default:
                        _logger.LogInformation($"❓ Неизвестный тип обновления: {update.Type}");
                        break;
                }
                _logger.LogInformation($"✅ Обновление типа {update.Type} успешно обработано");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"❌ Ошибка при обработке обновления типа {update.Type}");
            }
        }

        private Task HandleErrorAsync(ITelegramBotClient botClient, Exception exception, CancellationToken cancellationToken)
        {
            var errorMessage = exception switch
            {
                ApiRequestException apiRequestException => $"Telegram API Error:\n{apiRequestException.ErrorCode}\n{apiRequestException.Message}",
                _ => exception.ToString()
            };

            _logger.LogError($"❌ Telegram API Error: {errorMessage}");
            return Task.CompletedTask;
        }
    }
}
