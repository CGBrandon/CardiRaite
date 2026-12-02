/*
  Cardi Raite — RECREACIÓN COMPLETA DE LA BASE EN AZURE SQL

  EJECUTAR CONECTADO A master usando SSMS o VS Code + extensión MSSQL.
  NO ejecutar desde el Query Editor del portal: ese editor no conecta a master.

  ADVERTENCIA: elimina CardiRaiteDb junto con todos sus datos.
  Úsalo únicamente antes de cargar datos reales.
*/

IF DB_ID(N'CardiRaiteDb') IS NOT NULL
BEGIN
    DROP DATABASE [CardiRaiteDb];
    PRINT 'CardiRaiteDb anterior eliminada.';
END;
GO

CREATE DATABASE [CardiRaiteDb];
GO

PRINT 'CardiRaiteDb creada correctamente.';
PRINT 'Ahora cierra esta conexión, abre Query Editor sobre CardiRaiteDb y ejecuta CardiRaite.sql.';
GO
