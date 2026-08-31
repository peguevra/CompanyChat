using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Server.Data;
using Server.Hubs;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseWindowsService();

// Entity Framework Core + SQLite
builder.Services.AddDbContext<ChatDbContext>(options =>
    options.UseSqlite(
        builder.Configuration.GetConnectionString("ChatDatabase")));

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

// app.UseHttpsRedirection();

app.MapControllers();

// SignalR
app.MapHub<ChatHub>("/chatHub");

// React のルーティングに対応
app.MapFallbackToFile("index.html");

app.Run();