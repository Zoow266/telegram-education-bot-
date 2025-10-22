using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.ReplyMarkups;
using Telegram.Bot.Types.Enums;

namespace TelegramBot.Services
{
    public class MessageManagementService
    {
        private readonly ITelegramBotClient _botClient;
        private readonly ILogger<MessageManagementService> _logger;
        private readonly Dictionary<long, int> _lastBotMessageIds = new();

        public MessageManagementService(ITelegramBotClient botClient, ILogger<MessageManagementService> logger)
        {
            _botClient = botClient;
            _logger = logger;
        }

        /// <summary>
        /// Отправляет сообщение с автоматическим удалением предыдущего сообщения бота
        /// </summary>
        public async Task<Message> SendMessageWithAutoDeleteAsync(
            long chatId, 
            string text, 
            IReplyMarkup? replyMarkup = null, 
            ParseMode? parseMode = null, 
            CancellationToken cancellationToken = default)
        {
            try
            {
                // Удаляем предыдущее сообщение бота, если оно существует
                await DeleteLastBotMessageAsync(chatId, cancellationToken);

                // Отправляем новое сообщение
                var message = await _botClient.SendTextMessageAsync(
                    chatId,
                    text,
                    replyMarkup: replyMarkup,
                    parseMode: parseMode,
                    cancellationToken: cancellationToken);

                // Сохраняем ID нового сообщения
                _lastBotMessageIds[chatId] = message.MessageId;

                _logger.LogInformation($"📤 Отправлено сообщение в чат {chatId}, ID: {message.MessageId}");
                return message;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"❌ Ошибка отправки сообщения в чат {chatId}: {ex.Message}");
                throw;
            }
        }

        /// <summary>
        /// Отправляет сообщение с callback query ответом и автоматическим удалением
        /// </summary>
        public async Task<Message> SendMessageWithCallbackAsync(
            CallbackQuery callbackQuery,
            string text,
            IReplyMarkup? replyMarkup = null,
            ParseMode? parseMode = null,
            CancellationToken cancellationToken = default)
        {
            try
            {
                // Удаляем предыдущее сообщение бота
                await DeleteLastBotMessageAsync(callbackQuery.Message!.Chat.Id, cancellationToken);

                // Отправляем новое сообщение
                var message = await _botClient.SendTextMessageAsync(
                    callbackQuery.Message.Chat.Id,
                    text,
                    replyMarkup: replyMarkup,
                    parseMode: parseMode,
                    cancellationToken: cancellationToken);

                // Сохраняем ID нового сообщения
                _lastBotMessageIds[callbackQuery.Message.Chat.Id] = message.MessageId;

                _logger.LogInformation($"📤 Отправлено сообщение с callback в чат {callbackQuery.Message.Chat.Id}, ID: {message.MessageId}");
                return message;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"❌ Ошибка отправки сообщения с callback в чат {callbackQuery.Message!.Chat.Id}: {ex.Message}");
                throw;
            }
        }

        /// <summary>
        /// Удаляет последнее сообщение бота в чате
        /// </summary>
        private async Task DeleteLastBotMessageAsync(long chatId, CancellationToken cancellationToken)
        {
            try
            {
                if (_lastBotMessageIds.TryGetValue(chatId, out int lastMessageId))
                {
                    await _botClient.DeleteMessageAsync(chatId, lastMessageId, cancellationToken);
                    _logger.LogInformation($"🗑️ Удалено предыдущее сообщение бота в чате {chatId}, ID: {lastMessageId}");
                    
                    // Удаляем из словаря
                    _lastBotMessageIds.Remove(chatId);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, $"⚠️ Не удалось удалить предыдущее сообщение в чате {chatId}: {ex.Message}");
                // Не выбрасываем исключение, так как это не критично
            }
        }

        /// <summary>
        /// Очищает историю сообщений для чата
        /// </summary>
        public async Task ClearChatHistoryAsync(long chatId, CancellationToken cancellationToken = default)
        {
            try
            {
                if (_lastBotMessageIds.TryGetValue(chatId, out int lastMessageId))
                {
                    await _botClient.DeleteMessageAsync(chatId, lastMessageId, cancellationToken);
                    _lastBotMessageIds.Remove(chatId);
                    _logger.LogInformation($"🧹 Очищена история сообщений для чата {chatId}");
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, $"⚠️ Не удалось очистить историю для чата {chatId}: {ex.Message}");
            }
        }

        /// <summary>
        /// Отправляет сообщение без удаления предыдущего (для важных сообщений)
        /// </summary>
        public async Task<Message> SendPersistentMessageAsync(
            long chatId,
            string text,
            IReplyMarkup? replyMarkup = null,
            ParseMode? parseMode = null,
            CancellationToken cancellationToken = default)
        {
            try
            {
                var message = await _botClient.SendTextMessageAsync(
                    chatId,
                    text,
                    replyMarkup: replyMarkup,
                    parseMode: parseMode,
                    cancellationToken: cancellationToken);

                _logger.LogInformation($"📤 Отправлено постоянное сообщение в чат {chatId}, ID: {message.MessageId}");
                return message;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"❌ Ошибка отправки постоянного сообщения в чат {chatId}: {ex.Message}");
                throw;
            }
        }
    }
}
