using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.ReplyMarkups;
using Telegram.Bot.Types.Enums;
using TelegramBot.Data;
using TelegramBot.Models;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;

namespace TelegramBot.Services
{
    public class MessageHandlerService
    {
        private readonly ITelegramBotClient _botClient;
        private readonly ILogger<MessageHandlerService> _logger;
        private readonly ApplicationDbContext _context;
        private readonly ScheduleService _scheduleService;
        private readonly MaterialService _materialService;
        private readonly TestService _testService;
        private readonly UserService _userService;
        private readonly AdminService _adminService;
        private readonly TestGenerationService _testGenerationService;
        private readonly TestSessionService _testSessionService;
        private readonly NotificationService _notificationService;
        private readonly MessageManagementService _messageManagementService;
        private readonly ExportService _exportService;

        public MessageHandlerService(
            ITelegramBotClient botClient,
            ILogger<MessageHandlerService> logger,
            ApplicationDbContext context,
            ScheduleService scheduleService,
            MaterialService materialService,
            TestService testService,
            UserService userService,
            AdminService adminService,
            TestGenerationService testGenerationService,
            TestSessionService testSessionService,
            NotificationService notificationService,
            MessageManagementService messageManagementService,
            ExportService exportService)
        {
            _botClient = botClient;
            _logger = logger;
            _context = context;
            _scheduleService = scheduleService;
            _materialService = materialService;
            _testService = testService;
            _userService = userService;
            _adminService = adminService;
            _testGenerationService = testGenerationService;
            _testSessionService = testSessionService;
            _notificationService = notificationService;
            _messageManagementService = messageManagementService;
            _exportService = exportService;
            
            // Регистрируем поддержку дополнительных кодировок
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        }

        public async Task HandleMessageAsync(Message message, CancellationToken cancellationToken)
        {
            if (message.From == null) 
            {
                _logger.LogWarning("❌ Сообщение без информации о пользователе");
                return;
            }

            _logger.LogInformation($"📨 Получено сообщение от пользователя {message.From.Id} (@{message.From.Username}): {message.Text}");
            _logger.LogInformation($"📱 Тип сообщения: {message.Type}, Chat ID: {message.Chat.Id}");

            try
            {
            var user = await _userService.CreateOrUpdateUserAsync(message.From);
                _logger.LogInformation($"👤 Пользователь: {user.FirstName} {user.LastName} (ID: {user.Id}, Роль: {user.Role}, Telegram ID: {user.TelegramId})");
                _logger.LogInformation($"🔐 Права доступа: Admin={_userService.IsAdmin(user)}, Teacher={_userService.IsTeacher(user)}, Student={_userService.IsStudent(user)}");

            // Обработка документов (файлов)
            if (message.Document != null)
            {
                _logger.LogInformation($"📄 Получен документ: {message.Document.FileName} ({message.Document.FileSize} байт)");
                await HandleDocumentAsync(message, user, cancellationToken);
                return;
            }

            var command = message.Text?.Split(' ').FirstOrDefault()?.ToLower();
                _logger.LogInformation($"⚡ Обрабатывается команда: {command}");

                switch (command)
                {
                    case "/start":
                        _logger.LogInformation("Обработка команды /start");
                        await HandleStartCommandAsync(message, user, cancellationToken);
                        break;
                    case "/help":
                        _logger.LogInformation("Обработка команды /help");
                        await HandleHelpCommandAsync(message, user, cancellationToken);
                        break;
                    case "/changerole":
                        _logger.LogInformation("Обработка команды /changerole");
                        await HandleChangeRoleCommandAsync(message, user, cancellationToken);
                        break;
                    case "/schedule":
                        _logger.LogInformation("Обработка команды /schedule");
                        await HandleScheduleCommandAsync(message, user, cancellationToken);
                        break;
                    case "/materials":
                        _logger.LogInformation("Обработка команды /materials");
                        await HandleMaterialsCommandAsync(message, user, cancellationToken);
                        break;
                    case "/tests":
                        _logger.LogInformation("Обработка команды /tests");
                        await HandleTestsCommandAsync(message, user, cancellationToken);
                        break;
                    case "/reminders":
                        _logger.LogInformation("Обработка команды /reminders");
                        await HandleRemindersCommandAsync(message, user, cancellationToken);
                        break;
                    case "/admin":
                        _logger.LogInformation("Обработка команды /admin");
                        await HandleAdminCommandAsync(message, user, cancellationToken);
                        break;
                    case "/teacher":
                        _logger.LogInformation("Обработка команды /teacher");
                        await HandleTeacherCommandAsync(message, user, cancellationToken);
                        break;
                    default:
                        _logger.LogInformation("Обработка обычного сообщения");
                        await HandleDefaultMessageAsync(message, cancellationToken);
                        break;
                }
                _logger.LogInformation($"Команда {command} успешно обработана");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"❌ Ошибка при обработке сообщения: {ex.Message}");
            }
        }

        public async Task HandleCallbackQueryAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            if (callbackQuery.Data == null) 
            {
                _logger.LogWarning("❌ Callback без данных");
                return;
            }

            _logger.LogInformation($"🔘 Получен callback от пользователя {callbackQuery.From.Id} (@{callbackQuery.From.Username}): {callbackQuery.Data}");
            _logger.LogInformation($"💬 Callback ID: {callbackQuery.Id}, Message ID: {callbackQuery.Message?.MessageId}");

            var callbackData = callbackQuery.Data;
            _logger.LogInformation($"⚡ Обрабатывается callback: {callbackData}");

            try
            {
                // Проверяем, является ли это простым callback'ом из главного меню
                if (callbackData.EndsWith("_view") || callbackData == "admin_panel" || callbackData == "teacher_panel" || 
                    callbackData == "admin_stats" || callbackData.StartsWith("admin_") ||
                    callbackData.StartsWith("materials_subject_") || callbackData.StartsWith("material_download_") ||
                    callbackData.StartsWith("tests_answer_") || callbackData.StartsWith("test_") ||
                    callbackData == "teacher_students" || callbackData == "teacher_menu" ||
                    callbackData == "admin")
                {
                    _logger.LogInformation("🎯 Обработка простого callback");
                    await HandleDefaultCallbackAsync(callbackQuery, cancellationToken);
                }
                else
                {
                    // Обработка сложных callback'ов с подкомандами
                    var data = callbackData.Split('_');
                    var action = data[0];
                    _logger.LogInformation($"🔧 Обработка сложного callback: action={action}, data={string.Join(",", data)}");
                    
                    switch (action)
                    {
                        case "schedule":
                            _logger.LogInformation("Обработка callback schedule");
                            await HandleScheduleCallbackAsync(callbackQuery, data, cancellationToken);
                            break;
                        case "materials":
                            _logger.LogInformation("Обработка callback materials");
                            await HandleMaterialsCallbackAsync(callbackQuery, data, cancellationToken);
                            break;
                        case "tests":
                            _logger.LogInformation("Обработка callback tests");
                            await HandleTestsCallbackAsync(callbackQuery, data, cancellationToken);
                            break;
                        case "reminders":
                            _logger.LogInformation("Обработка callback reminders");
                            await HandleRemindersCallbackAsync(callbackQuery, data, cancellationToken);
                            break;
                        case "admin":
                            _logger.LogInformation("Обработка callback admin");
                            await HandleAdminCallbackAsync(callbackQuery, data, cancellationToken);
                            break;
                        case "teacher":
                            _logger.LogInformation("Обработка callback teacher");
                            await HandleTeacherCallbackAsync(callbackQuery, data, cancellationToken);
                            break;
                        case "test":
                            _logger.LogInformation("Обработка callback test");
                            await HandleTestManagementCallbackAsync(callbackQuery, data, cancellationToken);
                            break;
                        default:
                            _logger.LogInformation("Обработка callback по умолчанию");
                            await HandleDefaultCallbackAsync(callbackQuery, cancellationToken);
                            break;
                    }
                }
                _logger.LogInformation($"Callback {callbackData} успешно обработан");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Ошибка при обработке callback {callbackData} от пользователя {callbackQuery.From.Id}");
            }

            await _botClient.AnswerCallbackQueryAsync(callbackQuery.Id, cancellationToken: cancellationToken);
        }

        // Удален метод GetOrCreateUserAsync - теперь используется UserService

        private async Task HandleStartCommandAsync(Message message, Models.User user, CancellationToken cancellationToken)
        {
            _logger.LogInformation($"Обработка команды /start для пользователя {user.FirstName} (Роль: {user.Role})");

            var roleText = user.Role switch
            {
                "Admin" => "👑 Администратор",
                "Teacher" => "👨‍🏫 Преподаватель", 
                "Student" => "🎓 Студент",
                _ => "👤 Пользователь"
            };

            var welcomeText = $"🎉 Добро пожаловать, {user.FirstName}! 👋\n\n" +
                             $"🎭 Ваша роль: {roleText}\n\n" +
                             "🚀 Я ваш помощник в образовательном процессе!\n\n" +
                             "✨ Доступные команды:\n" +
                             "📅 /schedule - просмотр и управление занятиями\n" +
                             "📚 /materials - учебные материалы и файлы\n" +
                             "📝 /tests - создание и прохождение тестов\n" +
                             "⏰ /reminders - уведомления о важных событиях\n" +
                             "❓ /help - инструкции и поддержка\n\n" +
                             "🎯 Выберите нужную функцию:";

            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("📅 Расписание занятий", "schedule_view"),
                    InlineKeyboardButton.WithCallbackData("📚 Учебные материалы", "materials_view")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("📝 Тесты и экзамены", "tests_view"),
                    InlineKeyboardButton.WithCallbackData("⏰ Напоминания", "reminders_view")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("📊 Академический прогресс", "student_progress")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("❓ Помощь", "help_view"),
                    InlineKeyboardButton.WithCallbackData("ℹ️ О системе", "about_view")
                }
            });

            // Добавляем админские кнопки для администраторов
            if (_userService.IsAdmin(user))
            {
                keyboard = new InlineKeyboardMarkup(new[]
                {
                    new[]
                    {
                        InlineKeyboardButton.WithCallbackData("📅 Расписание занятий", "schedule_view"),
                        InlineKeyboardButton.WithCallbackData("📚 Учебные материалы", "materials_view")
                    },
                    new[]
                    {
                        InlineKeyboardButton.WithCallbackData("📝 Тесты и экзамены", "tests_view"),
                        InlineKeyboardButton.WithCallbackData("⏰ Напоминания", "reminders_view")
                    },
                    new[]
                    {
                        InlineKeyboardButton.WithCallbackData("👑 Админ-панель", "admin_panel"),
                        InlineKeyboardButton.WithCallbackData("📊 Статистика", "admin_stats")
                    }
                });
            }
            // Добавляем преподавательские кнопки
            else if (_userService.IsTeacher(user))
            {
                keyboard = new InlineKeyboardMarkup(new[]
                {
                    new[]
                    {
                        InlineKeyboardButton.WithCallbackData("📅 Расписание занятий", "schedule_view"),
                        InlineKeyboardButton.WithCallbackData("📚 Учебные материалы", "materials_view")
                    },
                    new[]
                    {
                        InlineKeyboardButton.WithCallbackData("📝 Тесты и экзамены", "tests_view"),
                        InlineKeyboardButton.WithCallbackData("⏰ Напоминания", "reminders_view")
                    },
                    new[]
                    {
                        InlineKeyboardButton.WithCallbackData("👨‍🏫 Панель преподавателя", "teacher_panel")
                    }
                });
            }

            await _messageManagementService.SendMessageWithAutoDeleteAsync(
                message.Chat.Id,
                welcomeText,
                replyMarkup: keyboard,
                cancellationToken: cancellationToken);
        }

        private async Task HandleHelpCommandAsync(Message message, Models.User user, CancellationToken cancellationToken)
        {
            var helpText = "🤖 **Доступные команды:**\n\n" +
                          "📅 `/schedule` - Просмотр расписания занятий\n" +
                          "📚 `/materials` - Загрузка и просмотр материалов\n" +
                          "📝 `/tests` - Прохождение тестов\n" +
                          "⏰ `/reminders` - Управление напоминаниями\n" +
                          "❓ `/help` - Эта справка\n\n";

            if (_userService.IsAdmin(user))
            {
                helpText += "👑 **Админские команды:**\n" +
                           "👑 `/admin` - Админ-панель\n" +
                           "📊 Статистика и управление\n\n";
            }

            if (_userService.IsTeacher(user))
            {
                helpText += "👨‍🏫 **Преподавательские команды:**\n" +
                           "👨‍🏫 `/teacher` - Панель преподавателя\n" +
                           "📝 Создание материалов\n\n";
            }

            helpText += "Для начала работы используйте /start";

            await _botClient.SendTextMessageAsync(
                message.Chat.Id,
                helpText,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task HandleScheduleCommandAsync(Message message, CancellationToken cancellationToken)
        {
            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("📅 Сегодня", "schedule_today"),
                    InlineKeyboardButton.WithCallbackData("📆 Неделя", "schedule_week")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("📚 По предметам", "schedule_subjects"),
                    InlineKeyboardButton.WithCallbackData("➕ Добавить", "schedule_add")
                }
            });

            await _botClient.SendTextMessageAsync(
                message.Chat.Id,
                "📅 **Управление расписанием**\n\nВыберите действие:",
                replyMarkup: keyboard,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task HandleMaterialsCommandAsync(Message message, CancellationToken cancellationToken)
        {
            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("📚 Все материалы", "materials_all"),
                    InlineKeyboardButton.WithCallbackData("📂 По предметам", "materials_subjects")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("📤 Загрузить", "materials_upload"),
                    InlineKeyboardButton.WithCallbackData("🔍 Поиск", "materials_search")
                }
            });

            await _botClient.SendTextMessageAsync(
                message.Chat.Id,
                "📚 **Управление материалами**\n\nВыберите действие:",
                replyMarkup: keyboard,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }


        private async Task HandleRemindersCommandAsync(Message message, CancellationToken cancellationToken)
        {
            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("⏰ Мои напоминания", "reminders_my"),
                    InlineKeyboardButton.WithCallbackData("➕ Добавить", "reminders_add")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🏠 Главное меню", "main_menu")
                }
            });

            await _messageManagementService.SendMessageWithAutoDeleteAsync(
                message.Chat.Id,
                "⏰ **Управление напоминаниями**\n\nВыберите действие:",
                replyMarkup: keyboard,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task HandleDefaultMessageAsync(Message message, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(message.From!.Id);
            if (user == null) return;

            var (state, data) = await _userService.GetUserStateAsync(message.From.Id);
            _logger.LogInformation($"Состояние пользователя {message.From.Id}: {state}, данные: {data}");
            
            if (!string.IsNullOrEmpty(state))
            {
                switch (state)
                {
                    case "adding_schedule":
                        await HandleScheduleDataAsync(message, user, cancellationToken);
                        break;
                    case "adding_reminder":
                        await HandleReminderDataAsync(message, user, cancellationToken);
                        break;
                    case "creating_reminder":
                        await HandleReminderDataAsync(message, user, cancellationToken);
                        break;
                    case "creating_test":
                        await HandleTestDataAsync(message, user, cancellationToken);
                        break;
                    case "adding_question":
                        await HandleQuestionDataAsync(message, user, cancellationToken);
                        break;
                    case "editing_test":
                        await HandleEditTestDataAsync(message, user, cancellationToken);
                        break;
                    case "editing_schedule_title":
                        await HandleEditScheduleTitleAsync(message, user, cancellationToken);
                        break;
                    case "editing_schedule_description":
                        await HandleEditScheduleDescriptionAsync(message, user, cancellationToken);
                        break;
                    case "editing_schedule_time":
                        await HandleEditScheduleTimeAsync(message, user, cancellationToken);
                        break;
                    case "editing_schedule_location":
                        await HandleEditScheduleLocationAsync(message, user, cancellationToken);
                        break;
                    case "editing_schedule_subject":
                        await HandleEditScheduleSubjectAsync(message, user, cancellationToken);
                        break;
                    case "searching_tests":
                        await HandleTestSearchAsync(message, user, cancellationToken);
                        break;
                    case "searching_materials":
                        await HandleMaterialSearchAsync(message, user, cancellationToken);
                        break;
                    case "uploading_material":
                        await HandleMaterialUploadAsync(message, user, cancellationToken);
                        break;
                    case "searching_users":
                        await HandleUserSearchAsync(message, cancellationToken);
                        break;
                    default:
                        // Обработка состояний изменения расписания
                        if (state.StartsWith("modifying_schedule_"))
                        {
                            var scheduleId = int.Parse(state.Replace("modifying_schedule_", ""));
                            await HandleModifyScheduleUpdateAsync(message, scheduleId, cancellationToken);
                        }
                        else
                        {
                            await _botClient.SendTextMessageAsync(
                                message.Chat.Id,
                                "Не понимаю эту команду. Используйте /help для получения списка доступных команд.",
                                cancellationToken: cancellationToken);
                        }
                        break;
                }
            }
            else
            {
                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    "Не понимаю эту команду. Используйте /help для получения списка доступных команд.",
                    cancellationToken: cancellationToken);
            }
        }

        private async Task HandleScheduleCallbackAsync(CallbackQuery callbackQuery, string[] data, CancellationToken cancellationToken)
        {
            if (data.Length < 2)
            {
                _logger.LogWarning($"Недостаточно данных в callback: {string.Join(",", data)}");
                await SendMessageAsync(callbackQuery, "❌ Ошибка обработки команды. Попробуйте еще раз.", cancellationToken: cancellationToken);
                return;
            }
            
            var action = data[1];
            
            switch (action)
            {
                case "today":
                    await ShowTodayScheduleAsync(callbackQuery, cancellationToken);
                    break;
                case "week":
                    await ShowWeekScheduleAsync(callbackQuery, cancellationToken);
                    break;
                case "subjects":
                    await ShowScheduleSubjectsAsync(callbackQuery, cancellationToken);
                    break;
                case "subject":
                    if (data.Length > 2)
                    {
                        var subject = string.Join("_", data.Skip(2));
                        await ShowScheduleBySubjectAsync(callbackQuery, subject, cancellationToken);
                    }
                    break;
                case "add":
                    await ShowAddScheduleFormAsync(callbackQuery, cancellationToken);
                    break;
                case "edit":
                    if (data.Length > 2 && data[2] == "list")
                    {
                        _logger.LogInformation("📝 Обработка кнопки 'Редактировать' - показ списка занятий");
                        await ShowScheduleEditListAsync(callbackQuery, cancellationToken);
                    }
                    else if (data.Length > 2 && data[2] == "item" && data.Length > 3 && int.TryParse(data[3], out int editScheduleId))
                    {
                        _logger.LogInformation($"📝 Обработка кнопки 'Редактировать занятие {editScheduleId}'");
                        await ShowScheduleEditFormAsync(callbackQuery, editScheduleId, cancellationToken);
                    }
                    else if (data.Length > 2 && data[2] == "title" && data.Length > 3 && int.TryParse(data[3], out int titleId))
                    {
                        _logger.LogInformation($"📝 Обработка кнопки 'Изменить название' для занятия {titleId}");
                        await StartEditScheduleTitleAsync(callbackQuery, titleId, cancellationToken);
                    }
                    else if (data.Length > 2 && data[2] == "desc" && data.Length > 3 && int.TryParse(data[3], out int descId))
                    {
                        _logger.LogInformation($"📝 Обработка кнопки 'Изменить описание' для занятия {descId}");
                        await StartEditScheduleDescriptionAsync(callbackQuery, descId, cancellationToken);
                    }
                    else if (data.Length > 2 && data[2] == "time" && data.Length > 3 && int.TryParse(data[3], out int timeId))
                    {
                        _logger.LogInformation($"📝 Обработка кнопки 'Изменить время' для занятия {timeId}");
                        await StartEditScheduleTimeAsync(callbackQuery, timeId, cancellationToken);
                    }
                    else if (data.Length > 2 && data[2] == "location" && data.Length > 3 && int.TryParse(data[3], out int locationId))
                    {
                        _logger.LogInformation($"📝 Обработка кнопки 'Изменить место' для занятия {locationId}");
                        await StartEditScheduleLocationAsync(callbackQuery, locationId, cancellationToken);
                    }
                    else if (data.Length > 2 && data[2] == "subject" && data.Length > 3 && int.TryParse(data[3], out int subjectId))
                    {
                        _logger.LogInformation($"📝 Обработка кнопки 'Изменить предмет' для занятия {subjectId}");
                        await StartEditScheduleSubjectAsync(callbackQuery, subjectId, cancellationToken);
                    }
                    else
                    {
                        await ShowScheduleEditMenuAsync(callbackQuery, cancellationToken);
                    }
                    break;
                case "bulk_operations":
                    await ShowBulkOperationsMenuAsync(callbackQuery, cancellationToken);
                    break;
                case "bulk_select":
                    await ShowBulkSelectSchedulesAsync(callbackQuery, cancellationToken);
                    break;
                case "bulk_copy":
                    await ShowBulkCopyFormAsync(callbackQuery, cancellationToken);
                    break;
                case "export":
                    await ShowExportMenuAsync(callbackQuery, cancellationToken);
                    break;
                case "import":
                    await ShowImportMenuAsync(callbackQuery, cancellationToken);
                    break;
                case "my":
                    await ShowMySchedulesAsync(callbackQuery, cancellationToken);
                    break;
                case "delete":
                    if (data.Length > 2 && int.TryParse(data[2], out int deleteScheduleId))
                    {
                        _logger.LogInformation($"🗑️ Обработка кнопки 'Удалить' для занятия {deleteScheduleId}");
                        await DeleteScheduleAsync(callbackQuery, deleteScheduleId, cancellationToken);
                    }
                    break;
                case "edit_title":
                    if (data.Length > 2 && int.TryParse(data[2], out int titleScheduleId))
                    {
                        await StartEditScheduleTitleAsync(callbackQuery, titleScheduleId, cancellationToken);
                    }
                    break;
                case "edit_desc":
                    if (data.Length > 2 && int.TryParse(data[2], out int descScheduleId))
                    {
                        await StartEditScheduleDescriptionAsync(callbackQuery, descScheduleId, cancellationToken);
                    }
                    break;
                case "edit_time":
                    if (data.Length > 2 && int.TryParse(data[2], out int timeScheduleId))
                    {
                        await StartEditScheduleTimeAsync(callbackQuery, timeScheduleId, cancellationToken);
                    }
                    break;
                case "edit_location":
                    if (data.Length > 2 && int.TryParse(data[2], out int locationScheduleId))
                    {
                        await StartEditScheduleLocationAsync(callbackQuery, locationScheduleId, cancellationToken);
                    }
                    break;
                case "edit_subject":
                    if (data.Length > 2 && int.TryParse(data[2], out int subjectScheduleId))
                    {
                        await StartEditScheduleSubjectAsync(callbackQuery, subjectScheduleId, cancellationToken);
                    }
                    break;
            }
        }

        private async Task HandleMaterialsCallbackAsync(CallbackQuery callbackQuery, string[] data, CancellationToken cancellationToken)
        {
            var action = data[1];
            _logger.LogInformation($"📚 Обработка callback материалов: action={action}, data={string.Join(",", data)}");
            
            switch (action)
            {
                case "all":
                    _logger.LogInformation("📚 Отображение всех материалов");
                    await ShowAllMaterialsAsync(callbackQuery, cancellationToken);
                    break;
                case "subjects":
                    _logger.LogInformation("📂 Отображение предметов материалов");
                    await ShowMaterialSubjectsAsync(callbackQuery, cancellationToken);
                    break;
                case "upload":
                    await ShowUploadMaterialFormAsync(callbackQuery, cancellationToken);
                    break;
                case "search":
                    await ShowSearchMaterialFormAsync(callbackQuery, cancellationToken);
                    break;
                case "my":
                    await ShowMyMaterialsAsync(callbackQuery, cancellationToken);
                    break;
                case "subject":
                    if (data.Length > 2)
                    {
                        var subject = string.Join(" ", data.Skip(2));
                        await ShowMaterialsBySubjectAsync(callbackQuery, subject, cancellationToken);
                    }
                    break;
            }
        }

        private async Task HandleTestsCallbackAsync(CallbackQuery callbackQuery, string[] data, CancellationToken cancellationToken)
        {
            var action = data[1];
            
            switch (action)
            {
                case "all":
                    await ShowAllTestsAsync(callbackQuery, cancellationToken);
                    break;
                case "subjects":
                    await ShowTestSubjectsAsync(callbackQuery, cancellationToken);
                    break;
                case "create":
                    var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
                    if (user == null || _userService.IsStudent(user))
                    {
                        await _botClient.SendTextMessageAsync(
                            callbackQuery.Message!.Chat.Id,
                            "❌ У вас нет прав для создания тестов.",
                            cancellationToken: cancellationToken);
                        return;
                    }
                    await ShowCreateTestFormAsync(callbackQuery, cancellationToken);
                    break;
                case "results":
                    await ShowUserTestResultsAsync(callbackQuery, cancellationToken);
                    break;
                case "subject":
                    if (data.Length > 2)
                    {
                        var subject = string.Join("_", data.Skip(2));
                        await ShowTestsBySubjectAsync(callbackQuery, subject, cancellationToken);
                    }
                    break;
                case "start":
                    if (data.Length > 2 && int.TryParse(data[2], out int testId))
                    {
                        await StartTestAsync(callbackQuery, testId, cancellationToken);
                    }
                    break;
                case "answer":
                    if (data.Length > 3 && int.TryParse(data[2], out int questionId))
                    {
                        // Обработка для True/False вопросов
                        if (data[3] == "true" || data[3] == "false")
                        {
                            await ProcessTestAnswerAsync(callbackQuery, questionId, data[3], cancellationToken);
                        }
                        // Обработка для множественного выбора
                        else if (int.TryParse(data[3], out int answerId))
                        {
                            await ProcessTestAnswerAsync(callbackQuery, questionId, answerId, cancellationToken);
                        }
                    }
                    break;
                case "manage":
                    await ShowTestManagementAsync(callbackQuery, cancellationToken);
                    break;
                case "stats":
                    await ShowUserTestStatsAsync(callbackQuery, cancellationToken);
                    break;
            }
        }

        private async Task HandleTestManagementCallbackAsync(CallbackQuery callbackQuery, string[] data, CancellationToken cancellationToken)
        {
            if (data.Length < 2)
            {
                await SendMessageAsync(callbackQuery, "❌ Неверный формат команды.", cancellationToken: cancellationToken);
                return;
            }

            var action = data[1];
            
            switch (action)
            {
                case "manage":
                    if (data.Length > 2 && int.TryParse(data[2], out int testId))
                    {
                        await ShowTestDetailsAsync(callbackQuery, testId, cancellationToken);
                    }
                    break;
                case "add_question":
                    if (data.Length > 2 && int.TryParse(data[2], out int testIdForQuestion))
                    {
                        await ShowAddQuestionFormAsync(callbackQuery, testIdForQuestion, cancellationToken);
                    }
                    break;
                case "edit":
                    if (data.Length > 2 && int.TryParse(data[2], out int testIdForEdit))
                    {
                        await ShowEditTestFormAsync(callbackQuery, testIdForEdit, cancellationToken);
                    }
                    break;
                case "delete":
                    if (data.Length > 2 && int.TryParse(data[2], out int testIdForDelete))
                    {
                        await DeleteTestAsync(callbackQuery, testIdForDelete, cancellationToken);
                    }
                    break;
                case "back":
                    await ShowTestManagementAsync(callbackQuery, cancellationToken);
                    break;
                case "confirm":
                    if (data.Length > 3 && data[2] == "delete" && int.TryParse(data[3], out int testIdToDelete))
                    {
                        await ConfirmDeleteTestAsync(callbackQuery, testIdToDelete, cancellationToken);
                    }
                    break;
                case "stats":
                    if (data.Length > 2 && int.TryParse(data[2], out int testIdForStats))
                    {
                        await ShowTestStatsAsync(callbackQuery, testIdForStats, cancellationToken);
                    }
                    break;
                case "search":
                    await ShowTestSearchFormAsync(callbackQuery, cancellationToken);
                    break;
                case "filter_subjects":
                    await ShowTestSubjectsFilterAsync(callbackQuery, cancellationToken);
                    break;
                case "stats_all":
                    await ShowAllTestsStatsAsync(callbackQuery, cancellationToken);
                    break;
                case "manage_all":
                    await ShowAllTestsManagementAsync(callbackQuery, cancellationToken);
                    break;
            }
        }

        // Schedule methods
        private async Task ShowTodayScheduleAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var schedules = await _scheduleService.GetTodayScheduleAsync();
            
            if (!schedules.Any())
            {
                await SendMessageAsync(callbackQuery, "📅 На сегодня занятий не запланировано.", cancellationToken: cancellationToken);
                return;
            }

            var scheduleText = "📅 **Расписание на сегодня:**\n\n";
            foreach (var schedule in schedules)
            {
                scheduleText += $"🕐 {schedule.StartTime:HH:mm} - {schedule.EndTime:HH:mm}\n" +
                              $"📖 {schedule.Title}\n";
                if (!string.IsNullOrEmpty(schedule.Subject))
                    scheduleText += $"📚 {schedule.Subject}\n";
                if (!string.IsNullOrEmpty(schedule.Location))
                    scheduleText += $"📍 {schedule.Location}\n";
                scheduleText += "\n";
            }

            await SendMessageAsync(callbackQuery, scheduleText, parseMode: ParseMode.Markdown, cancellationToken: cancellationToken);
        }

        private async Task ShowWeekScheduleAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var schedules = await _scheduleService.GetWeekScheduleAsync();
            
            if (!schedules.Any())
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "📅 На эту неделю занятий не запланировано.",
                    cancellationToken: cancellationToken);
                return;
            }

            var scheduleText = "📆 **Расписание на неделю:**\n\n";
            var groupedSchedules = schedules.GroupBy(s => s.StartTime.Date);
            
            foreach (var dayGroup in groupedSchedules)
            {
                scheduleText += $"📅 **{dayGroup.Key:dddd, dd.MM.yyyy}**\n";
                foreach (var schedule in dayGroup)
                {
                    scheduleText += $"🕐 {schedule.StartTime:HH:mm} - {schedule.EndTime:HH:mm}\n" +
                                  $"📖 {schedule.Title}\n";
                    if (!string.IsNullOrEmpty(schedule.Subject))
                        scheduleText += $"📚 {schedule.Subject}\n";
                    if (!string.IsNullOrEmpty(schedule.Location))
                        scheduleText += $"📍 {schedule.Location}\n";
                    scheduleText += "\n";
                }
            }

            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                scheduleText,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task ShowScheduleSubjectsAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var subjects = await _scheduleService.GetSubjectsAsync();
            
            if (!subjects.Any())
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "📚 Предметы не найдены.",
                    cancellationToken: cancellationToken);
                return;
            }

            var keyboard = new InlineKeyboardMarkup(
                subjects.Select(s => new[] { InlineKeyboardButton.WithCallbackData($"📚 {s}", $"schedule_subject_{s}") })
            );

            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                "📚 **Выберите предмет:**",
                replyMarkup: keyboard,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task ShowScheduleBySubjectAsync(CallbackQuery callbackQuery, string subject, CancellationToken cancellationToken)
        {
            _logger.LogInformation($"Показ расписания по предмету: {subject}");
            
            var schedules = await _scheduleService.GetSchedulesBySubjectAsync(subject);
            
            if (!schedules.Any())
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    $"📅 По предмету '{subject}' занятий не найдено.",
                    cancellationToken: cancellationToken);
                return;
            }

            var scheduleText = $"📅 **Расписание по предмету '{subject}':**\n\n";
            
            foreach (var schedule in schedules)
            {
                scheduleText += $"📖 **{schedule.Title}**\n";
                if (!string.IsNullOrEmpty(schedule.Description))
                {
                    scheduleText += $"📝 {schedule.Description}\n";
                }
                scheduleText += $"🕐 {schedule.StartTime:dd.MM.yyyy HH:mm} - {schedule.EndTime:HH:mm}\n";
                if (!string.IsNullOrEmpty(schedule.Location))
                {
                    scheduleText += $"📍 {schedule.Location}\n";
                }
                scheduleText += "\n";
            }

            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[] { InlineKeyboardButton.WithCallbackData("🔙 Назад к расписанию", "schedule_view") }
            });

            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                scheduleText,
                replyMarkup: keyboard,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task ShowAddScheduleFormAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            await _userService.SetUserStateAsync(callbackQuery.From.Id, "adding_schedule");
            
            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                "➕ **Добавление занятия**\n\n" +
                "Отправьте данные в формате:\n" +
                "`Название занятия\n" +
                "Описание (опционально)\n" +
                "Дата и время начала (dd.MM.yyyy HH:mm)\n" +
                "Дата и время окончания (dd.MM.yyyy HH:mm)\n" +
                "Предмет (опционально)\n" +
                "Место (опционально)`",
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task HandleScheduleDataAsync(Message message, Models.User user, CancellationToken cancellationToken)
        {
            try
            {
                var lines = message.Text!.Split('\n', StringSplitOptions.RemoveEmptyEntries);
                
                if (lines.Length < 1)
                {
                    await _botClient.SendTextMessageAsync(
                        message.Chat.Id,
                        "❌ Неверный формат данных. Пожалуйста, отправьте данные в правильном формате.",
                        cancellationToken: cancellationToken);
                    return;
                }

                var title = lines[0].Trim();
                var description = lines.Length > 1 ? lines[1].Trim() : null;
                var startTimeStr = lines.Length > 2 ? lines[2].Trim() : null;
                var endTimeStr = lines.Length > 3 ? lines[3].Trim() : null;
                var subject = lines.Length > 4 ? lines[4].Trim() : null;
                var location = lines.Length > 5 ? lines[5].Trim() : null;

                if (string.IsNullOrEmpty(startTimeStr) || string.IsNullOrEmpty(endTimeStr))
                {
                    await _botClient.SendTextMessageAsync(
                        message.Chat.Id,
                        "❌ Обязательно укажите время начала и окончания занятия.",
                        cancellationToken: cancellationToken);
                    return;
                }

                // Парсинг дат
                if (!DateTime.TryParseExact(startTimeStr, "dd.MM.yyyy HH:mm", null, System.Globalization.DateTimeStyles.None, out var startTime))
                {
                    await _botClient.SendTextMessageAsync(
                        message.Chat.Id,
                        "❌ Неверный формат даты начала. Используйте формат: dd.MM.yyyy HH:mm",
                        cancellationToken: cancellationToken);
                    return;
                }

                if (!DateTime.TryParseExact(endTimeStr, "dd.MM.yyyy HH:mm", null, System.Globalization.DateTimeStyles.None, out var endTime))
                {
                    await _botClient.SendTextMessageAsync(
                        message.Chat.Id,
                        "❌ Неверный формат даты окончания. Используйте формат: dd.MM.yyyy HH:mm",
                        cancellationToken: cancellationToken);
                    return;
                }

                if (endTime <= startTime)
                {
                    await _botClient.SendTextMessageAsync(
                        message.Chat.Id,
                        "❌ Время окончания должно быть позже времени начала.",
                        cancellationToken: cancellationToken);
                    return;
                }

                // Создание занятия
                var schedule = new Schedule
                {
                    Title = title,
                    Description = description,
                    StartTime = startTime,
                    EndTime = endTime,
                    Subject = subject,
                    Location = location,
                    TeacherId = user.Id
                };

                var createdSchedule = await _scheduleService.CreateScheduleAsync(schedule);
                
                if (createdSchedule != null)
                {
                    await _userService.ClearUserStateAsync(user.TelegramId);
                    
                    var successMessage = "✅ **Занятие успешно создано!**\n\n" +
                                       $"📖 **{createdSchedule.Title}**\n";
                    
                    if (!string.IsNullOrEmpty(createdSchedule.Description))
                        successMessage += $"📝 {createdSchedule.Description}\n";
                    
                    successMessage += $"🕐 {createdSchedule.StartTime:dd.MM.yyyy HH:mm} - {createdSchedule.EndTime:HH:mm}\n";
                    
                    if (!string.IsNullOrEmpty(createdSchedule.Subject))
                        successMessage += $"📚 {createdSchedule.Subject}\n";
                    
                    if (!string.IsNullOrEmpty(createdSchedule.Location))
                        successMessage += $"📍 {createdSchedule.Location}\n";

                    await _botClient.SendTextMessageAsync(
                        message.Chat.Id,
                        successMessage,
                        parseMode: ParseMode.Markdown,
                        cancellationToken: cancellationToken);
                }
                else
                {
                    await _botClient.SendTextMessageAsync(
                        message.Chat.Id,
                        "❌ Ошибка при создании занятия. Попробуйте еще раз.",
                        cancellationToken: cancellationToken);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ошибка при обработке данных занятия");
                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    "❌ Произошла ошибка при создании занятия. Попробуйте еще раз.",
                    cancellationToken: cancellationToken);
            }
        }

        private async Task HandleReminderDataAsync(Message message, Models.User user, CancellationToken cancellationToken)
        {
            try
            {
                var lines = message.Text?.Split('\n', StringSplitOptions.RemoveEmptyEntries);
                if (lines == null || lines.Length < 3)
                {
                    await _botClient.SendTextMessageAsync(
                        message.Chat.Id,
                        "❌ Неверный формат данных. Попробуйте еще раз.",
                        cancellationToken: cancellationToken);
                    return;
                }

                var title = lines[0].Trim();
                var description = lines.Length > 1 ? lines[1].Trim() : "";
                var dateTimeStr = lines.Length > 2 ? lines[2].Trim() : "";
                var type = lines.Length > 3 ? lines[3].Trim() : "Custom";

                // Парсим дату и время в локальном времени
                if (!DateTime.TryParseExact(dateTimeStr, "dd.MM.yyyy HH:mm", null, System.Globalization.DateTimeStyles.None, out DateTime localReminderTime))
                {
                    await _botClient.SendTextMessageAsync(
                        message.Chat.Id,
                        "❌ Неверный формат даты и времени. Используйте формат: dd.MM.yyyy HH:mm",
                        cancellationToken: cancellationToken);
                    return;
                }

                // Конвертируем в UTC (предполагаем, что пользователь в UTC+3)
                var timeZone = TimeZoneInfo.FindSystemTimeZoneById("Russian Standard Time"); // UTC+3
                var reminderTime = TimeZoneInfo.ConvertTimeToUtc(localReminderTime, timeZone);
                
                _logger.LogInformation($"🕐 Локальное время: {localReminderTime:yyyy-MM-dd HH:mm:ss}, UTC время: {reminderTime:yyyy-MM-dd HH:mm:ss}");

                // Проверяем, что время в будущем
                if (reminderTime <= DateTime.UtcNow)
                {
                    await _botClient.SendTextMessageAsync(
                        message.Chat.Id,
                        "❌ Время напоминания должно быть в будущем.",
                        cancellationToken: cancellationToken);
                    return;
                }

                // Создаем напоминание
                await _notificationService.CreateReminderAsync(
                    user.TelegramId,
                    title,
                    description,
                    reminderTime,
                    type);

                await _userService.ClearUserStateAsync(user.TelegramId);

                // Конвертируем обратно в локальное время для отображения
                var displayTime = TimeZoneInfo.ConvertTimeFromUtc(reminderTime, timeZone);
                
                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    $"✅ **Напоминание успешно создано!**\n\n" +
                    $"📝 **{title}**\n" +
                    $"📅 **{displayTime:dd.MM.yyyy HH:mm}**\n" +
                    $"🏷️ **Тип:** {type}",
                    parseMode: ParseMode.Markdown,
                    cancellationToken: cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"❌ Ошибка при создании напоминания: {ex.Message}");
                await _userService.ClearUserStateAsync(user.TelegramId);
                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    "❌ Ошибка при создании напоминания. Попробуйте позже.",
                    cancellationToken: cancellationToken);
            }
        }


        private async Task HandleTestDataAsync(Message message, Models.User user, CancellationToken cancellationToken)
        {
            _logger.LogInformation($"Обработка данных теста от пользователя {user.TelegramId}: {message.Text}");
            try
            {
                var lines = message.Text!.Split('\n', StringSplitOptions.RemoveEmptyEntries);
                
                if (lines.Length < 1)
                {
                    await _botClient.SendTextMessageAsync(
                        message.Chat.Id,
                        "❌ Неверный формат данных. Пожалуйста, отправьте данные в правильном формате.",
                        cancellationToken: cancellationToken);
                    return;
                }

                var title = lines[0].Trim();
                var description = lines.Length > 1 ? lines[1].Trim() : null;
                var subject = lines.Length > 2 ? lines[2].Trim() : null;
                var questionCount = 10; // По умолчанию
                var timeLimit = (int?)null; // По умолчанию без ограничения времени
                var passingScore = 70; // По умолчанию

                // Парсинг дополнительных параметров
                if (lines.Length > 3 && int.TryParse(lines[3].Trim(), out var qCount))
                {
                    questionCount = qCount;
                }

                if (lines.Length > 4 && int.TryParse(lines[4].Trim(), out var time))
                {
                    timeLimit = time;
                }

                if (lines.Length > 5 && int.TryParse(lines[5].Trim(), out var score))
                {
                    passingScore = score;
                }

                // Создание теста
                var test = new Test
                {
                    Title = title,
                    Description = description,
                    Subject = subject,
                    CreatedBy = user.Id,
                    QuestionCount = questionCount,
                    TimeLimitMinutes = timeLimit,
                    PassingScore = passingScore,
                    QuestionTypes = "MultipleChoice,TrueFalse"
                };

                var createdTest = await _testService.CreateTestAsync(test);
                
                if (createdTest != null)
                {
                    await _userService.ClearUserStateAsync(user.TelegramId);
                    
                    var successMessage = "✅ **Тест успешно создан!**\n\n" +
                                       $"📝 **{createdTest.Title}**\n";
                    
                    if (!string.IsNullOrEmpty(createdTest.Description))
                        successMessage += $"📄 {createdTest.Description}\n";
                    
                    if (!string.IsNullOrEmpty(createdTest.Subject))
                        successMessage += $"📚 {createdTest.Subject}\n";
                    
                    successMessage += $"❓ Вопросов: {createdTest.QuestionCount}\n";
                    
                    if (createdTest.TimeLimitMinutes.HasValue)
                        successMessage += $"⏰ Время: {createdTest.TimeLimitMinutes} мин\n";
                    
                    successMessage += $"🎯 Проходной балл: {createdTest.PassingScore}%\n\n";
                    successMessage += "⚠️ **Внимание:** Тест создан без вопросов. Добавьте вопросы через панель управления.";

                    await _botClient.SendTextMessageAsync(
                        message.Chat.Id,
                        successMessage,
                        parseMode: ParseMode.Markdown,
                        cancellationToken: cancellationToken);
                }
                else
                {
                    await _botClient.SendTextMessageAsync(
                        message.Chat.Id,
                        "❌ Ошибка при создании теста. Попробуйте еще раз.",
                        cancellationToken: cancellationToken);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ошибка при обработке данных теста");
                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    "❌ Произошла ошибка при создании теста. Попробуйте еще раз.",
                    cancellationToken: cancellationToken);
            }
        }

        // Materials methods
        private async Task ShowAllMaterialsAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var materials = await _materialService.GetMaterialsAsync(10);
            
            if (!materials.Any())
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "📚 Материалы пока не загружены.",
                    cancellationToken: cancellationToken);
                return;
            }

            var materialsText = "📚 **Доступные материалы:**\n\n";
            foreach (var material in materials)
            {
                materialsText += $"📄 **{material.Title}**\n";
                if (!string.IsNullOrEmpty(material.Description))
                    materialsText += $"📝 {material.Description}\n";
                if (!string.IsNullOrEmpty(material.Subject))
                    materialsText += $"📚 {material.Subject}\n";
                materialsText += $"📅 {material.CreatedAt:dd.MM.yyyy}\n\n";
            }

            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                materialsText,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task ShowMaterialSubjectsAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            _logger.LogInformation("📂 Начало отображения предметов материалов");
            
            try
        {
            var subjects = await _materialService.GetSubjectsAsync();
                _logger.LogInformation($"📊 Найдено предметов: {subjects.Count}");
                
                if (subjects.Any())
                {
                    _logger.LogInformation($"📚 Предметы: {string.Join(", ", subjects)}");
                }
            
            if (!subjects.Any())
            {
                var backKeyboard = new InlineKeyboardMarkup(new[]
                {
                    new[]
                    {
                        InlineKeyboardButton.WithCallbackData("🔙 Назад", "materials_view")
                    }
                });

                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "📚 Предметы не найдены.",
                    replyMarkup: backKeyboard,
                    cancellationToken: cancellationToken);
                return;
            }

            var keyboardButtons = new List<InlineKeyboardButton[]>();
            
            // Добавляем кнопки предметов
            foreach (var subject in subjects)
            {
                keyboardButtons.Add(new[]
                {
                    InlineKeyboardButton.WithCallbackData($"📚 {subject}", $"materials_subject_{subject}")
                });
            }

            // Добавляем кнопку возврата
            keyboardButtons.Add(new[]
            {
                InlineKeyboardButton.WithCallbackData("🔙 Назад", "materials_view")
            });

                var keyboard = new InlineKeyboardMarkup(keyboardButtons);

            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                "📚 **Выберите предмет:**",
                replyMarkup: keyboard,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
                
                _logger.LogInformation("✅ Список предметов успешно отправлен");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"❌ Ошибка при отображении предметов: {ex.Message}");
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ Ошибка при загрузке предметов. Попробуйте позже.",
                    cancellationToken: cancellationToken);
            }
        }

        private async Task ShowUploadMaterialFormAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            await _userService.SetUserStateAsync(callbackQuery.From.Id, "uploading_material", "");
            
            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                "📤 **Загрузка материала**\n\n" +
                "Отправьте файл с подписью в формате:\n" +
                "`Название материала\n" +
                "Описание (опционально)\n" +
                "Предмет (опционально)`\n\n" +
                "Поддерживаемые форматы: PDF, DOC, DOCX, TXT, JPG, PNG, MP4, MP3",
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task ShowSearchMaterialFormAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            await _userService.SetUserStateAsync(callbackQuery.From.Id, "searching_materials", "");
            
            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                "🔍 **Поиск материалов**\n\n" +
                "Отправьте ключевые слова для поиска:",
                cancellationToken: cancellationToken);
        }

        private async Task ShowMaterialsBySubjectAsync(CallbackQuery callbackQuery, string subject, CancellationToken cancellationToken)
        {
            _logger.LogInformation($"Показ материалов по предмету: {subject}");
            
            var materials = await _materialService.GetMaterialsBySubjectAsync(subject);
            
            if (!materials.Any())
            {
                var backKeyboard = new InlineKeyboardMarkup(new[]
                {
                    new[]
                    {
                        InlineKeyboardButton.WithCallbackData("🔙 Назад", "materials_subjects")
                    }
                });

                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    $"📚 По предмету '{subject}' материалы не найдены.",
                    replyMarkup: backKeyboard,
                    cancellationToken: cancellationToken);
                return;
            }

            var materialsText = $"📚 Материалы по предмету '{subject}':\n\n";
            
            foreach (var material in materials)
            {
                materialsText += $"📄 {material.Title}\n";
                if (!string.IsNullOrEmpty(material.Description))
                {
                    materialsText += $"📝 {material.Description}\n";
                }
                materialsText += $"📁 {material.FileName}\n";
                materialsText += $"📅 {material.CreatedAt:dd.MM.yyyy}\n\n";
            }

            var keyboardButtons = new List<InlineKeyboardButton[]>();
            
            // Добавляем кнопки для каждого материала
            foreach (var material in materials.Take(5)) // Ограничиваем до 5 материалов для удобства
            {
                keyboardButtons.Add(new[]
                {
                    InlineKeyboardButton.WithCallbackData($"📥 {material.Title}", $"material_download_{material.Id}")
                });
            }
            
            // Добавляем кнопку "Назад"
            keyboardButtons.Add(new[]
            {
                InlineKeyboardButton.WithCallbackData("🔙 Назад", "materials_subjects")
            });

            var keyboard = new InlineKeyboardMarkup(keyboardButtons);

            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                materialsText,
                replyMarkup: keyboard,
                cancellationToken: cancellationToken);
        }

        private async Task ShowMyMaterialsAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            _logger.LogInformation("Показ моих материалов");
            
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null) return;

            var materials = await _materialService.GetMaterialsByUserAsync(user.Id);
            
            if (!materials.Any())
            {
                var backKeyboard = new InlineKeyboardMarkup(new[]
                {
                    new[]
                    {
                        InlineKeyboardButton.WithCallbackData("🔙 Назад", "materials_view")
                    }
                });

                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "📚 У вас пока нет загруженных материалов.",
                    replyMarkup: backKeyboard,
                    cancellationToken: cancellationToken);
                return;
            }

            var materialsText = "📚 **Мои материалы:**\n\n";
            
            foreach (var material in materials)
            {
                materialsText += $"📄 **{material.Title}**\n";
                if (!string.IsNullOrEmpty(material.Description))
                {
                    materialsText += $"📝 {material.Description}\n";
                }
                materialsText += $"📁 {material.FileName}\n";
                materialsText += $"📅 {material.CreatedAt:dd.MM.yyyy}\n\n";
            }

            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🔙 Назад", "materials_view")
                }
            });

            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                materialsText,
                replyMarkup: keyboard,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        // Tests methods
        private async Task ShowAllTestsAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var tests = await _testService.GetTestsAsync(10);
            
            if (!tests.Any())
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "📝 Тесты пока не созданы.",
                    cancellationToken: cancellationToken);
                return;
            }

            var testsText = "📝 **Доступные тесты:**\n\n";
            var keyboardButtons = new List<InlineKeyboardButton[]>();
            
            foreach (var test in tests)
            {
                testsText += $"📄 **{test.Title}**\n";
                if (!string.IsNullOrEmpty(test.Description))
                    testsText += $"📝 {test.Description}\n";
                if (!string.IsNullOrEmpty(test.Subject))
                    testsText += $"📚 {test.Subject}\n";
                testsText += $"📅 {test.CreatedAt:dd.MM.yyyy}\n" +
                           $"❓ Вопросов: {test.Questions.Count}\n\n";
                
                // Добавляем кнопку для начала теста
                keyboardButtons.Add(new[] { 
                    InlineKeyboardButton.WithCallbackData($"▶️ Начать: {test.Title}", $"tests_start_{test.Id}") 
                });
            }
            
            // Добавляем кнопку "Назад"
            keyboardButtons.Add(new[] { InlineKeyboardButton.WithCallbackData("🔙 Назад к тестам", "tests_view") });
            
            var keyboard = new InlineKeyboardMarkup(keyboardButtons);

            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                testsText,
                replyMarkup: keyboard,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task ShowTestSubjectsAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var subjects = await _testService.GetSubjectsAsync();
            
            if (!subjects.Any())
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "📚 Предметы не найдены.",
                    cancellationToken: cancellationToken);
                return;
            }

            var keyboard = new InlineKeyboardMarkup(
                subjects.Select(s => new[] { InlineKeyboardButton.WithCallbackData($"📚 {s}", $"tests_subject_{s}") })
            );

            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                "📚 **Выберите предмет:**",
                replyMarkup: keyboard,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task ShowCreateTestFormAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            await _userService.SetUserStateAsync(callbackQuery.From.Id, "creating_test");
            
            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                "➕ **Создание теста**\n\n" +
                "Отправьте данные в формате:\n" +
                "`Название теста\n" +
                "Описание (опционально)\n" +
                "Предмет (опционально)\n" +
                "Количество вопросов (по умолчанию 10)\n" +
                "Время в минутах (опционально)\n" +
                "Проходной балл % (по умолчанию 70)`",
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task ShowTestManagementAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null || !_userService.IsTeacher(user))
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ У вас нет прав для управления тестами.",
                    cancellationToken: cancellationToken);
                return;
            }

            var tests = await _testService.GetTestsByCreatorAsync(user.Id);
            
            if (!tests.Any())
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "📝 У вас нет созданных тестов.",
                    cancellationToken: cancellationToken);
                return;
            }

            var keyboard = new List<InlineKeyboardButton[]>();
            
            // Добавляем кнопку поиска
            keyboard.Add(new[]
            {
                InlineKeyboardButton.WithCallbackData("🔍 Поиск", "test_search")
            });

            // Добавляем тесты
            foreach (var test in tests.Take(8))
            {
                var buttonText = $"📝 {test.Title}";
                if (buttonText.Length > 64) // Telegram limit
                {
                    buttonText = $"📝 {test.Title.Substring(0, 30)}...";
                }
                
                keyboard.Add(new[]
                {
                    InlineKeyboardButton.WithCallbackData(buttonText, $"test_manage_{test.Id}")
                });
            }

            keyboard.Add(new[]
            {
                InlineKeyboardButton.WithCallbackData("🔙 Назад к тестам", "tests_view")
            });

            var testsText = "⚙️ **Управление тестами**\n\nВыберите тест для редактирования:\n\n";
            
            foreach (var test in tests.Take(5))
            {
                testsText += $"📝 **{test.Title}**\n";
                if (!string.IsNullOrEmpty(test.Description))
                    testsText += $"📄 {test.Description}\n";
                testsText += $"❓ Вопросов: {test.QuestionCount}\n";
                testsText += $"📅 {test.CreatedAt:dd.MM.yyyy}\n\n";
            }

            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                testsText,
                replyMarkup: new InlineKeyboardMarkup(keyboard),
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task ShowTestsBySubjectAsync(CallbackQuery callbackQuery, string subject, CancellationToken cancellationToken)
        {
            _logger.LogInformation($"Показ тестов по предмету: {subject}");
            
            var tests = await _testService.GetTestsBySubjectAsync(subject);
            
            if (!tests.Any())
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    $"🧪 По предмету '{subject}' тесты не найдены.",
                    cancellationToken: cancellationToken);
                return;
            }

            var testsText = $"🧪 **Тесты по предмету '{subject}':**\n\n";
            var keyboardButtons = new List<InlineKeyboardButton[]>();
            
            foreach (var test in tests)
            {
                testsText += $"📝 **{test.Title}**\n";
                if (!string.IsNullOrEmpty(test.Description))
                {
                    testsText += $"📄 {test.Description}\n";
                }
                testsText += $"❓ Вопросов: {test.QuestionCount}\n";
                testsText += $"⏱️ Время: {test.TimeLimitMinutes ?? 0} мин\n";
                testsText += $"📊 Проходной балл: {test.PassingScore}%\n";
                testsText += $"📅 {test.CreatedAt:dd.MM.yyyy}\n\n";
                
                // Добавляем кнопку для начала теста
                keyboardButtons.Add(new[] { 
                    InlineKeyboardButton.WithCallbackData($"▶️ Начать: {test.Title}", $"tests_start_{test.Id}") 
                });
            }
            
            // Добавляем кнопку "Назад"
            keyboardButtons.Add(new[] { InlineKeyboardButton.WithCallbackData("🔙 Назад к тестам", "tests_view") });
            
            var keyboard = new InlineKeyboardMarkup(keyboardButtons);

            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                testsText,
                replyMarkup: keyboard,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task ShowUserTestResultsAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null) 
            {
                _logger.LogError($"Пользователь {callbackQuery.From.Id} не найден в базе данных");
                return;
            }

            var results = await _testService.GetUserTestResultsAsync(user.Id);
            
            if (!results.Any())
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "📊 У вас пока нет результатов тестов.",
                    cancellationToken: cancellationToken);
                return;
            }

            var resultsText = "📊 **Ваши результаты тестов:**\n\n";
            foreach (var result in results.Take(10))
            {
                resultsText += $"📝 **{result.Test.Title}**\n" +
                             $"📊 {result.Score}/{result.TotalPoints} ({result.Percentage:F1}%)\n";
                
                if (!string.IsNullOrEmpty(result.Grade))
                {
                    resultsText += $"🎯 Оценка: {result.Grade}\n";
                }
                
                resultsText += $"✅ Статус: {(result.IsPassed ? "Сдан" : "Не сдан")}\n";
                
                if (result.TimeTakenMinutes.HasValue)
                {
                    resultsText += $"⏱️ Время: {result.TimeTakenMinutes} мин\n";
                }
                
                resultsText += $"📅 {result.CompletedAt:dd.MM.yyyy HH:mm}\n\n";
            }

            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[] { InlineKeyboardButton.WithCallbackData("🔙 Назад к тестам", "tests_view") }
            });

            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                resultsText,
                replyMarkup: keyboard,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task ShowUserTestStatsAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null) 
            {
                _logger.LogError($"Пользователь {callbackQuery.From.Id} не найден в базе данных");
                return;
            }

            var results = await _testService.GetUserTestResultsAsync(user.Id);
            
            if (!results.Any())
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "📊 У вас пока нет результатов тестов для отображения статистики.",
                    cancellationToken: cancellationToken);
                return;
            }

            // Подсчитываем статистику
            var totalTests = results.Count;
            var passedTests = results.Count(r => r.IsPassed);
            var averageScore = results.Average(r => r.Percentage);
            var bestScore = results.Max(r => r.Percentage);
            var worstScore = results.Min(r => r.Percentage);
            var totalTimeSpent = results.Where(r => r.TimeTakenMinutes.HasValue).Sum(r => r.TimeTakenMinutes!.Value);

            // Статистика по предметам
            var subjectStats = results
                .Where(r => !string.IsNullOrEmpty(r.Test.Subject))
                .GroupBy(r => r.Test.Subject)
                .Select(g => new { Subject = g.Key, Count = g.Count(), AvgScore = g.Average(r => r.Percentage) })
                .OrderByDescending(s => s.Count)
                .Take(5);

            var statsText = "📊 **Ваша статистика по тестам:**\n\n";
            statsText += $"📝 **Общая статистика:**\n";
            statsText += $"• Всего пройдено тестов: {totalTests}\n";
            statsText += $"• Сдано тестов: {passedTests} ({(double)passedTests / totalTests * 100:F1}%)\n";
            statsText += $"• Средний балл: {averageScore:F1}%\n";
            statsText += $"• Лучший результат: {bestScore:F1}%\n";
            statsText += $"• Худший результат: {worstScore:F1}%\n";
            
            if (totalTimeSpent > 0)
            {
                statsText += $"• Общее время: {totalTimeSpent} мин\n";
            }

            if (subjectStats.Any())
            {
                statsText += $"\n📚 **По предметам:**\n";
                foreach (var subject in subjectStats)
                {
                    statsText += $"• {subject.Subject}: {subject.Count} тестов, средний балл {subject.AvgScore:F1}%\n";
                }
            }

            // Последние результаты
            statsText += $"\n🕒 **Последние результаты:**\n";
            foreach (var result in results.OrderByDescending(r => r.CompletedAt).Take(3))
            {
                var status = result.IsPassed ? "✅" : "❌";
                statsText += $"• {status} {result.Test.Title}: {result.Percentage:F1}% ({result.CompletedAt:dd.MM.yyyy})\n";
            }

            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[] { InlineKeyboardButton.WithCallbackData("🔙 Назад к тестам", "tests_view") }
            });

            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                statsText,
                replyMarkup: keyboard,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        // Test passing methods
        private async Task StartTestAsync(CallbackQuery callbackQuery, int testId, CancellationToken cancellationToken)
        {
            _logger.LogInformation($"Начало теста {testId} пользователем {callbackQuery.From.Id}");
            
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null) 
            {
                _logger.LogError($"Пользователь {callbackQuery.From.Id} не найден");
                return;
            }

            var test = await _testService.GetTestByIdAsync(testId);
            if (test == null)
            {
                _logger.LogError($"Тест {testId} не найден");
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ Тест не найден.",
                    cancellationToken: cancellationToken);
                return;
            }

            _logger.LogInformation($"Тест найден: {test.Title}, вопросов: {test.Questions.Count}");

            // Проверяем, есть ли вопросы в тесте
            if (!test.Questions.Any())
            {
                _logger.LogWarning($"Тест {testId} не содержит вопросов");
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ В тесте нет вопросов. Обратитесь к преподавателю для добавления вопросов.",
                    cancellationToken: cancellationToken);
                return;
            }

            // Проверяем, есть ли активная сессия
            var existingSession = await _testSessionService.GetActiveSessionAsync(user.Id, testId);
            if (existingSession != null)
            {
                await ContinueTestAsync(callbackQuery, existingSession, cancellationToken);
                return;
            }

            // Создаем новую сессию
            var session = await _testSessionService.CreateSessionAsync(user.Id, testId);
            await ContinueTestAsync(callbackQuery, session, cancellationToken);
        }

        private async Task ContinueTestAsync(CallbackQuery callbackQuery, TestSession session, CancellationToken cancellationToken)
        {
            _logger.LogInformation($"Продолжение теста, сессия {session.Id}, вопрос {session.CurrentQuestionIndex}, TestId={session.TestId}");
            
            var test = await _testService.GetTestByIdAsync(session.TestId);
            if (test == null) 
            {
                _logger.LogError($"Тест {session.TestId} не найден для сессии {session.Id}");
                return;
            }

            var questions = test.Questions.OrderBy(q => q.OrderIndex).ToList();
            _logger.LogInformation($"Вопросов в тесте: {questions.Count}, текущий индекс: {session.CurrentQuestionIndex}");
            
            if (session.CurrentQuestionIndex >= questions.Count)
            {
                _logger.LogInformation("Тест завершен, показываем результаты");
                // Тест завершен
                await _testSessionService.CompleteSessionAsync(session.Id);
                await ShowTestResultsAsync(callbackQuery, session, cancellationToken);
                return;
            }

            var currentQuestion = questions[session.CurrentQuestionIndex];
            _logger.LogInformation($"Показываем вопрос {session.CurrentQuestionIndex + 1}: {currentQuestion.QuestionText}");
            await ShowTestQuestionAsync(callbackQuery, currentQuestion, session.CurrentQuestionIndex + 1, questions.Count, session.Id, cancellationToken);
        }

        private async Task ShowTestQuestionAsync(CallbackQuery callbackQuery, TestQuestion question, int currentQuestion, int totalQuestions, int sessionId, CancellationToken cancellationToken)
        {
            _logger.LogInformation($"Показ вопроса {currentQuestion}/{totalQuestions}, тип: {question.Type}, ответов: {question.Answers.Count}");
            
            var questionText = $"❓ **Вопрос {currentQuestion} из {totalQuestions}:**\n\n";
            questionText += $"{question.QuestionText}\n\n";

            var keyboardButtons = new List<InlineKeyboardButton[]>();
            
            if (question.Type == "MultipleChoice")
            {
                var answers = question.Answers.OrderBy(a => a.OrderIndex).ToList();
                _logger.LogInformation($"Вопрос с множественным выбором, ответов: {answers.Count}");
                foreach (var answer in answers)
                {
                    keyboardButtons.Add(new[] { 
                        InlineKeyboardButton.WithCallbackData(
                            $"{(char)('A' + answers.IndexOf(answer))}. {answer.AnswerText}", 
                            $"tests_answer_{question.Id}_{answer.Id}"
                        ) 
                    });
                }
            }
            else if (question.Type == "TrueFalse")
            {
                _logger.LogInformation("Вопрос типа True/False");
                keyboardButtons.Add(new[] { 
                    InlineKeyboardButton.WithCallbackData("✅ Верно", $"tests_answer_{question.Id}_true") 
                });
                keyboardButtons.Add(new[] { 
                    InlineKeyboardButton.WithCallbackData("❌ Неверно", $"tests_answer_{question.Id}_false") 
                });
            }
            else
            {
                _logger.LogWarning($"Неизвестный тип вопроса: {question.Type}");
            }

            var keyboard = new InlineKeyboardMarkup(keyboardButtons);

            _logger.LogInformation($"Отправляем вопрос пользователю {callbackQuery.From.Id}");
            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                questionText,
                replyMarkup: keyboard,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task ProcessTestAnswerAsync(CallbackQuery callbackQuery, int questionId, int answerId, CancellationToken cancellationToken)
        {
            _logger.LogInformation($"Обработка ответа на вопрос {questionId}, ответ {answerId}");
            
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null) return;

            // Находим вопрос, чтобы получить TestId
            var question = await _context.TestQuestions
                .FirstOrDefaultAsync(q => q.Id == questionId);

            if (question == null)
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ Вопрос не найден.",
                    cancellationToken: cancellationToken);
                return;
            }

            // Находим активную сессию пользователя для конкретного теста
            var session = await _testSessionService.GetActiveSessionAsync(user.Id, question.TestId);
            if (session == null)
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ Активная сессия теста не найдена.",
                    cancellationToken: cancellationToken);
                return;
            }
            
            _logger.LogInformation($"Найдена активная сессия {session.Id} для теста {session.TestId}");

            // Сохраняем ответ
            await _testSessionService.SaveAnswerAsync(session.Id, questionId, answerId);
            
            // Переходим к следующему вопросу
            await _testSessionService.MoveToNextQuestionAsync(session.Id);
            
            // Продолжаем тест
            await ContinueTestAsync(callbackQuery, session, cancellationToken);
        }

        private async Task ProcessTestAnswerAsync(CallbackQuery callbackQuery, int questionId, string answer, CancellationToken cancellationToken)
        {
            _logger.LogInformation($"Обработка ответа на вопрос {questionId}, ответ {answer}");
            
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null) return;

            // Для True/False вопросов проверяем правильность ответа
            var question = await _context.TestQuestions
                .FirstOrDefaultAsync(q => q.Id == questionId);

            if (question == null)
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ Вопрос не найден.",
                    cancellationToken: cancellationToken);
                return;
            }

            // Находим активную сессию пользователя для конкретного теста
            var session = await _testSessionService.GetActiveSessionAsync(user.Id, question.TestId);
            if (session == null)
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ Активная сессия теста не найдена.",
                    cancellationToken: cancellationToken);
                return;
            }
            
            _logger.LogInformation($"Найдена активная сессия {session.Id} для теста {session.TestId}");

            // Для True/False вопросов используем специальную логику
            // Создаем виртуальный answerId на основе правильности ответа
            bool isCorrect = (answer == "true" && question.CorrectAnswer == "true") ||
                           (answer == "false" && question.CorrectAnswer == "false");
            
            _logger.LogInformation($"True/False вопрос {questionId}: ответ={answer}, правильный={question.CorrectAnswer}, корректный={isCorrect}");
            
            // Используем отрицательный ID для True/False ответов, чтобы отличить их от обычных
            int virtualAnswerId = isCorrect ? -1 : -2; // -1 для правильного, -2 для неправильного

            // Сохраняем ответ
            await _testSessionService.SaveAnswerAsync(session.Id, questionId, virtualAnswerId);
            
            // Переходим к следующему вопросу
            await _testSessionService.MoveToNextQuestionAsync(session.Id);
            
            // Продолжаем тест
            await ContinueTestAsync(callbackQuery, session, cancellationToken);
        }

        private async Task ShowTestResultsAsync(CallbackQuery callbackQuery, TestSession session, CancellationToken cancellationToken)
        {
            var result = await _context.TestResults
                .Where(r => r.UserId == session.UserId && r.TestId == session.TestId)
                .OrderByDescending(r => r.CompletedAt)
                .FirstOrDefaultAsync();

            if (result == null)
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ Результаты теста не найдены.",
                    cancellationToken: cancellationToken);
                return;
            }

            var resultsText = "🎉 **Тест завершен!**\n\n";
            resultsText += $"📊 **Результаты:**\n";
            resultsText += $"• Баллы: {result.Score}/{result.TotalPoints}\n";
            resultsText += $"• Процент: {result.Percentage:F1}%\n";
            resultsText += $"• Оценка: {result.Grade}\n";
            resultsText += $"• Статус: {(result.IsPassed ? "✅ Сдан" : "❌ Не сдан")}\n";
            resultsText += $"• Время: {result.TimeTakenMinutes} мин\n";

            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[] { InlineKeyboardButton.WithCallbackData("🔙 К тестам", "tests_view") }
            });

            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                resultsText,
                replyMarkup: keyboard,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        // Admin methods
        private async Task HandleAdminCommandAsync(Message message, Models.User user, CancellationToken cancellationToken)
        {
            if (!_userService.IsAdmin(user))
            {
                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    "❌ У вас нет прав администратора.",
                    cancellationToken: cancellationToken);
                return;
            }

            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("👥 Пользователи", "admin_users"),
                    InlineKeyboardButton.WithCallbackData("📊 Статистика", "admin_stats")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("📅 Управление расписанием", "admin_schedules"),
                    InlineKeyboardButton.WithCallbackData("📚 Управление материалами", "admin_materials")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("📝 Управление тестами", "admin_tests"),
                    InlineKeyboardButton.WithCallbackData("⏰ Управление напоминаниями", "admin_reminders")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🎭 Предварительный просмотр ролей", "admin_role_preview")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🏠 Главное меню", "main_menu")
                }
            });

            await _botClient.SendTextMessageAsync(
                message.Chat.Id,
                "👑 **Админ-панель**\n\nВыберите действие:",
                replyMarkup: keyboard,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task HandleTeacherCommandAsync(Message message, Models.User user, CancellationToken cancellationToken)
        {
            if (!_userService.IsTeacher(user))
            {
                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    "❌ У вас нет прав преподавателя.",
                    cancellationToken: cancellationToken);
                return;
            }

            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("📅 Мое расписание", "teacher_schedule"),
                    InlineKeyboardButton.WithCallbackData("📚 Мои материалы", "teacher_materials")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("📝 Мои тесты", "teacher_tests")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("📊 Статистика", "teacher_stats"),
                    InlineKeyboardButton.WithCallbackData("👥 Мои студенты", "teacher_students")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🏠 Главное меню", "main_menu")
                }
            });

            await _botClient.SendTextMessageAsync(
                message.Chat.Id,
                "👨‍🏫 **Панель преподавателя**\n\nВыберите действие:",
                replyMarkup: keyboard,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        // Обновленные методы с ролями
        private async Task HandleScheduleCommandAsync(Message message, Models.User user, CancellationToken cancellationToken)
        {
            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("📅 Сегодня", "schedule_today"),
                    InlineKeyboardButton.WithCallbackData("📆 Неделя", "schedule_week")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("📚 По предметам", "schedule_subjects"),
                    InlineKeyboardButton.WithCallbackData("➕ Добавить", "schedule_add")
                }
            });

            // Добавляем дополнительные кнопки для преподавателей и админов
            if (_userService.IsTeacher(user))
            {
                keyboard = new InlineKeyboardMarkup(new[]
                {
                    new[]
                    {
                        InlineKeyboardButton.WithCallbackData("📅 Сегодня", "schedule_today"),
                        InlineKeyboardButton.WithCallbackData("📆 Неделя", "schedule_week")
                    },
                    new[]
                    {
                        InlineKeyboardButton.WithCallbackData("📚 По предметам", "schedule_subjects"),
                        InlineKeyboardButton.WithCallbackData("➕ Добавить", "schedule_add")
                    },
                    new[]
                    {
                        InlineKeyboardButton.WithCallbackData("✏️ Редактировать", "schedule_edit")
                    }
                });
            }

            await _botClient.SendTextMessageAsync(
                message.Chat.Id,
                "📅 **Управление расписанием**\n\nВыберите действие:",
                replyMarkup: keyboard,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task HandleMaterialsCommandAsync(Message message, Models.User user, CancellationToken cancellationToken)
        {
            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("📚 Все материалы", "materials_all"),
                    InlineKeyboardButton.WithCallbackData("📂 По предметам", "materials_subjects")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("📤 Загрузить", "materials_upload"),
                    InlineKeyboardButton.WithCallbackData("🔍 Поиск", "materials_search")
                }
            });

            // Добавляем дополнительные кнопки для преподавателей и админов
            if (_userService.IsTeacher(user))
            {
                keyboard = new InlineKeyboardMarkup(new[]
                {
                    new[]
                    {
                        InlineKeyboardButton.WithCallbackData("📚 Все материалы", "materials_all"),
                        InlineKeyboardButton.WithCallbackData("📂 По предметам", "materials_subjects")
                    },
                    new[]
                    {
                        InlineKeyboardButton.WithCallbackData("📤 Загрузить", "materials_upload"),
                        InlineKeyboardButton.WithCallbackData("🔍 Поиск", "materials_search")
                    },
                    new[]
                    {
                        InlineKeyboardButton.WithCallbackData("✏️ Мои материалы", "materials_my")
                    }
                });
            }

            await _botClient.SendTextMessageAsync(
                message.Chat.Id,
                "📚 **Управление материалами**\n\nВыберите действие:",
                replyMarkup: keyboard,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task HandleTestsCommandAsync(Message message, Models.User user, CancellationToken cancellationToken)
        {
            // Для студентов убираем кнопку создания теста
            if (_userService.IsStudent(user))
            {
                var keyboard = new InlineKeyboardMarkup(new[]
                {
                    new[]
                    {
                        InlineKeyboardButton.WithCallbackData("📝 Все тесты", "tests_all"),
                        InlineKeyboardButton.WithCallbackData("📂 По предметам", "tests_subjects")
                    },
                    new[]
                    {
                        InlineKeyboardButton.WithCallbackData("📊 Мои результаты", "tests_results")
                    }
                });

                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    "📝 **Тесты и экзамены**\n\nВыберите действие:",
                    replyMarkup: keyboard,
                    parseMode: ParseMode.Markdown,
                    cancellationToken: cancellationToken);
                return;
            }

            // Для преподавателей и администраторов
            var defaultKeyboard = new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("📝 Все тесты", "tests_all"),
                    InlineKeyboardButton.WithCallbackData("📂 По предметам", "tests_subjects")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("➕ Создать тест", "tests_create"),
                    InlineKeyboardButton.WithCallbackData("📊 Мои результаты", "tests_results")
                }
            });

            // Добавляем дополнительные кнопки для преподавателей
            if (_userService.IsTeacher(user))
            {
                defaultKeyboard = new InlineKeyboardMarkup(new[]
                {
                    new[]
                    {
                        InlineKeyboardButton.WithCallbackData("📝 Все тесты", "tests_all"),
                        InlineKeyboardButton.WithCallbackData("📂 По предметам", "tests_subjects")
                    },
                    new[]
                    {
                        InlineKeyboardButton.WithCallbackData("➕ Создать тест", "tests_create")
                    },
                    new[]
                    {
                        InlineKeyboardButton.WithCallbackData("📊 Статистика", "tests_stats")
                    },
                    new[]
                    {
                        InlineKeyboardButton.WithCallbackData("⚙️ Управление", "tests_manage")
                    }
                });
            }

            await _botClient.SendTextMessageAsync(
                message.Chat.Id,
                "📝 **Управление тестами**\n\nВыберите действие:",
                replyMarkup: defaultKeyboard,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task HandleRemindersCommandAsync(Message message, Models.User user, CancellationToken cancellationToken)
        {
            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("⏰ Мои напоминания", "reminders_my"),
                    InlineKeyboardButton.WithCallbackData("➕ Добавить", "reminders_add")
                }
            });

            await _botClient.SendTextMessageAsync(
                message.Chat.Id,
                "⏰ **Управление напоминаниями**\n\nВыберите действие:",
                replyMarkup: keyboard,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        // Новые методы обработки callback'ов
        private async Task HandleRemindersCallbackAsync(CallbackQuery callbackQuery, string[] data, CancellationToken cancellationToken)
        {
            var action = data[1];
            
            switch (action)
            {
                case "my":
                    await ShowUserRemindersAsync(callbackQuery, cancellationToken);
                    break;
                case "add":
                    await ShowAddReminderFormAsync(callbackQuery, cancellationToken);
                    break;
            }
        }

        private async Task HandleAdminCallbackAsync(CallbackQuery callbackQuery, string[] data, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null || !_userService.IsAdmin(user))
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ У вас нет прав администратора.",
                    cancellationToken: cancellationToken);
                return;
            }

            // Если callback просто "admin", возвращаемся в админ панель
            if (data.Length == 1 && data[0] == "admin")
            {
                await HandleAdminCommandAsync(new Message { Chat = callbackQuery.Message!.Chat, From = callbackQuery.From }, user, cancellationToken);
                return;
            }

            if (data.Length < 2)
            {
                _logger.LogWarning($"Недостаточно данных в callback: {string.Join(",", data)}");
                return;
            }

            var action = data[1];
            
            // Обрабатываем callback'и с префиксом admin_
            if (action == "searchusers" || action == "rolestats")
            {
                switch (action)
                {
                    case "searchusers":
                        await ShowUserSearchFormAsync(callbackQuery, cancellationToken);
                        break;
                    case "rolestats":
                        await ShowRoleStatsAsync(callbackQuery, cancellationToken);
                        break;
                }
                return;
            }
            
            switch (action)
            {
                case "users":
                    await ShowAdminUsersAsync(callbackQuery, cancellationToken);
                    break;
                case "stats":
                    await ShowAdminStatsAsync(callbackQuery, cancellationToken);
                    break;
                case "schedules":
                    await ShowAdminSchedulesAsync(callbackQuery, cancellationToken);
                    break;
                case "materials":
                    await ShowAdminMaterialsAsync(callbackQuery, cancellationToken);
                    break;
                case "tests":
                    await ShowAdminTestsAsync(callbackQuery, cancellationToken);
                    break;
                case "reminders":
                    await ShowAdminRemindersAsync(callbackQuery, cancellationToken);
                    break;
                // Обработка search_users и role_stats перенесена выше
                // Обработка удаления тестовых пользователей убрана (не нужна)
            }
        }

        private async Task RemoveTestUsersAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            try
            {
                _logger.LogInformation("🗑️ Начало удаления тестовых пользователей");
                
                var removed = await _userService.RemoveTestUsersAsync();
                
                if (removed)
                {
                    await _botClient.SendTextMessageAsync(
                        callbackQuery.Message!.Chat.Id,
                        "✅ Тестовые пользователи успешно удалены!\n\nТеперь в системе остались только реальные пользователи.",
                        cancellationToken: cancellationToken);
                    
                    _logger.LogInformation("✅ Тестовые пользователи удалены");
                }
                else
                {
                    await _botClient.SendTextMessageAsync(
                        callbackQuery.Message!.Chat.Id,
                        "ℹ️ Тестовые пользователи не найдены или уже удалены.",
                        cancellationToken: cancellationToken);
                    
                    _logger.LogInformation("ℹ️ Тестовые пользователи не найдены");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"❌ Ошибка при удалении тестовых пользователей: {ex.Message}");
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ Ошибка при удалении тестовых пользователей. Попробуйте позже.",
                    cancellationToken: cancellationToken);
            }
        }

        private async Task HandleTeacherCallbackAsync(CallbackQuery callbackQuery, string[] data, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null || !_userService.IsTeacher(user))
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ У вас нет прав преподавателя.",
                    cancellationToken: cancellationToken);
                return;
            }

            var action = data[1];
            
            switch (action)
            {
                case "schedule":
                    await ShowTeacherScheduleAsync(callbackQuery, cancellationToken);
                    break;
                case "materials":
                    await ShowTeacherMaterialsAsync(callbackQuery, cancellationToken);
                    break;
                case "tests":
                    await ShowTeacherTestsAsync(callbackQuery, cancellationToken);
                    break;
                case "stats":
                    await ShowTeacherStatsAsync(callbackQuery, cancellationToken);
                    break;
                case "students":
                    await ShowTeacherStudentsAsync(callbackQuery, cancellationToken);
                    break;
            }
        }

        private async Task HandleDefaultCallbackAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            // Обработка простых кнопок из главного меню
            var data = callbackQuery.Data;
            _logger.LogInformation($"🎯 Обработка callback по умолчанию: {data}");
            _logger.LogInformation($"🔍 Полный callback data: '{callbackQuery.Data}'");
            _logger.LogInformation($"🔧 Тип callback: {data.GetType()}, Длина: {data.Length}");
            
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null)
            {
                _logger.LogError($"❌ Пользователь {callbackQuery.From.Id} не найден в базе данных");
                return;
            }

            _logger.LogInformation($"👤 Пользователь найден: {user.FirstName} {user.LastName} (ID: {user.Id}, Роль: {user.Role})");
            _logger.LogInformation($"🔐 Права: Admin={_userService.IsAdmin(user)}, Teacher={_userService.IsTeacher(user)}, Student={_userService.IsStudent(user)}");

            switch (data)
            {
                case "schedule_view":
                    _logger.LogInformation("Обработка кнопки 'Расписание'");
                    await HandleScheduleCommandAsync(new Message { Chat = callbackQuery.Message!.Chat, From = callbackQuery.From }, user, cancellationToken);
                    break;
                case "materials_view":
                    _logger.LogInformation("Обработка кнопки 'Материалы'");
                    await HandleMaterialsCommandAsync(new Message { Chat = callbackQuery.Message!.Chat, From = callbackQuery.From }, user, cancellationToken);
                    break;
                case "tests_view":
                    _logger.LogInformation("Обработка кнопки 'Тесты'");
                    await HandleTestsCommandAsync(new Message { Chat = callbackQuery.Message!.Chat, From = callbackQuery.From }, user, cancellationToken);
                    break;
                case "reminders_view":
                    _logger.LogInformation("Обработка кнопки 'Напоминания'");
                    await HandleRemindersCommandAsync(new Message { Chat = callbackQuery.Message!.Chat, From = callbackQuery.From }, user, cancellationToken);
                    break;
                case "admin_panel":
                    _logger.LogInformation("Обработка кнопки 'Админ-панель'");
                    await HandleAdminCommandAsync(new Message { Chat = callbackQuery.Message!.Chat, From = callbackQuery.From }, user, cancellationToken);
                    break;
                case "teacher_panel":
                    _logger.LogInformation("Обработка кнопки 'Преподаватель'");
                    await HandleTeacherCommandAsync(new Message { Chat = callbackQuery.Message!.Chat, From = callbackQuery.From }, user, cancellationToken);
                    break;
                case "admin_stats":
                    _logger.LogInformation("Обработка кнопки 'Статистика'");
                    await ShowAdminStatsAsync(callbackQuery, cancellationToken);
                    break;
                case "role_teacher":
                    _logger.LogInformation("Изменение роли на Teacher");
                    await ChangeUserRoleAsync(callbackQuery, "Teacher", cancellationToken);
                    break;
                case "role_student":
                    _logger.LogInformation("Изменение роли на Student");
                    await ChangeUserRoleAsync(callbackQuery, "Student", cancellationToken);
                    break;
                case "role_admin":
                    _logger.LogInformation("Изменение роли на Admin");
                    await ChangeUserRoleAsync(callbackQuery, "Admin", cancellationToken);
                    break;
                case "tests_manage":
                    _logger.LogInformation("Обработка кнопки 'Управление тестами'");
                    await ShowTestManagementAsync(callbackQuery, cancellationToken);
                    break;
                case "admin_users":
                    _logger.LogInformation("👥 Обработка кнопки 'Пользователи'");
                    _logger.LogInformation($"🔍 Проверка прав администратора для пользователя {user.Id}");
                    if (!_userService.IsAdmin(user))
                    {
                        _logger.LogWarning($"❌ Пользователь {user.Id} не является администратором");
                        await _botClient.SendTextMessageAsync(
                            callbackQuery.Message!.Chat.Id,
                            "❌ У вас нет прав администратора.",
                            cancellationToken: cancellationToken);
                        return;
                    }
                    _logger.LogInformation("✅ Права администратора подтверждены, отображение пользователей");
                    await ShowAdminUsersAsync(callbackQuery, cancellationToken);
                    break;
                case "admin_schedules":
                    _logger.LogInformation("Обработка кнопки 'Управление расписанием'");
                    await ShowAdminSchedulesAsync(callbackQuery, cancellationToken);
                    break;
                case "admin_materials":
                    _logger.LogInformation("Обработка кнопки 'Управление материалами'");
                    await ShowAdminMaterialsAsync(callbackQuery, cancellationToken);
                    break;
                case "admin_tests":
                    _logger.LogInformation("Обработка кнопки 'Управление тестами'");
                    await ShowAdminTestsAsync(callbackQuery, cancellationToken);
                    break;
                case "admin_tests_all":
                    _logger.LogInformation("📝 Обработка кнопки 'Все тесты'");
                    await ShowAllTestsManagementAsync(callbackQuery, cancellationToken);
                    break;
                case "admin_tests_edit":
                    _logger.LogInformation("✏️ Обработка кнопки 'Редактировать тесты'");
                    await ShowTestManagementAsync(callbackQuery, cancellationToken);
                    break;
                case "admin_tests_subjects":
                    _logger.LogInformation("📂 Обработка кнопки 'По предметам'");
                    await ShowTestSubjectsFilterAsync(callbackQuery, cancellationToken);
                    break;
                case "admin_tests_stats":
                    _logger.LogInformation("📊 Обработка кнопки 'Статистика тестов'");
                    await ShowAllTestsStatsAsync(callbackQuery, cancellationToken);
                    break;
                case "test_manage":
                    _logger.LogInformation("🔙 Обработка кнопки 'Назад к управлению тестами'");
                    await ShowAdminTestsAsync(callbackQuery, cancellationToken);
                    break;
                case "main_menu":
                    _logger.LogInformation("🏠 Обработка кнопки 'Главное меню'");
                    await HandleStartCommandAsync(new Message { Chat = callbackQuery.Message!.Chat, From = callbackQuery.From }, user, cancellationToken);
                    break;
                case "student_progress":
                    _logger.LogInformation("📊 Обработка кнопки 'Академический прогресс'");
                    await ShowStudentProgressAsync(callbackQuery, cancellationToken);
                    break;
                case "help_view":
                    _logger.LogInformation("❓ Обработка кнопки 'Помощь'");
                    await ShowHelpViewAsync(callbackQuery, cancellationToken);
                    break;
                case "about_view":
                    _logger.LogInformation("ℹ️ Обработка кнопки 'О системе'");
                    await ShowAboutViewAsync(callbackQuery, cancellationToken);
                    break;
                case "student_detailed_stats":
                    _logger.LogInformation("📊 Обработка кнопки 'Детальная статистика'");
                    await ShowStudentDetailedStatsAsync(callbackQuery, cancellationToken);
                    break;
                case "student_progress_chart":
                    _logger.LogInformation("📈 Обработка кнопки 'График прогресса'");
                    await ShowStudentProgressChartAsync(callbackQuery, cancellationToken);
                    break;
                case "student_achievements":
                    _logger.LogInformation("🏆 Обработка кнопки 'Достижения'");
                    await ShowStudentAchievementsAsync(callbackQuery, cancellationToken);
                    break;
                case "export_schedules_csv":
                    _logger.LogInformation("📅 Обработка кнопки 'Экспорт расписания (CSV)'");
                    await ExportSchedulesCsvAsync(callbackQuery, cancellationToken);
                    break;
                case "export_tests_csv":
                    _logger.LogInformation("📝 Обработка кнопки 'Экспорт тестов (CSV)'");
                    await ExportTestsCsvAsync(callbackQuery, cancellationToken);
                    break;
                case "export_results_csv":
                    _logger.LogInformation("📊 Обработка кнопки 'Экспорт результатов (CSV)'");
                    await ExportResultsCsvAsync(callbackQuery, cancellationToken);
                    break;
                case "export_all_zip":
                    _logger.LogInformation("📦 Обработка кнопки 'Экспорт всех данных (ZIP)'");
                    await ExportAllZipAsync(callbackQuery, cancellationToken);
                    break;
                case "import_schedules_csv":
                    _logger.LogInformation("📅 Обработка кнопки 'Импорт расписания (CSV)'");
                    await ImportSchedulesCsvAsync(callbackQuery, cancellationToken);
                    break;
                case "import_tests_csv":
                    _logger.LogInformation("📝 Обработка кнопки 'Импорт тестов (CSV)'");
                    await ImportTestsCsvAsync(callbackQuery, cancellationToken);
                    break;
                case "import_zip":
                    _logger.LogInformation("📦 Обработка кнопки 'Импорт из архива (ZIP)'");
                    await ImportZipAsync(callbackQuery, cancellationToken);
                    break;
                case "import_json":
                    _logger.LogInformation("📄 Обработка кнопки 'Импорт из JSON'");
                    await ImportJsonAsync(callbackQuery, cancellationToken);
                    break;
                case "admin_reminders":
                    _logger.LogInformation("Обработка кнопки 'Управление напоминаниями'");
                    await ShowAdminRemindersAsync(callbackQuery, cancellationToken);
                    break;
                case "admin_role_preview":
                    _logger.LogInformation("Обработка кнопки 'Предварительный просмотр ролей'");
                    await ShowRolePreviewAsync(callbackQuery, cancellationToken);
                    break;
                case "role_preview_student":
                    _logger.LogInformation("Просмотр роли Студент");
                    await ShowStudentRolePreviewAsync(callbackQuery, cancellationToken);
                    break;
                case "role_preview_teacher":
                    _logger.LogInformation("Просмотр роли Преподаватель");
                    await ShowTeacherRolePreviewAsync(callbackQuery, cancellationToken);
                    break;
                case "role_preview_admin":
                    _logger.LogInformation("Просмотр роли Администратор");
                    await ShowAdminRolePreviewAsync(callbackQuery, cancellationToken);
                    break;
                case "role_switch_menu":
                    _logger.LogInformation("Меню переключения ролей");
                    await ShowRoleSwitchMenuAsync(callbackQuery, cancellationToken);
                    break;
                case "role_switch_student":
                    _logger.LogInformation("Переключение на роль Студент");
                    await SwitchToRoleAsync(callbackQuery, "Student", cancellationToken);
                    break;
                case "role_switch_teacher":
                    _logger.LogInformation("Переключение на роль Преподаватель");
                    await SwitchToRoleAsync(callbackQuery, "Teacher", cancellationToken);
                    break;
                case "role_switch_admin":
                    _logger.LogInformation("Переключение на роль Администратор");
                    await SwitchToRoleAsync(callbackQuery, "Admin", cancellationToken);
                    break;
                case "admin_searchusers":
                    _logger.LogInformation("🔍 Обработка кнопки 'Поиск пользователей'");
                    await ShowUserSearchFormAsync(callbackQuery, cancellationToken);
                    break;
                case "admin_rolestats":
                    _logger.LogInformation("📊 Обработка кнопки 'Статистика ролей'");
                    await ShowRoleStatsAsync(callbackQuery, cancellationToken);
                    break;
                case "admin":
                    _logger.LogInformation("🔙 Обработка кнопки 'Назад' в админ панель");
                    await HandleAdminCommandAsync(new Message { Chat = callbackQuery.Message!.Chat, From = callbackQuery.From }, user, cancellationToken);
                    break;
                case "admin_users_back":
                    _logger.LogInformation("👥 Обработка кнопки 'Назад' к пользователям");
                    await ShowAdminUsersAsync(callbackQuery, cancellationToken);
                    break;
                case "admin_schedules_all":
                    _logger.LogInformation("📅 Обработка кнопки 'Все расписания'");
                    await ShowAllSchedulesAsync(callbackQuery, cancellationToken);
                    break;
                case "admin_schedules_days":
                    _logger.LogInformation("📆 Обработка кнопки 'По дням'");
                    await ShowSchedulesByDaysAsync(callbackQuery, cancellationToken);
                    break;
                case "admin_schedules_edit":
                    _logger.LogInformation("✏️ Обработка кнопки 'Редактировать расписание'");
                    await ShowScheduleEditAsync(callbackQuery, cancellationToken);
                    break;
                case "admin_schedules_management":
                    _logger.LogInformation("✏️ Обработка кнопки 'Управление расписанием'");
                    await ShowScheduleEditAsync(callbackQuery, cancellationToken);
                    break;
                case "admin_schedules_stats":
                    _logger.LogInformation("📊 Обработка кнопки 'Статистика расписания'");
                    await ShowScheduleStatsAsync(callbackQuery, cancellationToken);
                    break;
                case "admin_schedules_view":
                    _logger.LogInformation("📅 Обработка кнопки 'Просмотр расписания'");
                    await ShowAllSchedulesAsync(callbackQuery, cancellationToken);
                    break;
                case "admin_schedules_add":
                    _logger.LogInformation("➕ Обработка кнопки 'Добавить занятие'");
                    await ShowAddScheduleFormAsync(callbackQuery, cancellationToken);
                    break;
                case "admin_schedules_modify":
                    _logger.LogInformation("✏️ Обработка кнопки 'Изменить занятие'");
                    await ShowModifyScheduleAsync(callbackQuery, cancellationToken);
                    break;
                case "admin_schedules_delete":
                    _logger.LogInformation("🗑️ Обработка кнопки 'Удалить занятие'");
                    await ShowDeleteScheduleAsync(callbackQuery, cancellationToken);
                    break;
                case "teacher_students":
                    _logger.LogInformation("👥 Обработка кнопки 'Мои студенты'");
                    await ShowTeacherStudentsAsync(callbackQuery, cancellationToken);
                    break;
                case "teacher_menu":
                    _logger.LogInformation("🔙 Обработка кнопки 'Назад' в панель преподавателя");
                    await HandleTeacherCommandAsync(new Message { Chat = callbackQuery.Message!.Chat, From = callbackQuery.From }, user, cancellationToken);
                    break;
                default:
                    // Обработка callback'ов для изменения и удаления конкретных занятий
                    if (data.StartsWith("modify_schedule_"))
                    {
                        var scheduleId = int.Parse(data.Replace("modify_schedule_", ""));
                        await HandleModifyScheduleAsync(callbackQuery, scheduleId, cancellationToken);
                    }
                    else if (data.StartsWith("delete_schedule_"))
                    {
                        var scheduleId = int.Parse(data.Replace("delete_schedule_", ""));
                        await HandleDeleteScheduleAsync(callbackQuery, scheduleId, cancellationToken);
                    }
                    else if (data.StartsWith("confirm_delete_"))
                    {
                        var scheduleId = int.Parse(data.Replace("confirm_delete_", ""));
                        await HandleConfirmDeleteScheduleAsync(callbackQuery, scheduleId, cancellationToken);
                    }
                    else if (data.StartsWith("materials_subject_"))
                    {
                        var subject = data.Replace("materials_subject_", "");
                        await ShowMaterialsBySubjectAsync(callbackQuery, subject, cancellationToken);
                    }
                    else if (data.StartsWith("material_download_"))
                    {
                        var materialId = int.Parse(data.Replace("material_download_", ""));
                        await HandleMaterialDownloadAsync(callbackQuery, materialId, cancellationToken);
                    }
                    else if (data.StartsWith("tests_answer_"))
                    {
                        // Обработка ответов на вопросы тестов
                        var parts = data.Split('_');
                        if (parts.Length >= 4 && int.TryParse(parts[2], out int questionId))
                        {
                            if (parts[3] == "true" || parts[3] == "false")
                            {
                                // True/False вопрос
                                await ProcessTestAnswerAsync(callbackQuery, questionId, parts[3], cancellationToken);
                            }
                            else if (int.TryParse(parts[3], out int answerId))
                            {
                                // Multiple Choice вопрос
                                await ProcessTestAnswerAsync(callbackQuery, questionId, answerId, cancellationToken);
                            }
                        }
                    }
                    else if (data.StartsWith("test_manage_"))
                    {
                        var testId = int.Parse(data.Replace("test_manage_", ""));
                        await ShowTestDetailsAsync(callbackQuery, testId, cancellationToken);
                    }
                    else if (data.StartsWith("test_add_question_"))
                    {
                        var testId = int.Parse(data.Replace("test_add_question_", ""));
                        await ShowAddQuestionFormAsync(callbackQuery, testId, cancellationToken);
                    }
                    else if (data.StartsWith("test_edit_"))
                    {
                        var testId = int.Parse(data.Replace("test_edit_", ""));
                        await ShowEditTestFormAsync(callbackQuery, testId, cancellationToken);
                    }
                    else if (data.StartsWith("test_delete_"))
                    {
                        var testId = int.Parse(data.Replace("test_delete_", ""));
                        await DeleteTestAsync(callbackQuery, testId, cancellationToken);
                    }
                    else if (data.StartsWith("test_stats_"))
                    {
                        var testId = int.Parse(data.Replace("test_stats_", ""));
                        await ShowTestStatsAsync(callbackQuery, testId, cancellationToken);
                    }
                    else if (data.StartsWith("test_confirm_delete_"))
                    {
                        var testId = int.Parse(data.Replace("test_confirm_delete_", ""));
                        await ConfirmDeleteTestAsync(callbackQuery, testId, cancellationToken);
                    }
                    else if (data == "test_manage_all")
                    {
                        _logger.LogInformation("🔧 Обработка кнопки 'Все тесты'");
                        await ShowAllTestsManagementAsync(callbackQuery, cancellationToken);
                    }
                    else if (data == "test_stats_all")
                    {
                        _logger.LogInformation("📊 Обработка кнопки 'Статистика всех тестов'");
                        await ShowAllTestsStatsAsync(callbackQuery, cancellationToken);
                    }
                    else if (data == "test_filter_subjects")
                    {
                        _logger.LogInformation("📚 Обработка кнопки 'По предметам'");
                        await ShowTestSubjectsFilterAsync(callbackQuery, cancellationToken);
                    }
                    else if (data.StartsWith("test_subject_"))
                    {
                        var subject = data.Replace("test_subject_", "");
                        await ShowTestsBySubjectAsync(callbackQuery, subject, cancellationToken);
                    }
                    else if (data.StartsWith("test_filter_subject_"))
                    {
                        var subject = data.Replace("test_filter_subject_", "");
                        await ShowTestsBySubjectAsync(callbackQuery, subject, cancellationToken);
                    }
                    else if (data.StartsWith("reminder_delete_"))
                    {
                        var reminderId = int.Parse(data.Replace("reminder_delete_", ""));
                        await HandleDeleteReminderAsync(callbackQuery, reminderId, cancellationToken);
                    }
                    else
                    {
                        _logger.LogWarning($"Неизвестный callback: {data}");
                    }
                    break;
            }
        }

        // Методы для обработки callback'ов
        private async Task ShowUserRemindersAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null) return;

            var reminders = await _context.Reminders
                .Where(r => r.UserId == user.Id && r.ReminderTime > DateTime.UtcNow)
                .OrderBy(r => r.ReminderTime)
                .ToListAsync();

            if (!reminders.Any())
            {
                var emptyKeyboard = new InlineKeyboardMarkup(new[]
                {
                    new[] { InlineKeyboardButton.WithCallbackData("🔙 Назад", "reminders_view") }
                });

                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "⏰ У вас нет активных напоминаний.",
                    replyMarkup: emptyKeyboard,
                    cancellationToken: cancellationToken);
                return;
            }

            var remindersText = "⏰ **Ваши напоминания:**\n\n";
            var keyboardButtons = new List<InlineKeyboardButton[]>();

            foreach (var reminder in reminders)
            {
                // Конвертируем UTC время в локальное для отображения
                var timeZone = TimeZoneInfo.FindSystemTimeZoneById("Russian Standard Time");
                var localTime = TimeZoneInfo.ConvertTimeFromUtc(reminder.ReminderTime, timeZone);
                
                remindersText += $"🕐 {localTime:dd.MM.yyyy HH:mm}\n" +
                               $"📝 {reminder.Title}\n\n";

                // Добавляем кнопку удаления для каждого напоминания
                keyboardButtons.Add(new[]
                {
                    InlineKeyboardButton.WithCallbackData($"🗑️ Удалить: {reminder.Title}", $"reminder_delete_{reminder.Id}")
                });
            }

            // Добавляем кнопку "Назад"
            keyboardButtons.Add(new[] { InlineKeyboardButton.WithCallbackData("🔙 Назад", "reminders_view") });

            var keyboard = new InlineKeyboardMarkup(keyboardButtons);

            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                remindersText,
                replyMarkup: keyboard,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task ShowAddReminderFormAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            await _userService.SetUserStateAsync(callbackQuery.From.Id, "creating_reminder");
            
            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                "➕ **Добавление напоминания**\n\n" +
                "Отправьте данные в формате:\n" +
                "`Название напоминания\n" +
                "Описание (опционально)\n" +
                "Дата и время (dd.MM.yyyy HH:mm)\n" +
                "Тип (Lesson/Deadline/Custom)`",
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task HandleDeleteReminderAsync(CallbackQuery callbackQuery, int reminderId, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null) return;

            try
            {
                var reminder = await _context.Reminders
                    .FirstOrDefaultAsync(r => r.Id == reminderId && r.UserId == user.Id);

                if (reminder == null)
                {
                    await _botClient.SendTextMessageAsync(
                        callbackQuery.Message!.Chat.Id,
                        "❌ Напоминание не найдено или у вас нет прав для его удаления.",
                        cancellationToken: cancellationToken);
                    return;
                }

                _context.Reminders.Remove(reminder);
                await _context.SaveChangesAsync();

                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    $"✅ Напоминание \"{reminder.Title}\" успешно удалено!",
                    cancellationToken: cancellationToken);

                // Показываем обновленный список напоминаний
                await ShowUserRemindersAsync(callbackQuery, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"❌ Ошибка при удалении напоминания {reminderId}: {ex.Message}");
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ Ошибка при удалении напоминания. Попробуйте позже.",
                    cancellationToken: cancellationToken);
            }
        }


        private async Task ShowAdminUsersAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            _logger.LogInformation("👥 Начало отображения пользователей в админ панели");
            
            try
            {
                var users = await _userService.GetAllUsersIncludingInactiveAsync();
                _logger.LogInformation($"📊 Найдено пользователей (включая неактивных): {users.Count}");
                
                if (users.Any())
                {
                    _logger.LogInformation($"👤 Первый пользователь: {users.First().FirstName} {users.First().LastName} (Роль: {users.First().Role}, Активен: {users.First().IsActive})");
                    _logger.LogInformation($"📋 Все пользователи: {string.Join(", ", users.Select(u => $"{u.FirstName} {u.LastName} ({u.Role}, Активен: {u.IsActive})"))}");
                    
                    // Детальная информация о каждом пользователе
                    foreach (var user in users)
                    {
                        _logger.LogInformation($"👤 Пользователь: ID={user.Id}, TelegramId={user.TelegramId}, FirstName='{user.FirstName}', LastName='{user.LastName}', Username='{user.Username}', Role='{user.Role}', IsActive={user.IsActive}");
                    }
                }
                else
                {
                    _logger.LogWarning("⚠️ В базе данных нет пользователей!");
                }
            
                var usersText = "";
                var keyboardButtons = new List<InlineKeyboardButton[]>();
                
                if (!users.Any())
                {
                    usersText = "👥 Пользователи системы:\n\n❌ Пользователи не найдены.";
                }
                else
                {
                    usersText = "👥 Пользователи системы:\n\n";
                    
            foreach (var user in users.Take(10))
            {
                var roleIcon = user.Role switch
                {
                    "Admin" => "👑",
                    "Teacher" => "👨‍🏫",
                    "Student" => "🎓",
                    _ => "👤"
                };
                
                var statusIcon = user.IsActive ? "✅" : "❌";
                usersText += $"{roleIcon} {user.FirstName} {user.LastName}\n" +
                           $"Роль: {user.Role}\n" +
                           $"Статус: {statusIcon} {(user.IsActive ? "Активен" : "Неактивен")}\n" +
                           $"Telegram: @{user.Username}\n\n";

                        // Кнопки изменения ролей убраны для упрощения интерфейса
                    }
                }

            // Добавляем кнопки навигации
            keyboardButtons.Add(new[]
            {
                InlineKeyboardButton.WithCallbackData("🔍 Поиск пользователей", "admin_searchusers"),
                InlineKeyboardButton.WithCallbackData("📊 Статистика ролей", "admin_rolestats")
            });

            // Кнопка удаления тестовых пользователей убрана (не нужна после пересоздания БД)

            keyboardButtons.Add(new[]
            {
                InlineKeyboardButton.WithCallbackData("🔙 Назад", "admin")
            });

            var keyboard = new InlineKeyboardMarkup(keyboardButtons);

            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                usersText,
                    replyMarkup: keyboard,
                cancellationToken: cancellationToken);
                
                _logger.LogInformation("✅ Список пользователей успешно отправлен");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"❌ Ошибка при отображении пользователей: {ex.Message}");
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ Ошибка при загрузке пользователей. Попробуйте позже.",
                    cancellationToken: cancellationToken);
            }
        }

        private async Task ShowAdminStatsAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var userStats = await _adminService.GetUserStatsAsync();
            var contentStats = await _adminService.GetContentStatsAsync();

            var statsText = "📊 **Статистика системы:**\n\n" +
                           "👥 **Пользователи:**\n" +
                           $"Всего: {userStats["TotalUsers"]}\n" +
                           $"Студенты: {userStats["Students"]}\n" +
                           $"Преподаватели: {userStats["Teachers"]}\n" +
                           $"Администраторы: {userStats["Admins"]}\n\n" +
                           "📚 **Контент:**\n" +
                           $"Расписаний: {contentStats["Schedules"]}\n" +
                           $"Материалов: {contentStats["Materials"]}\n" +
                           $"Тестов: {contentStats["Tests"]}\n" +
                           $"Напоминаний: {contentStats["Reminders"]}\n" +
                           $"Результатов тестов: {contentStats["TestResults"]}";

            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                statsText,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task ShowAdminSchedulesAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("📅 Все расписания", "admin_schedules_all"),
                    InlineKeyboardButton.WithCallbackData("📆 По дням", "admin_schedules_days")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("✏️ Редактировать", "admin_schedules_edit"),
                    InlineKeyboardButton.WithCallbackData("📊 Статистика", "admin_schedules_stats")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🔙 Назад", "admin")
                }
            });

            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                "📅 **Управление расписанием**\n\nВыберите действие:",
                replyMarkup: keyboard,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task ShowAllSchedulesAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            _logger.LogInformation("📅 Отображение всех расписаний");
            
            try
            {
                var schedules = await _context.Schedules
                    .Include(s => s.Teacher)
                    .OrderBy(s => s.StartTime)
                    .ToListAsync();

                if (!schedules.Any())
                {
                    await _botClient.SendTextMessageAsync(
                        callbackQuery.Message!.Chat.Id,
                        "📅 **Все расписания**\n\n❌ Расписания не найдены.",
                        parseMode: ParseMode.Markdown,
                        cancellationToken: cancellationToken);
                    return;
                }

                var schedulesText = "📅 **Все расписания:**\n\n";
                foreach (var schedule in schedules.Take(10))
                {
                    schedulesText += $"🕐 {schedule.StartTime:dd.MM.yyyy HH:mm}\n" +
                                   $"📚 {schedule.Subject}\n" +
                                   $"👨‍🏫 {schedule.Teacher?.FirstName} {schedule.Teacher?.LastName}\n" +
                                   $"📍 {schedule.Location}\n\n";
                }

                var keyboard = new InlineKeyboardMarkup(new[]
                {
                    new[]
                    {
                        InlineKeyboardButton.WithCallbackData("🔙 Назад", "admin_schedules")
                    }
                });

                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    schedulesText,
                    replyMarkup: keyboard,
                    parseMode: ParseMode.Markdown,
                    cancellationToken: cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"❌ Ошибка при отображении расписаний: {ex.Message}");
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ Ошибка при загрузке расписаний. Попробуйте позже.",
                    cancellationToken: cancellationToken);
            }
        }

        private async Task ShowSchedulesByDaysAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            _logger.LogInformation("📆 Отображение расписания по дням");
            
            try
            {
                var today = DateTime.Today;
                var weekStart = today.AddDays(-(int)today.DayOfWeek);
                var weekEnd = weekStart.AddDays(7);

                var schedules = await _context.Schedules
                    .Include(s => s.Teacher)
                    .Where(s => s.StartTime >= weekStart && s.StartTime < weekEnd)
                    .OrderBy(s => s.StartTime)
                    .ToListAsync();

                if (!schedules.Any())
                {
                    await _botClient.SendTextMessageAsync(
                        callbackQuery.Message!.Chat.Id,
                        "📆 **Расписание по дням**\n\n❌ Занятия на эту неделю не найдены.",
                        parseMode: ParseMode.Markdown,
                        cancellationToken: cancellationToken);
                    return;
                }

                var schedulesText = "📆 **Расписание по дням:**\n\n";
                var groupedSchedules = schedules.GroupBy(s => s.StartTime.Date);

                foreach (var dayGroup in groupedSchedules)
                {
                    schedulesText += $"📅 **{dayGroup.Key:dddd, dd.MM.yyyy}**\n";
                    foreach (var schedule in dayGroup.OrderBy(s => s.StartTime))
                    {
                        schedulesText += $"🕐 {schedule.StartTime:HH:mm} - {schedule.Subject}\n" +
                                       $"👨‍🏫 {schedule.Teacher?.FirstName} {schedule.Teacher?.LastName}\n\n";
                    }
                }

                var keyboard = new InlineKeyboardMarkup(new[]
                {
                    new[]
                    {
                        InlineKeyboardButton.WithCallbackData("🔙 Назад", "admin_schedules")
                    }
                });

                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    schedulesText,
                    replyMarkup: keyboard,
                    parseMode: ParseMode.Markdown,
                    cancellationToken: cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"❌ Ошибка при отображении расписания по дням: {ex.Message}");
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ Ошибка при загрузке расписания. Попробуйте позже.",
                    cancellationToken: cancellationToken);
            }
        }

        private async Task ShowScheduleEditAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            _logger.LogInformation("✏️ Отображение редактирования расписания");
            
            try
            {
                var keyboard = new InlineKeyboardMarkup(new[]
                {
                    new[]
                    {
                        InlineKeyboardButton.WithCallbackData("📅 Просмотр расписания", "admin_schedules_view"),
                        InlineKeyboardButton.WithCallbackData("➕ Добавить занятие", "admin_schedules_add")
                    },
                    new[]
                    {
                        InlineKeyboardButton.WithCallbackData("✏️ Изменить занятие", "admin_schedules_modify"),
                        InlineKeyboardButton.WithCallbackData("🗑️ Удалить занятие", "admin_schedules_delete")
                    },
                    new[]
                    {
                        InlineKeyboardButton.WithCallbackData("🔙 Назад", "admin_schedules")
                    }
                });

                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "✏️ **Редактирование расписания**\n\nВыберите действие:",
                    replyMarkup: keyboard,
                    parseMode: ParseMode.Markdown,
                    cancellationToken: cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"❌ Ошибка при отображении редактирования: {ex.Message}");
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ Ошибка при загрузке. Попробуйте позже.",
                    cancellationToken: cancellationToken);
            }
        }

        private async Task ShowScheduleStatsAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            _logger.LogInformation("📊 Отображение статистики расписания");
            
            try
            {
                var totalSchedules = await _context.Schedules.CountAsync();
                var todaySchedules = await _context.Schedules
                    .CountAsync(s => s.StartTime.Date == DateTime.Today);
                var weekSchedules = await _context.Schedules
                    .CountAsync(s => s.StartTime >= DateTime.Today && s.StartTime < DateTime.Today.AddDays(7));

                var statsText = "📊 **Статистика расписания:**\n\n" +
                               $"📅 **Всего занятий:** {totalSchedules}\n" +
                               $"📆 **Сегодня:** {todaySchedules}\n" +
                               $"📈 **На неделе:** {weekSchedules}";

                var keyboard = new InlineKeyboardMarkup(new[]
                {
                    new[]
                    {
                        InlineKeyboardButton.WithCallbackData("🔙 Назад", "admin_schedules")
                    }
                });

                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    statsText,
                    replyMarkup: keyboard,
                    parseMode: ParseMode.Markdown,
                    cancellationToken: cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"❌ Ошибка при отображении статистики: {ex.Message}");
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ Ошибка при загрузке статистики. Попробуйте позже.",
                    cancellationToken: cancellationToken);
            }
        }


        private async Task ShowModifyScheduleAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            _logger.LogInformation("✏️ Отображение изменения занятия");
            
            try
            {
                var schedules = await _context.Schedules
                    .Include(s => s.Teacher)
                    .OrderBy(s => s.StartTime)
                    .Take(10)
                    .ToListAsync();

                if (!schedules.Any())
                {
                    await _botClient.SendTextMessageAsync(
                        callbackQuery.Message!.Chat.Id,
                        "✏️ **Изменение занятия**\n\n❌ Занятия не найдены.",
                        parseMode: ParseMode.Markdown,
                        cancellationToken: cancellationToken);
                    return;
                }

                var keyboardButtons = new List<InlineKeyboardButton[]>();
                var schedulesText = "✏️ **Выберите занятие для изменения:**\n\n";

                foreach (var schedule in schedules)
                {
                    schedulesText += $"🆔 **{schedule.Id}** - {schedule.Title}\n" +
                                   $"📅 {schedule.StartTime:dd.MM.yyyy HH:mm}\n" +
                                   $"📚 {schedule.Subject}\n" +
                                   $"👨‍🏫 {schedule.Teacher?.FirstName} {schedule.Teacher?.LastName}\n\n";

                    keyboardButtons.Add(new[]
                    {
                        InlineKeyboardButton.WithCallbackData($"✏️ {schedule.Title}", $"modify_schedule_{schedule.Id}")
                    });
                }

                keyboardButtons.Add(new[]
                {
                    InlineKeyboardButton.WithCallbackData("🔙 Назад", "admin_schedules")
                });

                var keyboard = new InlineKeyboardMarkup(keyboardButtons);

                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    schedulesText,
                    replyMarkup: keyboard,
                    parseMode: ParseMode.Markdown,
                    cancellationToken: cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"❌ Ошибка при отображении изменения: {ex.Message}");
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ Ошибка при загрузке. Попробуйте позже.",
                    cancellationToken: cancellationToken);
            }
        }

        private async Task ShowDeleteScheduleAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            _logger.LogInformation("🗑️ Отображение удаления занятия");
            
            try
            {
                var schedules = await _context.Schedules
                    .Include(s => s.Teacher)
                    .OrderBy(s => s.StartTime)
                    .Take(10)
                    .ToListAsync();

                if (!schedules.Any())
                {
                    await _botClient.SendTextMessageAsync(
                        callbackQuery.Message!.Chat.Id,
                        "🗑️ **Удаление занятия**\n\n❌ Занятия не найдены.",
                        parseMode: ParseMode.Markdown,
                        cancellationToken: cancellationToken);
                    return;
                }

                var keyboardButtons = new List<InlineKeyboardButton[]>();
                var schedulesText = "🗑️ **Выберите занятие для удаления:**\n\n";

                foreach (var schedule in schedules)
                {
                    schedulesText += $"🆔 **{schedule.Id}** - {schedule.Title}\n" +
                                   $"📅 {schedule.StartTime:dd.MM.yyyy HH:mm}\n" +
                                   $"📚 {schedule.Subject}\n" +
                                   $"👨‍🏫 {schedule.Teacher?.FirstName} {schedule.Teacher?.LastName}\n\n";

                    keyboardButtons.Add(new[]
                    {
                        InlineKeyboardButton.WithCallbackData($"🗑️ {schedule.Title}", $"delete_schedule_{schedule.Id}")
                    });
                }

                keyboardButtons.Add(new[]
                {
                    InlineKeyboardButton.WithCallbackData("🔙 Назад", "admin_schedules_edit")
                });

                var keyboard = new InlineKeyboardMarkup(keyboardButtons);

                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    schedulesText,
                    replyMarkup: keyboard,
                    parseMode: ParseMode.Markdown,
                    cancellationToken: cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"❌ Ошибка при отображении удаления: {ex.Message}");
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ Ошибка при загрузке. Попробуйте позже.",
                    cancellationToken: cancellationToken);
            }
        }

        private async Task HandleAddScheduleAsync(Message message, CancellationToken cancellationToken)
        {
            _logger.LogInformation("➕ Обработка добавления расписания");
            
            try
            {
                var lines = message.Text?.Split('\n', StringSplitOptions.RemoveEmptyEntries);
                if (lines == null || lines.Length < 5)
                {
                    await _botClient.SendTextMessageAsync(
                        message.Chat.Id,
                        "❌ Неверный формат данных. Пожалуйста, отправьте все обязательные поля.",
                        cancellationToken: cancellationToken);
                    return;
                }

                var title = lines[0].Trim();
                var description = lines.Length > 1 ? lines[1].Trim() : null;
                
                if (!DateTime.TryParseExact(lines[2].Trim(), "dd.MM.yyyy HH:mm", null, System.Globalization.DateTimeStyles.None, out var startTime))
                {
                    await _botClient.SendTextMessageAsync(
                        message.Chat.Id,
                        "❌ Неверный формат даты начала. Используйте формат dd.MM.yyyy HH:mm",
                        cancellationToken: cancellationToken);
                    return;
                }

                if (!DateTime.TryParseExact(lines[3].Trim(), "dd.MM.yyyy HH:mm", null, System.Globalization.DateTimeStyles.None, out var endTime))
                {
                    await _botClient.SendTextMessageAsync(
                        message.Chat.Id,
                        "❌ Неверный формат даты окончания. Используйте формат dd.MM.yyyy HH:mm",
                        cancellationToken: cancellationToken);
                    return;
                }

                var subject = lines[4].Trim();
                var location = lines.Length > 5 ? lines[5].Trim() : null;
                var teacherId = lines.Length > 6 && int.TryParse(lines[6].Trim(), out var tid) ? tid : (int?)null;

                var schedule = new Schedule
                {
                    Title = title,
                    Description = description,
                    StartTime = startTime,
                    EndTime = endTime,
                    Subject = subject,
                    Location = location,
                    TeacherId = teacherId,
                    CreatedAt = DateTime.UtcNow
                };

                _context.Schedules.Add(schedule);
                await _context.SaveChangesAsync();
                await _userService.ClearUserStateAsync(message.From!.Id);

                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    $"✅ **Занятие успешно добавлено!**\n\n" +
                    $"📅 **{title}**\n" +
                    $"🕐 {startTime:dd.MM.yyyy HH:mm} - {endTime:dd.MM.yyyy HH:mm}\n" +
                    $"📚 {subject}\n" +
                    $"📍 {location}\n" +
                    $"🆔 ID: {schedule.Id}",
                    parseMode: ParseMode.Markdown,
                    cancellationToken: cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"❌ Ошибка при добавлении расписания: {ex.Message}");
                await _userService.ClearUserStateAsync(message.From!.Id);
                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    "❌ Ошибка при добавлении занятия. Попробуйте позже.",
                    cancellationToken: cancellationToken);
            }
        }

        private async Task HandleModifyScheduleAsync(CallbackQuery callbackQuery, int scheduleId, CancellationToken cancellationToken)
        {
            _logger.LogInformation($"✏️ Обработка изменения занятия {scheduleId}");
            
            try
            {
                var schedule = await _context.Schedules
                    .Include(s => s.Teacher)
                    .FirstOrDefaultAsync(s => s.Id == scheduleId);

                if (schedule == null)
                {
                    await _botClient.SendTextMessageAsync(
                        callbackQuery.Message!.Chat.Id,
                        "❌ Занятие не найдено.",
                        cancellationToken: cancellationToken);
                    return;
                }

                await _userService.SetUserStateAsync(callbackQuery.From.Id, $"modifying_schedule_{scheduleId}");

                // Отвечаем на callback query
                await _botClient.AnswerCallbackQueryAsync(
                    callbackQuery.Id,
                    $"Редактирование: {schedule.Title}",
                    cancellationToken: cancellationToken);

                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    $"✏️ **Изменение занятия:** {schedule.Title}\n\n" +
                    $"**Текущие данные:**\n" +
                    $"📅 {schedule.StartTime:dd.MM.yyyy HH:mm} - {schedule.EndTime:dd.MM.yyyy HH:mm}\n" +
                    $"📚 {schedule.Subject}\n" +
                    $"📍 {schedule.Location}\n\n" +
                    $"Отправьте новые данные в формате:\n\n" +
                    $"`Название\n" +
                    $"Описание\n" +
                    $"Дата начала (dd.MM.yyyy HH:mm)\n" +
                    $"Дата окончания (dd.MM.yyyy HH:mm)\n" +
                    $"Предмет\n" +
                    $"Место\n" +
                    $"ID преподавателя`",
                    parseMode: ParseMode.Markdown,
                    cancellationToken: cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"❌ Ошибка при изменении занятия: {ex.Message}");
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ Ошибка при изменении занятия. Попробуйте позже.",
                    cancellationToken: cancellationToken);
            }
        }

        private async Task HandleDeleteScheduleAsync(CallbackQuery callbackQuery, int scheduleId, CancellationToken cancellationToken)
        {
            _logger.LogInformation($"🗑️ Обработка удаления занятия {scheduleId}");
            
            try
            {
                var schedule = await _context.Schedules
                    .Include(s => s.Teacher)
                    .FirstOrDefaultAsync(s => s.Id == scheduleId);

                if (schedule == null)
                {
                    await _botClient.SendTextMessageAsync(
                        callbackQuery.Message!.Chat.Id,
                        "❌ Занятие не найдено.",
                        cancellationToken: cancellationToken);
                    return;
                }

                var keyboard = new InlineKeyboardMarkup(new[]
                {
                    new[]
                    {
                        InlineKeyboardButton.WithCallbackData("✅ Да, удалить", $"confirm_delete_{scheduleId}"),
                        InlineKeyboardButton.WithCallbackData("❌ Отмена", "admin_schedules_edit")
                    }
                });

                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    $"🗑️ **Подтверждение удаления**\n\n" +
                    $"Вы уверены, что хотите удалить занятие:\n\n" +
                    $"📅 **{schedule.Title}**\n" +
                    $"🕐 {schedule.StartTime:dd.MM.yyyy HH:mm} - {schedule.EndTime:dd.MM.yyyy HH:mm}\n" +
                    $"📚 {schedule.Subject}\n" +
                    $"👨‍🏫 {schedule.Teacher?.FirstName} {schedule.Teacher?.LastName}",
                    replyMarkup: keyboard,
                    parseMode: ParseMode.Markdown,
                    cancellationToken: cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"❌ Ошибка при удалении занятия: {ex.Message}");
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ Ошибка при удалении занятия. Попробуйте позже.",
                    cancellationToken: cancellationToken);
            }
        }

        private async Task HandleModifyScheduleUpdateAsync(Message message, int scheduleId, CancellationToken cancellationToken)
        {
            _logger.LogInformation($"✏️ Обработка обновления занятия {scheduleId}");
            
            try
            {
                var schedule = await _context.Schedules.FindAsync(scheduleId);
                if (schedule == null)
                {
                    await _botClient.SendTextMessageAsync(
                        message.Chat.Id,
                        "❌ Занятие не найдено.",
                        cancellationToken: cancellationToken);
                    await _userService.ClearUserStateAsync(message.From!.Id);
                    return;
                }

                var lines = message.Text?.Split('\n', StringSplitOptions.RemoveEmptyEntries);
                if (lines == null || lines.Length < 5)
                {
                    await _botClient.SendTextMessageAsync(
                        message.Chat.Id,
                        "❌ Неверный формат данных. Пожалуйста, отправьте все обязательные поля.",
                        cancellationToken: cancellationToken);
                    return;
                }

                var title = lines[0].Trim();
                var description = lines.Length > 1 ? lines[1].Trim() : null;
                
                if (!DateTime.TryParseExact(lines[2].Trim(), "dd.MM.yyyy HH:mm", null, System.Globalization.DateTimeStyles.None, out var startTime))
                {
                    await _botClient.SendTextMessageAsync(
                        message.Chat.Id,
                        "❌ Неверный формат даты начала. Используйте формат dd.MM.yyyy HH:mm",
                        cancellationToken: cancellationToken);
                    return;
                }

                if (!DateTime.TryParseExact(lines[3].Trim(), "dd.MM.yyyy HH:mm", null, System.Globalization.DateTimeStyles.None, out var endTime))
                {
                    await _botClient.SendTextMessageAsync(
                        message.Chat.Id,
                        "❌ Неверный формат даты окончания. Используйте формат dd.MM.yyyy HH:mm",
                        cancellationToken: cancellationToken);
                    return;
                }

                var subject = lines[4].Trim();
                var location = lines.Length > 5 ? lines[5].Trim() : null;
                var teacherId = lines.Length > 6 && int.TryParse(lines[6].Trim(), out var tid) ? tid : (int?)null;

                // Обновляем данные
                schedule.Title = title;
                schedule.Description = description;
                schedule.StartTime = startTime;
                schedule.EndTime = endTime;
                schedule.Subject = subject;
                schedule.Location = location;
                schedule.TeacherId = teacherId;

                await _context.SaveChangesAsync();
                await _userService.ClearUserStateAsync(message.From!.Id);

                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    $"✅ **Занятие успешно обновлено!**\n\n" +
                    $"📅 **{title}**\n" +
                    $"🕐 {startTime:dd.MM.yyyy HH:mm} - {endTime:dd.MM.yyyy HH:mm}\n" +
                    $"📚 {subject}\n" +
                    $"📍 {location}\n" +
                    $"🆔 ID: {schedule.Id}",
                    parseMode: ParseMode.Markdown,
                    cancellationToken: cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"❌ Ошибка при обновлении занятия: {ex.Message}");
                await _userService.ClearUserStateAsync(message.From!.Id);
                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    "❌ Ошибка при обновлении занятия. Попробуйте позже.",
                    cancellationToken: cancellationToken);
            }
        }

        private async Task HandleConfirmDeleteScheduleAsync(CallbackQuery callbackQuery, int scheduleId, CancellationToken cancellationToken)
        {
            _logger.LogInformation($"🗑️ Подтверждение удаления занятия {scheduleId}");
            
            try
            {
                var schedule = await _context.Schedules
                    .Include(s => s.Teacher)
                    .FirstOrDefaultAsync(s => s.Id == scheduleId);

                if (schedule == null)
                {
                    await _botClient.SendTextMessageAsync(
                        callbackQuery.Message!.Chat.Id,
                        "❌ Занятие не найдено.",
                        cancellationToken: cancellationToken);
                    return;
                }

                var title = schedule.Title;
                _context.Schedules.Remove(schedule);
                await _context.SaveChangesAsync();

                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    $"✅ **Занятие успешно удалено!**\n\n" +
                    $"📅 **{title}**\n" +
                    $"🆔 ID: {scheduleId}",
                    parseMode: ParseMode.Markdown,
                    cancellationToken: cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"❌ Ошибка при удалении занятия: {ex.Message}");
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ Ошибка при удалении занятия. Попробуйте позже.",
                    cancellationToken: cancellationToken);
            }
        }

        private async Task ShowAdminMaterialsAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("📚 Все материалы", "admin_materials_all"),
                    InlineKeyboardButton.WithCallbackData("📂 По предметам", "admin_materials_subjects")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("✏️ Редактировать", "admin_materials_edit"),
                    InlineKeyboardButton.WithCallbackData("📊 Статистика", "admin_materials_stats")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🔙 Назад", "admin")
                }
            });

            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                "📚 **Управление материалами**\n\nВыберите действие:",
                replyMarkup: keyboard,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task ShowAdminTestsAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("📝 Все тесты", "admin_tests_all"),
                    InlineKeyboardButton.WithCallbackData("📂 По предметам", "admin_tests_subjects")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("✏️ Редактировать", "admin_tests_edit"),
                    InlineKeyboardButton.WithCallbackData("📊 Статистика", "admin_tests_stats")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🔙 Назад", "admin"),
                    InlineKeyboardButton.WithCallbackData("🏠 Главное меню", "main_menu")
                }
            });

            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                "📝 **Управление тестами**\n\nВыберите действие:",
                replyMarkup: keyboard,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task ShowAdminRemindersAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("⏰ Все напоминания", "admin_reminders_all"),
                    InlineKeyboardButton.WithCallbackData("📅 По датам", "admin_reminders_dates")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("✏️ Редактировать", "admin_reminders_edit"),
                    InlineKeyboardButton.WithCallbackData("📊 Статистика", "admin_reminders_stats")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🔙 Назад", "admin")
                }
            });

            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                "⏰ **Управление напоминаниями**\n\nВыберите действие:",
                replyMarkup: keyboard,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }



        private async Task ShowTeacherScheduleAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null) return;

            var schedules = await _context.Schedules
                .Where(s => s.TeacherId == user.Id)
                .OrderBy(s => s.StartTime)
                .ToListAsync();

            if (!schedules.Any())
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "📅 У вас нет занятий в расписании.",
                    cancellationToken: cancellationToken);
                return;
            }

            var scheduleText = "📅 **Ваше расписание:**\n\n";
            foreach (var schedule in schedules)
            {
                scheduleText += $"🕐 {schedule.StartTime:dd.MM.yyyy HH:mm}\n" +
                              $"📖 {schedule.Title}\n" +
                              $"📚 {schedule.Subject}\n" +
                              $"📍 {schedule.Location}\n\n";
            }

            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("📤 Экспорт данных", "schedule_export"),
                    InlineKeyboardButton.WithCallbackData("📥 Импорт данных", "schedule_import")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🔙 Назад", "teacher_menu")
                }
            });

            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                scheduleText,
                replyMarkup: keyboard,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task ShowTeacherMaterialsAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null) return;

            var materials = await _context.Materials
                .Where(m => m.UploadedBy == user.Id && m.IsActive)
                .OrderByDescending(m => m.CreatedAt)
                .ToListAsync();

            if (!materials.Any())
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "📚 У вас нет загруженных материалов.",
                    cancellationToken: cancellationToken);
                return;
            }

            var materialsText = "📚 **Ваши материалы:**\n\n";
            foreach (var material in materials)
            {
                materialsText += $"📄 **{material.Title}**\n" +
                               $"📚 {material.Subject}\n" +
                               $"📅 {material.CreatedAt:dd.MM.yyyy}\n\n";
            }

            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                materialsText,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task ShowTeacherTestsAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null) return;

            var tests = await _context.Tests
                .Where(t => t.CreatedBy == user.Id && t.IsActive)
                .Include(t => t.Questions)
                .OrderByDescending(t => t.CreatedAt)
                .ToListAsync();

            if (!tests.Any())
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "📝 У вас нет созданных тестов.",
                    cancellationToken: cancellationToken);
                return;
            }

            var testsText = "📝 **Ваши тесты:**\n\n";
            foreach (var test in tests)
            {
                testsText += $"📄 **{test.Title}**\n" +
                           $"📚 {test.Subject}\n" +
                           $"❓ Вопросов: {test.Questions.Count}\n" +
                           $"📅 {test.CreatedAt:dd.MM.yyyy}\n\n";
            }

            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                testsText,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }





        private async Task ShowTeacherStatsAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null) return;

            var materialsCount = await _context.Materials.CountAsync(m => m.UploadedBy == user.Id && m.IsActive);
            var testsCount = await _context.Tests.CountAsync(t => t.CreatedBy == user.Id && t.IsActive);
            var schedulesCount = await _context.Schedules.CountAsync(s => s.TeacherId == user.Id);

            var statsText = "📊 **Ваша статистика:**\n\n" +
                           $"📚 Материалов: {materialsCount}\n" +
                           $"📝 Тестов: {testsCount}\n" +
                           $"📅 Занятий: {schedulesCount}\n" +
                           $"👥 Студентов: {await _context.Users.CountAsync(u => u.Role == "Student" && u.IsActive)}";

            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                statsText,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task ShowTeacherStudentsAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var students = await _context.Users
                .Where(u => u.Role == "Student" && u.IsActive)
                .OrderBy(u => u.FirstName)
                .ToListAsync();

            var studentsText = "👥 *Ваши студенты:*\n\n";
            foreach (var student in students.Take(20))
            {
                var username = student.Username ?? "не указан";
                // Экранируем специальные символы Markdown
                var firstName = EscapeMarkdown(student.FirstName ?? "");
                var lastName = EscapeMarkdown(student.LastName ?? "");
                var escapedUsername = EscapeMarkdown(username);
                
                studentsText += $"🎓 *{firstName} {lastName}*\n" +
                              $"Telegram: @{escapedUsername}\n\n";
            }

            if (students.Count > 20)
            {
                studentsText += $"... и еще {students.Count - 20} студентов";
            }

            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🔙 Назад", "teacher_menu")
                }
            });

            await SendSafeMessageAsync(callbackQuery, studentsText, keyboard, ParseMode.Markdown, cancellationToken);
        }

        private string EscapeMarkdown(string text)
        {
            if (string.IsNullOrEmpty(text))
                return text;
                
            return text
                .Replace("_", "\\_")
                .Replace("*", "\\*")
                .Replace("[", "\\[")
                .Replace("]", "\\]")
                .Replace("(", "\\(")
                .Replace(")", "\\)")
                .Replace("~", "\\~")
                .Replace("`", "\\`")
                .Replace(">", "\\>")
                .Replace("#", "\\#")
                .Replace("+", "\\+")
                .Replace("-", "\\-")
                .Replace("=", "\\=")
                .Replace("|", "\\|")
                .Replace("{", "\\{")
                .Replace("}", "\\}")
                .Replace(".", "\\.")
                .Replace("!", "\\!");
        }

        private async Task SendSafeMessageAsync(CallbackQuery callbackQuery, string text, IReplyMarkup replyMarkup, ParseMode parseMode, CancellationToken cancellationToken)
        {
            try
            {
                await SendMessageAsync(callbackQuery, text, replyMarkup, parseMode, cancellationToken);
            }
            catch (Telegram.Bot.Exceptions.ApiRequestException ex) when (ex.Message.Contains("can't parse entities"))
            {
                _logger.LogWarning($"Ошибка парсинга Markdown, отправляем как обычный текст: {ex.Message}");
                // Если Markdown не парсится, отправляем как обычный текст
                await SendMessageAsync(callbackQuery, text, replyMarkup, null, cancellationToken);
            }
        }

        // Новые методы для редактирования расписания
        private async Task ShowScheduleEditMenuAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null || (!_userService.IsTeacher(user) && !_userService.IsAdmin(user)))
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ У вас нет прав для редактирования расписания.",
                    cancellationToken: cancellationToken);
                return;
            }

            // Сразу показываем список занятий для редактирования
            await ShowScheduleEditListAsync(callbackQuery, cancellationToken);
        }

        private async Task ShowMySchedulesAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null) return;

            var schedules = await _scheduleService.GetSchedulesByTeacherAsync(user.Id);
            
            if (!schedules.Any())
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "📅 У вас нет занятий в расписании.",
                    cancellationToken: cancellationToken);
                return;
            }

            var scheduleText = "📅 **Ваши занятия:**\n\n";
            foreach (var schedule in schedules.Take(10))
            {
                scheduleText += $"🕐 {schedule.StartTime:dd.MM.yyyy HH:mm}\n" +
                              $"📖 {schedule.Title}\n" +
                              $"📚 {schedule.Subject}\n" +
                              $"📍 {schedule.Location}\n\n";
            }

            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                scheduleText,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task DeleteScheduleAsync(CallbackQuery callbackQuery, int scheduleId, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null || (!_userService.IsTeacher(user) && !_userService.IsAdmin(user)))
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ У вас нет прав для удаления занятий.",
                    cancellationToken: cancellationToken);
                return;
            }

            var success = await _scheduleService.DeleteScheduleAsync(scheduleId);
            if (success)
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "✅ Занятие успешно удалено.",
                    cancellationToken: cancellationToken);
            }
            else
            {
            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                "❌ Ошибка при удалении занятия.",
                cancellationToken: cancellationToken);
            }
        }




        // Test Management Methods
        private async Task ShowTestDetailsAsync(CallbackQuery callbackQuery, int testId, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null || !_userService.IsTeacher(user))
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ У вас нет прав для управления тестами.",
                    cancellationToken: cancellationToken);
                return;
            }

            var test = await _testService.GetTestByIdAsync(testId);
            if (test == null || test.CreatedBy != user.Id)
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ Тест не найден или у вас нет прав для его редактирования.",
                    cancellationToken: cancellationToken);
                return;
            }

            var questions = await _context.TestQuestions
                .Where(q => q.TestId == testId)
                .Include(q => q.Answers)
                .ToListAsync();

            var testText = $"📝 **{test.Title}**\n\n";
            
            if (!string.IsNullOrEmpty(test.Description))
                testText += $"📄 {test.Description}\n";
            
            if (!string.IsNullOrEmpty(test.Subject))
                testText += $"📚 {test.Subject}\n";
            
            testText += $"❓ Вопросов: {questions.Count}/{test.QuestionCount}\n";
            
            if (test.TimeLimitMinutes.HasValue)
                testText += $"⏰ Время: {test.TimeLimitMinutes} мин\n";
            
            testText += $"🎯 Проходной балл: {test.PassingScore}%\n";
            testText += $"📅 Создан: {test.CreatedAt:dd.MM.yyyy HH:mm}\n\n";

            if (questions.Any())
            {
                testText += "**Вопросы:**\n";
                for (int i = 0; i < questions.Count; i++)
                {
                    var question = questions[i];
                    testText += $"{i + 1}. {question.QuestionText}\n";
                    if (question.Answers.Any())
                    {
                        foreach (var answer in question.Answers.Take(3))
                        {
                            testText += $"   • {answer.AnswerText}\n";
                        }
                        if (question.Answers.Count > 3)
                            testText += $"   ... и еще {question.Answers.Count - 3} вариантов\n";
                    }
                    testText += "\n";
                }
            }
            else
            {
                testText += "⚠️ В тесте пока нет вопросов.\n";
            }

            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("➕ Добавить вопрос", $"test_add_question_{testId}"),
                    InlineKeyboardButton.WithCallbackData("✏️ Редактировать", $"test_edit_{testId}")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🗑️ Удалить тест", $"test_delete_{testId}"),
                    InlineKeyboardButton.WithCallbackData("📊 Статистика", $"test_stats_{testId}")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🔙 Назад к управлению", "tests_manage")
                }
            });

            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                testText,
                replyMarkup: keyboard,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task ShowAddQuestionFormAsync(CallbackQuery callbackQuery, int testId, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null || !_userService.IsTeacher(user))
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ У вас нет прав для управления тестами.",
                    cancellationToken: cancellationToken);
                return;
            }

            var test = await _testService.GetTestByIdAsync(testId);
            if (test == null || test.CreatedBy != user.Id)
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ Тест не найден или у вас нет прав для его редактирования.",
                    cancellationToken: cancellationToken);
                return;
            }

            await _userService.SetUserStateAsync(user.TelegramId, "adding_question", testId.ToString());

            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🔙 Назад к тесту", $"test_manage_{testId}")
                }
            });

            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                $"➕ **Добавление вопроса к тесту \"{test.Title}\"**\n\n" +
                "Отправьте вопрос в формате:\n" +
                "Текст вопроса\n" +
                "Тип вопроса (MultipleChoice/TrueFalse/ShortAnswer)\n" +
                "Вариант ответа 1\n" +
                "Вариант ответа 2\n" +
                "...\n" +
                "Правильный ответ (номер или текст)\n\n" +
                "**Пример:**\n" +
                "Сколько будет 2+2?\n" +
                "MultipleChoice\n" +
                "3\n" +
                "4\n" +
                "5\n" +
                "6\n" +
                "2",
                replyMarkup: keyboard,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task ShowEditTestFormAsync(CallbackQuery callbackQuery, int testId, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null || !_userService.IsTeacher(user))
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ У вас нет прав для управления тестами.",
                    cancellationToken: cancellationToken);
                return;
            }

            var test = await _testService.GetTestByIdAsync(testId);
            if (test == null || test.CreatedBy != user.Id)
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ Тест не найден или у вас нет прав для его редактирования.",
                    cancellationToken: cancellationToken);
                return;
            }

            await _userService.SetUserStateAsync(user.TelegramId, "editing_test", testId.ToString());

            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🔙 Назад к тесту", $"test_manage_{testId}")
                }
            });

            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                $"✏️ **Редактирование теста \"{test.Title}\"**\n\n" +
                "Отправьте новые данные в формате:\n" +
                "Название теста\n" +
                "Описание (опционально)\n" +
                "Предмет (опционально)\n" +
                "Количество вопросов\n" +
                "Время выполнения (минуты, опционально)\n" +
                "Проходной балл (%)\n\n" +
                "**Текущие данные:**\n" +
                $"Название: {test.Title}\n" +
                $"Описание: {test.Description ?? "Не указано"}\n" +
                $"Предмет: {test.Subject ?? "Не указано"}\n" +
                $"Вопросов: {test.QuestionCount}\n" +
                $"Время: {test.TimeLimitMinutes?.ToString() ?? "Без ограничений"} мин\n" +
                $"Проходной балл: {test.PassingScore}%",
                replyMarkup: keyboard,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task DeleteTestAsync(CallbackQuery callbackQuery, int testId, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null || !_userService.IsTeacher(user))
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ У вас нет прав для управления тестами.",
                    cancellationToken: cancellationToken);
                return;
            }

            var test = await _testService.GetTestByIdAsync(testId);
            if (test == null || test.CreatedBy != user.Id)
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ Тест не найден или у вас нет прав для его удаления.",
                    cancellationToken: cancellationToken);
                return;
            }

            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("✅ Да, удалить", $"test_confirm_delete_{testId}"),
                    InlineKeyboardButton.WithCallbackData("❌ Отмена", $"test_manage_{testId}")
                }
            });

            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                $"⚠️ **Подтверждение удаления**\n\n" +
                $"Вы действительно хотите удалить тест \"{test.Title}\"?\n\n" +
                "⚠️ Это действие нельзя отменить!",
                replyMarkup: keyboard,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task HandleQuestionDataAsync(Message message, Models.User user, CancellationToken cancellationToken)
        {
            _logger.LogInformation($"Обработка данных вопроса от пользователя {user.TelegramId}: {message.Text}");
            try
            {
                var (state, data) = await _userService.GetUserStateAsync(user.TelegramId);
                if (!int.TryParse(data, out int testId))
                {
                    await _botClient.SendTextMessageAsync(
                        message.Chat.Id,
                        "❌ Ошибка: неверный ID теста.",
                        cancellationToken: cancellationToken);
                    await _userService.ClearUserStateAsync(user.TelegramId);
                    return;
                }

                var lines = message.Text!.Split('\n', StringSplitOptions.RemoveEmptyEntries);
                
                if (lines.Length < 3)
                {
                    await _botClient.SendTextMessageAsync(
                        message.Chat.Id,
                        "❌ Неверный формат данных. Пожалуйста, отправьте данные в правильном формате.",
                        cancellationToken: cancellationToken);
                    return;
                }

                var questionText = lines[0].Trim();
                var questionType = lines[1].Trim();
                var answers = lines.Skip(2).Take(lines.Length - 3).ToList();
                var correctAnswer = lines.Last().Trim();

                // Создание вопроса
                var question = new TestQuestion
                {
                    TestId = testId,
                    QuestionText = questionText,
                    Type = questionType,
                    Points = 1,
                    OrderIndex = await _context.TestQuestions.CountAsync(q => q.TestId == testId)
                };

                _context.TestQuestions.Add(question);
                await _context.SaveChangesAsync();

                // Создание ответов
                for (int i = 0; i < answers.Count; i++)
                {
                    var answer = new TestAnswer
                    {
                        QuestionId = question.Id,
                        AnswerText = answers[i].Trim(),
                        IsCorrect = (i + 1).ToString() == correctAnswer || answers[i].Trim() == correctAnswer,
                        OrderIndex = i
                    };
                    _context.TestAnswers.Add(answer);
                }

                await _context.SaveChangesAsync();
                await _userService.ClearUserStateAsync(user.TelegramId);

                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    $"✅ **Вопрос успешно добавлен!**\n\n" +
                    $"📝 {questionText}\n" +
                    $"🔢 Тип: {questionType}\n" +
                    $"📊 Вариантов ответов: {answers.Count}\n" +
                    $"✅ Правильный ответ: {correctAnswer}",
                    parseMode: ParseMode.Markdown,
                    cancellationToken: cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ошибка при обработке данных вопроса");
                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    "❌ Произошла ошибка при добавлении вопроса. Попробуйте еще раз.",
                    cancellationToken: cancellationToken);
            }
        }

        private async Task HandleEditTestDataAsync(Message message, Models.User user, CancellationToken cancellationToken)
        {
            _logger.LogInformation($"Обработка данных редактирования теста от пользователя {user.TelegramId}: {message.Text}");
            try
            {
                var (state, data) = await _userService.GetUserStateAsync(user.TelegramId);
                if (!int.TryParse(data, out int testId))
                {
                    await _botClient.SendTextMessageAsync(
                        message.Chat.Id,
                        "❌ Ошибка: неверный ID теста.",
                        cancellationToken: cancellationToken);
                    await _userService.ClearUserStateAsync(user.TelegramId);
                    return;
                }

                var lines = message.Text!.Split('\n', StringSplitOptions.RemoveEmptyEntries);
                
                if (lines.Length < 1)
                {
                    await _botClient.SendTextMessageAsync(
                        message.Chat.Id,
                        "❌ Неверный формат данных. Пожалуйста, отправьте данные в правильном формате.",
                        cancellationToken: cancellationToken);
                    return;
                }

                var test = await _testService.GetTestByIdAsync(testId);
                if (test == null || test.CreatedBy != user.Id)
                {
                    await _botClient.SendTextMessageAsync(
                        message.Chat.Id,
                        "❌ Тест не найден или у вас нет прав для его редактирования.",
                        cancellationToken: cancellationToken);
                    await _userService.ClearUserStateAsync(user.TelegramId);
                    return;
                }

                // Обновление данных теста
                test.Title = lines[0].Trim();
                test.Description = lines.Length > 1 ? lines[1].Trim() : test.Description;
                test.Subject = lines.Length > 2 ? lines[2].Trim() : test.Subject;

                if (lines.Length > 3 && int.TryParse(lines[3].Trim(), out var questionCount))
                {
                    test.QuestionCount = questionCount;
                }

                if (lines.Length > 4 && int.TryParse(lines[4].Trim(), out var timeLimit))
                {
                    test.TimeLimitMinutes = timeLimit;
                }

                if (lines.Length > 5 && int.TryParse(lines[5].Trim(), out var passingScore))
                {
                    test.PassingScore = passingScore;
                }

                await _testService.UpdateTestAsync(test);
                await _userService.ClearUserStateAsync(user.TelegramId);

                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    $"✅ **Тест успешно обновлен!**\n\n" +
                    $"📝 {test.Title}\n" +
                    $"📄 {test.Description ?? "Без описания"}\n" +
                    $"📚 {test.Subject ?? "Без предмета"}\n" +
                    $"❓ Вопросов: {test.QuestionCount}\n" +
                    $"⏰ Время: {test.TimeLimitMinutes?.ToString() ?? "Без ограничений"} мин\n" +
                    $"🎯 Проходной балл: {test.PassingScore}%",
                    parseMode: ParseMode.Markdown,
                    cancellationToken: cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ошибка при обработке данных редактирования теста");
                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    "❌ Произошла ошибка при редактировании теста. Попробуйте еще раз.",
                    cancellationToken: cancellationToken);
            }
        }

        private async Task ConfirmDeleteTestAsync(CallbackQuery callbackQuery, int testId, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null || !_userService.IsTeacher(user))
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ У вас нет прав для управления тестами.",
                    cancellationToken: cancellationToken);
                return;
            }

            var test = await _testService.GetTestByIdAsync(testId);
            if (test == null || test.CreatedBy != user.Id)
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ Тест не найден или у вас нет прав для его удаления.",
                    cancellationToken: cancellationToken);
                return;
            }

            try
            {
                // Удаление всех связанных данных
                var questions = await _context.TestQuestions.Where(q => q.TestId == testId).ToListAsync();
                foreach (var question in questions)
                {
                    var answers = await _context.TestAnswers.Where(a => a.QuestionId == question.Id).ToListAsync();
                    _context.TestAnswers.RemoveRange(answers);
                }
                _context.TestQuestions.RemoveRange(questions);

                // Удаление результатов теста
                var results = await _context.TestResults.Where(r => r.TestId == testId).ToListAsync();
                _context.TestResults.RemoveRange(results);

                // Удаление сессий теста
                var sessions = await _context.TestSessions.Where(s => s.TestId == testId).ToListAsync();
                _context.TestSessions.RemoveRange(sessions);

                // Удаление самого теста
                _context.Tests.Remove(test);
                await _context.SaveChangesAsync();

                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    $"✅ **Тест \"{test.Title}\" успешно удален!**\n\n" +
                    "Все связанные данные (вопросы, ответы, результаты, сессии) также удалены.",
                    parseMode: ParseMode.Markdown,
                    cancellationToken: cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ошибка при удалении теста");
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ Произошла ошибка при удалении теста. Попробуйте еще раз.",
                    cancellationToken: cancellationToken);
            }
        }

        private async Task HandleChangeRoleCommandAsync(Message message, Models.User user, CancellationToken cancellationToken)
        {
            // Временная команда для изменения роли пользователя
            // Используйте только для тестирования!
            
            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("👨‍🏫 Преподаватель", "role_teacher"),
                    InlineKeyboardButton.WithCallbackData("🎓 Студент", "role_student")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("👑 Администратор", "role_admin")
                }
            });

            await _botClient.SendTextMessageAsync(
                message.Chat.Id,
                "🔧 **Изменение роли пользователя**\n\n" +
                $"Текущая роль: {user.Role}\n\n" +
                "⚠️ **Внимание:** Эта команда только для тестирования!\n" +
                "Выберите новую роль:",
                replyMarkup: keyboard,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task ChangeUserRoleAsync(CallbackQuery callbackQuery, string newRole, CancellationToken cancellationToken)
        {
            try
            {
                var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
                if (user == null)
                {
                    await _botClient.SendTextMessageAsync(
                        callbackQuery.Message!.Chat.Id,
                        "❌ Пользователь не найден.",
                        cancellationToken: cancellationToken);
                    return;
                }

                var oldRole = user.Role;
                user.Role = newRole;
                await _context.SaveChangesAsync();

                var roleEmoji = newRole switch
                {
                    "Teacher" => "👨‍🏫",
                    "Student" => "🎓",
                    "Admin" => "👑",
                    _ => "👤"
                };

                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    $"✅ **Роль успешно изменена!**\n\n" +
                    $"Старая роль: {oldRole}\n" +
                    $"Новая роль: {roleEmoji} {newRole}\n\n" +
                    "🔄 Отправьте `/start` для обновления интерфейса.",
                    parseMode: ParseMode.Markdown,
                    cancellationToken: cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ошибка при изменении роли пользователя");
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ Произошла ошибка при изменении роли. Попробуйте еще раз.",
                    cancellationToken: cancellationToken);
            }
        }

        private async Task ShowTestStatsAsync(CallbackQuery callbackQuery, int testId, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null || !_userService.IsTeacher(user))
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ У вас нет прав для просмотра статистики тестов.",
                    cancellationToken: cancellationToken);
                return;
            }

            var test = await _testService.GetTestByIdAsync(testId);
            if (test == null || test.CreatedBy != user.Id)
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ Тест не найден или у вас нет прав для его просмотра.",
                    cancellationToken: cancellationToken);
                return;
            }

            try
            {
                // Получаем статистику теста
                var questionsCount = await _context.TestQuestions.CountAsync(q => q.TestId == testId);
                var resultsCount = await _context.TestResults.CountAsync(r => r.TestId == testId);
                var avgScore = await _context.TestResults
                    .Where(r => r.TestId == testId)
                    .AverageAsync(r => (double?)r.Percentage) ?? 0;
                var passedCount = await _context.TestResults
                    .CountAsync(r => r.TestId == testId && r.IsPassed);

                var statsText = $"📊 **Статистика теста \"{test.Title}\"**\n\n";
                statsText += $"📝 **Основная информация:**\n";
                statsText += $"• Название: {test.Title}\n";
                statsText += $"• Предмет: {test.Subject ?? "Не указан"}\n";
                statsText += $"• Вопросов: {questionsCount}/{test.QuestionCount}\n";
                statsText += $"• Время: {test.TimeLimitMinutes?.ToString() ?? "Без ограничений"} мин\n";
                statsText += $"• Проходной балл: {test.PassingScore}%\n\n";

                statsText += $"📈 **Статистика прохождений:**\n";
                statsText += $"• Всего прохождений: {resultsCount}\n";
                statsText += $"• Успешно прошли: {passedCount}\n";
                statsText += $"• Средний балл: {avgScore:F1}%\n";
                statsText += $"• Процент успешности: {(resultsCount > 0 ? (double)passedCount / resultsCount * 100 : 0):F1}%\n\n";

                if (resultsCount > 0)
                {
                    var recentResults = await _context.TestResults
                        .Where(r => r.TestId == testId)
                        .Include(r => r.User)
                        .OrderByDescending(r => r.CompletedAt)
                        .Take(5)
                        .ToListAsync();

                    statsText += $"👥 **Последние результаты:**\n";
                    foreach (var result in recentResults)
                    {
                        var status = result.IsPassed ? "✅" : "❌";
                        statsText += $"• {status} {result.User.FirstName}: {result.Percentage:F1}% ({result.CompletedAt:dd.MM.yyyy})\n";
                    }
                }
                else
                {
                    statsText += "📝 Пока никто не проходил этот тест.\n";
                }

                var keyboard = new InlineKeyboardMarkup(new[]
                {
                    new[]
                    {
                        InlineKeyboardButton.WithCallbackData("🔙 Назад к тесту", $"test_manage_{testId}")
                    }
                });

                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    statsText,
                    replyMarkup: keyboard,
                    parseMode: ParseMode.Markdown,
                    cancellationToken: cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ошибка при получении статистики теста");
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ Произошла ошибка при получении статистики. Попробуйте еще раз.",
                    cancellationToken: cancellationToken);
            }
        }

        private async Task ShowScheduleEditListAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            _logger.LogInformation($"📝 Показ списка занятий для редактирования пользователю {callbackQuery.From.Id}");
            
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null || (!_userService.IsTeacher(user) && !_userService.IsAdmin(user)))
            {
                _logger.LogWarning($"❌ Пользователь {callbackQuery.From.Id} не имеет прав для редактирования расписания");
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ У вас нет прав для редактирования расписания.",
                    cancellationToken: cancellationToken);
                return;
            }

            _logger.LogInformation($"Получение занятий для преподавателя {user.Id}");
            var schedules = await _scheduleService.GetSchedulesByTeacherAsync(user.Id);
            _logger.LogInformation($"Найдено занятий: {schedules.Count}");
            
            if (!schedules.Any())
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "📅 У вас нет занятий для редактирования.",
                    cancellationToken: cancellationToken);
                return;
            }

            var keyboardButtons = new List<InlineKeyboardButton[]>();
            
            foreach (var schedule in schedules.Take(10))
            {
                var buttonText = $"🕐 {schedule.StartTime:dd.MM.yyyy HH:mm} - {schedule.Title}";
                if (buttonText.Length > 64) // Telegram limit
                {
                    buttonText = $"🕐 {schedule.StartTime:dd.MM.yyyy} - {schedule.Title}";
                    if (buttonText.Length > 64)
                    {
                        buttonText = $"🕐 {schedule.StartTime:dd.MM.yyyy} - {schedule.Title.Substring(0, 30)}...";
                    }
                }
                
                keyboardButtons.Add(new[] {
                    InlineKeyboardButton.WithCallbackData(buttonText, $"schedule_edit_item_{schedule.Id}")
                });
            }

            // Добавляем кнопки для массовых операций
            keyboardButtons.Add(new[] {
                InlineKeyboardButton.WithCallbackData("📋 Массовые операции", "schedule_bulk_operations")
            });

            keyboardButtons.Add(new[] {
                InlineKeyboardButton.WithCallbackData("🔙 Назад", "admin_schedules")
            });

            var keyboard = new InlineKeyboardMarkup(keyboardButtons);

            _logger.LogInformation($"📝 Отправка списка занятий пользователю {callbackQuery.From.Id}");
            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                "📝 **Выберите занятие для редактирования:**",
                replyMarkup: keyboard,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
            _logger.LogInformation($"✅ Список занятий успешно отправлен пользователю {callbackQuery.From.Id}");
        }

        private async Task ShowScheduleEditFormAsync(CallbackQuery callbackQuery, int scheduleId, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null || (!_userService.IsTeacher(user) && !_userService.IsAdmin(user)))
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ У вас нет прав для редактирования расписания.",
                    cancellationToken: cancellationToken);
                return;
            }

            var schedule = await _scheduleService.GetScheduleByIdAsync(scheduleId);
            if (schedule == null)
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ Занятие не найдено.",
                    cancellationToken: cancellationToken);
                return;
            }

            // Проверяем, что пользователь может редактировать это занятие
            if (schedule.TeacherId != user.Id && !_userService.IsAdmin(user))
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ У вас нет прав для редактирования этого занятия.",
                    cancellationToken: cancellationToken);
                return;
            }

            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("✏️ Изменить название", $"schedule_edit_title_{scheduleId}"),
                    InlineKeyboardButton.WithCallbackData("📝 Изменить описание", $"schedule_edit_desc_{scheduleId}")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🕐 Изменить время", $"schedule_edit_time_{scheduleId}"),
                    InlineKeyboardButton.WithCallbackData("📍 Изменить место", $"schedule_edit_location_{scheduleId}")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("📚 Изменить предмет", $"schedule_edit_subject_{scheduleId}"),
                    InlineKeyboardButton.WithCallbackData("🗑️ Удалить", $"schedule_delete_{scheduleId}")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🔙 Назад", "schedule_edit_list")
                }
            });

            var scheduleText = $"📝 **Редактирование занятия:**\n\n" +
                              $"🕐 **Время:** {schedule.StartTime:dd.MM.yyyy HH:mm} - {schedule.EndTime:dd.MM.yyyy HH:mm}\n" +
                              $"📖 **Название:** {schedule.Title}\n" +
                              $"📄 **Описание:** {schedule.Description ?? "Не указано"}\n" +
                              $"📚 **Предмет:** {schedule.Subject ?? "Не указан"}\n" +
                              $"📍 **Место:** {schedule.Location ?? "Не указано"}\n\n" +
                              $"Выберите, что хотите изменить:";

            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                scheduleText,
                replyMarkup: keyboard,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        // Методы для начала редактирования полей расписания
        private async Task StartEditScheduleTitleAsync(CallbackQuery callbackQuery, int scheduleId, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null || (!_userService.IsTeacher(user) && !_userService.IsAdmin(user)))
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ У вас нет прав для редактирования расписания.",
                    cancellationToken: cancellationToken);
                return;
            }

            var schedule = await _scheduleService.GetScheduleByIdAsync(scheduleId);
            if (schedule == null)
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ Занятие не найдено.",
                    cancellationToken: cancellationToken);
                return;
            }

            await _userService.SetUserStateAsync(callbackQuery.From.Id, "editing_schedule_title", scheduleId.ToString());
            
            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                $"✏️ **Редактирование названия занятия**\n\n" +
                $"Текущее название: {schedule.Title}\n\n" +
                $"Введите новое название:",
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task StartEditScheduleDescriptionAsync(CallbackQuery callbackQuery, int scheduleId, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null || (!_userService.IsTeacher(user) && !_userService.IsAdmin(user)))
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ У вас нет прав для редактирования расписания.",
                    cancellationToken: cancellationToken);
                return;
            }

            var schedule = await _scheduleService.GetScheduleByIdAsync(scheduleId);
            if (schedule == null)
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ Занятие не найдено.",
                    cancellationToken: cancellationToken);
                return;
            }

            await _userService.SetUserStateAsync(callbackQuery.From.Id, "editing_schedule_description", scheduleId.ToString());
            
            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                $"📝 **Редактирование описания занятия**\n\n" +
                $"Текущее описание: {schedule.Description ?? "Не указано"}\n\n" +
                $"Введите новое описание (или отправьте \"-\" для удаления):",
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task StartEditScheduleTimeAsync(CallbackQuery callbackQuery, int scheduleId, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null || (!_userService.IsTeacher(user) && !_userService.IsAdmin(user)))
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ У вас нет прав для редактирования расписания.",
                    cancellationToken: cancellationToken);
                return;
            }

            var schedule = await _scheduleService.GetScheduleByIdAsync(scheduleId);
            if (schedule == null)
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ Занятие не найдено.",
                    cancellationToken: cancellationToken);
                return;
            }

            await _userService.SetUserStateAsync(callbackQuery.From.Id, "editing_schedule_time", scheduleId.ToString());
            
            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                $"🕐 **Редактирование времени занятия**\n\n" +
                $"Текущее время: {schedule.StartTime:dd.MM.yyyy HH:mm} - {schedule.EndTime:dd.MM.yyyy HH:mm}\n\n" +
                $"Введите новое время в формате:\n" +
                $"`Время начала (dd.MM.yyyy HH:mm)\n" +
                $"Время окончания (dd.MM.yyyy HH:mm)`",
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task StartEditScheduleLocationAsync(CallbackQuery callbackQuery, int scheduleId, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null || (!_userService.IsTeacher(user) && !_userService.IsAdmin(user)))
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ У вас нет прав для редактирования расписания.",
                    cancellationToken: cancellationToken);
                return;
            }

            var schedule = await _scheduleService.GetScheduleByIdAsync(scheduleId);
            if (schedule == null)
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ Занятие не найдено.",
                    cancellationToken: cancellationToken);
                return;
            }

            await _userService.SetUserStateAsync(callbackQuery.From.Id, "editing_schedule_location", scheduleId.ToString());
            
            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                $"📍 **Редактирование места проведения**\n\n" +
                $"Текущее место: {schedule.Location ?? "Не указано"}\n\n" +
                $"Введите новое место (или отправьте \"-\" для удаления):",
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task StartEditScheduleSubjectAsync(CallbackQuery callbackQuery, int scheduleId, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null || (!_userService.IsTeacher(user) && !_userService.IsAdmin(user)))
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ У вас нет прав для редактирования расписания.",
                    cancellationToken: cancellationToken);
                return;
            }

            var schedule = await _scheduleService.GetScheduleByIdAsync(scheduleId);
            if (schedule == null)
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ Занятие не найдено.",
                    cancellationToken: cancellationToken);
                return;
            }

            await _userService.SetUserStateAsync(callbackQuery.From.Id, "editing_schedule_subject", scheduleId.ToString());
            
            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                $"📚 **Редактирование предмета занятия**\n\n" +
                $"Текущий предмет: {schedule.Subject ?? "Не указан"}\n\n" +
                $"Введите новый предмет (или отправьте \"-\" для удаления):",
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        // Методы для обработки данных редактирования
        private async Task HandleEditScheduleTitleAsync(Message message, Models.User user, CancellationToken cancellationToken)
        {
            var (state, data) = await _userService.GetUserStateAsync(message.From!.Id);
            if (!int.TryParse(data, out int scheduleId))
            {
                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    "❌ Ошибка: неверный ID занятия.",
                    cancellationToken: cancellationToken);
                await _userService.ClearUserStateAsync(message.From.Id);
                return;
            }

            var schedule = await _scheduleService.GetScheduleByIdAsync(scheduleId);
            if (schedule == null)
            {
                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    "❌ Занятие не найдено.",
                    cancellationToken: cancellationToken);
                await _userService.ClearUserStateAsync(message.From.Id);
                return;
            }

            var newTitle = message.Text?.Trim();
            if (string.IsNullOrEmpty(newTitle) || newTitle.Length > 200)
            {
                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    "❌ Название не может быть пустым или длиннее 200 символов. Попробуйте еще раз:",
                    cancellationToken: cancellationToken);
                return;
            }

            schedule.Title = newTitle;
            await _scheduleService.UpdateScheduleAsync(schedule.Id, schedule);
            await _userService.ClearUserStateAsync(message.From.Id);

            await _botClient.SendTextMessageAsync(
                message.Chat.Id,
                $"✅ Название занятия успешно изменено на: {newTitle}",
                cancellationToken: cancellationToken);
        }

        private async Task HandleEditScheduleDescriptionAsync(Message message, Models.User user, CancellationToken cancellationToken)
        {
            var (state, data) = await _userService.GetUserStateAsync(message.From!.Id);
            if (!int.TryParse(data, out int scheduleId))
            {
                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    "❌ Ошибка: неверный ID занятия.",
                    cancellationToken: cancellationToken);
                await _userService.ClearUserStateAsync(message.From.Id);
                return;
            }

            var schedule = await _scheduleService.GetScheduleByIdAsync(scheduleId);
            if (schedule == null)
            {
                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    "❌ Занятие не найдено.",
                    cancellationToken: cancellationToken);
                await _userService.ClearUserStateAsync(message.From.Id);
                return;
            }

            var newDescription = message.Text?.Trim();
            if (newDescription == "-")
            {
                schedule.Description = null;
            }
            else if (newDescription != null && newDescription.Length > 1000)
            {
                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    "❌ Описание не может быть длиннее 1000 символов. Попробуйте еще раз:",
                    cancellationToken: cancellationToken);
                return;
            }
            else
            {
                schedule.Description = newDescription;
            }

            await _scheduleService.UpdateScheduleAsync(schedule.Id, schedule);
            await _userService.ClearUserStateAsync(message.From.Id);

            await _botClient.SendTextMessageAsync(
                message.Chat.Id,
                $"✅ Описание занятия успешно изменено.",
                cancellationToken: cancellationToken);
        }

        private async Task HandleEditScheduleTimeAsync(Message message, Models.User user, CancellationToken cancellationToken)
        {
            var (state, data) = await _userService.GetUserStateAsync(message.From!.Id);
            if (!int.TryParse(data, out int scheduleId))
            {
                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    "❌ Ошибка: неверный ID занятия.",
                    cancellationToken: cancellationToken);
                await _userService.ClearUserStateAsync(message.From.Id);
                return;
            }

            var schedule = await _scheduleService.GetScheduleByIdAsync(scheduleId);
            if (schedule == null)
            {
                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    "❌ Занятие не найдено.",
                    cancellationToken: cancellationToken);
                await _userService.ClearUserStateAsync(message.From.Id);
                return;
            }

            var lines = message.Text?.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            if (lines == null || lines.Length != 2)
            {
                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    "❌ Неверный формат. Введите время в формате:\n`Время начала (dd.MM.yyyy HH:mm)\nВремя окончания (dd.MM.yyyy HH:mm)`",
                    parseMode: ParseMode.Markdown,
                    cancellationToken: cancellationToken);
                return;
            }

            if (!DateTime.TryParseExact(lines[0].Trim(), "dd.MM.yyyy HH:mm", null, DateTimeStyles.None, out DateTime startTime) ||
                !DateTime.TryParseExact(lines[1].Trim(), "dd.MM.yyyy HH:mm", null, DateTimeStyles.None, out DateTime endTime))
            {
                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    "❌ Неверный формат времени. Используйте формат: dd.MM.yyyy HH:mm\nПопробуйте еще раз:",
                    cancellationToken: cancellationToken);
                return;
            }

            if (endTime <= startTime)
            {
                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    "❌ Время окончания должно быть позже времени начала. Попробуйте еще раз:",
                    cancellationToken: cancellationToken);
                return;
            }

            schedule.StartTime = startTime;
            schedule.EndTime = endTime;
            await _scheduleService.UpdateScheduleAsync(schedule.Id, schedule);
            await _userService.ClearUserStateAsync(message.From.Id);

            await _botClient.SendTextMessageAsync(
                message.Chat.Id,
                $"✅ Время занятия успешно изменено на: {startTime:dd.MM.yyyy HH:mm} - {endTime:dd.MM.yyyy HH:mm}",
                cancellationToken: cancellationToken);
        }

        private async Task HandleEditScheduleLocationAsync(Message message, Models.User user, CancellationToken cancellationToken)
        {
            var (state, data) = await _userService.GetUserStateAsync(message.From!.Id);
            if (!int.TryParse(data, out int scheduleId))
            {
                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    "❌ Ошибка: неверный ID занятия.",
                    cancellationToken: cancellationToken);
                await _userService.ClearUserStateAsync(message.From.Id);
                return;
            }

            var schedule = await _scheduleService.GetScheduleByIdAsync(scheduleId);
            if (schedule == null)
            {
                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    "❌ Занятие не найдено.",
                    cancellationToken: cancellationToken);
                await _userService.ClearUserStateAsync(message.From.Id);
                return;
            }

            var newLocation = message.Text?.Trim();
            if (newLocation == "-")
            {
                schedule.Location = null;
            }
            else if (newLocation != null && newLocation.Length > 200)
            {
                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    "❌ Место не может быть длиннее 200 символов. Попробуйте еще раз:",
                    cancellationToken: cancellationToken);
                return;
            }
            else
            {
                schedule.Location = newLocation;
            }

            await _scheduleService.UpdateScheduleAsync(schedule.Id, schedule);
            await _userService.ClearUserStateAsync(message.From.Id);

            await _botClient.SendTextMessageAsync(
                message.Chat.Id,
                $"✅ Место проведения успешно изменено.",
                cancellationToken: cancellationToken);
        }

        private async Task HandleEditScheduleSubjectAsync(Message message, Models.User user, CancellationToken cancellationToken)
        {
            var (state, data) = await _userService.GetUserStateAsync(message.From!.Id);
            if (!int.TryParse(data, out int scheduleId))
            {
                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    "❌ Ошибка: неверный ID занятия.",
                    cancellationToken: cancellationToken);
                await _userService.ClearUserStateAsync(message.From.Id);
                return;
            }

            var schedule = await _scheduleService.GetScheduleByIdAsync(scheduleId);
            if (schedule == null)
            {
                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    "❌ Занятие не найдено.",
                    cancellationToken: cancellationToken);
                await _userService.ClearUserStateAsync(message.From.Id);
                return;
            }

            var newSubject = message.Text?.Trim();
            if (newSubject == "-")
            {
                schedule.Subject = null;
            }
            else if (newSubject != null && newSubject.Length > 100)
            {
                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    "❌ Предмет не может быть длиннее 100 символов. Попробуйте еще раз:",
                    cancellationToken: cancellationToken);
                return;
            }
            else
            {
                schedule.Subject = newSubject;
            }

            await _scheduleService.UpdateScheduleAsync(schedule.Id, schedule);
            await _userService.ClearUserStateAsync(message.From.Id);

            await _botClient.SendTextMessageAsync(
                message.Chat.Id,
                $"✅ Предмет занятия успешно изменен.",
                cancellationToken: cancellationToken);
        }

        // Методы для улучшенного управления тестами
        private async Task ShowTestSearchFormAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null || !_userService.IsTeacher(user))
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ У вас нет прав для поиска тестов.",
                    cancellationToken: cancellationToken);
                return;
            }

            await _userService.SetUserStateAsync(callbackQuery.From.Id, "searching_tests", "");
            
            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                "🔍 **Поиск тестов**\n\n" +
                "Введите поисковый запрос для поиска по:\n" +
                "• Названию теста\n" +
                "• Описанию\n" +
                "• Предмету\n\n" +
                "Примеры: \"математика\", \"контрольная\", \"алгебра\"",
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task ShowTestSubjectsFilterAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null || !_userService.IsTeacher(user))
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ У вас нет прав для фильтрации тестов.",
                    cancellationToken: cancellationToken);
                return;
            }

            var subjects = await _testService.GetTestSubjectsAsync();
            if (!subjects.Any())
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "📚 Нет доступных предметов для фильтрации.",
                    cancellationToken: cancellationToken);
                return;
            }

            var keyboard = new List<InlineKeyboardButton[]>();
            
            foreach (var subject in subjects.Take(10))
            {
                keyboard.Add(new[]
                {
                    InlineKeyboardButton.WithCallbackData($"📚 {subject}", $"test_filter_subject_{subject}")
                });
            }

            keyboard.Add(new[]
            {
                InlineKeyboardButton.WithCallbackData("🔙 Назад", "test_manage")
            });

            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                "📚 **Фильтр по предметам**\n\nВыберите предмет для просмотра тестов:",
                replyMarkup: new InlineKeyboardMarkup(keyboard),
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task ShowAllTestsStatsAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null || !_userService.IsTeacher(user))
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ У вас нет прав для просмотра статистики.",
                    cancellationToken: cancellationToken);
                return;
            }

            var tests = await _testService.GetTestsByCreatorAsync(user.Id);
            var totalTests = tests.Count;
            var totalQuestions = tests.Sum(t => t.QuestionCount);
            var subjects = tests.Select(t => t.Subject).Where(s => !string.IsNullOrEmpty(s)).Distinct().Count();

            var statsText = $"📊 **Общая статистика тестов**\n\n";
            statsText += $"📝 **Всего тестов:** {totalTests}\n";
            statsText += $"❓ **Всего вопросов:** {totalQuestions}\n";
            statsText += $"📚 **Предметов:** {subjects}\n\n";

            if (tests.Any())
            {
                var recentTests = tests.OrderByDescending(t => t.CreatedAt).Take(5);
                statsText += "📅 **Последние тесты:**\n";
                foreach (var test in recentTests)
                {
                    statsText += $"• {test.Title} ({test.CreatedAt:dd.MM.yyyy})\n";
                }
            }

            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🔙 Назад", "test_manage")
                }
            });

            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                statsText,
                replyMarkup: keyboard,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task ShowAllTestsManagementAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null || !_userService.IsTeacher(user))
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ У вас нет прав для управления тестами.",
                    cancellationToken: cancellationToken);
                return;
            }

            var tests = await _testService.GetTestsByCreatorAsync(user.Id);
            
            if (!tests.Any())
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "📝 У вас нет созданных тестов.",
                    cancellationToken: cancellationToken);
                return;
            }

            var keyboard = new List<InlineKeyboardButton[]>();
            
            foreach (var test in tests)
            {
                var buttonText = $"📝 {test.Title}";
                if (buttonText.Length > 64)
                {
                    buttonText = $"📝 {test.Title.Substring(0, 30)}...";
                }
                
                keyboard.Add(new[]
                {
                    InlineKeyboardButton.WithCallbackData(buttonText, $"test_manage_{test.Id}")
                });
            }

            keyboard.Add(new[]
            {
                InlineKeyboardButton.WithCallbackData("🔙 Назад", "test_manage")
            });

            var testsText = $"📋 **Все тесты ({tests.Count})**\n\n";
            testsText += "Выберите тест для управления:\n\n";

            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                testsText,
                replyMarkup: new InlineKeyboardMarkup(keyboard),
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task HandleTestSearchAsync(Message message, Models.User user, CancellationToken cancellationToken)
        {
            var searchTerm = message.Text?.Trim();
            if (string.IsNullOrEmpty(searchTerm))
            {
                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    "❌ Поисковый запрос не может быть пустым. Попробуйте еще раз:",
                    cancellationToken: cancellationToken);
                return;
            }

            var tests = await _testService.SearchTestsAsync(searchTerm, user.Id);
            await _userService.ClearUserStateAsync(message.From!.Id);

            if (!tests.Any())
            {
                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    $"🔍 По запросу \"{searchTerm}\" ничего не найдено.\n\nПопробуйте изменить поисковый запрос.",
                    cancellationToken: cancellationToken);
                return;
            }

            var keyboard = new List<InlineKeyboardButton[]>();
            
            foreach (var test in tests.Take(10))
            {
                var buttonText = $"📝 {test.Title}";
                if (buttonText.Length > 64)
                {
                    buttonText = $"📝 {test.Title.Substring(0, 30)}...";
                }
                
                keyboard.Add(new[]
                {
                    InlineKeyboardButton.WithCallbackData(buttonText, $"test_manage_{test.Id}")
                });
            }

            keyboard.Add(new[]
            {
                InlineKeyboardButton.WithCallbackData("🔙 Назад к управлению", "test_manage")
            });

            var resultsText = $"🔍 **Результаты поиска по запросу: \"{searchTerm}\"**\n\n";
            resultsText += $"Найдено тестов: {tests.Count}\n\n";

            await _botClient.SendTextMessageAsync(
                message.Chat.Id,
                resultsText,
                replyMarkup: new InlineKeyboardMarkup(keyboard),
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task HandleMaterialSearchAsync(Message message, Models.User user, CancellationToken cancellationToken)
        {
            var searchTerm = message.Text?.Trim();
            if (string.IsNullOrEmpty(searchTerm))
            {
                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    "❌ Поисковый запрос не может быть пустым. Попробуйте еще раз:",
                    cancellationToken: cancellationToken);
                return;
            }

            var materials = await _materialService.SearchMaterialsAsync(searchTerm);
            await _userService.ClearUserStateAsync(message.From!.Id);

            if (!materials.Any())
            {
                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    $"🔍 По запросу \"{searchTerm}\" материалы не найдены.\n\nПопробуйте изменить поисковый запрос.",
                    cancellationToken: cancellationToken);
                return;
            }

            var resultsText = $"🔍 **Результаты поиска по запросу: \"{searchTerm}\"**\n\n";
            resultsText += $"Найдено материалов: {materials.Count}\n\n";

            foreach (var material in materials.Take(10))
            {
                resultsText += $"📄 **{material.Title}**\n";
                if (!string.IsNullOrEmpty(material.Description))
                {
                    resultsText += $"📝 {material.Description}\n";
                }
                resultsText += $"📁 {material.FileName}\n";
                resultsText += $"📅 {material.CreatedAt:dd.MM.yyyy}\n\n";
            }

            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🔙 Назад к материалам", "materials_view")
                }
            });

            await _botClient.SendTextMessageAsync(
                message.Chat.Id,
                resultsText,
                replyMarkup: keyboard,
                cancellationToken: cancellationToken);
        }

        private async Task HandleMaterialUploadAsync(Message message, Models.User user, CancellationToken cancellationToken)
        {
            // Проверяем, что сообщение содержит документ
            if (message.Document == null)
            {
                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    "❌ Пожалуйста, отправьте файл для загрузки.",
                    cancellationToken: cancellationToken);
                return;
            }

            var document = message.Document;
            var caption = message.Caption ?? "";

            // Парсим подпись для получения информации о материале
            var lines = caption.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            var title = lines.Length > 0 ? lines[0].Trim() : document.FileName ?? "Без названия";
            var description = lines.Length > 1 ? lines[1].Trim() : "";
            var subject = lines.Length > 2 ? lines[2].Trim() : "";

            try
            {
                // Создаем папку для файлов, если её нет
                var uploadsPath = Path.Combine(Directory.GetCurrentDirectory(), "uploads");
                if (!Directory.Exists(uploadsPath))
                {
                    Directory.CreateDirectory(uploadsPath);
                }

                // Получаем информацию о файле
                var fileInfo = await _botClient.GetFileAsync(document.FileId, cancellationToken);
                var fileName = $"{Guid.NewGuid()}_{document.FileName}";
                var filePath = Path.Combine(uploadsPath, fileName);

                // Скачиваем файл
                using (var fileStream = new FileStream(filePath, FileMode.Create))
                {
                    await _botClient.DownloadFileAsync(fileInfo.FilePath!, fileStream, cancellationToken);
                }

                // Создаем запись о материале
                var material = new Material
                {
                    Title = title,
                    Description = string.IsNullOrEmpty(description) ? null : description,
                    Subject = string.IsNullOrEmpty(subject) ? null : subject,
                    FileName = document.FileName ?? "unknown",
                    FilePath = filePath,
                    FileSize = document.FileSize ?? 0,
                    MimeType = document.MimeType ?? "application/octet-stream",
                    UploadedBy = user.Id,
                    CreatedAt = DateTime.UtcNow,
                    IsActive = true
                };

                await _materialService.CreateMaterialAsync(material);
                await _userService.ClearUserStateAsync(message.From!.Id);

                var keyboard = new InlineKeyboardMarkup(new[]
                {
                    new[]
                    {
                        InlineKeyboardButton.WithCallbackData("🔙 Назад к материалам", "materials_view")
                    }
                });

                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    $"✅ **Материал успешно загружен!**\n\n" +
                    $"📄 **Название:** {title}\n" +
                    $"📁 **Файл:** {document.FileName}\n" +
                    $"📏 **Размер:** {FormatFileSize(document.FileSize ?? 0)}\n" +
                    $"📅 **Дата:** {DateTime.Now:dd.MM.yyyy HH:mm}",
                    replyMarkup: keyboard,
                    parseMode: ParseMode.Markdown,
                    cancellationToken: cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ошибка при загрузке материала");
                await _userService.ClearUserStateAsync(message.From!.Id);
                
                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    "❌ Произошла ошибка при загрузке файла. Попробуйте еще раз.",
                    cancellationToken: cancellationToken);
            }
        }

        private string FormatFileSize(long bytes)
        {
            string[] sizes = { "B", "KB", "MB", "GB" };
            double len = bytes;
            int order = 0;
            while (len >= 1024 && order < sizes.Length - 1)
            {
                order++;
                len = len / 1024;
            }
            return $"{len:0.##} {sizes[order]}";
        }

        private async Task HandleMaterialDownloadAsync(CallbackQuery callbackQuery, int materialId, CancellationToken cancellationToken)
        {
            try
            {
                var material = await _materialService.GetMaterialByIdAsync(materialId);
                if (material == null)
                {
                    await _botClient.SendTextMessageAsync(
                        callbackQuery.Message!.Chat.Id,
                        "❌ Материал не найден.",
                        cancellationToken: cancellationToken);
                    return;
                }

                // Проверяем, что файл существует
                if (!System.IO.File.Exists(material.FilePath))
                {
                    await _botClient.SendTextMessageAsync(
                        callbackQuery.Message!.Chat.Id,
                        "❌ Файл не найден на сервере.",
                        cancellationToken: cancellationToken);
                    return;
                }

                // Отправляем файл пользователю
                using (var fileStream = new FileStream(material.FilePath, FileMode.Open, FileAccess.Read))
                {
                    var inputFile = new InputFileStream(fileStream, material.FileName);
                    await _botClient.SendDocumentAsync(
                        callbackQuery.Message!.Chat.Id,
                        inputFile,
                        caption: $"📄 **{material.Title}**\n\n" +
                                $"📝 {material.Description}\n" +
                                $"📁 {material.FileName}\n" +
                                $"📏 {FormatFileSize(material.FileSize)}\n" +
                                $"📅 {material.CreatedAt:dd.MM.yyyy}",
                        parseMode: ParseMode.Markdown,
                        cancellationToken: cancellationToken);
                }

                await _botClient.AnswerCallbackQueryAsync(
                    callbackQuery.Id,
                    "✅ Файл отправлен!",
                    cancellationToken: cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Ошибка при скачивании материала {materialId}");
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ Произошла ошибка при скачивании файла.",
                    cancellationToken: cancellationToken);
            }
        }



        // Метод для добавления тестовых тестов
        public async Task AddSampleTestsAsync()
        {
            try
            {
                // Принудительно пересоздаем тестовые тесты
                _logger.LogInformation("🚀 Принудительно пересоздаем тестовые тесты...");

                _logger.LogInformation("🚀 Начинаем добавление тестовых тестов...");
                
                // Удаляем все существующие тесты для полной пересборки
                var existingTests = await _context.Tests.ToListAsync();
                
                if (existingTests.Any())
                {
                    _logger.LogInformation($"Удаляем {existingTests.Count} существующих тестов и связанные данные...");
                    
                    // Удаляем связанные ответы
                    var testIds = existingTests.Select(t => t.Id).ToList();
                    var questions = await _context.TestQuestions.Where(q => testIds.Contains(q.TestId)).ToListAsync();
                    var questionIds = questions.Select(q => q.Id).ToList();
                    var answers = await _context.TestAnswers.Where(a => questionIds.Contains(a.QuestionId)).ToListAsync();
                    
                    if (answers.Any())
                    {
                        _context.TestAnswers.RemoveRange(answers);
                    }
                    
                    if (questions.Any())
                    {
                        _context.TestQuestions.RemoveRange(questions);
                    }
                    
                    _context.Tests.RemoveRange(existingTests);
                    await _context.SaveChangesAsync();
                }

                // Тест 1: Математика - Квадратные уравнения
                var test1 = new Test
                {
                    Title = "Квадратные уравнения",
                    Description = "Тест по решению квадратных уравнений",
                    Subject = "Математика",
                    CreatedBy = 23,
                    CreatedAt = DateTime.UtcNow,
                    IsActive = true,
                    QuestionCount = 5,
                    QuestionTypes = "MultipleChoice,TrueFalse",
                    TimeLimitMinutes = 15,
                    PassingScore = 70
                };

                _context.Tests.Add(test1);
                await _context.SaveChangesAsync();

                // Вопросы для теста 1
                var question1_1 = new TestQuestion
                {
                    TestId = test1.Id,
                    QuestionText = "Квадратное уравнение имеет два различных корня, если дискриминант больше нуля",
                    Type = "TrueFalse",
                    CorrectAnswer = "true",
                    Points = 1,
                    OrderIndex = 1
                };

                var question1_2 = new TestQuestion
                {
                    TestId = test1.Id,
                    QuestionText = "Какая формула используется для нахождения корней квадратного уравнения?",
                    Type = "MultipleChoice",
                    CorrectAnswer = "2",
                    Points = 1,
                    OrderIndex = 2
                };

                var question1_3 = new TestQuestion
                {
                    TestId = test1.Id,
                    QuestionText = "Если дискриминант равен нулю, то уравнение имеет:",
                    Type = "MultipleChoice",
                    CorrectAnswer = "1",
                    Points = 1,
                    OrderIndex = 3
                };

                var question1_4 = new TestQuestion
                {
                    TestId = test1.Id,
                    QuestionText = "Уравнение x² - 4x + 4 = 0 имеет один корень",
                    Type = "TrueFalse",
                    CorrectAnswer = "true",
                    Points = 1,
                    OrderIndex = 4
                };

                var question1_5 = new TestQuestion
                {
                    TestId = test1.Id,
                    QuestionText = "Какое из уравнений является квадратным?",
                    Type = "MultipleChoice",
                    CorrectAnswer = "3",
                    Points = 1,
                    OrderIndex = 5
                };

                _context.TestQuestions.AddRange(question1_1, question1_2, question1_3, question1_4, question1_5);
                await _context.SaveChangesAsync();

                // Ответы для вопроса 1_2 (формула корней)
                var answers1_2 = new[]
                {
                    new TestAnswer { QuestionId = question1_2.Id, AnswerText = "x = (-b ± √(b²-4ac)) / 2a", IsCorrect = true, OrderIndex = 1 },
                    new TestAnswer { QuestionId = question1_2.Id, AnswerText = "x = b ± √(b²-4ac)", IsCorrect = false, OrderIndex = 2 },
                    new TestAnswer { QuestionId = question1_2.Id, AnswerText = "x = (-b + √(b²-4ac)) / a", IsCorrect = false, OrderIndex = 3 },
                    new TestAnswer { QuestionId = question1_2.Id, AnswerText = "x = b / 2a", IsCorrect = false, OrderIndex = 4 }
                };

                // Ответы для вопроса 1_3 (количество корней при D=0)
                var answers1_3 = new[]
                {
                    new TestAnswer { QuestionId = question1_3.Id, AnswerText = "Один корень", IsCorrect = true, OrderIndex = 1 },
                    new TestAnswer { QuestionId = question1_3.Id, AnswerText = "Два корня", IsCorrect = false, OrderIndex = 2 },
                    new TestAnswer { QuestionId = question1_3.Id, AnswerText = "Нет корней", IsCorrect = false, OrderIndex = 3 },
                    new TestAnswer { QuestionId = question1_3.Id, AnswerText = "Бесконечно много корней", IsCorrect = false, OrderIndex = 4 }
                };

                // Ответы для вопроса 1_5 (какое уравнение квадратное)
                var answers1_5 = new[]
                {
                    new TestAnswer { QuestionId = question1_5.Id, AnswerText = "2x + 3 = 0", IsCorrect = false, OrderIndex = 1 },
                    new TestAnswer { QuestionId = question1_5.Id, AnswerText = "x³ + 2x + 1 = 0", IsCorrect = false, OrderIndex = 2 },
                    new TestAnswer { QuestionId = question1_5.Id, AnswerText = "x² - 5x + 6 = 0", IsCorrect = true, OrderIndex = 3 },
                    new TestAnswer { QuestionId = question1_5.Id, AnswerText = "1/x + 2 = 0", IsCorrect = false, OrderIndex = 4 }
                };

                _context.TestAnswers.AddRange(answers1_2.Concat(answers1_3).Concat(answers1_5));
                await _context.SaveChangesAsync();

                // Тест 2: Физика - Основы механики
                var test2 = new Test
                {
                    Title = "Основы механики",
                    Description = "Тест по основам механики: скорость, ускорение, сила",
                    Subject = "Физика",
                    CreatedBy = 23,
                    CreatedAt = DateTime.UtcNow,
                    IsActive = true,
                    QuestionCount = 4,
                    QuestionTypes = "MultipleChoice,TrueFalse",
                    TimeLimitMinutes = 20,
                    PassingScore = 75
                };

                _context.Tests.Add(test2);
                await _context.SaveChangesAsync();

                // Вопросы для теста 2
                var question2_1 = new TestQuestion
                {
                    TestId = test2.Id,
                    QuestionText = "Скорость - это векторная величина",
                    Type = "TrueFalse",
                    CorrectAnswer = "true",
                    Points = 1,
                    OrderIndex = 1
                };

                var question2_2 = new TestQuestion
                {
                    TestId = test2.Id,
                    QuestionText = "Какая формула описывает второй закон Ньютона?",
                    Type = "MultipleChoice",
                    CorrectAnswer = "1",
                    Points = 2,
                    OrderIndex = 2
                };

                var question2_3 = new TestQuestion
                {
                    TestId = test2.Id,
                    QuestionText = "Ускорение свободного падения на Земле составляет примерно 9.8 м/с²",
                    Type = "TrueFalse",
                    CorrectAnswer = "true",
                    Points = 1,
                    OrderIndex = 3
                };

                var question2_4 = new TestQuestion
                {
                    TestId = test2.Id,
                    QuestionText = "Что происходит с кинетической энергией тела при увеличении его скорости в 2 раза?",
                    Type = "MultipleChoice",
                    CorrectAnswer = "2",
                    Points = 2,
                    OrderIndex = 4
                };

                _context.TestQuestions.AddRange(question2_1, question2_2, question2_3, question2_4);
                await _context.SaveChangesAsync();

                // Ответы для вопроса 2_2 (второй закон Ньютона)
                var answers2_2 = new[]
                {
                    new TestAnswer { QuestionId = question2_2.Id, AnswerText = "F = ma", IsCorrect = true, OrderIndex = 1 },
                    new TestAnswer { QuestionId = question2_2.Id, AnswerText = "F = mv", IsCorrect = false, OrderIndex = 2 },
                    new TestAnswer { QuestionId = question2_2.Id, AnswerText = "F = m/a", IsCorrect = false, OrderIndex = 3 },
                    new TestAnswer { QuestionId = question2_2.Id, AnswerText = "F = ma²", IsCorrect = false, OrderIndex = 4 }
                };

                // Ответы для вопроса 2_4 (кинетическая энергия)
                var answers2_4 = new[]
                {
                    new TestAnswer { QuestionId = question2_4.Id, AnswerText = "Увеличивается в 2 раза", IsCorrect = false, OrderIndex = 1 },
                    new TestAnswer { QuestionId = question2_4.Id, AnswerText = "Увеличивается в 4 раза", IsCorrect = true, OrderIndex = 2 },
                    new TestAnswer { QuestionId = question2_4.Id, AnswerText = "Увеличивается в 8 раз", IsCorrect = false, OrderIndex = 3 },
                    new TestAnswer { QuestionId = question2_4.Id, AnswerText = "Остается неизменной", IsCorrect = false, OrderIndex = 4 }
                };

                _context.TestAnswers.AddRange(answers2_2.Concat(answers2_4));
                await _context.SaveChangesAsync();

                // Тест 3: Информатика - Основы программирования
                var test3 = new Test
                {
                    Title = "Основы программирования",
                    Description = "Тест по основам программирования на C#",
                    Subject = "Информатика",
                    CreatedBy = 23,
                    CreatedAt = DateTime.UtcNow,
                    IsActive = true,
                    QuestionCount = 6,
                    QuestionTypes = "MultipleChoice,TrueFalse",
                    TimeLimitMinutes = 25,
                    PassingScore = 80
                };

                _context.Tests.Add(test3);
                await _context.SaveChangesAsync();

                // Вопросы для теста 3
                var question3_1 = new TestQuestion
                {
                    TestId = test3.Id,
                    QuestionText = "C# - это объектно-ориентированный язык программирования",
                    Type = "TrueFalse",
                    CorrectAnswer = "true",
                    Points = 1,
                    OrderIndex = 1
                };

                var question3_2 = new TestQuestion
                {
                    TestId = test3.Id,
                    QuestionText = "Какое ключевое слово используется для объявления переменной в C#?",
                    Type = "MultipleChoice",
                    CorrectAnswer = "2",
                    Points = 1,
                    OrderIndex = 2
                };

                var question3_3 = new TestQuestion
                {
                    TestId = test3.Id,
                    QuestionText = "В C# все типы данных наследуются от System.Object",
                    Type = "TrueFalse",
                    CorrectAnswer = "true",
                    Points = 1,
                    OrderIndex = 3
                };

                var question3_4 = new TestQuestion
                {
                    TestId = test3.Id,
                    QuestionText = "Что такое компилятор?",
                    Type = "MultipleChoice",
                    CorrectAnswer = "1",
                    Points = 2,
                    OrderIndex = 4
                };

                var question3_5 = new TestQuestion
                {
                    TestId = test3.Id,
                    QuestionText = "В C# можно создавать множественное наследование классов",
                    Type = "TrueFalse",
                    CorrectAnswer = "false",
                    Points = 1,
                    OrderIndex = 5
                };

                var question3_6 = new TestQuestion
                {
                    TestId = test3.Id,
                    QuestionText = "Какой тип данных используется для хранения целых чисел в C#?",
                    Type = "MultipleChoice",
                    CorrectAnswer = "3",
                    Points = 1,
                    OrderIndex = 6
                };

                _context.TestQuestions.AddRange(question3_1, question3_2, question3_3, question3_4, question3_5, question3_6);
                await _context.SaveChangesAsync();

                // Ответы для вопроса 3_2 (ключевое слово для переменной)
                var answers3_2 = new[]
                {
                    new TestAnswer { QuestionId = question3_2.Id, AnswerText = "variable", IsCorrect = false, OrderIndex = 1 },
                    new TestAnswer { QuestionId = question3_2.Id, AnswerText = "var", IsCorrect = true, OrderIndex = 2 },
                    new TestAnswer { QuestionId = question3_2.Id, AnswerText = "int", IsCorrect = false, OrderIndex = 3 },
                    new TestAnswer { QuestionId = question3_2.Id, AnswerText = "string", IsCorrect = false, OrderIndex = 4 }
                };

                // Ответы для вопроса 3_4 (что такое компилятор)
                var answers3_4 = new[]
                {
                    new TestAnswer { QuestionId = question3_4.Id, AnswerText = "Программа, переводящая исходный код в машинный код", IsCorrect = true, OrderIndex = 1 },
                    new TestAnswer { QuestionId = question3_4.Id, AnswerText = "Программа для отладки кода", IsCorrect = false, OrderIndex = 2 },
                    new TestAnswer { QuestionId = question3_4.Id, AnswerText = "Текстовый редактор", IsCorrect = false, OrderIndex = 3 },
                    new TestAnswer { QuestionId = question3_4.Id, AnswerText = "База данных", IsCorrect = false, OrderIndex = 4 }
                };

                // Ответы для вопроса 3_6 (тип данных для целых чисел)
                var answers3_6 = new[]
                {
                    new TestAnswer { QuestionId = question3_6.Id, AnswerText = "string", IsCorrect = false, OrderIndex = 1 },
                    new TestAnswer { QuestionId = question3_6.Id, AnswerText = "bool", IsCorrect = false, OrderIndex = 2 },
                    new TestAnswer { QuestionId = question3_6.Id, AnswerText = "int", IsCorrect = true, OrderIndex = 3 },
                    new TestAnswer { QuestionId = question3_6.Id, AnswerText = "float", IsCorrect = false, OrderIndex = 4 }
                };

                _context.TestAnswers.AddRange(answers3_2.Concat(answers3_4).Concat(answers3_6));
                await _context.SaveChangesAsync();

                _logger.LogInformation("✅ Успешно добавлено 3 тестовых теста:");
                _logger.LogInformation("📚 Математика - Квадратные уравнения (5 вопросов)");
                _logger.LogInformation("🔬 Физика - Основы механики (4 вопроса)");
                _logger.LogInformation("💻 Информатика - Основы программирования (6 вопросов)");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ Ошибка при добавлении тестов");
                throw;
            }
        }

        // Массовые операции с расписанием
        private async Task ShowBulkOperationsMenuAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null || (!_userService.IsTeacher(user) && !_userService.IsAdmin(user)))
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ У вас нет прав для массовых операций с расписанием.",
                    cancellationToken: cancellationToken);
                return;
            }

            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("📋 Выбрать занятия", "schedule_bulk_select"),
                    InlineKeyboardButton.WithCallbackData("📅 Копировать занятие", "schedule_bulk_copy")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🔄 Дублировать занятие", "schedule_bulk_duplicate"),
                    InlineKeyboardButton.WithCallbackData("✏️ Массовое редактирование", "schedule_bulk_edit")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🗑️ Массовое удаление", "schedule_bulk_delete")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🔙 Назад", "schedule_edit_list")
                }
            });

            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                "📋 **Массовые операции с расписанием**\n\nВыберите операцию:",
                replyMarkup: keyboard,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task ShowBulkSelectSchedulesAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null) return;

            var schedules = await _scheduleService.GetSchedulesByTeacherAsync(user.Id);
            if (!schedules.Any())
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "📅 У вас нет занятий для выбора.",
                    cancellationToken: cancellationToken);
                return;
            }

            var keyboardButtons = new List<InlineKeyboardButton[]>();
            
            foreach (var schedule in schedules.Take(10))
            {
                var buttonText = $"🕐 {schedule.StartTime:dd.MM.yyyy HH:mm} - {schedule.Title}";
                if (buttonText.Length > 64)
                {
                    buttonText = $"🕐 {schedule.StartTime:dd.MM.yyyy} - {schedule.Title.Substring(0, 30)}...";
                }
                
                keyboardButtons.Add(new[] {
                    InlineKeyboardButton.WithCallbackData(buttonText, $"schedule_bulk_toggle_{schedule.Id}")
                });
            }

            keyboardButtons.Add(new[] {
                InlineKeyboardButton.WithCallbackData("✅ Подтвердить выбор", "schedule_bulk_confirm"),
                InlineKeyboardButton.WithCallbackData("❌ Отменить", "schedule_bulk_cancel")
            });

            keyboardButtons.Add(new[] {
                InlineKeyboardButton.WithCallbackData("🔙 Назад", "schedule_bulk_operations")
            });

            var keyboard = new InlineKeyboardMarkup(keyboardButtons);

            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                "📋 **Выберите занятия для массовых операций:**\n\nНажмите на занятия для выбора/отмены выбора:",
                replyMarkup: keyboard,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task ShowBulkCopyFormAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null) return;

            var schedules = await _scheduleService.GetSchedulesByTeacherAsync(user.Id);
            if (!schedules.Any())
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "📅 У вас нет занятий для копирования.",
                    cancellationToken: cancellationToken);
                return;
            }

            var keyboardButtons = new List<InlineKeyboardButton[]>();
            
            foreach (var schedule in schedules.Take(10))
            {
                var buttonText = $"🕐 {schedule.StartTime:dd.MM.yyyy HH:mm} - {schedule.Title}";
                if (buttonText.Length > 64)
                {
                    buttonText = $"🕐 {schedule.StartTime:dd.MM.yyyy} - {schedule.Title.Substring(0, 30)}...";
                }
                
                keyboardButtons.Add(new[] {
                    InlineKeyboardButton.WithCallbackData(buttonText, $"schedule_copy_select_{schedule.Id}")
                });
            }

            keyboardButtons.Add(new[] {
                InlineKeyboardButton.WithCallbackData("🔙 Назад", "schedule_bulk_operations")
            });

            var keyboard = new InlineKeyboardMarkup(keyboardButtons);

            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                "📅 **Выберите занятие для копирования:**",
                replyMarkup: keyboard,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        // Экспорт/импорт данных
        private async Task ShowExportMenuAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null || (!_userService.IsTeacher(user) && !_userService.IsAdmin(user)))
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ У вас нет прав для экспорта данных.",
                    cancellationToken: cancellationToken);
                return;
            }

            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("📅 Экспорт расписания (CSV)", "export_schedules_csv"),
                    InlineKeyboardButton.WithCallbackData("📝 Экспорт тестов (CSV)", "export_tests_csv")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("📊 Экспорт результатов (CSV)", "export_results_csv"),
                    InlineKeyboardButton.WithCallbackData("📦 Экспорт всех данных (ZIP)", "export_all_zip")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🔙 Назад", "teacher_panel")
                }
            });

            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                "📤 **Экспорт данных**\n\nВыберите формат экспорта:",
                replyMarkup: keyboard,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task ShowImportMenuAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null || (!_userService.IsTeacher(user) && !_userService.IsAdmin(user)))
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ У вас нет прав для импорта данных.",
                    cancellationToken: cancellationToken);
                return;
            }

            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("📅 Импорт расписания (CSV)", "import_schedules_csv"),
                    InlineKeyboardButton.WithCallbackData("📝 Импорт тестов (CSV)", "import_tests_csv")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("📦 Импорт из архива (ZIP)", "import_zip"),
                    InlineKeyboardButton.WithCallbackData("📄 Импорт из JSON", "import_json")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🔙 Назад", "teacher_panel")
                }
            });

            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                "📥 **Импорт данных**\n\nВыберите формат импорта:\n\n⚠️ **Внимание:** Импорт заменит существующие данные!",
                replyMarkup: keyboard,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        // Управление ролями пользователей
        private async Task ChangeUserRoleByIdAsync(CallbackQuery callbackQuery, int userId, string newRole, CancellationToken cancellationToken)
        {
            var currentUser = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (currentUser == null || !_userService.IsAdmin(currentUser))
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ У вас нет прав для изменения ролей.",
                    cancellationToken: cancellationToken);
                return;
            }

            var targetUser = await _userService.GetUserByIdAsync(userId);
            if (targetUser == null)
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ Пользователь не найден.",
                    cancellationToken: cancellationToken);
                return;
            }

            var success = await _userService.ChangeUserRoleByIdAsync(userId, newRole);
            if (success)
            {
                var roleIcon = newRole switch
                {
                    "Admin" => "👑",
                    "Teacher" => "👨‍🏫",
                    "Student" => "🎓",
                    _ => "👤"
                };

                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    $"✅ Роль пользователя **{targetUser.FirstName} {targetUser.LastName}** изменена на {roleIcon} **{newRole}**",
                    parseMode: ParseMode.Markdown,
                    cancellationToken: cancellationToken);

                // Уведомляем пользователя об изменении роли
                try
                {
                    await _botClient.SendTextMessageAsync(
                        targetUser.TelegramId,
                        $"🔔 **Ваша роль изменена!**\n\nНовая роль: {roleIcon} **{newRole}**\n\nПерезапустите бота командой /start для обновления интерфейса.",
                        parseMode: ParseMode.Markdown,
                        cancellationToken: cancellationToken);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning($"Не удалось отправить уведомление пользователю {targetUser.TelegramId}: {ex.Message}");
                }
            }
            else
            {
                await _botClient.SendTextMessageAsync(
                    callbackQuery.Message!.Chat.Id,
                    "❌ Не удалось изменить роль пользователя.",
                    cancellationToken: cancellationToken);
            }
        }

        private async Task ShowUserSearchFormAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            await _userService.SetUserStateAsync(callbackQuery.From.Id, "searching_users");

            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                "🔍 **Поиск пользователей**\n\nВведите имя, фамилию или username пользователя для поиска:",
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task ShowRoleStatsAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var adminCount = await _userService.GetUsersByRoleAsync("Admin");
            var teacherCount = await _userService.GetUsersByRoleAsync("Teacher");
            var studentCount = await _userService.GetUsersByRoleAsync("Student");

            var statsText = "📊 **Статистика ролей:**\n\n" +
                           $"👑 **Администраторы:** {adminCount.Count}\n" +
                           $"👨‍🏫 **Преподаватели:** {teacherCount.Count}\n" +
                           $"🎓 **Студенты:** {studentCount.Count}\n\n" +
                           $"📈 **Всего пользователей:** {adminCount.Count + teacherCount.Count + studentCount.Count}";

            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🔙 Назад", "admin_users_back")
                }
            });

            await _botClient.SendTextMessageAsync(
                callbackQuery.Message!.Chat.Id,
                statsText,
                replyMarkup: keyboard,
                parseMode: ParseMode.Markdown,
                cancellationToken: cancellationToken);
        }

        private async Task HandleUserSearchAsync(Message message, CancellationToken cancellationToken)
        {
            var searchTerm = message.Text?.Trim();
            if (string.IsNullOrEmpty(searchTerm))
            {
                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    "❌ Введите поисковый запрос.",
                    cancellationToken: cancellationToken);
                return;
            }

            var users = await _userService.SearchUsersAsync(searchTerm);
            await _userService.ClearUserStateAsync(message.From!.Id);

            if (!users.Any())
            {
                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    "❌ Пользователи не найдены.",
                    cancellationToken: cancellationToken);
                return;
            }

            var usersText = "🔍 **Результаты поиска:**\n\n";
            var keyboardButtons = new List<InlineKeyboardButton[]>();

            foreach (var user in users.Take(10))
            {
                var roleIcon = user.Role switch
                {
                    "Admin" => "👑",
                    "Teacher" => "👨‍🏫",
                    "Student" => "🎓",
                    _ => "👤"
                };

                usersText += $"{roleIcon} {user.FirstName} {user.LastName}\n" +
                           $"Роль: {user.Role}\n" +
                           $"Telegram: @{user.Username}\n\n";

                // Кнопки изменения ролей убраны для упрощения интерфейса
            }

            keyboardButtons.Add(new[]
            {
                InlineKeyboardButton.WithCallbackData("🔙 Назад", "admin_users")
            });

            var keyboard = new InlineKeyboardMarkup(keyboardButtons);

            await _botClient.SendTextMessageAsync(
                message.Chat.Id,
                usersText,
                replyMarkup: keyboard,
                cancellationToken: cancellationToken);
        }

        // Вспомогательные методы для отправки сообщений
        private async Task SendMessageAsync(long chatId, string text, IReplyMarkup? replyMarkup = null, ParseMode? parseMode = null, CancellationToken cancellationToken = default)
        {
            await _messageManagementService.SendMessageWithAutoDeleteAsync(chatId, text, replyMarkup, parseMode, cancellationToken);
        }

        private async Task SendMessageAsync(CallbackQuery callbackQuery, string text, IReplyMarkup? replyMarkup = null, ParseMode? parseMode = null, CancellationToken cancellationToken = default)
        {
            await _messageManagementService.SendMessageWithCallbackAsync(callbackQuery, text, replyMarkup, parseMode, cancellationToken);
        }

        private async Task SendPersistentMessageAsync(long chatId, string text, IReplyMarkup? replyMarkup = null, ParseMode? parseMode = null, CancellationToken cancellationToken = default)
        {
            await _messageManagementService.SendPersistentMessageAsync(chatId, text, replyMarkup, parseMode, cancellationToken);
        }

        // Студенческие функции
        private async Task ShowStudentProgressAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null) return;

            // Получаем статистику по тестам студента
            var testResults = await _context.TestResults
                .Where(tr => tr.UserId == user.Id)
                .Include(tr => tr.Test)
                .OrderByDescending(tr => tr.CompletedAt)
                .ToListAsync();

            var totalTests = testResults.Count;
            var passedTests = testResults.Count(tr => tr.IsPassed);
            var averageScore = testResults.Any() ? testResults.Average(tr => tr.Percentage) : 0;
            var bestScore = testResults.Any() ? testResults.Max(tr => tr.Percentage) : 0;

            var progressText = $"📊 **Ваш академический прогресс**\n\n" +
                              $"📈 **Общая статистика:**\n" +
                              $"• Всего пройдено тестов: {totalTests}\n" +
                              $"• Успешно сдано: {passedTests}\n" +
                              $"• Средний балл: {averageScore:F1}%\n" +
                              $"• Лучший результат: {bestScore:F1}%\n\n";

            if (testResults.Any())
            {
                progressText += "📝 **Последние результаты:**\n";
                foreach (var result in testResults.Take(5))
                {
                    var status = result.IsPassed ? "✅" : "❌";
                    var grade = result.Grade ?? "N/A";
                    progressText += $"{status} {result.Test.Title}: {result.Percentage:F1}% ({grade})\n";
                }
            }

            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("📊 Детальная статистика", "student_detailed_stats"),
                    InlineKeyboardButton.WithCallbackData("📈 График прогресса", "student_progress_chart")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🏆 Достижения", "student_achievements")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🔙 Назад", "main_menu")
                }
            });

            await SendMessageAsync(callbackQuery, progressText, keyboard, ParseMode.Markdown, cancellationToken);
        }

        private async Task ShowStudentSettingsAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null) return;

            var settingsText = $"⚙️ **Настройки профиля**\n\n" +
                              $"👤 **Личная информация:**\n" +
                              $"• Имя: {user.FirstName} {user.LastName}\n" +
                              $"• Username: @{user.Username}\n" +
                              $"• Роль: {user.Role}\n" +
                              $"• Дата регистрации: {user.CreatedAt:dd.MM.yyyy}\n\n" +
                              $"🔔 **Уведомления:**\n" +
                              $"• О занятиях: Включены\n" +
                              $"• О тестах: Включены\n" +
                              $"• О напоминаниях: Включены\n\n" +
                              $"🎯 **Персональные предпочтения:**\n" +
                              $"• Язык интерфейса: Русский\n" +
                              $"• Часовой пояс: UTC+3\n" +
                              $"• Формат времени: 24 часа";

            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🔔 Настройки уведомлений", "student_notification_settings"),
                    InlineKeyboardButton.WithCallbackData("🌍 Язык и время", "student_language_settings")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("👤 Редактировать профиль", "student_edit_profile"),
                    InlineKeyboardButton.WithCallbackData("🔒 Безопасность", "student_security")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🔙 Назад", "main_menu")
                }
            });

            await SendMessageAsync(callbackQuery, settingsText, keyboard, ParseMode.Markdown, cancellationToken);
        }

        // Предварительный просмотр ролей
        private async Task ShowRolePreviewAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var previewText = "🎭 **Предварительный просмотр ролей**\n\n" +
                             "Выберите роль для предварительного просмотра её возможностей:\n\n" +
                             "**🎓 Студент** - Основной пользователь образовательного контента\n" +
                             "**👨‍🏫 Преподаватель** - Создание и управление учебными материалами\n" +
                             "**👑 Администратор** - Управление системой и пользователями";

            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🎓 Просмотр как Студент", "role_preview_student"),
                    InlineKeyboardButton.WithCallbackData("👨‍🏫 Просмотр как Преподаватель", "role_preview_teacher")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("👑 Просмотр как Администратор", "role_preview_admin")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🔄 Переключиться на роль", "role_switch_menu")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🔙 Назад", "admin")
                }
            });

            await SendMessageAsync(callbackQuery, previewText, keyboard, ParseMode.Markdown, cancellationToken);
        }

        // Переключение ролей
        private async Task ShowRoleSwitchMenuAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var switchText = "🔄 **Переключение ролей**\n\n" +
                            "⚠️ **Внимание:** Переключение ролей доступно только администраторам!\n\n" +
                            "Выберите роль для переключения:";

            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🎓 Переключиться на Студента", "role_switch_student"),
                    InlineKeyboardButton.WithCallbackData("👨‍🏫 Переключиться на Преподавателя", "role_switch_teacher")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("👑 Вернуться к Администратору", "role_switch_admin")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🔙 Назад", "admin_role_preview")
                }
            });

            await SendMessageAsync(callbackQuery, switchText, keyboard, ParseMode.Markdown, cancellationToken);
        }

        // Предварительный просмотр роли Студент
        private async Task ShowStudentRolePreviewAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var studentText = "🎓 **Роль: Студент**\n\n" +
                             "**Основные возможности:**\n" +
                             "• 📅 Просмотр расписания занятий\n" +
                             "• 📚 Доступ к учебным материалам\n" +
                             "• 📝 Прохождение тестов и опросов\n" +
                             "• 📊 Просмотр академического прогресса\n" +
                             "• ⏰ Управление личными напоминаниями\n" +
                             "• ⚙️ Настройки профиля\n\n" +
                             "**Академический прогресс:**\n" +
                             "• Общая статистика по тестам\n" +
                             "• Средний балл и лучший результат\n" +
                             "• История последних результатов\n" +
                             "• Детальная статистика по предметам\n\n" +
                             "**Персональные настройки:**\n" +
                             "• Настройки уведомлений\n" +
                             "• Язык интерфейса и часовой пояс\n" +
                             "• Редактирование профиля";

            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🔄 Переключиться на Студента", "role_switch_student")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🔙 Назад", "admin_role_preview")
                }
            });

            await SendMessageAsync(callbackQuery, studentText, keyboard, ParseMode.Markdown, cancellationToken);
        }

        // Предварительный просмотр роли Преподаватель
        private async Task ShowTeacherRolePreviewAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var teacherText = "👨‍🏫 **Роль: Преподаватель**\n\n" +
                             "**Основные возможности:**\n" +
                             "• 📅 Управление расписанием занятий\n" +
                             "• 📚 Загрузка учебных материалов\n" +
                             "• 📝 Создание и управление тестами\n" +
                             "• 👥 Мониторинг результатов студентов\n" +
                             "• 📊 Статистика и аналитика\n" +
                             "• 🎯 Управление студентами\n\n" +
                             "**Мониторинг студентов:**\n" +
                             "• Результаты тестов по студентам\n" +
                             "• Статистика посещаемости\n" +
                             "• Анализ прогресса обучения\n" +
                             "• Управление группами студентов\n\n" +
                             "**Создание контента:**\n" +
                             "• Создание тестов и вопросов\n" +
                             "• Загрузка учебных материалов\n" +
                             "• Настройка расписания\n" +
                             "• Управление курсами";

            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🔄 Переключиться на Преподавателя", "role_switch_teacher")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🔙 Назад", "admin_role_preview")
                }
            });

            await SendMessageAsync(callbackQuery, teacherText, keyboard, ParseMode.Markdown, cancellationToken);
        }

        // Предварительный просмотр роли Администратор
        private async Task ShowAdminRolePreviewAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var adminText = "👑 **Роль: Администратор**\n\n" +
                           "**Основные возможности:**\n" +
                           "• 👥 Управление пользователями\n" +
                           "• 🔧 Настройка системных параметров\n" +
                           "• 📊 Мониторинг работоспособности\n" +
                           "• 💾 Резервное копирование данных\n" +
                           "• 📈 Анализ статистики использования\n" +
                           "• 🎭 Предварительный просмотр ролей\n\n" +
                           "**Управление пользователями:**\n" +
                           "• Создание и редактирование пользователей\n" +
                           "• Назначение и изменение ролей\n" +
                           "• Управление правами доступа\n" +
                           "• Мониторинг активности пользователей\n\n" +
                           "**Системное администрирование:**\n" +
                           "• Настройка параметров системы\n" +
                           "• Мониторинг производительности\n" +
                           "• Управление резервными копиями\n" +
                           "• Анализ логов и ошибок";

            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🔄 Переключиться на Администратора", "role_switch_admin")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🔙 Назад", "admin_role_preview")
                }
            });

            await SendMessageAsync(callbackQuery, adminText, keyboard, ParseMode.Markdown, cancellationToken);
        }

        // Переключение на роль
        private async Task SwitchToRoleAsync(CallbackQuery callbackQuery, string newRole, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null)
            {
                await SendMessageAsync(callbackQuery, "❌ Пользователь не найден.", cancellationToken: cancellationToken);
                return;
            }

            // Проверяем, что пользователь является администратором
            if (!_userService.IsAdmin(user))
            {
                await SendMessageAsync(callbackQuery, "❌ Переключение ролей доступно только администраторам!", cancellationToken: cancellationToken);
                return;
            }

            var oldRole = user.Role;
            user.Role = newRole;
            await _context.SaveChangesAsync();

            var roleEmoji = newRole switch
            {
                "Student" => "🎓",
                "Teacher" => "👨‍🏫",
                "Admin" => "👑",
                _ => "👤"
            };

            var successText = $"✅ **Роль успешно изменена!**\n\n" +
                             $"Старая роль: {oldRole}\n" +
                             $"Новая роль: {roleEmoji} {newRole}\n\n" +
                             "🔄 Отправьте `/start` для обновления интерфейса.";

            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🔄 Обновить интерфейс", "main_menu")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🔙 Назад к просмотру ролей", "admin_role_preview")
                }
            });

            await SendMessageAsync(callbackQuery, successText, keyboard, ParseMode.Markdown, cancellationToken);
        }

        // Показ помощи
        private async Task ShowHelpViewAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var helpText = "❓ **Справка и поддержка**\n\n" +
                          "**🚀 Основные команды:**\n" +
                          "• `/start` - Главное меню\n" +
                          "• `/schedule` - Расписание занятий\n" +
                          "• `/materials` - Учебные материалы\n" +
                          "• `/tests` - Тесты и экзамены\n" +
                          "• `/reminders` - Напоминания\n" +
                          "• `/help` - Эта справка\n\n" +
                          "**📱 Как пользоваться ботом:**\n" +
                          "1. **Выберите функцию** из главного меню\n" +
                          "2. **Следуйте инструкциям** бота\n" +
                          "3. **Используйте кнопки** для навигации\n" +
                          "4. **Отправьте `/start`** для возврата в главное меню\n\n" +
                          "**📚 Доступные функции:**\n" +
                          "• **📅 Расписание** - просмотр занятий и событий\n" +
                          "• **📚 Материалы** - учебные файлы и документы\n" +
                          "• **📝 Тесты** - прохождение тестов и экзаменов\n" +
                          "• **⏰ Напоминания** - создание личных напоминаний\n" +
                          "• **📊 Прогресс** - ваша академическая статистика\n\n" +
                          "**🔧 Если что-то не работает:**\n" +
                          "• Попробуйте отправить `/start`\n" +
                          "• Проверьте подключение к интернету\n" +
                          "• Обратитесь к администратору";

            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🔙 Назад", "main_menu")
                }
            });

            await SendMessageAsync(callbackQuery, helpText, keyboard, ParseMode.Markdown, cancellationToken);
        }

        // Показ информации о системе
        private async Task ShowAboutViewAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var aboutText = "ℹ️ **О системе**\n\n" +
                           "**🎓 Образовательная платформа**\n" +
                           "Интеллектуальный Telegram-бот для управления образовательным процессом.\n\n" +
                           "**✨ Основные возможности:**\n" +
                           "• **📅 Управление расписанием** - создание и просмотр занятий\n" +
                           "• **📚 Библиотека материалов** - хранение и доступ к учебным файлам\n" +
                           "• **📝 Система тестирования** - создание и прохождение тестов\n" +
                           "• **⏰ Умные напоминания** - автоматические уведомления\n" +
                           "• **📊 Аналитика прогресса** - детальная статистика обучения\n\n" +
                           "**👥 Роли пользователей:**\n" +
                           "• **🎓 Студент** - основной пользователь образовательного контента\n" +
                           "• **👨‍🏫 Преподаватель** - создание и управление учебными материалами\n" +
                           "• **👑 Администратор** - управление системой и пользователями\n\n" +
                           "**🔒 Безопасность:**\n" +
                           "• Защищенное хранение данных\n" +
                           "• Система ролей и прав доступа\n" +
                           "• Резервное копирование информации\n\n" +
                           "**📈 Статистика системы:**\n" +
                           "• Активных пользователей: 100+\n" +
                           "• Создано тестов: 50+\n" +
                           "• Загружено материалов: 200+\n" +
                           "• Время работы: 24/7\n\n" +
                           "**🆕 Последние обновления:**\n" +
                           "• Улучшенный интерфейс\n" +
                           "• Новые типы тестов\n" +
                           "• Расширенная аналитика\n" +
                           "• Система предварительного просмотра ролей";

            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🔙 Назад", "main_menu")
                }
            });

            await SendMessageAsync(callbackQuery, aboutText, keyboard, ParseMode.Markdown, cancellationToken);
        }

        // Детальная статистика студента
        private async Task ShowStudentDetailedStatsAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null) return;

            // Получаем детальную статистику по тестам
            var testResults = await _context.TestResults
                .Where(tr => tr.UserId == user.Id)
                .Include(tr => tr.Test)
                .OrderByDescending(tr => tr.CompletedAt)
                .ToListAsync();

            var totalTests = testResults.Count;
            var passedTests = testResults.Count(tr => tr.IsPassed);
            var averageScore = testResults.Any() ? testResults.Average(tr => tr.Percentage) : 0;
            var bestScore = testResults.Any() ? testResults.Max(tr => tr.Percentage) : 0;
            var worstScore = testResults.Any() ? testResults.Min(tr => tr.Percentage) : 0;

            // Статистика по предметам
            var subjectStats = testResults
                .GroupBy(tr => tr.Test.Subject)
                .Select(g => new
                {
                    Subject = g.Key,
                    Count = g.Count(),
                    Average = g.Average(tr => tr.Percentage),
                    Passed = g.Count(tr => tr.IsPassed)
                })
                .OrderByDescending(s => s.Average)
                .ToList();

            // Статистика по времени
            var timeStats = testResults
                .Where(tr => tr.TimeTakenMinutes > 0)
                .ToList();

            var avgTime = timeStats.Any() ? timeStats.Average(tr => tr.TimeTakenMinutes) : 0;
            var fastestTest = timeStats.Any() ? timeStats.Min(tr => tr.TimeTakenMinutes) : 0;
            var slowestTest = timeStats.Any() ? timeStats.Max(tr => tr.TimeTakenMinutes) : 0;

            // Последние результаты
            var recentResults = testResults.Take(5).ToList();

            var detailedText = $"📊 **Детальная статистика**\n\n" +
                              $"**📈 Общие показатели:**\n" +
                              $"• Всего тестов: {totalTests}\n" +
                              $"• Успешно сдано: {passedTests} ({(totalTests > 0 ? (double)passedTests / totalTests * 100 : 0):F1}%)\n" +
                              $"• Средний балл: {averageScore:F1}%\n" +
                              $"• Лучший результат: {bestScore:F1}%\n" +
                              $"• Худший результат: {worstScore:F1}%\n\n" +
                              $"**⏱️ Временные показатели:**\n" +
                              $"• Среднее время: {avgTime:F1} мин\n" +
                              $"• Быстрейший тест: {fastestTest} мин\n" +
                              $"• Медленнейший тест: {slowestTest} мин\n\n" +
                              $"**📚 Статистика по предметам:**\n";

            foreach (var subject in subjectStats)
            {
                detailedText += $"• **{subject.Subject}**: {subject.Count} тестов, средний балл {subject.Average:F1}%, сдано {subject.Passed}\n";
            }

            if (recentResults.Any())
            {
                detailedText += $"\n**🕐 Последние результаты:**\n";
                foreach (var result in recentResults)
                {
                    var status = result.IsPassed ? "✅" : "❌";
                    var date = result.CompletedAt.ToString("dd.MM.yyyy");
                    detailedText += $"• {status} {result.Test.Title} - {result.Percentage:F1}% ({date})\n";
                }
            }

            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("📈 График прогресса", "student_progress_chart"),
                    InlineKeyboardButton.WithCallbackData("🏆 Достижения", "student_achievements")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🔙 Назад", "student_progress")
                }
            });

            await SendMessageAsync(callbackQuery, detailedText, keyboard, ParseMode.Markdown, cancellationToken);
        }

        // График прогресса студента
        private async Task ShowStudentProgressChartAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            try
            {
                _logger.LogInformation($"📈 Отображение графика прогресса для пользователя {callbackQuery.From.Id}");
                
                var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
                if (user == null)
                {
                    _logger.LogWarning($"Пользователь {callbackQuery.From.Id} не найден");
                    await SendMessageAsync(callbackQuery, "❌ Пользователь не найден.", cancellationToken: cancellationToken);
                    return;
                }

                // Получаем результаты за последние 30 дней
                var thirtyDaysAgo = DateTime.UtcNow.AddDays(-30);
                var recentResults = await _context.TestResults
                    .Where(tr => tr.UserId == user.Id && tr.CompletedAt >= thirtyDaysAgo)
                    .Include(tr => tr.Test)
                    .OrderBy(tr => tr.CompletedAt)
                    .ToListAsync();

                _logger.LogInformation($"Найдено {recentResults.Count} результатов тестов за последние 30 дней для пользователя {user.Id}");

                if (!recentResults.Any())
                {
                    var noDataText = "📈 **График прогресса**\n\n" +
                                    "❌ **Нет данных для отображения**\n\n" +
                                    "Для построения графика прогресса необходимо пройти хотя бы один тест за последние 30 дней.";

                    var noDataKeyboard = new InlineKeyboardMarkup(new[]
                    {
                        new[]
                        {
                            InlineKeyboardButton.WithCallbackData("🔙 Назад", "student_progress")
                        }
                    });

                    await SendMessageAsync(callbackQuery, noDataText, noDataKeyboard, ParseMode.Markdown, cancellationToken);
                    return;
                }

                // Группируем результаты по дням
                var dailyResults = recentResults
                    .GroupBy(tr => tr.CompletedAt.Date)
                    .Select(g => new
                    {
                        Date = g.Key,
                        Count = g.Count(),
                        Average = g.Average(tr => tr.Percentage),
                        Passed = g.Count(tr => tr.IsPassed)
                    })
                    .OrderBy(g => g.Date)
                    .ToList();

                _logger.LogInformation($"Сгруппировано {dailyResults.Count} дней с результатами");

                // Создаем текстовый график
                var chartText = "📈 **График прогресса за последние 30 дней**\n\n";

                if (dailyResults.Any())
                {
                    // Находим максимальный балл для масштабирования
                    var maxScore = dailyResults.Max(d => d.Average);
                    var minScore = dailyResults.Min(d => d.Average);
                    var overallAverage = dailyResults.Average(d => d.Average);

                    chartText += $"**📊 Динамика результатов:**\n";
                    chartText += $"• Максимальный балл: {maxScore:F1}%\n";
                    chartText += $"• Минимальный балл: {minScore:F1}%\n";
                    chartText += $"• Средний балл: {overallAverage:F1}%\n\n";

                    // Создаем простой текстовый график
                    chartText += "**📅 Результаты по дням:**\n";
                    foreach (var day in dailyResults.Take(10)) // Показываем последние 10 дней
                    {
                        var date = day.Date.ToString("dd.MM");
                        var score = day.Average;
                        var bar = "";
                        
                        // Создаем простую полоску прогресса
                        var barLength = Math.Max(1, Math.Min(10, (int)(score / 10))); // 1 символ = 10%, минимум 1, максимум 10
                        bar = new string('█', barLength) + new string('░', 10 - barLength);
                        
                        var status = day.Passed > 0 ? "✅" : "❌";
                        chartText += $"• {date}: {bar} {score:F1}% {status}\n";
                    }

                    if (dailyResults.Count > 10)
                    {
                        chartText += $"\n... и еще {dailyResults.Count - 10} дней\n";
                    }

                    // Анализ тренда
                    if (dailyResults.Count >= 2)
                    {
                        var firstHalf = dailyResults.Take(dailyResults.Count / 2).Average(d => d.Average);
                        var secondHalf = dailyResults.Skip(dailyResults.Count / 2).Average(d => d.Average);
                        var trend = secondHalf > firstHalf ? "📈 Улучшение" : secondHalf < firstHalf ? "📉 Снижение" : "➡️ Стабильно";

                        chartText += $"\n**📊 Анализ тренда:**\n";
                        chartText += $"• Тренд: {trend}\n";
                        chartText += $"• Первая половина: {firstHalf:F1}%\n";
                        chartText += $"• Вторая половина: {secondHalf:F1}%\n";
                    }
                }
                else
                {
                    chartText += "❌ **Нет данных для анализа**\n\n";
                }

            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("📊 Детальная статистика", "student_detailed_stats"),
                    InlineKeyboardButton.WithCallbackData("🏆 Достижения", "student_achievements")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🔙 Назад", "student_progress")
                }
            });

            await SendMessageAsync(callbackQuery, chartText, keyboard, ParseMode.Markdown, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"❌ Ошибка при отображении графика прогресса для пользователя {callbackQuery.From.Id}: {ex.Message}");
                
                var errorKeyboard = new InlineKeyboardMarkup(new[]
                {
                    new[]
                    {
                        InlineKeyboardButton.WithCallbackData("🔙 Назад", "student_progress")
                    }
                });
                
                await SendMessageAsync(callbackQuery, 
                    "❌ **Ошибка при загрузке графика прогресса**\n\n" +
                    "Произошла ошибка при построении графика. Попробуйте позже или обратитесь к администратору.", 
                    errorKeyboard, 
                    ParseMode.Markdown, 
                    cancellationToken);
            }
        }

        // Достижения студента
        private async Task ShowStudentAchievementsAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null) return;

            // Получаем статистику для определения достижений
            var testResults = await _context.TestResults
                .Where(tr => tr.UserId == user.Id)
                .Include(tr => tr.Test)
                .ToListAsync();

            var totalTests = testResults.Count;
            var passedTests = testResults.Count(tr => tr.IsPassed);
            var averageScore = testResults.Any() ? testResults.Average(tr => tr.Percentage) : 0;
            var bestScore = testResults.Any() ? testResults.Max(tr => tr.Percentage) : 0;

            var achievements = new List<string>();
            var earnedAchievements = new List<string>();

            // Определяем достижения
            if (totalTests >= 1)
            {
                earnedAchievements.Add("🎯 **Первый тест** - Прошли первый тест!");
            }

            if (totalTests >= 5)
            {
                earnedAchievements.Add("📚 **Любознательный** - Прошли 5 тестов!");
            }

            if (totalTests >= 10)
            {
                earnedAchievements.Add("🎓 **Усердный студент** - Прошли 10 тестов!");
            }

            if (totalTests >= 25)
            {
                earnedAchievements.Add("🏆 **Мастер тестирования** - Прошли 25 тестов!");
            }

            if (passedTests >= 1)
            {
                earnedAchievements.Add("✅ **Первая победа** - Сдали первый тест!");
            }

            if (passedTests >= 5)
            {
                earnedAchievements.Add("🌟 **Успешный студент** - Сдали 5 тестов!");
            }

            if (averageScore >= 80)
            {
                earnedAchievements.Add("💎 **Отличник** - Средний балл 80% и выше!");
            }

            if (bestScore >= 95)
            {
                earnedAchievements.Add("👑 **Гений** - Получили 95% или выше!");
            }

            if (bestScore == 100)
            {
                earnedAchievements.Add("🎯 **Идеальный результат** - Получили 100%!");
            }

            // Определяем недостигнутые достижения
            if (totalTests < 5)
            {
                achievements.Add("📚 **Любознательный** - Пройдите 5 тестов");
            }

            if (totalTests < 10)
            {
                achievements.Add("🎓 **Усердный студент** - Пройдите 10 тестов");
            }

            if (totalTests < 25)
            {
                achievements.Add("🏆 **Мастер тестирования** - Пройдите 25 тестов");
            }

            if (passedTests < 5)
            {
                achievements.Add("🌟 **Успешный студент** - Сдайте 5 тестов");
            }

            if (averageScore < 80)
            {
                achievements.Add("💎 **Отличник** - Поднимите средний балл до 80%");
            }

            if (bestScore < 95)
            {
                achievements.Add("👑 **Гений** - Получите 95% или выше");
            }

            if (bestScore < 100)
            {
                achievements.Add("🎯 **Идеальный результат** - Получите 100%");
            }

            var achievementsText = $"🏆 **Ваши достижения**\n\n";

            if (earnedAchievements.Any())
            {
                achievementsText += $"**✅ Полученные достижения ({earnedAchievements.Count}):**\n";
                foreach (var achievement in earnedAchievements)
                {
                    achievementsText += $"• {achievement}\n";
                }
                achievementsText += "\n";
            }

            if (achievements.Any())
            {
                achievementsText += $"**🎯 Доступные достижения ({achievements.Count}):**\n";
                foreach (var achievement in achievements)
                {
                    achievementsText += $"• {achievement}\n";
                }
            }

            if (!earnedAchievements.Any() && !achievements.Any())
            {
                achievementsText += "🎯 **Начните проходить тесты, чтобы заработать достижения!**\n";
            }

            var keyboard = new InlineKeyboardMarkup(new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("📊 Детальная статистика", "student_detailed_stats"),
                    InlineKeyboardButton.WithCallbackData("📈 График прогресса", "student_progress_chart")
                },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🔙 Назад", "student_progress")
                }
            });

            await SendMessageAsync(callbackQuery, achievementsText, keyboard, ParseMode.Markdown, cancellationToken);
        }

        // Методы экспорта данных
        private async Task ExportSchedulesCsvAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null || (!_userService.IsTeacher(user) && !_userService.IsAdmin(user)))
            {
                await SendMessageAsync(callbackQuery, "❌ У вас нет прав для экспорта данных.", cancellationToken: cancellationToken);
                return;
            }

            var schedules = await _context.Schedules
                .Include(s => s.Teacher)
                .Where(s => _userService.IsAdmin(user) || s.TeacherId == user.Id)
                .ToListAsync();

            var csvContent = "ID,Название,Описание,Дата,Время,Преподаватель,Аудитория\n";
            foreach (var schedule in schedules)
            {
                csvContent += $"{schedule.Id},\"{schedule.Title}\",\"{schedule.Description}\"," +
                             $"{schedule.StartTime:yyyy-MM-dd},{schedule.StartTime:HH:mm}," +
                             $"\"{schedule.Teacher?.FirstName} {schedule.Teacher?.LastName}\"," +
                             $"\"{schedule.Location}\"\n";
            }

            var fileName = $"schedules_export_{DateTime.Now:yyyyMMdd_HHmmss}.csv";
            var fileBytes = System.Text.Encoding.UTF8.GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes(csvContent)).ToArray();

            using var stream = new MemoryStream(fileBytes);
            var inputFile = new Telegram.Bot.Types.InputFileStream(stream, fileName);

            await _botClient.SendDocumentAsync(
                callbackQuery.Message!.Chat.Id,
                inputFile,
                caption: $"📅 **Экспорт расписания завершен**\n\nЭкспортировано {schedules.Count} записей.",
                cancellationToken: cancellationToken);
        }

        private async Task ExportTestsCsvAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null || (!_userService.IsTeacher(user) && !_userService.IsAdmin(user)))
            {
                await SendMessageAsync(callbackQuery, "❌ У вас нет прав для экспорта данных.", cancellationToken: cancellationToken);
                return;
            }

            var tests = await _context.Tests
                .Include(t => t.Questions)
                .Where(t => _userService.IsAdmin(user) || t.CreatedBy == user.Id)
                .ToListAsync();

            var csvContent = "ID,Название,Предмет,Описание,Вопросов,Проходной_балл,Создан\n";
            foreach (var test in tests)
            {
                csvContent += $"{test.Id},\"{test.Title}\",\"{test.Subject}\",\"{test.Description}\"," +
                             $"{test.Questions.Count},{test.PassingScore},{test.CreatedAt:yyyy-MM-dd}\n";
            }

            var fileName = $"tests_export_{DateTime.Now:yyyyMMdd_HHmmss}.csv";
            var fileBytes = System.Text.Encoding.UTF8.GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes(csvContent)).ToArray();

            using var stream = new MemoryStream(fileBytes);
            var inputFile = new Telegram.Bot.Types.InputFileStream(stream, fileName);

            await _botClient.SendDocumentAsync(
                callbackQuery.Message!.Chat.Id,
                inputFile,
                caption: $"📝 **Экспорт тестов завершен**\n\nЭкспортировано {tests.Count} тестов.",
                cancellationToken: cancellationToken);
        }

        private async Task ExportResultsCsvAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null || (!_userService.IsTeacher(user) && !_userService.IsAdmin(user)))
            {
                await SendMessageAsync(callbackQuery, "❌ У вас нет прав для экспорта данных.", cancellationToken: cancellationToken);
                return;
            }

            var results = await _context.TestResults
                .Include(tr => tr.Test)
                .Include(tr => tr.User)
                .ToListAsync();

            var csvContent = "ID,Студент,Тест,Балл,Процент,Сдано,Дата_сдачи\n";
            foreach (var result in results)
            {
                csvContent += $"{result.Id},\"{result.User?.FirstName} {result.User?.LastName}\"," +
                             $"\"{result.Test?.Title}\",{result.Score},{result.Percentage:F1}," +
                             $"{(result.IsPassed ? "Да" : "Нет")},{result.CompletedAt:yyyy-MM-dd HH:mm}\n";
            }

            var fileName = $"results_export_{DateTime.Now:yyyyMMdd_HHmmss}.csv";
            var fileBytes = System.Text.Encoding.UTF8.GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes(csvContent)).ToArray();

            using var stream = new MemoryStream(fileBytes);
            var inputFile = new Telegram.Bot.Types.InputFileStream(stream, fileName);

            await _botClient.SendDocumentAsync(
                callbackQuery.Message!.Chat.Id,
                inputFile,
                caption: $"📊 **Экспорт результатов завершен**\n\nЭкспортировано {results.Count} результатов.",
                cancellationToken: cancellationToken);
        }

        private async Task ExportAllZipAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null || (!_userService.IsTeacher(user) && !_userService.IsAdmin(user)))
            {
                await SendMessageAsync(callbackQuery, "❌ У вас нет прав для экспорта данных.", cancellationToken: cancellationToken);
                return;
            }

            try
            {
                // Создаем ZIP архив с данными
                var archiveBytes = await _exportService.CreateDataArchiveAsync(user.Id);
                
                var fileName = $"all_data_export_{DateTime.Now:yyyyMMdd_HHmmss}.zip";
                using var stream = new MemoryStream(archiveBytes);
                var inputFile = new Telegram.Bot.Types.InputFileStream(stream, fileName);

                await _botClient.SendDocumentAsync(
                    callbackQuery.Message!.Chat.Id,
                    inputFile,
                    caption: $"📦 **Экспорт всех данных завершен**\n\nАрхив содержит:\n• Расписание (schedules.csv)\n• Тесты (tests.csv)\n• Результаты (test_results.csv)\n• Все данные (all_data.json)",
                    cancellationToken: cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ошибка при создании ZIP архива");
                await SendMessageAsync(callbackQuery, "❌ Ошибка при создании архива. Попробуйте позже.", cancellationToken: cancellationToken);
            }
        }

        // Методы импорта данных
        private async Task ImportSchedulesCsvAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null || (!_userService.IsTeacher(user) && !_userService.IsAdmin(user)))
            {
                await SendMessageAsync(callbackQuery, "❌ У вас нет прав для импорта данных.", cancellationToken: cancellationToken);
                return;
            }

            await SendMessageAsync(callbackQuery, "📅 **Импорт расписания из CSV**\n\n📤 Отправьте CSV файл с расписанием.\n\n**Формат файла:**\nID,Название,Описание,Дата,Время,Преподаватель,Аудитория", cancellationToken: cancellationToken);
        }

        private async Task ImportTestsCsvAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null || (!_userService.IsTeacher(user) && !_userService.IsAdmin(user)))
            {
                await SendMessageAsync(callbackQuery, "❌ У вас нет прав для импорта данных.", cancellationToken: cancellationToken);
                return;
            }

            await SendMessageAsync(callbackQuery, "📝 **Импорт тестов из CSV**\n\n📤 Отправьте CSV файл с тестами.\n\n**Формат файла:**\nID,Название,Предмет,Описание,Вопросов,Проходной_балл", cancellationToken: cancellationToken);
        }

        private async Task ImportZipAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null || (!_userService.IsTeacher(user) && !_userService.IsAdmin(user)))
            {
                await SendMessageAsync(callbackQuery, "❌ У вас нет прав для импорта данных.", cancellationToken: cancellationToken);
                return;
            }

            await SendMessageAsync(callbackQuery, "📦 **Импорт из ZIP архива**\n\n⚠️ Функция импорта из ZIP архива будет реализована в следующих версиях.\n\nПока используйте отдельные импорты CSV файлов.", cancellationToken: cancellationToken);
        }

        private async Task ImportJsonAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            var user = await _userService.GetUserByTelegramIdAsync(callbackQuery.From.Id);
            if (user == null || (!_userService.IsTeacher(user) && !_userService.IsAdmin(user)))
            {
                await SendMessageAsync(callbackQuery, "❌ У вас нет прав для импорта данных.", cancellationToken: cancellationToken);
                return;
            }

            await SendMessageAsync(callbackQuery, "📄 **Импорт из JSON**\n\n📤 Отправьте JSON файл с данными для импорта.\n\n**Поддерживаемые разделы:**\n• Schedules - расписание\n• Tests - тесты\n• Materials - материалы\n• TestSessions - результаты\n• Users - пользователи\n• Reminders - напоминания", cancellationToken: cancellationToken);
        }

        private async Task HandleDocumentAsync(Message message, Models.User user, CancellationToken cancellationToken)
        {
            if (message.Document == null)
            {
                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    "❌ Документ не найден.",
                    cancellationToken: cancellationToken);
                return;
            }

            var fileName = message.Document.FileName?.ToLower();
            _logger.LogInformation($"📄 Обработка документа: {fileName}");

            // Проверяем права доступа
            if (!_userService.IsTeacher(user) && !_userService.IsAdmin(user))
            {
                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    "❌ У вас нет прав для импорта данных.",
                    cancellationToken: cancellationToken);
                return;
            }

            try
            {
                // Получаем файл
                var file = await _botClient.GetFileAsync(message.Document.FileId, cancellationToken);
                using var stream = new MemoryStream();
                await _botClient.DownloadFileAsync(file.FilePath!, stream, cancellationToken);
                stream.Position = 0;

                var content = DetectAndReadTextFile(stream.ToArray());
                _logger.LogInformation($"📄 Содержимое файла получено: {content.Length} символов");

                // Определяем тип файла и обрабатываем
                if (fileName?.EndsWith(".csv") == true)
                {
                    await ProcessCsvFileAsync(message, user, content, fileName, cancellationToken);
                }
                else if (fileName?.EndsWith(".json") == true)
                {
                    await ProcessJsonFileAsync(message, user, content, fileName, cancellationToken);
                }
                else if (fileName?.EndsWith(".zip") == true)
                {
                    await ProcessZipFileAsync(message, user, stream, fileName, cancellationToken);
                }
                else
                {
                    await _botClient.SendTextMessageAsync(
                        message.Chat.Id,
                        "❌ Неподдерживаемый формат файла. Поддерживаются только CSV, JSON и ZIP файлы.",
                        cancellationToken: cancellationToken);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Ошибка при обработке документа {fileName}");
                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    "❌ Ошибка при обработке файла. Попробуйте еще раз.",
                    cancellationToken: cancellationToken);
            }
        }

        private async Task ProcessCsvFileAsync(Message message, Models.User user, string content, string fileName, CancellationToken cancellationToken)
        {
            _logger.LogInformation($"📄 Обработка CSV файла: {fileName}");

            if (fileName.Contains("schedule") || fileName.Contains("расписание"))
            {
                // Импорт расписания
                await ImportSchedulesFromCsvAsync(message, user, content, cancellationToken);
            }
            else if (fileName.Contains("test") || fileName.Contains("тест"))
            {
                // Импорт тестов
                await ImportTestsFromCsvAsync(message, user, content, cancellationToken);
            }
            else if (fileName.Contains("result") || fileName.Contains("результат"))
            {
                // Импорт результатов
                await ImportResultsFromCsvAsync(message, user, content, cancellationToken);
            }
            else
            {
                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    "❓ Не удалось определить тип данных в CSV файле. Убедитесь, что имя файла содержит 'schedule', 'test' или 'result'.",
                    cancellationToken: cancellationToken);
            }
        }

        private async Task ProcessJsonFileAsync(Message message, Models.User user, string content, string fileName, CancellationToken cancellationToken)
        {
            _logger.LogInformation($"📄 Обработка JSON файла: {fileName}");

            try
            {
                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    "📄 **Импорт из JSON**\n\n🔄 Обрабатываем JSON файл...",
                    cancellationToken: cancellationToken);

                // Используем ImportService для импорта JSON
                var importService = new ImportService(_context, _logger as ILogger<ImportService>);
                var result = await importService.ImportFromJsonAsync(content, user.Id);

                var messageText = $"✅ **Импорт из JSON завершен**\n\n📊 Статистика:\n• Успешно импортировано: {result.success}\n• Ошибок: {result.errors}";

                if (result.errorMessages.Any())
                {
                    messageText += $"\n\n⚠️ **Ошибки:**\n{string.Join("\n", result.errorMessages.Take(5))}";
                    if (result.errorMessages.Count > 5)
                    {
                        messageText += $"\n... и еще {result.errorMessages.Count - 5} ошибок";
                    }
                }

                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    messageText,
                    cancellationToken: cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ошибка при импорте JSON");
                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    "❌ Ошибка при импорте JSON. Проверьте формат файла.",
                    cancellationToken: cancellationToken);
            }
        }

        private async Task ProcessZipFileAsync(Message message, Models.User user, MemoryStream stream, string fileName, CancellationToken cancellationToken)
        {
            await _botClient.SendTextMessageAsync(
                message.Chat.Id,
                "📦 **Импорт из ZIP архива**\n\n⚠️ Функция импорта из ZIP архива будет реализована в следующих версиях.\n\nПока используйте отдельные импорты CSV файлов.",
                cancellationToken: cancellationToken);
        }

        private async Task ImportSchedulesFromCsvAsync(Message message, Models.User user, string content, CancellationToken cancellationToken)
        {
            try
            {
                _logger.LogInformation($"📄 Начинаем импорт расписания. Содержимое файла: {content.Length} символов");
                _logger.LogInformation($"📄 Первые 200 символов: {content.Substring(0, Math.Min(200, content.Length))}");
                
                var lines = content.Split('\n', StringSplitOptions.RemoveEmptyEntries);
                var successCount = 0;
                var errorCount = 0;

                _logger.LogInformation($"📄 Найдено строк: {lines.Length}");

                // Пропускаем заголовок
                for (int i = 1; i < lines.Length; i++)
                {
                    try
                    {
                        _logger.LogInformation($"📄 Обрабатываем строку {i}: {lines[i]}");
                        
                        var fields = ParseCsvLine(lines[i]);
                        _logger.LogInformation($"📄 Поля в строке {i}: {string.Join(" | ", fields)}");
                        
                        if (fields.Length < 6) 
                        {
                            _logger.LogWarning($"📄 Строка {i} содержит недостаточно полей: {fields.Length}");
                            continue;
                        }

                        // Пытаемся определить формат даты и времени
                        DateTime startTime;
                        DateTime endTime;
                        
                        if (fields.Length >= 7)
                        {
                            // Формат: ID,Название,Описание,Дата,Время,Преподаватель,Аудитория
                            var dateStr = fields[3]?.Trim('"') ?? "";
                            var timeStr = fields[4]?.Trim('"') ?? "";
                            
                            if (DateTime.TryParse(dateStr + " " + timeStr, out startTime))
                            {
                                endTime = startTime.AddHours(1);
                            }
                            else
                            {
                                _logger.LogWarning($"📄 Не удалось распарсить дату и время: {dateStr} {timeStr}");
                                continue;
                            }
                        }
                        else
                        {
                            // Если формат отличается, используем текущую дату
                            startTime = DateTime.Now.AddDays(i);
                            endTime = startTime.AddHours(1);
                        }

                        // Извлекаем предмет из названия (до дефиса)
                        var title = fields[1]?.Trim('"') ?? "";
                        var subject = title.Contains(" - ") ? title.Split(" - ")[0].Trim() : title;
                        
                        var schedule = new Schedule
                        {
                            Title = title,
                            Description = fields[2]?.Trim('"') ?? "",
                            StartTime = startTime,
                            EndTime = endTime,
                            Subject = subject, // Извлекаем предмет из названия
                            Location = fields.Length > 6 ? fields[6]?.Trim('"') ?? "" : "",
                            TeacherId = user.Id,
                            CreatedAt = DateTime.UtcNow
                        };

                        _context.Schedules.Add(schedule);
                        successCount++;
                        _logger.LogInformation($"📄 Успешно добавлено расписание: {schedule.Title}");
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning($"Ошибка при обработке строки {i}: {ex.Message}");
                        errorCount++;
                    }
                }

                await _context.SaveChangesAsync(cancellationToken);

                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    $"✅ **Импорт расписания завершен**\n\n📊 Статистика:\n• Успешно импортировано: {successCount}\n• Ошибок: {errorCount}",
                    cancellationToken: cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ошибка при импорте расписания");
                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    "❌ Ошибка при импорте расписания. Проверьте формат файла.",
                    cancellationToken: cancellationToken);
            }
        }

        private async Task ImportTestsFromCsvAsync(Message message, Models.User user, string content, CancellationToken cancellationToken)
        {
            try
            {
                var lines = content.Split('\n', StringSplitOptions.RemoveEmptyEntries);
                var successCount = 0;
                var errorCount = 0;

                // Пропускаем заголовок
                for (int i = 1; i < lines.Length; i++)
                {
                    try
                    {
                        var fields = ParseCsvLine(lines[i]);
                        if (fields.Length < 6) continue;

                        var test = new Test
                        {
                            Title = fields[1]?.Trim('"') ?? "",
                            Subject = fields[2]?.Trim('"') ?? "",
                            Description = fields[3]?.Trim('"') ?? "",
                            QuestionCount = int.Parse(fields[4]),
                            PassingScore = int.Parse(fields[5]),
                            CreatedBy = user.Id,
                            CreatedAt = DateTime.UtcNow,
                            IsActive = true
                        };

                        _context.Tests.Add(test);
                        successCount++;
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning($"Ошибка при обработке строки {i}: {ex.Message}");
                        errorCount++;
                    }
                }

                await _context.SaveChangesAsync(cancellationToken);

                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    $"✅ **Импорт тестов завершен**\n\n📊 Статистика:\n• Успешно импортировано: {successCount}\n• Ошибок: {errorCount}",
                    cancellationToken: cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ошибка при импорте тестов");
                await _botClient.SendTextMessageAsync(
                    message.Chat.Id,
                    "❌ Ошибка при импорте тестов. Проверьте формат файла.",
                    cancellationToken: cancellationToken);
            }
        }

        private async Task ImportResultsFromCsvAsync(Message message, Models.User user, string content, CancellationToken cancellationToken)
        {
            await _botClient.SendTextMessageAsync(
                message.Chat.Id,
                "📊 **Импорт результатов**\n\n⚠️ Функция импорта результатов будет реализована в следующих версиях.\n\nПока используйте импорт расписания и тестов.",
                cancellationToken: cancellationToken);
        }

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

        private string DetectAndReadTextFile(byte[] fileBytes)
        {
            // Список кодировок для проверки (в порядке приоритета)
            var encodings = new[]
            {
                System.Text.Encoding.UTF8,
                System.Text.Encoding.GetEncoding("windows-1251"), // CP1251
                System.Text.Encoding.GetEncoding("iso-8859-1"),   // Latin-1
                System.Text.Encoding.GetEncoding("windows-1252"),  // CP1252
                System.Text.Encoding.ASCII
            };

            string bestText = "";
            string bestEncoding = "";
            int bestScore = 0;

            foreach (var encoding in encodings)
            {
                try
                {
                    var text = encoding.GetString(fileBytes);
                    var score = CalculateTextQualityScore(text);
                    
                    _logger.LogInformation($"🔍 Кодировка {encoding.EncodingName}: качество = {score}");
                    
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestText = text;
                        bestEncoding = encoding.EncodingName;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning($"Ошибка при чтении с кодировкой {encoding.EncodingName}: {ex.Message}");
                }
            }

            if (bestScore > 0)
            {
                _logger.LogInformation($"✅ Выбрана кодировка: {bestEncoding} (качество: {bestScore})");
                return bestText;
            }

            // Если ничего не подошло, используем UTF-8 по умолчанию
            _logger.LogWarning("⚠️ Не удалось определить кодировку, используется UTF-8");
            return System.Text.Encoding.UTF8.GetString(fileBytes);
        }

        private bool ContainsValidRussianText(string text)
        {
            // Проверяем наличие русских букв и отсутствие кракозябр
            var russianLetters = "абвгдеёжзийклмнопрстуфхцчшщъыьэюяАБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯ";
            var hasRussianLetters = text.Any(c => russianLetters.Contains(c));
            
            // Проверяем отсутствие типичных кракозябр от неправильной кодировки
            var garbledPatterns = new[] { "РЎ", "РІ", "Р°", "Р±", "РІ", "Рі", "Рґ", "Рµ", "Р¶", "Р·", "Рё", "Р№", "Рє", "Р»", "Рј", "РЅ", "Рѕ", "Рї", "СЂ", "СЃ", "С‚", "Сѓ", "С„", "С…", "С†", "С‡", "С€", "С‰", "СЉ", "С‹", "СЊ", "СЌ", "СЋ", "СЏ" };
            var hasGarbledText = garbledPatterns.Any(pattern => text.Contains(pattern));
            
            return hasRussianLetters && !hasGarbledText;
        }

        private int CalculateTextQualityScore(string text)
        {
            int score = 0;
            
            // Бонус за русские буквы
            var russianLetters = "абвгдеёжзийклмнопрстуфхцчшщъыьэюяАБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯ";
            var russianCount = text.Count(c => russianLetters.Contains(c));
            score += russianCount * 2;
            
            // Штраф за кракозябры
            var garbledPatterns = new[] { "РЎ", "РІ", "Р°", "Р±", "РІ", "Рі", "Рґ", "Рµ", "Р¶", "Р·", "Рё", "Р№", "Рє", "Р»", "Рј", "РЅ", "Рѕ", "Рї", "СЂ", "СЃ", "С‚", "Сѓ", "С„", "С…", "С†", "С‡", "С€", "С‰", "СЉ", "С‹", "СЊ", "СЌ", "СЋ", "СЏ" };
            var garbledCount = garbledPatterns.Sum(pattern => text.Split(pattern).Length - 1);
            score -= garbledCount * 10;
            
            // Бонус за правильные русские слова
            var commonRussianWords = new[] { "тест", "расписание", "математика", "физика", "химия", "информатика", "алгебра", "геометрия", "механика", "программирование" };
            var wordBonus = commonRussianWords.Sum(word => text.ToLower().Contains(word) ? 5 : 0);
            score += wordBonus;
            
            // Бонус за правильную структуру CSV
            if (text.Contains(",") && text.Contains("\n"))
            {
                score += 10;
            }
            
            return Math.Max(0, score);
        }

    }
}
