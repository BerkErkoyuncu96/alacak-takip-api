-- perf-seed.sql ile eklenen geçici veriyi siler.
SET NOCOUNT ON;
USE AlacakTakip;

DELETE i FROM dbo.Invoices AS i INNER JOIN dbo.Customers AS c ON c.Id = i.CustomerId WHERE c.Title LIKE 'PERF-%';
DELETE FROM dbo.Customers WHERE Title LIKE 'PERF-%';

SELECT COUNT(*) AS KalanPerfCari FROM dbo.Customers WHERE Title LIKE 'PERF-%';