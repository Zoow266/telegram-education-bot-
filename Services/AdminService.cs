using Microsoft.EntityFrameworkCore;
using TelegramBot.Data;
using TelegramBot.Models;

namespace TelegramBot.Services
{
    public class AdminService
    {
        private readonly ApplicationDbContext _context;
        private readonly UserService _userService;

        public AdminService(ApplicationDbContext context, UserService userService)
        {
            _context = context;
            _userService = userService;
        }

        // Управление пользователями
        public async Task<List<Models.User>> GetAllUsersAsync()
        {
            return await _context.Users
                .Where(u => u.IsActive)
                .OrderBy(u => u.Role)
                .ThenBy(u => u.FirstName)
                .ToListAsync();
        }

        public async Task<bool> ChangeUserRoleAsync(int userId, string newRole)
        {
            var user = await _context.Users.FindAsync(userId);
            if (user == null) return false;

            user.Role = newRole;
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> DeactivateUserAsync(int userId)
        {
            var user = await _context.Users.FindAsync(userId);
            if (user == null) return false;

            user.IsActive = false;
            await _context.SaveChangesAsync();
            return true;
        }

        // Статистика
        public async Task<Dictionary<string, int>> GetUserStatsAsync()
        {
            var stats = new Dictionary<string, int>();
            
            stats["TotalUsers"] = await _context.Users.CountAsync(u => u.IsActive);
            stats["Students"] = await _context.Users.CountAsync(u => u.Role == "Student" && u.IsActive);
            stats["Teachers"] = await _context.Users.CountAsync(u => u.Role == "Teacher" && u.IsActive);
            stats["Admins"] = await _context.Users.CountAsync(u => u.Role == "Admin" && u.IsActive);
            
            return stats;
        }

        public async Task<Dictionary<string, int>> GetContentStatsAsync()
        {
            var stats = new Dictionary<string, int>();
            
            stats["Schedules"] = await _context.Schedules.CountAsync();
            stats["Materials"] = await _context.Materials.CountAsync(m => m.IsActive);
            stats["Tests"] = await _context.Tests.CountAsync(t => t.IsActive);
            stats["Reminders"] = await _context.Reminders.CountAsync();
            stats["TestResults"] = await _context.TestResults.CountAsync();
            
            return stats;
        }

        // Управление расписанием
        public async Task<List<Schedule>> GetAllSchedulesAsync()
        {
            return await _context.Schedules
                .Include(s => s.Teacher)
                .OrderBy(s => s.StartTime)
                .ToListAsync();
        }

        public async Task<bool> DeleteScheduleAsync(int scheduleId)
        {
            var schedule = await _context.Schedules.FindAsync(scheduleId);
            if (schedule == null) return false;

            _context.Schedules.Remove(schedule);
            await _context.SaveChangesAsync();
            return true;
        }

        // Управление материалами
        public async Task<List<Material>> GetAllMaterialsAsync()
        {
            return await _context.Materials
                .Include(m => m.Uploader)
                .Where(m => m.IsActive)
                .OrderByDescending(m => m.CreatedAt)
                .ToListAsync();
        }

        public async Task<bool> DeleteMaterialAsync(int materialId)
        {
            var material = await _context.Materials.FindAsync(materialId);
            if (material == null) return false;

            material.IsActive = false;
            await _context.SaveChangesAsync();
            return true;
        }

        // Управление тестами
        public async Task<List<Test>> GetAllTestsAsync()
        {
            return await _context.Tests
                .Include(t => t.Creator)
                .Include(t => t.Questions)
                .Where(t => t.IsActive)
                .OrderByDescending(t => t.CreatedAt)
                .ToListAsync();
        }

        public async Task<bool> DeleteTestAsync(int testId)
        {
            var test = await _context.Tests.FindAsync(testId);
            if (test == null) return false;

            test.IsActive = false;
            await _context.SaveChangesAsync();
            return true;
        }
    }
}
