using Microsoft.EntityFrameworkCore;
using TelegramBot.Data;
using TelegramBot.Models;

namespace TelegramBot.Services
{
    public class ScheduleService
    {
        private readonly ApplicationDbContext _context;

        public ScheduleService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<List<Schedule>> GetTodayScheduleAsync()
        {
            var today = DateTime.Today;
            return await _context.Schedules
                .Where(s => s.StartTime.Date == today)
                .OrderBy(s => s.StartTime)
                .ToListAsync();
        }

        public async Task<List<Schedule>> GetWeekScheduleAsync()
        {
            var startOfWeek = DateTime.Today.AddDays(-(int)DateTime.Today.DayOfWeek);
            var endOfWeek = startOfWeek.AddDays(7);
            
            return await _context.Schedules
                .Where(s => s.StartTime >= startOfWeek && s.StartTime < endOfWeek)
                .OrderBy(s => s.StartTime)
                .ToListAsync();
        }

        public async Task<List<Schedule>> GetSchedulesBySubjectAsync(string subject)
        {
            return await _context.Schedules
                .Where(s => s.Subject == subject)
                .OrderBy(s => s.StartTime)
                .ToListAsync();
        }

        public async Task<Schedule?> CreateScheduleAsync(Schedule schedule)
        {
            _context.Schedules.Add(schedule);
            await _context.SaveChangesAsync();
            return schedule;
        }

        public async Task<bool> UpdateScheduleAsync(int id, Schedule updatedSchedule)
        {
            var schedule = await _context.Schedules.FindAsync(id);
            if (schedule == null) return false;

            schedule.Title = updatedSchedule.Title;
            schedule.Description = updatedSchedule.Description;
            schedule.StartTime = updatedSchedule.StartTime;
            schedule.EndTime = updatedSchedule.EndTime;
            schedule.Subject = updatedSchedule.Subject;
            schedule.Location = updatedSchedule.Location;

            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> DeleteScheduleAsync(int id)
        {
            var schedule = await _context.Schedules.FindAsync(id);
            if (schedule == null) return false;

            _context.Schedules.Remove(schedule);
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<List<string>> GetSubjectsAsync()
        {
            return await _context.Schedules
                .Where(s => !string.IsNullOrEmpty(s.Subject))
                .Select(s => s.Subject!)
                .Distinct()
                .ToListAsync();
        }

        public async Task<List<Schedule>> GetSchedulesByTeacherAsync(int teacherId)
        {
            return await _context.Schedules
                .Where(s => s.TeacherId == teacherId)
                .OrderBy(s => s.StartTime)
                .ToListAsync();
        }

        public async Task<Schedule?> GetScheduleByIdAsync(int id)
        {
            return await _context.Schedules.FindAsync(id);
        }

        // Массовые операции
        public async Task<bool> CopyScheduleAsync(int scheduleId, int newTeacherId, DateTime newStartTime, DateTime newEndTime)
        {
            var originalSchedule = await _context.Schedules.FindAsync(scheduleId);
            if (originalSchedule == null) return false;

            var newSchedule = new Schedule
            {
                Title = originalSchedule.Title + " (копия)",
                Description = originalSchedule.Description,
                StartTime = newStartTime,
                EndTime = newEndTime,
                Subject = originalSchedule.Subject,
                Location = originalSchedule.Location,
                TeacherId = newTeacherId,
                CreatedAt = DateTime.UtcNow
            };

            _context.Schedules.Add(newSchedule);
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> BulkUpdateSchedulesAsync(List<int> scheduleIds, string? newTitle = null, string? newDescription = null, 
            string? newSubject = null, string? newLocation = null)
        {
            var schedules = await _context.Schedules
                .Where(s => scheduleIds.Contains(s.Id))
                .ToListAsync();

            if (!schedules.Any()) return false;

            foreach (var schedule in schedules)
            {
                if (!string.IsNullOrEmpty(newTitle))
                    schedule.Title = newTitle;
                if (!string.IsNullOrEmpty(newDescription))
                    schedule.Description = newDescription;
                if (!string.IsNullOrEmpty(newSubject))
                    schedule.Subject = newSubject;
                if (!string.IsNullOrEmpty(newLocation))
                    schedule.Location = newLocation;
            }

            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> BulkDeleteSchedulesAsync(List<int> scheduleIds)
        {
            var schedules = await _context.Schedules
                .Where(s => scheduleIds.Contains(s.Id))
                .ToListAsync();

            if (!schedules.Any()) return false;

            _context.Schedules.RemoveRange(schedules);
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> DuplicateScheduleAsync(int scheduleId, int copies, TimeSpan interval)
        {
            var originalSchedule = await _context.Schedules.FindAsync(scheduleId);
            if (originalSchedule == null) return false;

            var newSchedules = new List<Schedule>();

            for (int i = 1; i <= copies; i++)
            {
                var newStartTime = originalSchedule.StartTime.Add(interval * i);
                var newEndTime = originalSchedule.EndTime.Add(interval * i);

                var newSchedule = new Schedule
                {
                    Title = originalSchedule.Title + $" (копия {i})",
                    Description = originalSchedule.Description,
                    StartTime = newStartTime,
                    EndTime = newEndTime,
                    Subject = originalSchedule.Subject,
                    Location = originalSchedule.Location,
                    TeacherId = originalSchedule.TeacherId,
                    CreatedAt = DateTime.UtcNow
                };

                newSchedules.Add(newSchedule);
            }

            _context.Schedules.AddRange(newSchedules);
            await _context.SaveChangesAsync();
            return true;
        }
    }
}
