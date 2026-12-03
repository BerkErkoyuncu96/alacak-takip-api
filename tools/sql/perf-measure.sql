-- Aging SP'sini önce index'le, sonra index'siz çalıştırır ve okunan sayfa sayısını gösterir.
SET NOCOUNT ON;
USE AlacakTakip;

CREATE TABLE #r (CustomerId uniqueidentifier, CustomerTitle nvarchar(200), Currency nchar(3),
    NotDue decimal(38,2), Days1To30 decimal(38,2), Days31To60 decimal(38,2), Days61To90 decimal(38,2),
    Over90 decimal(38,2), TotalOutstanding decimal(38,2), OpenInvoiceCount int);

DECLARE @today date = CAST(GETDATE() AS date);

PRINT '===== 1) IX_Invoices_Aging ACIK =====';
SET STATISTICS IO, TIME ON;
INSERT INTO #r EXEC dbo.usp_GetAgingReport @AsOfDate = @today;
SET STATISTICS IO, TIME OFF;

ALTER INDEX IX_Invoices_Aging ON dbo.Invoices DISABLE;
TRUNCATE TABLE #r;

PRINT '===== 2) IX_Invoices_Aging KAPALI =====';
SET STATISTICS IO, TIME ON;
INSERT INTO #r EXEC dbo.usp_GetAgingReport @AsOfDate = @today;
SET STATISTICS IO, TIME OFF;

ALTER INDEX IX_Invoices_Aging ON dbo.Invoices REBUILD;   -- index'i geri aç
PRINT '===== Index yeniden etkin =====';