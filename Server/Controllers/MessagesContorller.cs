
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Server.Data;
using Server.Hubs;
using Server.Models;

namespace Server.Controllers;

[ApiController]
[Route("api/[controller]")]
public class MessagesController : ControllerBase
{
    private readonly ChatDbContext _db;
    private readonly IHubContext<ChatHub> _hubContext;

    public MessagesController(
        ChatDbContext db,
        IHubContext<ChatHub> hubContext)
    {
        _db = db;
        _hubContext = hubContext;
    }

    // メッセージ一覧取得
    [HttpGet]
    public async Task<IActionResult> GetMessages([FromQuery] int roomId)
    {
        var messages = await _db.Messages
            .Where(m => m.RoomId == roomId)
            .OrderBy(m => m.CreatedAt)
            .Select(m => new
            {
                m.Id,
                m.RoomId,
                m.UserId,

                UserName = _db.Users
                    .Where(u => u.Id == m.UserId)
                    .Select(u => u.Name)
                    .FirstOrDefault(),

                m.Text,
                m.CreatedAt,
                m.MentionMessageId,

                MentionMessage = m.MentionMessageId == null
                    ? null
                    : _db.Messages
                        .Where(mm => mm.Id == m.MentionMessageId)
                        .Select(mm => new
                        {
                            mm.Id,
                            mm.Text,

                            UserName = _db.Users
                                .Where(u => u.Id == mm.UserId)
                                .Select(u => u.Name)
                                .FirstOrDefault()
                        })
                        .FirstOrDefault(),

                ReadUsers = _db.MessageReads
                    .Where(r => r.MessageId == m.Id)
                    .Join(
                        _db.Users,
                        r => r.UserId,
                        u => u.Id,
                        (r, u) => new
                        {
                            u.Id,
                            u.Name,
                            r.ReadAt
                        })
                    .OrderBy(r => r.ReadAt)
                    .ToList()
            })
            .ToListAsync();

        // SQLiteから取得したDateTimeはKindがUnspecifiedになるため、
        // UTCとして明示してからJSONにシリアライズする。
        var result = messages.Select(m => new
        {
            m.Id,
            m.RoomId,
            m.UserId,
            m.UserName,
            m.Text,

            CreatedAt = DateTime.SpecifyKind(
                m.CreatedAt,
                DateTimeKind.Utc),

            m.MentionMessageId,
            m.MentionMessage,

            ReadUsers = m.ReadUsers.Select(r => new
            {
                r.Id,
                r.Name,

                ReadAt = DateTime.SpecifyKind(
                    r.ReadAt,
                    DateTimeKind.Utc)
            })
        });

        return Ok(result);
    }

    // メッセージ送信
    [HttpPost]
    public async Task<IActionResult> SendMessage([FromBody] Message message)
    {
        if (string.IsNullOrWhiteSpace(message.Text))
        {
            return BadRequest("メッセージが空です。");
        }

        var userExists = await _db.Users
            .AnyAsync(u => u.Id == message.UserId);

        if (!userExists)
        {
            return BadRequest("指定された利用者が存在しません。");
        }

        var roomExists = await _db.Rooms
            .AnyAsync(r => r.Id == message.RoomId);

        if (!roomExists)
        {
            return BadRequest("指定された部屋が存在しません。");
        }

        // メンション元メッセージが指定されている場合は存在確認
        if (message.MentionMessageId.HasValue)
        {
            var mentionMessageExists = await _db.Messages
                .AnyAsync(m =>
                    m.Id == message.MentionMessageId.Value &&
                    m.RoomId == message.RoomId);

            if (!mentionMessageExists)
            {
                return BadRequest(
                    "指定されたメンション元メッセージが存在しません。");
            }
        }

        var newMessage = new Message
        {
            RoomId = message.RoomId,
            UserId = message.UserId,
            Text = message.Text,
            CreatedAt = DateTime.UtcNow,
            MentionMessageId = message.MentionMessageId
        };

        _db.Messages.Add(newMessage);

        await _db.SaveChangesAsync();

        // メンション元メッセージを取得
        var mentionMessage = newMessage.MentionMessageId == null
            ? null
            : await _db.Messages
                .Where(m => m.Id == newMessage.MentionMessageId)
                .Select(m => new
                {
                    m.Id,
                    m.Text,

                    UserName = _db.Users
                        .Where(u => u.Id == m.UserId)
                        .Select(u => u.Name)
                        .FirstOrDefault()
                })
                .FirstOrDefaultAsync();

        // 投稿者名を取得
        var userName = await _db.Users
            .Where(u => u.Id == newMessage.UserId)
            .Select(u => u.Name)
            .FirstAsync();

        // SignalRで配信するメッセージ
        var broadcastMessage = new
        {
            newMessage.Id,
            newMessage.RoomId,
            newMessage.UserId,
            UserName = userName,
            newMessage.Text,
            newMessage.CreatedAt,
            newMessage.MentionMessageId,
            MentionMessage = mentionMessage,
            ReadUsers = Array.Empty<object>()
        };

        // 接続中の全クライアントへ配信
        await _hubContext
            .Clients
            .All
            .SendAsync("ReceiveMessage", broadcastMessage);

        return Ok(broadcastMessage);
    }

    // 既読登録
    [HttpPost("{messageId}/read")]
    public async Task<IActionResult> MarkAsRead(
        int messageId,
        [FromBody] ReadMessageRequest request)
    {
        // メッセージを取得
        var message = await _db.Messages
            .FirstOrDefaultAsync(m => m.Id == messageId);

        if (message == null)
        {
            return NotFound("指定されたメッセージが存在しません。");
        }

        // 利用者を確認
        var user = await _db.Users
            .FirstOrDefaultAsync(u => u.Id == request.UserId);

        if (user == null)
        {
            return BadRequest("指定された利用者が存在しません。");
        }

        // 自分自身の投稿は既読登録しない
        if (message.UserId == request.UserId)
        {
            return Ok();
        }

        // 既に既読なら何もしない
        var alreadyRead = await _db.MessageReads
            .AnyAsync(r =>
                r.MessageId == messageId &&
                r.UserId == request.UserId);

        if (alreadyRead)
        {
            return Ok();
        }

        // 既読を登録
        var messageRead = new MessageRead
        {
            MessageId = messageId,
            UserId = request.UserId,
            ReadAt = DateTime.UtcNow
        };

        _db.MessageReads.Add(messageRead);

        await _db.SaveChangesAsync();

        // 現在の既読者一覧を取得
        var readUsers = await _db.MessageReads
            .Where(r => r.MessageId == messageId)
            .Join(
                _db.Users,
                r => r.UserId,
                u => u.Id,
                (r, u) => new
                {
                    u.Id,
                    u.Name,
                    r.ReadAt
                })
            .OrderBy(r => r.ReadAt)
            .ToListAsync();

        // 既読情報をリアルタイム配信
        await _hubContext
            .Clients
            .All
            .SendAsync(
                "MessageRead",
                messageId,
                readUsers);

        return Ok(readUsers);
    }
}

public class ReadMessageRequest
{
    public int UserId { get; set; }
}
