namespace HotelSystem.Network;

internal sealed record HotelNetworkMessage(string Type, string Content, DateTime SentAt)
{
    public static HotelNetworkMessage Create(string type, string content) =>
        new(type, content, DateTime.UtcNow);
}
