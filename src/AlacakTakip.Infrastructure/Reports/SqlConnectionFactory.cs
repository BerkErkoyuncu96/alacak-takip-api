using Microsoft.Data.SqlClient;

namespace AlacakTakip.Infrastructure.Reports;

/// <summary>Dapper sorguları için bağlantı üretir. Her sorgu kendi bağlantısını açıp kapatır (havuzdan gelir).</summary>
internal sealed class SqlConnectionFactory(string connectionString)
{
    public SqlConnection Create() => new(connectionString);
}