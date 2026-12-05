using Dapper;
using Microsoft.Data.SqlClient;

namespace AlacakTakip.NotificationWorker;

/// <summary>
/// Bildirim servisinin kendi verisi: notification şeması. Şemanın sahibi bu servistir (API'nin migration'ları bilmez).
///
/// Inbox deseni: Mesaj kimliği InboxMessages tablosuna birincil anahtar olarak yazılır, bildirim kaydı da AYNI transaction'da.
/// Aynı mesaj tekrar gelirse PK ihlali olur → "zaten işlendi" → bildirim ikinci kez oluşmaz.
/// </summary>
internal sealed class NotificationStore(WorkerSettings settings)
{
    private const string SchemaSql = """
        IF SCHEMA_ID(N'notification') IS NULL
            EXEC(N'CREATE SCHEMA notification');

        IF OBJECT_ID(N'notification.InboxMessages', N'U') IS NULL
            CREATE TABLE notification.InboxMessages
            (
                MessageId   uniqueidentifier NOT NULL CONSTRAINT PK_InboxMessages PRIMARY KEY,
                MessageType nvarchar(100)    NOT NULL,
                ProcessedAt datetimeoffset   NOT NULL
            );

        IF OBJECT_ID(N'notification.Notifications', N'U') IS NULL
            CREATE TABLE notification.Notifications
            (
                Id         uniqueidentifier NOT NULL CONSTRAINT PK_Notifications PRIMARY KEY,
                MessageId  uniqueidentifier NOT NULL,
                CustomerId uniqueidentifier NOT NULL,
                Channel    nvarchar(20)     NOT NULL,
                Subject    nvarchar(200)    NOT NULL,
                Body       nvarchar(1000)   NOT NULL,
                CreatedAt  datetimeoffset   NOT NULL
            );
        """;

    public async Task EnsureSchemaAsync(CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(settings.SqlConnectionString);
        await connection.ExecuteAsync(new CommandDefinition(SchemaSql, cancellationToken: cancellationToken));
    }

    /// <returns>Yeni işlendiyse true; bu mesaj daha önce işlenmişse false.</returns>
    public async Task<bool> TryStoreAsync(
        Guid messageId, string messageType, Notification notification, CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(settings.SqlConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);

        try
        {
            await connection.ExecuteAsync(new CommandDefinition(
                """
                INSERT INTO notification.InboxMessages (MessageId, MessageType, ProcessedAt)
                VALUES (@MessageId, @MessageType, @ProcessedAt);
                """,
                new { MessageId = messageId, MessageType = messageType, ProcessedAt = notification.CreatedAt },
                transaction,
                cancellationToken: cancellationToken));
        }
        catch (SqlException ex) when (ex.Number is 2627 or 2601)
        {
            await transaction.RollbackAsync(cancellationToken);
            return false;
        }

        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO notification.Notifications (Id, MessageId, CustomerId, Channel, Subject, Body, CreatedAt)
            VALUES (@Id, @MessageId, @CustomerId, @Channel, @Subject, @Body, @CreatedAt);
            """,
            new
            {
                notification.Id,
                MessageId = messageId,
                notification.CustomerId,
                notification.Channel,
                notification.Subject,
                notification.Body,
                notification.CreatedAt
            },
            transaction,
            cancellationToken: cancellationToken));

        await transaction.CommitAsync(cancellationToken);
        return true;
    }
}