-- Idempotent: safe on every deploy. Variables come from db-init.sh (sqlcmd -v).
-- The API gets its own login, owner of its database only; "sa" is used for setup and backups alone.
IF DB_ID(N'$(DbName)') IS NULL
    EXEC(N'CREATE DATABASE [$(DbName)]');
GO
IF SUSER_ID(N'$(AppUser)') IS NULL
    EXEC(N'CREATE LOGIN [$(AppUser)] WITH PASSWORD = N''$(AppPassword)'', DEFAULT_DATABASE = [$(DbName)], CHECK_POLICY = ON');
ELSE
    EXEC(N'ALTER LOGIN [$(AppUser)] WITH PASSWORD = N''$(AppPassword)''');
GO
USE [$(DbName)];
-- After a restore on a new server the user exists but is linked to the old login: re-link it.
IF USER_ID(N'$(AppUser)') IS NULL
    EXEC(N'CREATE USER [$(AppUser)] FOR LOGIN [$(AppUser)]');
ELSE
    EXEC(N'ALTER USER [$(AppUser)] WITH LOGIN = [$(AppUser)]');
ALTER ROLE db_owner ADD MEMBER [$(AppUser)];
GO
