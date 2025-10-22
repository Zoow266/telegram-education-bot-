using Microsoft.EntityFrameworkCore;
using TelegramBot.Data;
using TelegramBot.Models;

namespace TelegramBot.Services
{
    public class UserService
    {
        private readonly ApplicationDbContext _context;

        public UserService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<Models.User?> GetUserByTelegramIdAsync(long telegramId)
        {
            return await _context.Users
                .FirstOrDefaultAsync(u => u.TelegramId == telegramId);
        }

        public async Task<Models.User> CreateOrUpdateUserAsync(Telegram.Bot.Types.User telegramUser)
        {
            var user = await GetUserByTelegramIdAsync(telegramUser.Id);
            
            if (user == null)
            {
                // Проверяем, первый ли это пользователь в системе
                var isFirstUser = await IsFirstUserAsync(telegramUser.Id);
                var defaultRole = isFirstUser ? "Admin" : "Student";

                user = new Models.User
                {
                    TelegramId = telegramUser.Id,
                    Username = telegramUser.Username,
                    FirstName = telegramUser.FirstName,
                    LastName = telegramUser.LastName,
                    Role = defaultRole
                };
                _context.Users.Add(user);
            }
            else
            {
                user.Username = telegramUser.Username;
                user.FirstName = telegramUser.FirstName;
                user.LastName = telegramUser.LastName;
            }

            await _context.SaveChangesAsync();
            return user;
        }

        public async Task<bool> UpdateUserRoleAsync(int userId, string role)
        {
            var user = await _context.Users.FindAsync(userId);
            if (user == null) return false;

            user.Role = role;
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<List<Models.User>> GetAllUsersAsync()
        {
            return await _context.Users
                .ToListAsync();
        }

        public async Task<List<Models.User>> GetAllUsersIncludingInactiveAsync()
        {
            return await _context.Users
                .ToListAsync();
        }

        public async Task<bool> RemoveTestUsersAsync()
        {
            try
            {
                // Удаляем тестовых пользователей (не zoow26)
                var testUsers = await _context.Users
                    .Where(u => u.Username != "zoow26" && 
                               (u.Username.Contains("admin_") || 
                                u.Username.Contains("teacher_") || 
                                u.Username.Contains("student_")))
                    .ToListAsync();

                if (testUsers.Any())
                {
                    _context.Users.RemoveRange(testUsers);
                    await _context.SaveChangesAsync();
                    return true;
                }
                return false;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Ошибка при удалении тестовых пользователей: {ex.Message}");
                return false;
            }
        }

        public bool IsAdmin(Models.User user) => user.Role == "Admin";
        public bool IsTeacher(Models.User user) => user.Role == "Teacher" || user.Role == "Admin";
        public bool IsStudent(Models.User user) => user.Role == "Student";

        public async Task<bool> SetUserStateAsync(long telegramId, string state, string? data = null)
        {
            var user = await GetUserByTelegramIdAsync(telegramId);
            if (user == null) return false;

            user.CurrentState = state;
            user.StateData = data;
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<(string? state, string? data)> GetUserStateAsync(long telegramId)
        {
            var user = await GetUserByTelegramIdAsync(telegramId);
            if (user == null) return (null, null);

            return (user.CurrentState, user.StateData);
        }

        public async Task<bool> ClearUserStateAsync(long telegramId)
        {
            var user = await GetUserByTelegramIdAsync(telegramId);
            if (user == null) return false;

            user.CurrentState = null;
            user.StateData = null;
            await _context.SaveChangesAsync();
            return true;
        }

        // Управление ролями
        public async Task<bool> ChangeUserRoleAsync(long telegramId, string newRole)
        {
            var user = await GetUserByTelegramIdAsync(telegramId);
            if (user == null) return false;

            user.Role = newRole;
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> ChangeUserRoleByIdAsync(int userId, string newRole)
        {
            var user = await _context.Users.FindAsync(userId);
            if (user == null) return false;

            user.Role = newRole;
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<Models.User?> GetUserByIdAsync(int userId)
        {
            return await _context.Users.FindAsync(userId);
        }

        public async Task<List<Models.User>> GetUsersByRoleAsync(string role)
        {
            return await _context.Users
                .Where(u => u.Role == role && u.IsActive)
                .OrderBy(u => u.FirstName)
                .ToListAsync();
        }

        public async Task<List<Models.User>> SearchUsersAsync(string searchTerm)
        {
            return await _context.Users
                .Where(u => u.IsActive && 
                           (u.FirstName.Contains(searchTerm) || 
                            u.LastName.Contains(searchTerm) || 
                            u.Username.Contains(searchTerm)))
                .OrderBy(u => u.FirstName)
                .ToListAsync();
        }

        public async Task<bool> IsFirstUserAsync(long telegramId)
        {
            var userCount = await _context.Users.CountAsync();
            return userCount == 0;
        }

        public async Task<bool> MakeFirstUserAdminAsync(long telegramId)
        {
            var user = await GetUserByTelegramIdAsync(telegramId);
            if (user == null) return false;

            user.Role = "Admin";
            await _context.SaveChangesAsync();
            return true;
        }
    }
}
