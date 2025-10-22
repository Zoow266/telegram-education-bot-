using Microsoft.EntityFrameworkCore;
using TelegramBot.Data;
using TelegramBot.Services;
using Telegram.Bot;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllers();

// Add Entity Framework
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseMySql(builder.Configuration.GetConnectionString("DefaultConnection"),
        new MySqlServerVersion(new Version(8, 0, 0))));

// Add Telegram Bot
builder.Services.AddSingleton<ITelegramBotClient>(provider =>
{
    var botToken = builder.Configuration["TelegramBot:Token"] ?? throw new InvalidOperationException("TelegramBot:Token not found in configuration");
    return new TelegramBotClient(botToken);
});

// Add services
builder.Services.AddScoped<ScheduleService>();
builder.Services.AddScoped<MaterialService>();
builder.Services.AddScoped<TestService>();
builder.Services.AddScoped<UserService>();
builder.Services.AddScoped<AdminService>();
builder.Services.AddScoped<TestGenerationService>();
builder.Services.AddScoped<TestScoringService>();
builder.Services.AddScoped<TestSessionService>();
builder.Services.AddScoped<ExportService>();
builder.Services.AddScoped<ImportService>();
builder.Services.AddScoped<NotificationService>();
builder.Services.AddScoped<AnalyticsService>();
builder.Services.AddScoped<MessageManagementService>();
builder.Services.AddScoped<MessageHandlerService>();

// Add background services
builder.Services.AddHostedService<ReminderService>();
builder.Services.AddHostedService<TelegramBotService>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseAuthorization();

app.MapControllers();

// Health check endpoint
app.MapGet("/", () => "Telegram Bot is running!");
app.MapGet("/health", () => "OK");

app.Run();
