using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Server.Data;
using Server.Hubs;

var builder = WebApplication.CreateBuilder(args);

// Windowsサービス
builder.Host.UseWindowsService(options =>
{
    options.ServiceName = "CompanyChat";
});

// ログ
builder.Logging.AddEventLog(options =>
{
    options.SourceName = "CompanyChat";
    options.LogName = "Application";
});

// SQLiteデータベース
var dataDirectory = Path.GetFullPath(
    Path.Combine(AppContext.BaseDirectory, "..", "Data"));

Directory.CreateDirectory(dataDirectory);

var databasePath = Path.Combine(dataDirectory, "chat.db");

builder.Services.AddDbContext<ChatDbContext>(options =>
    options.UseSqlite($"Data Source={databasePath}"));

// SignalR
builder.Services.AddSignalR();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

// データベース初期化
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ChatDbContext>();
    await DbInitializer.InitializeAsync(db);
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// React の静的ファイルを配信
app.UseDefaultFiles();
app.UseStaticFiles();

app.UseHttpsRedirection();

app.MapControllers();

// SignalR
app.MapHub<ChatHub>("/chatHub");

// React のルーティングに対応
app.MapFallbackToFile("index.html");

app.Run("http://0.0.0.0:5098");