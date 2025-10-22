using Microsoft.EntityFrameworkCore;
using TelegramBot.Data;
using TelegramBot.Models;

namespace TelegramBot.Services
{
    public class TestGenerationService
    {
        private readonly ApplicationDbContext _context;
        private readonly TestService _testService;

        public TestGenerationService(ApplicationDbContext context, TestService testService)
        {
            _context = context;
            _testService = testService;
        }

        public class TestGenerationSettings
        {
            public int QuestionCount { get; set; } = 10;
            public string QuestionType { get; set; } = "MultipleChoice";
            public string QuestionTypes { get; set; } = "MultipleChoice,TrueFalse";
            public string Subject { get; set; } = "";
            public int MaterialId { get; set; } = 0;
            public int? TimeLimitMinutes { get; set; }
            public int PassingScore { get; set; } = 70;
        }

        public async Task<Test> GenerateTestFromMaterialAsync(int materialId, TestGenerationSettings settings, int creatorId)
        {
            var material = await _context.Materials.FindAsync(materialId);
            if (material == null) throw new ArgumentException("Material not found");

            var test = new Test
            {
                Title = $"Тест по материалу: {material.Title}",
                Description = $"Автоматически сгенерированный тест на основе материала '{material.Title}'",
                MaterialId = materialId,
                Subject = material.Subject,
                CreatedBy = creatorId,
                QuestionCount = settings.QuestionCount,
                QuestionTypes = settings.QuestionTypes,
                TimeLimitMinutes = settings.TimeLimitMinutes,
                PassingScore = settings.PassingScore
            };

            await _testService.CreateTestAsync(test);

            // Генерируем вопросы на основе материала
            await GenerateQuestionsForTestAsync(test.Id, settings);

            return test;
        }

        private async Task GenerateQuestionsForTestAsync(int testId, TestGenerationSettings settings)
        {
            var material = await _context.Materials.FindAsync(settings.MaterialId);
            if (material == null) return;

            // Простая генерация вопросов на основе названия и описания материала
            var questions = new List<TestQuestion>();
            
            for (int i = 0; i < settings.QuestionCount; i++)
            {
                var question = new TestQuestion
                {
                    TestId = testId,
                    QuestionText = GenerateQuestionText(material, i),
                    Type = settings.QuestionType,
                    Points = 1,
                    OrderIndex = i
                };

                questions.Add(question);
            }

            foreach (var question in questions)
            {
                await _testService.AddQuestionAsync(question);
                
                // Добавляем варианты ответов
                await GenerateAnswersForQuestionAsync(question.Id, question.QuestionText);
            }
        }

        private string GenerateQuestionText(Material material, int questionIndex)
        {
            var questions = new List<string>
            {
                $"Какой предмет изучается в материале '{material.Title}'?",
                $"Когда был создан материал '{material.Title}'?",
                $"Кто загрузил материал '{material.Title}'?",
                $"Какой тип файла у материала '{material.Title}'?",
                $"Что является основной темой материала '{material.Title}'?",
                $"Сколько байт занимает материал '{material.Title}'?",
                $"В каком году был создан материал '{material.Title}'?",
                $"Какой MIME-тип у материала '{material.Title}'?",
                $"Активен ли материал '{material.Title}'?",
                $"Какое описание у материала '{material.Title}'?"
            };

            return questions[questionIndex % questions.Count];
        }

        private async Task GenerateAnswersForQuestionAsync(int questionId, string questionText)
        {
            var answers = new List<TestAnswer>();
            
            // Генерируем 4 варианта ответа
            for (int i = 0; i < 4; i++)
            {
                var answer = new TestAnswer
                {
                    QuestionId = questionId,
                    AnswerText = GenerateAnswerText(questionText, i),
                    IsCorrect = i == 0, // Первый ответ всегда правильный
                    OrderIndex = i
                };
                answers.Add(answer);
            }

            foreach (var answer in answers)
            {
                await _testService.AddAnswerAsync(answer);
            }
        }

        private string GenerateAnswerText(string questionText, int answerIndex)
        {
            var answers = new List<string>
            {
                "Правильный ответ",
                "Неправильный вариант 1",
                "Неправильный вариант 2", 
                "Неправильный вариант 3"
            };

            return answers[answerIndex];
        }

        public async Task<Test> GenerateTestFromSubjectAsync(string subject, TestGenerationSettings settings, int creatorId)
        {
            var materials = await _context.Materials
                .Where(m => m.Subject == subject && m.IsActive)
                .ToListAsync();

            if (!materials.Any())
                throw new ArgumentException("No materials found for this subject");

            var test = new Test
            {
                Title = $"Тест по предмету: {subject}",
                Description = $"Автоматически сгенерированный тест по предмету '{subject}'",
                Subject = subject,
                CreatedBy = creatorId,
                QuestionCount = settings.QuestionCount,
                QuestionTypes = settings.QuestionTypes,
                TimeLimitMinutes = settings.TimeLimitMinutes,
                PassingScore = settings.PassingScore
            };

            await _testService.CreateTestAsync(test);

            // Генерируем вопросы на основе всех материалов по предмету
            await GenerateQuestionsForSubjectAsync(test.Id, materials, settings);

            return test;
        }

        private async Task GenerateQuestionsForSubjectAsync(int testId, List<Material> materials, TestGenerationSettings settings)
        {
            var questions = new List<TestQuestion>();
            
            for (int i = 0; i < settings.QuestionCount; i++)
            {
                var material = materials[i % materials.Count];
                var question = new TestQuestion
                {
                    TestId = testId,
                    QuestionText = GenerateSubjectQuestionText(material, i),
                    Type = settings.QuestionType,
                    Points = 1,
                    OrderIndex = i
                };

                questions.Add(question);
            }

            foreach (var question in questions)
            {
                await _testService.AddQuestionAsync(question);
                await GenerateAnswersForQuestionAsync(question.Id, question.QuestionText);
            }
        }

        private string GenerateSubjectQuestionText(Material material, int questionIndex)
        {
            var questions = new List<string>
            {
                $"Как называется материал по предмету '{material.Subject}'?",
                $"Когда был создан материал '{material.Title}'?",
                $"Какой размер у файла '{material.Title}'?",
                $"Какой тип файла у материала '{material.Title}'?",
                $"Активен ли материал '{material.Title}'?",
                $"Кто загрузил материал '{material.Title}'?",
                $"Какое описание у материала '{material.Title}'?",
                $"Какой MIME-тип у файла '{material.Title}'?",
                $"В каком году создан материал '{material.Title}'?",
                $"Какой предмет изучается в '{material.Title}'?"
            };

            return questions[questionIndex % questions.Count];
        }
    }
}
