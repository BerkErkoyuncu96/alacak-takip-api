-- Ölçüm için geçici veri: 2.000 cari x 50 fatura = 100.000 fatura (yaklaşık %60'ı ödenmiş).
-- Sadece aging ölçümü içindir; ledger kaydı oluşturmaz. Ölçümden sonra perf-cleanup.sql ile silin.
SET NOCOUNT ON;
USE AlacakTakip;

INSERT INTO dbo.Customers (Id, Title, TaxNumber, Iban, CreatedAt)
SELECT TOP (2000)
    NEWID(),
    CONCAT('PERF-', ROW_NUMBER() OVER (ORDER BY (SELECT NULL))),
    CONCAT('8', RIGHT(CONCAT('000000000', ROW_NUMBER() OVER (ORDER BY (SELECT NULL))), 9)),
    NULL,
    SYSDATETIMEOFFSET()
FROM sys.all_objects a CROSS JOIN sys.all_objects b;

-- Rastgele değerler önce geçici tabloya yazılır; böylece "ödendi mi" bilgisi her satırda tutarlı kalır.
SELECT
    c.Id AS CustomerId,
    n.k,
    DATEADD(DAY, -(ABS(CHECKSUM(NEWID())) % 240), CAST(GETDATE() AS date)) AS IssueDate,
    CAST(100 + ABS(CHECKSUM(NEWID())) % 50000 AS decimal(18,2))            AS Amount,
    ABS(CHECKSUM(NEWID())) % 100                                            AS R
INTO #src
FROM dbo.Customers AS c
CROSS JOIN (SELECT TOP (50) ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS k FROM sys.all_objects) AS n
WHERE c.Title LIKE 'PERF-%';

INSERT INTO dbo.Invoices (Id, CustomerId, Number, IssueDate, DueDate, Status, Amount, Currency, PaidAmount, PaidCurrency)
SELECT
    NEWID(), CustomerId, CONCAT('PERF-', k), IssueDate, DATEADD(DAY, 30, IssueDate),
    CASE WHEN R < 60 THEN 'Paid'
         WHEN DATEADD(DAY, 30, IssueDate) < CAST(GETDATE() AS date) THEN 'Overdue'
         ELSE 'Open' END,
    Amount, 'TRY',
    CASE WHEN R < 60 THEN Amount ELSE 0 END, 'TRY'
FROM #src;

SELECT COUNT(*) AS ToplamFatura, SUM(CASE WHEN Status <> 'Paid' THEN 1 ELSE 0 END) AS AcikFatura FROM dbo.Invoices;