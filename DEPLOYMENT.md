# 🚀 Развертывание Telegram бота на бесплатных серверах

## 📋 Обзор платформ

### 🆓 Бесплатные платформы для развертывания:

1. **Railway** (рекомендуется) - 500 часов в месяц бесплатно
2. **Render** - 750 часов в месяц бесплатно  
3. **Heroku** - 550 часов в месяц бесплатно
4. **Fly.io** - 160 часов в месяц бесплатно

## 🚂 Railway (Рекомендуется)

### 1️⃣ Подготовка

1. **Создайте аккаунт на [Railway.app](https://railway.app)**
2. **Подключите GitHub репозиторий**
3. **Настройте переменные окружения**

### 2️⃣ Настройка переменных окружения

В Railway Dashboard добавьте следующие переменные:

```
TELEGRAM_BOT_TOKEN=ваш_токен_бота
DATABASE_URL=mysql://username:password@host:port/database
WEBHOOK_URL=https://your-app-name.railway.app/webhook
ASPNETCORE_ENVIRONMENT=Production
```

### 3️⃣ Настройка базы данных

**Вариант 1: MySQL на Railway**
1. Добавьте MySQL сервис в Railway
2. Скопируйте строку подключения
3. Установите переменную `DATABASE_URL`

**Вариант 2: Внешняя база данных**
- **PlanetScale** (бесплатно до 1GB)
- **Supabase** (бесплатно до 500MB)
- **Neon** (бесплатно до 3GB)

### 4️⃣ Развертывание

1. Railway автоматически обнаружит Dockerfile
2. Приложение будет собрано и развернуто
3. Получите URL вашего приложения

### 5️⃣ Настройка Webhook

```bash
curl -X POST "https://api.telegram.org/bot<YOUR_BOT_TOKEN>/setWebhook" \
     -H "Content-Type: application/json" \
     -d '{"url": "https://your-app-name.railway.app/webhook"}'
```

## 🎨 Render

### 1️⃣ Подготовка

1. **Создайте аккаунт на [Render.com](https://render.com)**
2. **Подключите GitHub репозиторий**

### 2️⃣ Настройка сервиса

**Web Service:**
- **Build Command:** `docker build -t telegram-bot .`
- **Start Command:** `docker run -p 10000:8080 telegram-bot`
- **Environment:** Docker

**Database Service:**
- **Type:** PostgreSQL (бесплатно до 1GB)
- **Или подключите внешнюю MySQL базу**

### 3️⃣ Переменные окружения

```
TELEGRAM_BOT_TOKEN=ваш_токен_бота
DATABASE_URL=postgresql://username:password@host:port/database
WEBHOOK_URL=https://your-app-name.onrender.com/webhook
ASPNETCORE_ENVIRONMENT=Production
```

## 🦅 Fly.io

### 1️⃣ Установка Fly CLI

```bash
# Windows (PowerShell)
iwr https://fly.io/install.ps1 -useb | iex

# macOS/Linux
curl -L https://fly.io/install.sh | sh
```

### 2️⃣ Создание fly.toml

```toml
app = "your-telegram-bot"
primary_region = "ams"

[build]

[env]
  ASPNETCORE_ENVIRONMENT = "Production"
  ASPNETCORE_URLS = "http://0.0.0.0:8080"

[[services]]
  protocol = "tcp"
  internal_port = 8080
  processes = ["app"]

  [[services.ports]]
    port = 80
    handlers = ["http"]
    force_https = true

  [[services.ports]]
    port = 443
    handlers = ["tls", "http"]

  [services.concurrency]
    type = "connections"
    hard_limit = 25
    soft_limit = 20

  [[services.tcp_checks]]
    interval = "15s"
    timeout = "2s"
    grace_period = "1s"
```

### 3️⃣ Развертывание

```bash
fly auth login
fly launch
fly deploy
```

## 🐳 Локальное тестирование с Docker

### 1️⃣ Подготовка

```bash
# Клонируйте репозиторий
git clone <your-repo-url>
cd telegram-bot

# Создайте .env файл
cp env.example .env
# Отредактируйте .env файл с вашими настройками
```

### 2️⃣ Запуск

```bash
# Запустите с Docker Compose
docker-compose up -d

# Проверьте логи
docker-compose logs -f app
```

### 3️⃣ Тестирование

- **Приложение:** http://localhost:8080
- **База данных:** localhost:3306
- **Telegram бот:** Найдите вашего бота в Telegram

## 🔧 Настройка базы данных

### 1️⃣ Создание базы данных

```sql
-- Выполните скрипт из Database/Complete_Setup.sql
-- Это создаст все необходимые таблицы
```

### 2️⃣ Заполнение тестовыми данными

```sql
-- Выполните скрипт из Database/Complete_Test_Data.sql
-- Это добавит тестовые данные для демонстрации
```

## 📱 Настройка Telegram бота

### 1️⃣ Создание бота

1. Найдите [@BotFather](https://t.me/botfather) в Telegram
2. Отправьте команду `/newbot`
3. Следуйте инструкциям
4. Сохраните токен бота

### 2️⃣ Настройка команд

```bash
curl -X POST "https://api.telegram.org/bot<YOUR_BOT_TOKEN>/setMyCommands" \
     -H "Content-Type: application/json" \
     -d '{
       "commands": [
         {"command": "start", "description": "Начать работу с ботом"},
         {"command": "help", "description": "Справка по командам"},
         {"command": "schedule", "description": "Просмотр расписания"},
         {"command": "materials", "description": "Доступ к материалам"},
         {"command": "tests", "description": "Прохождение тестов"},
         {"command": "reminders", "description": "Управление напоминаниями"},
         {"command": "admin", "description": "Панель администратора"},
         {"command": "teacher", "description": "Панель преподавателя"}
       ]
     }'
```

## 🚨 Решение проблем

### ❌ Бот не отвечает

1. **Проверьте токен бота**
2. **Убедитесь, что приложение запущено**
3. **Проверьте логи приложения**

### ❌ Ошибки базы данных

1. **Проверьте строку подключения**
2. **Убедитесь, что база данных доступна**
3. **Проверьте права доступа**

### ❌ Webhook не работает

1. **Проверьте URL webhook**
2. **Убедитесь, что приложение принимает POST запросы**
3. **Проверьте SSL сертификат**

## 📊 Мониторинг

### 1️⃣ Логи приложения

```bash
# Railway
railway logs

# Render
# Логи доступны в Dashboard

# Fly.io
fly logs
```

### 2️⃣ Метрики

- **CPU использование**
- **Память**
- **Сетевая активность**
- **Ошибки**

## 🔄 Обновление

### 1️⃣ Автоматическое обновление

При push в main ветку:
- Railway: автоматически пересобирает и развертывает
- Render: автоматически пересобирает и развертывает
- Fly.io: требует `fly deploy`

### 2️⃣ Ручное обновление

```bash
# Railway
railway up

# Fly.io
fly deploy
```

## 💰 Стоимость

### 🆓 Бесплатные планы

- **Railway:** 500 часов/месяц
- **Render:** 750 часов/месяц
- **Fly.io:** 160 часов/месяц

### 💳 Платные планы

- **Railway:** $5/месяц за неограниченное время
- **Render:** $7/месяц за неограниченное время
- **Fly.io:** $1.94/месяц за неограниченное время

## 🎯 Рекомендации

### ✅ Лучший выбор для начала

1. **Railway** - самый простой в настройке
2. **Render** - больше бесплатных часов
3. **Fly.io** - лучшая производительность

### 🔧 Для production

1. **Используйте платные планы** для стабильности
2. **Настройте мониторинг** и алерты
3. **Регулярно обновляйте** зависимости

## 📞 Поддержка

Если у вас возникли проблемы:

1. **Проверьте логи** приложения
2. **Обратитесь к документации** платформы
3. **Создайте issue** в репозитории

---

**Удачного развертывания!** 🚀
