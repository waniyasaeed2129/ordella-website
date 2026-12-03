/*
  Ordella — baseline an EXISTING database before applying the Deliverable 4 migrations.

  Use this ONLY if your database was created earlier with your own `Add-Migration InitialCreate`
  / `Update-Database` (Deliverable 2/3 instructions), so its tables already exist but
  __EFMigrationsHistory does not contain the project's baseline migration.

  What it does: records the project's baseline migration (20261203104858_InitialCreate) as
  already applied. It does NOT create, drop, or modify any table or row of your data.
  Afterwards run `Update-Database`, which applies only 20261203104937_StorefrontNichesSectionsGuestOrders
  (adds columns/tables and backfills sections + order history from your existing data).

  Safe to run more than once. Take a backup first (always good practice before a schema change).
*/
SET NOCOUNT ON;

IF OBJECT_ID(N'[dbo].[Shops]') IS NULL
BEGIN
    PRINT 'No Shops table found: this is a new/empty database. Do not run this script; just run Update-Database.';
    RETURN;
END

IF OBJECT_ID(N'[dbo].[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [dbo].[__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END

IF NOT EXISTS (SELECT 1 FROM [dbo].[__EFMigrationsHistory] WHERE [MigrationId] = N'20261203104858_InitialCreate')
BEGIN
    INSERT INTO [dbo].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261203104858_InitialCreate', N'8.0.34');
    PRINT 'Baseline recorded. Now run Update-Database.';
END
ELSE
    PRINT 'Baseline already recorded. Nothing to do.';
