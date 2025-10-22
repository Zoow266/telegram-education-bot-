-- ===============================================================================
-- ПОЛНАЯ НАСТРОЙКА БАЗЫ ДАННЫХ TELEGRAM БОТА
-- ===============================================================================
-- Универсальный скрипт для создания всех таблиц и заполнения тестовыми данными
-- Использование: mysql -u root telegram_bot_db < Complete_Setup.sql
-- ===============================================================================

-- Установка кодировки и отключение проверки внешних ключей
SET NAMES utf8mb4;
SET FOREIGN_KEY_CHECKS = 0;

-- ===============================================================================
-- СОЗДАНИЕ ВСЕХ ТАБЛИЦ
-- ===============================================================================

-- Создание таблицы пользователей
CREATE TABLE IF NOT EXISTS `users` (
    `id` int NOT NULL AUTO_INCREMENT,
    `telegram_id` bigint NOT NULL,
    `username` varchar(255) DEFAULT NULL,
    `first_name` varchar(255) DEFAULT NULL,
    `last_name` varchar(255) DEFAULT NULL,
    `role` varchar(50) NOT NULL DEFAULT 'Student',
    `is_active` tinyint(1) NOT NULL DEFAULT 1,
    `created_at` datetime(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
    `current_state` longtext,
    `state_data` longtext,
    PRIMARY KEY (`id`),
    UNIQUE KEY `IX_users_telegram_id` (`telegram_id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- Создание таблицы расписания
CREATE TABLE IF NOT EXISTS `schedules` (
    `id` int NOT NULL AUTO_INCREMENT,
    `title` varchar(255) NOT NULL,
    `description` longtext,
    `start_time` datetime(6) NOT NULL,
    `end_time` datetime(6) NOT NULL,
    `subject` varchar(100) DEFAULT NULL,
    `location` varchar(255) DEFAULT NULL,
    `teacher_id` int DEFAULT NULL,
    `created_at` datetime(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
    `is_recurring` tinyint(1) NOT NULL DEFAULT 0,
    `recurring_pattern` varchar(50) DEFAULT NULL,
    PRIMARY KEY (`id`),
    KEY `IX_schedules_teacher_id` (`teacher_id`),
    CONSTRAINT `FK_schedules_users_teacher_id` FOREIGN KEY (`teacher_id`) REFERENCES `users` (`id`) ON DELETE SET NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- Создание таблицы напоминаний
CREATE TABLE IF NOT EXISTS `reminders` (
    `id` int NOT NULL AUTO_INCREMENT,
    `title` varchar(255) NOT NULL,
    `description` longtext,
    `reminder_time` datetime(6) NOT NULL,
    `reminder_type` varchar(50) NOT NULL,
    `related_id` int DEFAULT NULL,
    `file_path` varchar(500) DEFAULT NULL,
    `file_name` varchar(255) DEFAULT NULL,
    `file_type` varchar(100) DEFAULT NULL,
    `is_sent` tinyint(1) NOT NULL DEFAULT 0,
    `user_id` int NOT NULL,
    `created_at` datetime(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
    PRIMARY KEY (`id`),
    KEY `IX_reminders_user_id` (`user_id`),
    CONSTRAINT `FK_reminders_users_user_id` FOREIGN KEY (`user_id`) REFERENCES `users` (`id`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- Создание таблицы материалов
CREATE TABLE IF NOT EXISTS `materials` (
    `id` int NOT NULL AUTO_INCREMENT,
    `title` varchar(255) NOT NULL,
    `description` longtext,
    `file_path` varchar(500) NOT NULL,
    `file_name` varchar(255) NOT NULL,
    `file_size` bigint NOT NULL,
    `mime_type` varchar(100) NOT NULL,
    `subject` varchar(100) DEFAULT NULL,
    `uploaded_by` int NOT NULL,
    `created_at` datetime(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
    `is_active` tinyint(1) NOT NULL DEFAULT 1,
    PRIMARY KEY (`id`),
    KEY `IX_materials_uploaded_by` (`uploaded_by`),
    CONSTRAINT `FK_materials_users_uploaded_by` FOREIGN KEY (`uploaded_by`) REFERENCES `users` (`id`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- Создание таблицы тестов
CREATE TABLE IF NOT EXISTS `tests` (
    `id` int NOT NULL AUTO_INCREMENT,
    `title` varchar(255) NOT NULL,
    `description` longtext,
    `material_id` int DEFAULT NULL,
    `subject` varchar(100) DEFAULT NULL,
    `created_by` int NOT NULL,
    `created_at` datetime(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
    `is_active` tinyint(1) NOT NULL DEFAULT 1,
    `question_count` int NOT NULL DEFAULT 0,
    `question_types` varchar(255) DEFAULT NULL,
    `time_limit_minutes` int DEFAULT NULL,
    `passing_score` int DEFAULT NULL,
    PRIMARY KEY (`id`),
    KEY `IX_tests_created_by` (`created_by`),
    KEY `IX_tests_material_id` (`material_id`),
    CONSTRAINT `FK_tests_materials_material_id` FOREIGN KEY (`material_id`) REFERENCES `materials` (`id`) ON DELETE SET NULL,
    CONSTRAINT `FK_tests_users_created_by` FOREIGN KEY (`created_by`) REFERENCES `users` (`id`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- Создание таблицы вопросов тестов
CREATE TABLE IF NOT EXISTS `test_questions` (
    `id` int NOT NULL AUTO_INCREMENT,
    `test_id` int NOT NULL,
    `question_text` longtext NOT NULL,
    `question_type` varchar(50) NOT NULL,
    `correct_answer` longtext,
    `points` int NOT NULL DEFAULT 1,
    `order_index` int NOT NULL DEFAULT 0,
    PRIMARY KEY (`id`),
    KEY `IX_test_questions_test_id` (`test_id`),
    CONSTRAINT `FK_test_questions_tests_test_id` FOREIGN KEY (`test_id`) REFERENCES `tests` (`id`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- Создание таблицы ответов на вопросы
CREATE TABLE IF NOT EXISTS `test_answers` (
    `id` int NOT NULL AUTO_INCREMENT,
    `question_id` int NOT NULL,
    `answer_text` longtext NOT NULL,
    `is_correct` tinyint(1) NOT NULL DEFAULT 0,
    `order_index` int NOT NULL DEFAULT 0,
    PRIMARY KEY (`id`),
    KEY `IX_test_answers_question_id` (`question_id`),
    CONSTRAINT `FK_test_answers_test_questions_question_id` FOREIGN KEY (`question_id`) REFERENCES `test_questions` (`id`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- Создание таблицы результатов тестов
CREATE TABLE IF NOT EXISTS `test_results` (
    `id` int NOT NULL AUTO_INCREMENT,
    `test_id` int NOT NULL,
    `user_id` int NOT NULL,
    `score` int NOT NULL,
    `total_points` int NOT NULL,
    `percentage` decimal(5,2) NOT NULL,
    `completed_at` datetime(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
    `grade` varchar(1) DEFAULT NULL,
    `is_passed` tinyint(1) NOT NULL,
    `time_taken_minutes` int DEFAULT NULL,
    PRIMARY KEY (`id`),
    KEY `IX_test_results_test_id` (`test_id`),
    KEY `IX_test_results_user_id` (`user_id`),
    CONSTRAINT `FK_test_results_tests_test_id` FOREIGN KEY (`test_id`) REFERENCES `tests` (`id`) ON DELETE CASCADE,
    CONSTRAINT `FK_test_results_users_user_id` FOREIGN KEY (`user_id`) REFERENCES `users` (`id`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- Создание таблицы сессий тестирования
CREATE TABLE IF NOT EXISTS `testsessions` (
    `id` int NOT NULL AUTO_INCREMENT,
    `user_id` int NOT NULL,
    `test_id` int NOT NULL,
    `current_question_index` int NOT NULL DEFAULT 0,
    `answers_json` longtext NOT NULL DEFAULT '{}',
    `started_at` datetime(6) NOT NULL,
    `completed_at` datetime(6) NULL,
    `is_completed` tinyint(1) NOT NULL DEFAULT 0,
    PRIMARY KEY (`id`),
    KEY `IX_TestSessions_UserId` (`user_id`),
    KEY `IX_TestSessions_TestId` (`test_id`),
    KEY `IX_TestSessions_UserId_TestId` (`user_id`, `test_id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- ===============================================================================
-- ОЧИСТКА И ПОДГОТОВКА
-- ===============================================================================

-- Очистка существующих данных
DELETE FROM test_results;
DELETE FROM test_answers;
DELETE FROM test_questions;
DELETE FROM testsessions;
DELETE FROM tests;
DELETE FROM materials;
DELETE FROM reminders;
DELETE FROM schedules;
DELETE FROM users;

-- Сброс автоинкремента
ALTER TABLE users AUTO_INCREMENT = 1;
ALTER TABLE schedules AUTO_INCREMENT = 1;
ALTER TABLE reminders AUTO_INCREMENT = 1;
ALTER TABLE materials AUTO_INCREMENT = 1;
ALTER TABLE tests AUTO_INCREMENT = 1;
ALTER TABLE test_questions AUTO_INCREMENT = 1;
ALTER TABLE test_answers AUTO_INCREMENT = 1;
ALTER TABLE test_results AUTO_INCREMENT = 1;
ALTER TABLE testsessions AUTO_INCREMENT = 1;

-- ===============================================================================
-- ЗАПОЛНЕНИЕ ТЕСТОВЫМИ ДАННЫМИ
-- ===============================================================================

-- Пользователи
INSERT INTO `users` (`telegram_id`, `username`, `first_name`, `last_name`, `role`, `is_active`, `created_at`, `current_state`, `state_data`) VALUES
(123456789, 'admin', 'Администратор', 'Системы', 'Admin', 1, NOW(), NULL, NULL),
(987654321, 'teacher1', 'Иван', 'Иванов', 'Teacher', 1, NOW(), NULL, NULL),
(555666777, 'student1', 'Петр', 'Петров', 'Student', 1, NOW(), NULL, NULL),
(111222333, 'student2', 'Анна', 'Сидорова', 'Student', 1, NOW(), NULL, NULL),
(444555666, 'teacher2', 'Мария', 'Козлова', 'Teacher', 1, NOW(), NULL, NULL);

-- Материалы
INSERT INTO `materials` (`title`, `description`, `file_path`, `file_name`, `file_size`, `mime_type`, `subject`, `uploaded_by`, `created_at`, `is_active`) VALUES
('Математика - Алгебра', 'Учебные материалы по алгебре для студентов', 'uploads/algebra_lecture.pdf', 'algebra_lecture.pdf', 1024000, 'application/pdf', 'Математика', 2, NOW(), 1),
('Физика - Механика', 'Лабораторные работы по механике', 'uploads/physics_lab.pdf', 'physics_lab.pdf', 2048000, 'application/pdf', 'Физика', 2, NOW(), 1),
('Программирование на C#', 'Основы программирования на C#', 'uploads/csharp_tutorial.pdf', 'csharp_tutorial.pdf', 1536000, 'application/pdf', 'Программирование', 5, NOW(), 1),
('Базы данных', 'Практические задания по базам данных', 'uploads/database_practical.pdf', 'database_practical.pdf', 1280000, 'application/pdf', 'Информатика', 5, NOW(), 1),
('Электричество', 'Лабораторные работы по электричеству', 'uploads/electricity_practical.pdf', 'electricity_practical.pdf', 1792000, 'application/pdf', 'Физика', 2, NOW(), 1);

-- Расписание
INSERT INTO `schedules` (`title`, `description`, `start_time`, `end_time`, `subject`, `location`, `teacher_id`, `created_at`, `is_recurring`, `recurring_pattern`) VALUES
('Математика - Алгебра', 'Изучение квадратных уравнений', '2025-01-20 09:00:00', '2025-01-20 10:30:00', 'Математика', 'Аудитория 101', 2, NOW(), 0, NULL),
('Физика - Механика', 'Законы Ньютона', '2025-01-20 11:00:00', '2025-01-20 12:30:00', 'Физика', 'Лаборатория физики', 2, NOW(), 0, NULL),
('Программирование C#', 'Основы ООП в C#', '2025-01-21 09:00:00', '2025-01-21 10:30:00', 'Программирование', 'Компьютерный класс 1', 5, NOW(), 0, NULL),
('Базы данных', 'SQL запросы и оптимизация', '2025-01-21 11:00:00', '2025-01-21 12:30:00', 'Информатика', 'Компьютерный класс 2', 5, NOW(), 0, NULL),
('Электричество', 'Законы Ома и Кирхгофа', '2025-01-22 09:00:00', '2025-01-22 10:30:00', 'Физика', 'Лаборатория электричества', 2, NOW(), 0, NULL);

-- Напоминания
INSERT INTO `reminders` (`title`, `description`, `reminder_time`, `reminder_type`, `related_id`, `file_path`, `file_name`, `file_type`, `is_sent`, `user_id`, `created_at`) VALUES
('Напоминание о занятии', 'Не забудьте про занятие по математике', '2025-01-20 08:30:00', 'Lesson', 1, NULL, NULL, NULL, 0, 3, NOW()),
('Дедлайн по лабораторной', 'Срок сдачи лабораторной по физике', '2025-01-25 23:59:00', 'Deadline', 2, NULL, NULL, NULL, 0, 3, NOW()),
('Подготовка к тесту', 'Тест по программированию через 2 дня', '2025-01-19 18:00:00', 'Custom', NULL, NULL, NULL, NULL, 0, 4, NOW());

-- Тесты
INSERT INTO `tests` (`title`, `description`, `material_id`, `subject`, `created_by`, `created_at`, `is_active`, `question_count`, `question_types`, `time_limit_minutes`, `passing_score`) VALUES
('Тест по алгебре', 'Проверка знаний по квадратным уравнениям', 1, 'Математика', 2, NOW(), 1, 5, 'MultipleChoice,TrueFalse', 30, 70),
('Тест по механике', 'Законы Ньютона и кинематика', 2, 'Физика', 2, NOW(), 1, 4, 'MultipleChoice', 25, 75),
('Тест по программированию C#', 'Основы ООП и синтаксис C#', 3, 'Программирование', 5, NOW(), 1, 6, 'MultipleChoice,TrueFalse', 40, 80),
('Тест по базам данных', 'SQL запросы и нормализация', 4, 'Информатика', 5, NOW(), 1, 5, 'MultipleChoice', 35, 75),
('Тест по электричеству', 'Законы Ома и электрические цепи', 5, 'Физика', 2, NOW(), 1, 4, 'MultipleChoice,TrueFalse', 20, 70);

-- ===============================================================================
-- ВОПРОСЫ И ОТВЕТЫ ДЛЯ ТЕСТОВ
-- ===============================================================================

-- Вопросы для теста по алгебре (ID=1)
INSERT INTO `test_questions` (`test_id`, `question_text`, `question_type`, `correct_answer`, `points`, `order_index`) VALUES
(1, 'Что такое квадратное уравнение?', 'MultipleChoice', 'Уравнение вида ax² + bx + c = 0', 1, 1),
(1, 'Дискриминант квадратного уравнения вычисляется по формуле D = b² - 4ac', 'TrueFalse', 'True', 1, 2),
(1, 'Если дискриминант равен нулю, то уравнение имеет:', 'MultipleChoice', 'Один корень', 1, 3),
(1, 'Формула корней квадратного уравнения: x = (-b ± √D) / 2a', 'TrueFalse', 'True', 1, 4),
(1, 'При каком условии квадратное уравнение не имеет действительных корней?', 'MultipleChoice', 'D < 0', 1, 5);

-- Вопросы для теста по механике (ID=2)
INSERT INTO `test_questions` (`test_id`, `question_text`, `question_type`, `correct_answer`, `points`, `order_index`) VALUES
(2, 'Первый закон Ньютона гласит:', 'MultipleChoice', 'Тело сохраняет состояние покоя или равномерного прямолинейного движения', 1, 1),
(2, 'Второй закон Ньютона: F = ma', 'TrueFalse', 'True', 1, 2),
(2, 'Третий закон Ньютона:', 'MultipleChoice', 'Силы действия и противодействия равны по модулю и противоположны по направлению', 1, 3),
(2, 'Ускорение тела прямо пропорционально приложенной силе', 'TrueFalse', 'True', 1, 4);

-- Вопросы для теста по программированию (ID=3)
INSERT INTO `test_questions` (`test_id`, `question_text`, `question_type`, `correct_answer`, `points`, `order_index`) VALUES
(3, 'Что такое класс в C#?', 'MultipleChoice', 'Шаблон для создания объектов', 1, 1),
(3, 'C# поддерживает множественное наследование', 'TrueFalse', 'False', 1, 2),
(3, 'Что такое инкапсуляция?', 'MultipleChoice', 'Сокрытие внутренней реализации класса', 1, 3),
(3, 'Ключевое слово для наследования в C#:', 'MultipleChoice', ':', 1, 4),
(3, 'Полиморфизм позволяет одному интерфейсу представлять разные типы', 'TrueFalse', 'True', 1, 5),
(3, 'Что такое абстрактный класс?', 'MultipleChoice', 'Класс, который нельзя инстанцировать напрямую', 1, 6);

-- Вопросы для теста по базам данных (ID=4)
INSERT INTO `test_questions` (`test_id`, `question_text`, `question_type`, `correct_answer`, `points`, `order_index`) VALUES
(4, 'Что такое PRIMARY KEY?', 'MultipleChoice', 'Уникальный идентификатор записи', 1, 1),
(4, 'FOREIGN KEY создает связь между таблицами', 'TrueFalse', 'True', 1, 2),
(4, 'Что такое нормализация?', 'MultipleChoice', 'Процесс организации данных для уменьшения избыточности', 1, 3),
(4, 'SELECT * FROM table_name - это пример DDL команды', 'TrueFalse', 'False', 1, 4),
(4, 'Что такое индекс в базе данных?', 'MultipleChoice', 'Структура для ускорения поиска данных', 1, 5);

-- Вопросы для теста по электричеству (ID=5)
INSERT INTO `test_questions` (`test_id`, `question_text`, `question_type`, `correct_answer`, `points`, `order_index`) VALUES
(5, 'Закон Ома: U = I * R', 'TrueFalse', 'True', 1, 1),
(5, 'Что измеряется в амперах?', 'MultipleChoice', 'Сила тока', 1, 2),
(5, 'Первый закон Кирхгофа:', 'MultipleChoice', 'Сумма токов, входящих в узел, равна сумме токов, выходящих из узла', 1, 3),
(5, 'Мощность электрического тока вычисляется по формуле P = U * I', 'TrueFalse', 'True', 1, 4);

-- ===============================================================================
-- ОТВЕТЫ НА ВОПРОСЫ
-- ===============================================================================

-- Ответы для вопросов теста по алгебре
INSERT INTO `test_answers` (`question_id`, `answer_text`, `is_correct`, `order_index`) VALUES
(1, 'Уравнение вида ax² + bx + c = 0', 1, 1),
(1, 'Уравнение первой степени', 0, 2),
(1, 'Система уравнений', 0, 3),
(1, 'Линейное уравнение', 0, 4),
(2, 'True', 1, 1),
(2, 'False', 0, 2),
(3, 'Два корня', 0, 1),
(3, 'Один корень', 1, 2),
(3, 'Нет корней', 0, 3),
(3, 'Бесконечно много корней', 0, 4),
(4, 'True', 1, 1),
(4, 'False', 0, 2),
(5, 'D > 0', 0, 1),
(5, 'D = 0', 0, 2),
(5, 'D < 0', 1, 3),
(5, 'D ≥ 0', 0, 4);

-- Ответы для вопросов теста по механике
INSERT INTO `test_answers` (`question_id`, `answer_text`, `is_correct`, `order_index`) VALUES
(6, 'Тело сохраняет состояние покоя или равномерного прямолинейного движения', 1, 1),
(6, 'Сила равна произведению массы на ускорение', 0, 2),
(6, 'Силы действия и противодействия равны', 0, 3),
(6, 'Энергия сохраняется', 0, 4),
(7, 'True', 1, 1),
(7, 'False', 0, 2),
(8, 'Силы действия и противодействия равны по модулю и противоположны по направлению', 1, 1),
(8, 'Сила пропорциональна скорости', 0, 2),
(8, 'Ускорение обратно пропорционально массе', 0, 3),
(8, 'Импульс сохраняется', 0, 4),
(9, 'True', 1, 1),
(9, 'False', 0, 2);

-- Ответы для вопросов теста по программированию
INSERT INTO `test_answers` (`question_id`, `answer_text`, `is_correct`, `order_index`) VALUES
(10, 'Шаблон для создания объектов', 1, 1),
(10, 'Функция', 0, 2),
(10, 'Переменная', 0, 3),
(10, 'Метод', 0, 4),
(11, 'True', 0, 1),
(11, 'False', 1, 2),
(12, 'Сокрытие внутренней реализации класса', 1, 1),
(12, 'Наследование свойств', 0, 2),
(12, 'Множественное наследование', 0, 3),
(12, 'Переопределение методов', 0, 4),
(13, ':', 1, 1),
(13, 'extends', 0, 2),
(13, 'implements', 0, 3),
(13, 'inherits', 0, 4),
(14, 'True', 1, 1),
(14, 'False', 0, 2),
(15, 'Класс, который нельзя инстанцировать напрямую', 1, 1),
(15, 'Обычный класс', 0, 2),
(15, 'Статический класс', 0, 3),
(15, 'Частичный класс', 0, 4);

-- Ответы для вопросов теста по базам данных
INSERT INTO `test_answers` (`question_id`, `answer_text`, `is_correct`, `order_index`) VALUES
(16, 'Уникальный идентификатор записи', 1, 1),
(16, 'Внешний ключ', 0, 2),
(16, 'Индекс', 0, 3),
(16, 'Ограничение', 0, 4),
(17, 'True', 1, 1),
(17, 'False', 0, 2),
(18, 'Процесс организации данных для уменьшения избыточности', 1, 1),
(18, 'Создание индексов', 0, 2),
(18, 'Резервное копирование', 0, 3),
(18, 'Шифрование данных', 0, 4),
(19, 'True', 0, 1),
(19, 'False', 1, 2),
(20, 'Структура для ускорения поиска данных', 1, 1),
(20, 'Ограничение целостности', 0, 2),
(20, 'Внешний ключ', 0, 3),
(20, 'Первичный ключ', 0, 4);

-- Ответы для вопросов теста по электричеству
INSERT INTO `test_answers` (`question_id`, `answer_text`, `is_correct`, `order_index`) VALUES
(21, 'True', 1, 1),
(21, 'False', 0, 2),
(22, 'Сила тока', 1, 1),
(22, 'Напряжение', 0, 2),
(22, 'Сопротивление', 0, 3),
(22, 'Мощность', 0, 4),
(23, 'Сумма токов, входящих в узел, равна сумме токов, выходящих из узла', 1, 1),
(23, 'Сумма напряжений в контуре равна нулю', 0, 2),
(23, 'Мощность равна произведению тока на напряжение', 0, 3),
(23, 'Сопротивление обратно пропорционально току', 0, 4),
(24, 'True', 1, 1),
(24, 'False', 0, 2);

-- ===============================================================================
-- ПРИМЕРЫ РЕЗУЛЬТАТОВ ТЕСТОВ
-- ===============================================================================

INSERT INTO `test_results` (`test_id`, `user_id`, `score`, `total_points`, `percentage`, `completed_at`, `grade`, `is_passed`, `time_taken_minutes`) VALUES
(1, 3, 4, 5, 80.00, '2025-01-15 10:30:00', 'B', 1, 25),
(1, 4, 3, 5, 60.00, '2025-01-15 11:15:00', 'C', 0, 28),
(2, 3, 3, 4, 75.00, '2025-01-16 09:45:00', 'B', 1, 20),
(3, 4, 5, 6, 83.33, '2025-01-17 14:20:00', 'B', 1, 35),
(4, 3, 4, 5, 80.00, '2025-01-18 16:10:00', 'B', 1, 30);

-- ===============================================================================
-- АКТИВНЫЕ СЕССИИ ТЕСТИРОВАНИЯ
-- ===============================================================================

INSERT INTO `testsessions` (`user_id`, `test_id`, `current_question_index`, `answers_json`, `started_at`, `completed_at`, `is_completed`) VALUES
(3, 5, 2, '{"1": "True", "2": "Сила тока"}', '2025-01-19 10:00:00', NULL, 0),
(4, 1, 0, '{}', '2025-01-19 11:30:00', NULL, 0);

-- ===============================================================================
-- ВОССТАНОВЛЕНИЕ ОГРАНИЧЕНИЙ И ПРОВЕРКА
-- ===============================================================================

SET FOREIGN_KEY_CHECKS = 1;

-- Проверка результатов
SELECT '=== СТАТИСТИКА БАЗЫ ДАННЫХ ===' as info;
SELECT 'Пользователи:' as Table_Name, COUNT(*) as Count FROM users
UNION ALL
SELECT 'Материалы:', COUNT(*) FROM materials
UNION ALL
SELECT 'Расписание:', COUNT(*) FROM schedules
UNION ALL
SELECT 'Напоминания:', COUNT(*) FROM reminders
UNION ALL
SELECT 'Тесты:', COUNT(*) FROM tests
UNION ALL
SELECT 'Вопросы:', COUNT(*) FROM test_questions
UNION ALL
SELECT 'Ответы:', COUNT(*) FROM test_answers
UNION ALL
SELECT 'Результаты:', COUNT(*) FROM test_results
UNION ALL
SELECT 'Сессии:', COUNT(*) FROM testsessions;

-- Показать структуру основных таблиц
SELECT '=== СТРУКТУРА ТАБЛИЦ ===' as info;
SHOW TABLES;

SELECT '=== ВНЕШНИЕ КЛЮЧИ ===' as info;
SELECT 
    TABLE_NAME as 'Таблица',
    COLUMN_NAME as 'Колонка',
    CONSTRAINT_NAME as 'Ограничение',
    REFERENCED_TABLE_NAME as 'Ссылается на таблицу'
FROM information_schema.KEY_COLUMN_USAGE 
WHERE TABLE_SCHEMA = 'telegram_bot_db' 
AND REFERENCED_TABLE_NAME IS NOT NULL
ORDER BY TABLE_NAME;

SELECT '=== БАЗА ДАННЫХ УСПЕШНО НАСТРОЕНА! ===' as Status;
