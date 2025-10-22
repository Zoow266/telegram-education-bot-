using Microsoft.EntityFrameworkCore;
using TelegramBot.Data;
using TelegramBot.Models;

namespace TelegramBot.Services
{
    public class TestScoringService
    {
        private readonly ApplicationDbContext _context;

        public TestScoringService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<TestResult> CalculateScoreAsync(int testId, int userId, Dictionary<int, string> userAnswers, int? timeTakenMinutes = null)
        {
            var test = await _context.Tests
                .Include(t => t.Questions)
                .ThenInclude(q => q.Answers)
                .FirstOrDefaultAsync(t => t.Id == testId);

            if (test == null)
                throw new ArgumentException("Test not found");

            var questions = test.Questions.OrderBy(q => q.OrderIndex).ToList();
            var totalPoints = questions.Sum(q => q.Points);
            var earnedPoints = 0;

            // Подсчитываем правильные ответы
            foreach (var question in questions)
            {
                if (userAnswers.ContainsKey(question.Id))
                {
                    var userAnswer = userAnswers[question.Id];
                    var correctAnswer = question.CorrectAnswer;

                    if (IsAnswerCorrect(question, userAnswer))
                    {
                        earnedPoints += question.Points;
                    }
                }
            }

            var percentage = totalPoints > 0 ? (decimal)earnedPoints / totalPoints * 100 : 0;
            var isPassed = percentage >= test.PassingScore;
            var grade = CalculateGrade(percentage);

            var result = new TestResult
            {
                TestId = testId,
                UserId = userId,
                Score = earnedPoints,
                TotalPoints = totalPoints,
                Percentage = percentage,
                Grade = grade,
                IsPassed = isPassed,
                TimeTakenMinutes = timeTakenMinutes,
                CompletedAt = DateTime.UtcNow
            };

            _context.TestResults.Add(result);
            await _context.SaveChangesAsync();

            return result;
        }

        private bool IsAnswerCorrect(TestQuestion question, string userAnswer)
        {
            switch (question.Type)
            {
                case "MultipleChoice":
                    return question.Answers.Any(a => a.IsCorrect && a.AnswerText == userAnswer);
                
                case "TrueFalse":
                    return question.CorrectAnswer?.ToLower() == userAnswer.ToLower();
                
                case "OpenEnded":
                    // Для открытых вопросов можно добавить более сложную логику
                    return question.CorrectAnswer?.ToLower().Contains(userAnswer.ToLower()) == true;
                
                default:
                    return false;
            }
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

        public async Task<List<TestResult>> GetUserTestResultsAsync(int userId)
        {
            return await _context.TestResults
                .Include(r => r.Test)
                .Where(r => r.UserId == userId)
                .OrderByDescending(r => r.CompletedAt)
                .ToListAsync();
        }

        public async Task<List<TestResult>> GetTestResultsAsync(int testId)
        {
            return await _context.TestResults
                .Include(r => r.User)
                .Where(r => r.TestId == testId)
                .OrderByDescending(r => r.CompletedAt)
                .ToListAsync();
        }

        public async Task<TestStatistics> GetTestStatisticsAsync(int testId)
        {
            var results = await _context.TestResults
                .Where(r => r.TestId == testId)
                .ToListAsync();

            if (!results.Any())
                return new TestStatistics();

            return new TestStatistics
            {
                TotalAttempts = results.Count,
                PassedAttempts = results.Count(r => r.IsPassed),
                AverageScore = results.Average(r => r.Percentage),
                HighestScore = results.Max(r => r.Percentage),
                LowestScore = results.Min(r => r.Percentage),
                AverageTime = results.Where(r => r.TimeTakenMinutes.HasValue).Average(r => r.TimeTakenMinutes!.Value),
                GradeDistribution = results.GroupBy(r => r.Grade)
                    .ToDictionary(g => g.Key ?? "Unknown", g => g.Count())
            };
        }

        public class TestStatistics
        {
            public int TotalAttempts { get; set; }
            public int PassedAttempts { get; set; }
            public decimal AverageScore { get; set; }
            public decimal HighestScore { get; set; }
            public decimal LowestScore { get; set; }
            public double AverageTime { get; set; }
            public Dictionary<string, int> GradeDistribution { get; set; } = new();
        }
    }
}
