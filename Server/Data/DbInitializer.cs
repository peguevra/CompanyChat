using Microsoft.EntityFrameworkCore;
using Server.Models;

namespace Server.Data;

public static class DbInitializer
{
    public static async Task InitializeAsync(ChatDbContext db)
    {
        await db.Database.MigrateAsync();

        if (!await db.Users.AnyAsync())
        {
            db.Users.AddRange(
                new User { Name = "押柄" },
                new User { Name = "市場" },
                new User { Name = "熊谷" },
                new User { Name = "新山" }
            );

            await db.SaveChangesAsync();
        }

        if (!await db.Rooms.AnyAsync())
        {
            db.Rooms.Add(
                new Room { Name = "事務Chat" }
            );

            await db.SaveChangesAsync();
        }
    }
}