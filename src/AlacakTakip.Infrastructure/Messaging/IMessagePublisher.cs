namespace AlacakTakip.Infrastructure.Messaging;

public sealed record RabbitMqOptions(string Uri);

/// <summary>Mesaj kuyruğuna yayın. Görev tamamlandığında broker mesajı kalıcı olarak teslim almıştır (publisher confirm).</summary>
public interface IMessagePublisher
{
    Task PublishAsync(Guid messageId, string type, string payload, CancellationToken cancellationToken);
}