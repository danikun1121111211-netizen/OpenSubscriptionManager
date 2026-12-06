-- Proposed schema reconstructed from application queries. For a NEW demo database only.
-- Run after EF Core migrations. Review and test before any other use.
IF OBJECT_ID(N'dbo.SeguimientosCobro', N'U') IS NULL
BEGIN
 CREATE TABLE dbo.SeguimientosCobro (
 VentaId int NOT NULL PRIMARY KEY REFERENCES dbo.Ventas(Id),
 FechaPrometida date NOT NULL, Nota nvarchar(500) NOT NULL DEFAULT N'',
 Estado nvarchar(30) NOT NULL DEFAULT N'Pendiente', DiasRenovacion int NOT NULL DEFAULT 30,
 ImportePendiente decimal(18,2) NOT NULL DEFAULT 0, ReservarPerfil bit NOT NULL DEFAULT 0,
 FechaActualizacion datetime2 NOT NULL DEFAULT SYSDATETIME()
 );
END;
IF OBJECT_ID(N'dbo.CobrosVenta', N'U') IS NULL
BEGIN
 CREATE TABLE dbo.CobrosVenta (
 Id int IDENTITY(1,1) PRIMARY KEY, VentaId int NOT NULL REFERENCES dbo.Ventas(Id),
 Tipo nvarchar(30) NOT NULL, FechaCobro datetime2 NOT NULL, Importe decimal(18,2) NOT NULL,
 Moneda nvarchar(20) NOT NULL, FechaInicio datetime2 NOT NULL, FechaVencimiento datetime2 NOT NULL,
 Dias int NOT NULL, FechaRegistro datetime2 NOT NULL DEFAULT SYSDATETIME()
 );
 CREATE INDEX IX_CobrosVenta_VentaId ON dbo.CobrosVenta(VentaId);
END;
