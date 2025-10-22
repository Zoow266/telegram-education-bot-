using Microsoft.EntityFrameworkCore;
using TelegramBot.Data;
using TelegramBot.Models;

namespace TelegramBot.Services
{
    public class TestService
    {
        private readonly ApplicationDbContext _context;

        public TestService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<List<Test>> GetTestsAsync(int? limit = null)
        {
            var query = _context.Tests
                .Where(t => t.IsActive)
                .Include(t => t.Questions)
                .OrderByDescending(t => t.CreatedAt);

            if (limit.HasValue)
                return await query.Take(limit.Value).ToListAsync();

            return await query.ToListAsync();
        }

        public async Task<Test?> GetTestByIdAsync(int id)
        {
            return await _context.Tests
                .Where(t => t.IsActive)
                .Include(t => t.Questions)
                    .ThenInclude(q => q.Answers)
                .FirstOrDefaultAsync(t => t.Id == id);
        }

        public async Task<Test> CreateTestAsync(Test test)
        {
            _context.Tests.Add(test);
            await _context.SaveChangesAsync();
            return test;
        }

        public async Task<Test?> UpdateTestAsync(Test test)
        {
            var existingTest = await _context.Tests.FindAsync(test.Id);
            if (existingTest == null) return null;

            existingTest.Title = test.Title;
            existingTest.Description = test.Description;
            existingTest.Subject = test.Subject;
            existingTest.QuestionCount = test.QuestionCount;
            existingTest.TimeLimitMinutes = test.TimeLimitMinutes;
            existingTest.PassingScore = test.PassingScore;
            existingTest.QuestionTypes = test.QuestionTypes;

            await _context.SaveChangesAsync();
            return existingTest;
        }

        public async Task<TestQuestion> AddQuestionAsync(TestQuestion question)
        {
            _context.TestQuestions.Add(question);
            await _context.SaveChangesAsync();
            return question;
        }

        public async Task<TestAnswer> AddAnswerAsync(TestAnswer answer)
        {
            _context.TestAnswers.Add(answer);
            await _context.SaveChangesAsync();
            return answer;
        }

        public async Task<TestResult> SubmitTestResultAsync(TestResult result)
        {
            _context.TestResults.Add(result);
            await _context.SaveChangesAsync();
            return result;
        }

        public async Task<List<TestResult>> GetUserTestResultsAsync(int userId)
        {
            return await _context.TestResults
                .Where(r => r.UserId == userId)
                .Include(r => r.Test)
                .OrderByDescending(r => r.CompletedAt)
                .ToListAsync();
        }

        public async Task<List<TestResult>> GetTestResultsAsync(int testId)
        {
            return await _context.TestResults
                .Where(r => r.TestId == testId)
                .Include(r => r.User)
                .OrderByDescending(r => r.CompletedAt)
                .ToListAsync();
        }

        public async Task<bool> DeleteTestAsync(int id)
        {
            var test = await _context.Tests.FindAsync(id);
            if (test == null) return false;

            test.IsActive = false;
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<List<string>> GetSubjectsAsync()
        {
            return await _context.Tests
                .Where(t => t.IsActive && !string.IsNullOrEmpty(t.Subject))
                .Select(t => t.Subject!)
                .Distinct()
                .ToListAsync();
        }

        public async Task<List<Test>> GetTestsBySubjectAsync(string subject)
        {
            return await _context.Tests
                .Where(t => t.IsActive && t.Subject == subject)
                .Include(t => t.Questions)
                .OrderByDescending(t => t.CreatedAt)
                .ToListAsync();
        }

        public async Task<List<Test>> GetTestsByCreatorAsync(int creatorId)
        {
            return await _context.Tests
                .Where(t => t.CreatedBy == creatorId && t.IsActive)
                .Include(t => t.Questions)
                .OrderByDescending(t => t.CreatedAt)
                .ToListAsync();
        }

        public async Task<List<Test>> SearchTestsAsync(string searchTerm, int? creatorId = null)
        {
            var query = _context.Tests
                .Where(t => t.IsActive && 
                           (t.Title.Contains(searchTerm) || 
                            t.Description.Contains(searchTerm) || 
                            t.Subject.Contains(searchTerm)));

            if (creatorId.HasValue)
            {
                query = query.Where(t => t.CreatedBy == creatorId.Value);
            }

            return await query
                .Include(t => t.Questions)
                .OrderByDescending(t => t.CreatedAt)
                .ToListAsync();
        }

        public async Task<List<string>> GetTestSubjectsAsync()
        {
            return await _context.Tests
                .Where(t => t.IsActive && !string.IsNullOrEmpty(t.Subject))
                .Select(t => t.Subject)
                .Distinct()
                .OrderBy(s => s)
                .ToListAsync();
        }
    }
}
