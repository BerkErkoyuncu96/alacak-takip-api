namespace AlacakTakip.NotificationWorker;

internal sealed record WorkerSettings(string SqlConnectionString, string RabbitMqUri)
{
    public static WorkerSettings From(IConfiguration configuration) => new(
        configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("ConnectionStrings:Default tanımlı değil (user-secrets)."),
        configuration.GetConnectionString("RabbitMq")
            ?? throw new InvalidOperationException("ConnectionStrings:RabbitMq tanımlı değil (user-secrets)."));
}