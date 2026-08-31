using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Server.Data;
using Server.Models;

namespace Server.Controllers;

[ApiController]
[Route("api/[controller]")]
public class UsersController : ControllerBase
{
    private readonly ChatDbContext _db;

    public UsersController(ChatDbContext db)
    {
        _db = db;
    }

    // メンバー一覧取得
    [HttpGet]
    public async Task<IActionResult> GetUsers()
    {
        var users = await _db.Users
            .OrderBy(u => u.Id)
            .ToListAsync();

        return Ok(users);
    }

    // メンバー追加
    [HttpPost]
    public async Task<IActionResult> AddUser([FromBody] User user)
    {
        if (string.IsNullOrWhiteSpace(user.Name))
        {
            return BadRequest(new
            {
                message = "名前を入力してください。"
            });
        }

        var name = user.Name.Trim();

        // 同名ユーザーが既に存在する場合
        var exists = await _db.Users
            .AnyAsync(u => u.Name == name);

        if (exists)
        {
            return Conflict(new
            {
                message = "同じ名前のメンバーが既に存在します。"
            });
        }

        var newUser = new User
        {
            Name = name
        };

        _db.Users.Add(newUser);
        await _db.SaveChangesAsync();

        return CreatedAtAction(
            nameof(GetUsers),
            new { id = newUser.Id },
            newUser);
    }
}