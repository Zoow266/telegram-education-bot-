using Microsoft.EntityFrameworkCore;
using TelegramBot.Data;
using TelegramBot.Models;

namespace TelegramBot.Services
{
    public class AnalyticsService
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<AnalyticsService> _logger;

        public AnalyticsService(ApplicationDbContext context, ILogger<AnalyticsService> logger)
        {
            _context = context;
            _logger = logger;
        }

        // Общая статистика преподавателя
        public async Task<TeacherAnalytics> GetTeacherAnalyticsAsync(int teacherId)
        {
            var schedules = await _context.Schedules
                .Where(s => s.TeacherId == teacherId)
                .ToListAsync();

            var tests = await _context.Tests
                .Where(t => t.CreatedBy == teacherId && t.IsActive)
                .ToListAsync();

            var testResults = await _context.TestResults
                .Include(tr => tr.Test)
                .Where(tr => tr.Test.CreatedBy == teacherId)
                .ToListAsync();

            var students = await _context.Users
                .Where(u => u.Role == "Student" && u.IsActive)
                .ToListAsync();

            return new TeacherAnalytics
            {
                TotalSchedules = schedules.Count,
                TotalTests = tests.Count,
                TotalStudents = students.Count,
                TotalTestAttempts = testResults.Count,
                AverageTestScore = testResults.Any() ? (double)testResults.Average(tr => tr.Percentage) : 0,
                PassRate = testResults.Any() ? (double)testResults.Count(tr => tr.IsPassed) / testResults.Count * 100 : 0,
                MostPopularSubject = GetMostPopularSubject(schedules, tests),
                RecentActivity = await GetRecentActivityAsync(teacherId)
            };
        }

        // Статистика по тестам
        public async Task<List<TestAnalytics>> GetTestAnalyticsAsync(int teacherId)
        {
            var tests = await _context.Tests
                .Where(t => t.CreatedBy == teacherId && t.IsActive)
                .Include(t => t.Results)
                .ToListAsync();

            var analytics = new List<TestAnalytics>();

            foreach (var test in tests)
            {
                var results = test.Results.ToList();
                analytics.Add(new TestAnalytics
                {
                    TestId = test.Id,
                    TestTitle = test.Title,
                    Subject = test.Subject ?? "Не указан",
                    TotalAttempts = results.Count,
                    AverageScore = results.Any() ? (double)results.Average(r => r.Percentage) : 0,
                    PassRate = results.Any() ? (double)results.Count(r => r.IsPassed) / results.Count * 100 : 0,
                    BestScore = results.Any() ? (double)results.Max(r => r.Percentage) : 0,
                    WorstScore = results.Any() ? (double)results.Min(r => r.Percentage) : 0,
                    AverageTime = results.Any() ? results.Average(r => r.TimeTakenMinutes ?? 0) : 0,
                    CreatedAt = test.CreatedAt
                });
            }

            return analytics.OrderByDescending(a => a.TotalAttempts).ToList();
        }

        // Статистика по студентам
        public async Task<List<StudentAnalytics>> GetStudentAnalyticsAsync(int teacherId)
        {
            var students = await _context.Users
                .Where(u => u.Role == "Student" && u.IsActive)
                .Include(u => u.TestResults)
                .ThenInclude(tr => tr.Test)
                .Where(u => u.TestResults.Any(tr => tr.Test.CreatedBy == teacherId))
                .ToListAsync();

            var analytics = new List<StudentAnalytics>();

            foreach (var student in students)
            {
                var results = student.TestResults.Where(tr => tr.Test.CreatedBy == teacherId).ToList();
                analytics.Add(new StudentAnalytics
                {
                    StudentId = student.Id,
                    StudentName = $"{student.FirstName} {student.LastName}",
                    TotalTests = results.Count,
                    AverageScore = results.Any() ? (double)results.Average(r => r.Percentage) : 0,
                    PassedTests = results.Count(r => r.IsPassed),
                    FailedTests = results.Count(r => !r.IsPassed),
                    BestScore = results.Any() ? (double)results.Max(r => r.Percentage) : 0,
                    LastTestDate = results.Any() ? results.Max(r => r.CompletedAt) : null
                });
            }

            return analytics.OrderByDescending(a => a.AverageScore).ToList();
        }

        // Статистика по предметам
        public async Task<List<SubjectAnalytics>> GetSubjectAnalyticsAsync(int teacherId)
        {
            var subjects = await _context.Tests
                .Where(t => t.CreatedBy == teacherId && t.IsActive && !string.IsNullOrEmpty(t.Subject))
                .GroupBy(t => t.Subject)
                .Select(g => new { Subject = g.Key, Tests = g.ToList() })
                .ToListAsync();

            var analytics = new List<SubjectAnalytics>();

            foreach (var subject in subjects)
            {
                var allResults = await _context.TestResults
                    .Include(tr => tr.Test)
                    .Where(tr => tr.Test.CreatedBy == teacherId && tr.Test.Subject == subject.Subject)
                    .ToListAsync();

                analytics.Add(new SubjectAnalytics
                {
                    Subject = subject.Subject,
                    TotalTests = subject.Tests.Count,
                    TotalAttempts = allResults.Count,
                    AverageScore = allResults.Any() ? (double)allResults.Average(r => r.Percentage) : 0,
                    PassRate = allResults.Any() ? (double)allResults.Count(r => r.IsPassed) / allResults.Count * 100 : 0,
                    UniqueStudents = allResults.Select(r => r.UserId).Distinct().Count()
                });
            }

            return analytics.OrderByDescending(a => a.TotalAttempts).ToList();
        }

        // Недавняя активность
        private async Task<List<RecentActivity>> GetRecentActivityAsync(int teacherId)
        {
            var activities = new List<RecentActivity>();

            // Недавние занятия
            var recentSchedules = await _context.Schedules
                .Where(s => s.TeacherId == teacherId)
                .OrderByDescending(s => s.CreatedAt)
                .Take(5)
                .ToListAsync();

            foreach (var schedule in recentSchedules)
            {
                activities.Add(new RecentActivity
                {
                    Type = "Schedule",
                    Title = schedule.Title,
                    Description = $"Занятие по {schedule.Subject ?? "неизвестному предмету"}",
                    Date = schedule.CreatedAt,
                    Icon = "📅"
                });
            }

            // Недавние тесты
            var recentTests = await _context.Tests
                .Where(t => t.CreatedBy == teacherId)
                .OrderByDescending(t => t.CreatedAt)
                .Take(5)
                .ToListAsync();

            foreach (var test in recentTests)
            {
                activities.Add(new RecentActivity
                {
                    Type = "Test",
                    Title = test.Title,
                    Description = $"Тест по {test.Subject ?? "неизвестному предмету"}",
                    Date = test.CreatedAt,
                    Icon = "📝"
                });
            }

            // Недавние результаты
            var recentResults = await _context.TestResults
                .Include(tr => tr.Test)
                .Include(tr => tr.User)
                .Where(tr => tr.Test.CreatedBy == teacherId)
                .OrderByDescending(tr => tr.CompletedAt)
                .Take(5)
                .ToListAsync();

            foreach (var result in recentResults)
            {
                activities.Add(new RecentActivity
                {
                    Type = "Result",
                    Title = $"{result.User.FirstName} {result.User.LastName}",
                    Description = $"Прошел тест '{result.Test.Title}' с результатом {result.Percentage:F1}%",
                    Date = result.CompletedAt,
                    Icon = result.IsPassed ? "✅" : "❌"
                });
            }

            return activities.OrderByDescending(a => a.Date).Take(10).ToList();
        }

        // Самый популярный предмет
        private string GetMostPopularSubject(List<Schedule> schedules, List<Test> tests)
        {
            var allSubjects = schedules.Select(s => s.Subject)
                .Concat(tests.Select(t => t.Subject))
                .Where(s => !string.IsNullOrEmpty(s))
                .GroupBy(s => s)
                .OrderByDescending(g => g.Count())
                .FirstOrDefault();

            return allSubjects?.Key ?? "Не определен";
        }
    }

    // Модели для аналитики
    public class TeacherAnalytics
    {
        public int TotalSchedules { get; set; }
        public int TotalTests { get; set; }
        public int TotalStudents { get; set; }
        public int TotalTestAttempts { get; set; }
        public double AverageTestScore { get; set; }
        public double PassRate { get; set; }
        public string MostPopularSubject { get; set; } = "";
        public List<RecentActivity> RecentActivity { get; set; } = new();
    }

    public class TestAnalytics
    {
        public int TestId { get; set; }
        public string TestTitle { get; set; } = "";
        public string Subject { get; set; } = "";
        public int TotalAttempts { get; set; }
        public double AverageScore { get; set; }
        public double PassRate { get; set; }
        public double BestScore { get; set; }
        public double WorstScore { get; set; }
        public double AverageTime { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class StudentAnalytics
    {
        public int StudentId { get; set; }
        public string StudentName { get; set; } = "";
        public int TotalTests { get; set; }
        public double AverageScore { get; set; }
        public int PassedTests { get; set; }
        public int FailedTests { get; set; }
        public double BestScore { get; set; }
        public DateTime? LastTestDate { get; set; }
    }

    public class SubjectAnalytics
    {
        public string Subject { get; set; } = "";
        public int TotalTests { get; set; }
        public int TotalAttempts { get; set; }
        public double AverageScore { get; set; }
        public double PassRate { get; set; }
        public int UniqueStudents { get; set; }
    }

    public class RecentActivity
    {
        public string Type { get; set; } = "";
        public string Title { get; set; } = "";
        public string Description { get; set; } = "";
        public DateTime Date { get; set; }
        public string Icon { get; set; } = "";
    }
}
