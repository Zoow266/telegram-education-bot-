using Microsoft.EntityFrameworkCore;
using TelegramBot.Data;
using TelegramBot.Models;
using System.Text.Json;

namespace TelegramBot.Services
{
    public class TestSessionService
    {
        private readonly ApplicationDbContext _context;

        public TestSessionService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<TestSession?> GetActiveSessionAsync(int userId, int testId)
        {
            return await _context.TestSessions
                .Where(s => s.UserId == userId && s.TestId == testId && !s.IsCompleted)
                .FirstOrDefaultAsync();
        }

        public async Task<TestSession> CreateSessionAsync(int userId, int testId)
        {
            // Завершаем предыдущие сессии для этого теста
            var existingSessions = await _context.TestSessions
                .Where(s => s.UserId == userId && s.TestId == testId && !s.IsCompleted)
                .ToListAsync();

            foreach (var session in existingSessions)
            {
                session.IsCompleted = true;
                session.CompletedAt = DateTime.UtcNow;
            }

            var newSession = new TestSession
            {
                UserId = userId,
                TestId = testId,
                CurrentQuestionIndex = 0,
                AnswersJson = "{}",
                StartedAt = DateTime.UtcNow,
                IsCompleted = false
            };

            _context.TestSessions.Add(newSession);
            await _context.SaveChangesAsync();
            return newSession;
        }

        public async Task<bool> SaveAnswerAsync(int sessionId, int questionId, int answerId)
        {
            var session = await _context.TestSessions.FindAsync(sessionId);
            if (session == null) return false;

            var answers = JsonSerializer.Deserialize<Dictionary<string, string>>(session.AnswersJson) ?? new Dictionary<string, string>();
            answers[questionId.ToString()] = answerId.ToString();
            session.AnswersJson = JsonSerializer.Serialize(answers);

            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> MoveToNextQuestionAsync(int sessionId)
        {
            var session = await _context.TestSessions.FindAsync(sessionId);
            if (session == null) return false;

            session.CurrentQuestionIndex++;
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> CompleteSessionAsync(int sessionId)
        {
            var session = await _context.TestSessions
                .Include(s => s.Test)
                .ThenInclude(t => t.Questions)
                .ThenInclude(q => q.Answers)
                .FirstOrDefaultAsync(s => s.Id == sessionId);

            if (session == null) return false;

            session.IsCompleted = true;
            session.CompletedAt = DateTime.UtcNow;

            // Подсчитываем результаты
            var answers = JsonSerializer.Deserialize<Dictionary<string, string>>(session.AnswersJson) ?? new Dictionary<string, string>();
            int score = 0;
            int totalPoints = 0;

            foreach (var question in session.Test.Questions.OrderBy(q => q.OrderIndex))
            {
                totalPoints += question.Points;
                
                if (answers.TryGetValue(question.Id.ToString(), out var answerIdStr) && 
                    int.TryParse(answerIdStr, out var answerId))
                {
                    bool isCorrect = false;
                    
                    if (question.Type == "TrueFalse")
                    {
                        // Для True/False вопросов используем виртуальные ID
                        // -1 означает правильный ответ, -2 означает неправильный
                        isCorrect = (answerId == -1);
                        Console.WriteLine($"True/False вопрос {question.Id}: answerId={answerId}, isCorrect={isCorrect}");
                    }
                    else
                    {
                        // Для обычных вопросов ищем ответ в базе данных
                        var answer = question.Answers.FirstOrDefault(a => a.Id == answerId);
                        isCorrect = answer != null && answer.IsCorrect;
                    }
                    
                    if (isCorrect)
                    {
                        score += question.Points;
                    }
                }
            }

            var percentage = totalPoints > 0 ? (decimal)score / totalPoints * 100 : 0;
            var isPassed = percentage >= session.Test.PassingScore;
            var grade = CalculateGrade(percentage);
            var timeTaken = (int)(DateTime.UtcNow - session.StartedAt).TotalMinutes;

            // Создаем результат теста
            var result = new TestResult
            {
                TestId = session.TestId,
                UserId = session.UserId,
                Score = score,
                TotalPoints = totalPoints,
                Percentage = percentage,
                CompletedAt = DateTime.UtcNow,
                Grade = grade,
                IsPassed = isPassed,
                TimeTakenMinutes = timeTaken
            };

            _context.TestResults.Add(result);
            await _context.SaveChangesAsync();
            return true;
        }

        private string CalculateGrade(decimal percentage)
        {
            return percentage switch
            {
                >= 90 => "A",
                >= 80 => "B",
                >= 70 => "C",
                >= 60 => "D",
                _ => "F"
            };
        }
    }
}
