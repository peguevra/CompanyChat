namespace Server.Models;

public class Message
{
    public int Id { get; set; }

    public int RoomId { get; set; }

    public int UserId { get; set; }

    public string Text { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}