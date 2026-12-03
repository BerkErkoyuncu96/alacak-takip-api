using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AlacakTakip.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Aging raporu için stored procedure ve filtrelenmiş kapsayan index.
    /// EF modelinde karşılığı olmayan veritabanı nesneleri de migration ile versiyonlanır:
    /// her ortama aynı 'database update' komutuyla kurulur, Down ile geri alınır.
    /// </summary>
    public partial class AddAgingReport : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Sadece ödenmemiş faturaları içeren, raporun ihtiyaç duyduğu bütün kolonları taşıyan index.
            // Rapor tabloya hiç dokunmadan sadece bu küçük index'i okuyarak çalışır.
            migrationBuilder.Sql("""
                CREATE INDEX IX_Invoices_Aging
                    ON dbo.Invoices (CustomerId, DueDate)
                    INCLUDE (Amount, PaidAmount, Currency, Status)
                    WHERE Status <> N'Paid';
                """);

            migrationBuilder.Sql("""
                CREATE OR ALTER PROCEDURE dbo.usp_GetAgingReport
                    @AsOfDate   date,
                    @CustomerId uniqueidentifier = NULL,
                    @Currency   nchar(3)         = NULL
                AS
                BEGIN
                    SET NOCOUNT ON;

                    SELECT
                        c.Id    AS CustomerId,
                        c.Title AS CustomerTitle,
                        i.Currency,
                        SUM(CASE WHEN i.DueDate >= @AsOfDate
                                 THEN i.Amount - i.PaidAmount ELSE 0 END)                         AS NotDue,
                        SUM(CASE WHEN DATEDIFF(DAY, i.DueDate, @AsOfDate) BETWEEN 1 AND 30
                                 THEN i.Amount - i.PaidAmount ELSE 0 END)                         AS Days1To30,
                        SUM(CASE WHEN DATEDIFF(DAY, i.DueDate, @AsOfDate) BETWEEN 31 AND 60
                                 THEN i.Amount - i.PaidAmount ELSE 0 END)                         AS Days31To60,
                        SUM(CASE WHEN DATEDIFF(DAY, i.DueDate, @AsOfDate) BETWEEN 61 AND 90
                                 THEN i.Amount - i.PaidAmount ELSE 0 END)                         AS Days61To90,
                        SUM(CASE WHEN DATEDIFF(DAY, i.DueDate, @AsOfDate) > 90
                                 THEN i.Amount - i.PaidAmount ELSE 0 END)                         AS Over90,
                        SUM(i.Amount - i.PaidAmount)                                              AS TotalOutstanding,
                        COUNT(*)                                                                  AS OpenInvoiceCount
                    FROM dbo.Invoices AS i
                    INNER JOIN dbo.Customers AS c ON c.Id = i.CustomerId
                    WHERE i.Status <> N'Paid'
                      AND (@CustomerId IS NULL OR i.CustomerId = @CustomerId)
                      AND (@Currency   IS NULL OR i.Currency   = @Currency)
                    GROUP BY c.Id, c.Title, i.Currency
                    ORDER BY TotalOutstanding DESC
                    -- İsteğe bağlı filtreler (@x IS NULL OR ...) tek bir önbellek planıyla iyi çalışmaz:
                    -- filtresiz çağrı için üretilen plan, tek cari için de kullanılırsa yavaşlar (parameter sniffing).
                    -- RECOMPILE her çağrıda parametrelere uygun plan üretir; bu rapor sık çağrılmadığı için maliyeti düşük.
                    OPTION (RECOMPILE);
                END
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP PROCEDURE IF EXISTS dbo.usp_GetAgingReport;");
            migrationBuilder.Sql("DROP INDEX IF EXISTS IX_Invoices_Aging ON dbo.Invoices;");
        }
    }
}