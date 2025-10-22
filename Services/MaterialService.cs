using Microsoft.EntityFrameworkCore;
using TelegramBot.Data;
using TelegramBot.Models;

namespace TelegramBot.Services
{
    public class MaterialService
    {
        private readonly ApplicationDbContext _context;

        public MaterialService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<List<Material>> GetMaterialsAsync(int? limit = null)
        {
            var query = _context.Materials
                .Where(m => m.IsActive)
                .OrderByDescending(m => m.CreatedAt);

            if (limit.HasValue)
                return await query.Take(limit.Value).ToListAsync();

            return await query.ToListAsync();
        }

        public async Task<List<Material>> GetMaterialsBySubjectAsync(string subject)
        {
            return await _context.Materials
                .Where(m => m.IsActive && m.Subject == subject)
                .OrderByDescending(m => m.CreatedAt)
                .ToListAsync();
        }

        public async Task<Material?> GetMaterialByIdAsync(int id)
        {
            return await _context.Materials
                .FirstOrDefaultAsync(m => m.Id == id && m.IsActive);
        }

        public async Task<Material> CreateMaterialAsync(Material material)
        {
            material.UserId = material.UploadedBy; // Устанавливаем UserId равным UploadedBy
            _context.Materials.Add(material);
            await _context.SaveChangesAsync();
            return material;
        }

        public async Task<bool> UpdateMaterialAsync(int id, Material updatedMaterial)
        {
            var material = await _context.Materials.FindAsync(id);
            if (material == null) return false;

            material.Title = updatedMaterial.Title;
            material.Description = updatedMaterial.Description;
            material.Subject = updatedMaterial.Subject;

            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> DeleteMaterialAsync(int id)
        {
            var material = await _context.Materials.FindAsync(id);
            if (material == null) return false;

            material.IsActive = false;
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<List<string>> GetSubjectsAsync()
        {
            return await _context.Materials
                .Where(m => m.IsActive && !string.IsNullOrEmpty(m.Subject))
                .Select(m => m.Subject!)
                .Distinct()
                .ToListAsync();
        }

        public async Task<List<Material>> SearchMaterialsAsync(string searchTerm)
        {
            var term = searchTerm.ToLower();
            return await _context.Materials
                .Where(m => m.IsActive && 
                    (m.Title.ToLower().Contains(term) || 
                     m.Description.ToLower().Contains(term) || 
                     m.Subject.ToLower().Contains(term)))
                .OrderByDescending(m => m.CreatedAt)
                .ToListAsync();
        }

        public async Task<List<Material>> GetMaterialsByUserAsync(int userId)
        {
            return await _context.Materials
                .Where(m => m.IsActive && m.UserId == userId)
                .OrderByDescending(m => m.CreatedAt)
                .ToListAsync();
        }
    }
}
