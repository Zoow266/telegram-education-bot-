using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TelegramBot.Data;
using TelegramBot.Models;

namespace TelegramBot.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AdminController : ControllerBase
    {
        private readonly ApplicationDbContext _context;

        public AdminController(ApplicationDbContext context)
        {
            _context = context;
        }

        [HttpGet("dashboard")]
        public async Task<IActionResult> GetDashboard()
        {
            var stats = new
            {
                TotalUsers = await _context.Users.CountAsync(),
                Students = await _context.Users.CountAsync(u => u.Role == "Student"),
                Teachers = await _context.Users.CountAsync(u => u.Role == "Teacher"),
                Admins = await _context.Users.CountAsync(u => u.Role == "Admin"),
                TotalSchedules = await _context.Schedules.CountAsync(),
                TotalMaterials = await _context.Materials.CountAsync(),
                TotalTests = await _context.Tests.CountAsync(),
                TotalReminders = await _context.Reminders.CountAsync()
            };

            return Ok(stats);
        }

        [HttpGet("schedules")]
        public async Task<IActionResult> GetSchedules()
        {
            var schedules = await _context.Schedules
                .Include(s => s.Teacher)
                .OrderBy(s => s.StartTime)
                .Select(s => new
                {
                    s.Id,
                    s.Title,
                    s.Description,
                    s.StartTime,
                    s.EndTime,
                    s.Subject,
                    s.Location,
                    TeacherName = s.Teacher != null ? $"{s.Teacher.FirstName} {s.Teacher.LastName}" : "Не назначен"
                })
                .ToListAsync();

            return Ok(schedules);
        }

        [HttpPost("schedules")]
        public async Task<IActionResult> CreateSchedule([FromBody] CreateScheduleRequest request)
        {
            var schedule = new Schedule
            {
                Title = request.Title,
                Description = request.Description,
                StartTime = request.StartTime,
                EndTime = request.EndTime,
                Subject = request.Subject,
                Location = request.Location,
                TeacherId = request.TeacherId
            };

            _context.Schedules.Add(schedule);
            await _context.SaveChangesAsync();

            return Ok(new { Id = schedule.Id, Message = "Расписание успешно создано" });
        }

        [HttpPut("schedules/{id}")]
        public async Task<IActionResult> UpdateSchedule(int id, [FromBody] UpdateScheduleRequest request)
        {
            var schedule = await _context.Schedules.FindAsync(id);
            if (schedule == null)
                return NotFound("Расписание не найдено");

            schedule.Title = request.Title;
            schedule.Description = request.Description;
            schedule.StartTime = request.StartTime;
            schedule.EndTime = request.EndTime;
            schedule.Subject = request.Subject;
            schedule.Location = request.Location;
            schedule.TeacherId = request.TeacherId;

            await _context.SaveChangesAsync();

            return Ok(new { Message = "Расписание успешно обновлено" });
        }

        [HttpDelete("schedules/{id}")]
        public async Task<IActionResult> DeleteSchedule(int id)
        {
            var schedule = await _context.Schedules.FindAsync(id);
            if (schedule == null)
                return NotFound("Расписание не найдено");

            _context.Schedules.Remove(schedule);
            await _context.SaveChangesAsync();

            return Ok(new { Message = "Расписание успешно удалено" });
        }

        [HttpGet("users")]
        public async Task<IActionResult> GetUsers()
        {
            var users = await _context.Users
                .Select(u => new
                {
                    u.Id,
                    u.TelegramId,
                    u.Username,
                    u.FirstName,
                    u.LastName,
                    u.Role,
                    u.IsActive,
                    u.CreatedAt
                })
                .ToListAsync();

            return Ok(users);
        }

        [HttpGet("materials")]
        public async Task<IActionResult> GetMaterials()
        {
            var materials = await _context.Materials
                .Include(m => m.Uploader)
                .Select(m => new
                {
                    m.Id,
                    m.Title,
                    m.Description,
                    m.Subject,
                    m.FileName,
                    m.FileSize,
                    m.MimeType,
                    UploaderName = $"{m.Uploader.FirstName} {m.Uploader.LastName}",
                    m.CreatedAt,
                    m.IsActive
                })
                .ToListAsync();

            return Ok(materials);
        }

        [HttpGet("tests")]
        public async Task<IActionResult> GetTests()
        {
            var tests = await _context.Tests
                .Include(t => t.Creator)
                .Include(t => t.Questions)
                .Select(t => new
                {
                    t.Id,
                    t.Title,
                    t.Description,
                    t.Subject,
                    CreatorName = $"{t.Creator.FirstName} {t.Creator.LastName}",
                    ActualQuestionCount = t.Questions.Count,
                    t.QuestionCount,
                    t.QuestionTypes,
                    t.TimeLimitMinutes,
                    t.PassingScore,
                    t.CreatedAt,
                    t.IsActive
                })
                .ToListAsync();

            return Ok(tests);
        }
    }

    public class CreateScheduleRequest
    {
        public string Title { get; set; } = string.Empty;
        public string? Description { get; set; }
        public DateTime StartTime { get; set; }
        public DateTime EndTime { get; set; }
        public string? Subject { get; set; }
        public string? Location { get; set; }
        public int? TeacherId { get; set; }
    }

    public class UpdateScheduleRequest
    {
        public string Title { get; set; } = string.Empty;
        public string? Description { get; set; }
        public DateTime StartTime { get; set; }
        public DateTime EndTime { get; set; }
        public string? Subject { get; set; }
        public string? Location { get; set; }
        public int? TeacherId { get; set; }
    }
}
