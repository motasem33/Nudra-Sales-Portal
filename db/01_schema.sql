IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217120146_InitialCreate'
)
BEGIN
    CREATE TABLE [AuditLogs] (
        [Id] uniqueidentifier NOT NULL,
        [Actor] nvarchar(max) NOT NULL,
        [Action] nvarchar(max) NOT NULL,
        [Entity] nvarchar(max) NOT NULL,
        [EntityKey] nvarchar(max) NOT NULL,
        [Details] nvarchar(max) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_AuditLogs] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217120146_InitialCreate'
)
BEGIN
    CREATE TABLE [PriceQuotes] (
        [Id] uniqueidentifier NOT NULL,
        [QuoteNumber] nvarchar(450) NOT NULL,
        [CustomerName] nvarchar(max) NOT NULL,
        [CustomerPhone] nvarchar(max) NULL,
        [CustomerCompany] nvarchar(max) NULL,
        [ValidityDays] int NOT NULL,
        [Notes] nvarchar(max) NULL,
        [SubtotalExTax] decimal(18,2) NOT NULL,
        [TaxTotal] decimal(18,2) NOT NULL,
        [TotalIncl] decimal(18,2) NOT NULL,
        [OneTimeTotal] decimal(18,2) NOT NULL,
        [MonthlyTotal] decimal(18,2) NOT NULL,
        [YearlyTotal] decimal(18,2) NOT NULL,
        [CreatedBy] nvarchar(max) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_PriceQuotes] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217120146_InitialCreate'
)
BEGIN
    CREATE TABLE [Products] (
        [Id] uniqueidentifier NOT NULL,
        [Sku] nvarchar(450) NOT NULL,
        [Barcode] nvarchar(max) NULL,
        [Section] nvarchar(max) NOT NULL,
        [SubGroup] nvarchar(max) NOT NULL,
        [Brand] nvarchar(max) NULL,
        [NameFull] nvarchar(max) NOT NULL,
        [NameAr] nvarchar(max) NULL,
        [Size] nvarchar(max) NULL,
        [Unit] nvarchar(max) NOT NULL,
        [LabelsPerRoll] int NULL,
        [ImageUrl] nvarchar(max) NULL,
        [StoreProductId] nvarchar(450) NULL,
        [StoreCategory] nvarchar(max) NULL,
        [PriceIncl] decimal(18,2) NULL,
        [TaxRatePct] decimal(5,2) NOT NULL,
        [DiscountPct] decimal(5,2) NOT NULL,
        [DealerPrice] decimal(18,2) NULL,
        [MinPrice] decimal(18,2) NULL,
        [CostPrice] decimal(18,2) NULL,
        [Availability] nvarchar(max) NOT NULL,
        [IsActive] bit NOT NULL,
        [OnSale] bit NOT NULL,
        [SaleUntil] datetime2 NULL,
        [IsPinned] bit NOT NULL,
        [Condition] nvarchar(max) NULL,
        [Review] nvarchar(max) NULL,
        [Description] nvarchar(max) NULL,
        [DescriptionAr] nvarchar(max) NULL,
        [Source] nvarchar(max) NULL,
        [Notes] nvarchar(max) NULL,
        [NoteForSales] nvarchar(max) NULL,
        [Supplier] nvarchar(max) NULL,
        [AtOffice] nvarchar(max) NULL,
        [AvailableAtSource] nvarchar(max) NULL,
        [MissingFromStore] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Products] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217120146_InitialCreate'
)
BEGIN
    CREATE TABLE [Settings] (
        [Key] nvarchar(450) NOT NULL,
        [Value] nvarchar(max) NOT NULL,
        CONSTRAINT [PK_Settings] PRIMARY KEY ([Key])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217120146_InitialCreate'
)
BEGIN
    CREATE TABLE [SyncRuns] (
        [Id] uniqueidentifier NOT NULL,
        [StartedAt] datetime2 NOT NULL,
        [FinishedAt] datetime2 NULL,
        [Status] nvarchar(max) NOT NULL,
        [ProductsSeen] int NOT NULL,
        [Created] int NOT NULL,
        [Updated] int NOT NULL,
        [Missing] int NOT NULL,
        [Message] nvarchar(max) NULL,
        CONSTRAINT [PK_SyncRuns] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217120146_InitialCreate'
)
BEGIN
    CREATE TABLE [Users] (
        [Id] uniqueidentifier NOT NULL,
        [Email] nvarchar(450) NOT NULL,
        [PasswordHash] nvarchar(max) NOT NULL,
        [Role] nvarchar(max) NOT NULL,
        [DisplayName] nvarchar(max) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Users] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217120146_InitialCreate'
)
BEGIN
    CREATE TABLE [DeploymentOptions] (
        [Id] uniqueidentifier NOT NULL,
        [ProductId] uniqueidentifier NOT NULL,
        [NameEn] nvarchar(max) NOT NULL,
        [NameAr] nvarchar(max) NULL,
        [Description] nvarchar(max) NULL,
        [OneTimePrice] decimal(18,2) NULL,
        [MonthlyPrice] decimal(18,2) NULL,
        [YearlyPrice] decimal(18,2) NULL,
        [SetupFee] decimal(18,2) NULL,
        [MinPrice] decimal(18,2) NULL,
        [IncludedUsers] int NULL,
        [IncludedBranches] int NULL,
        [IncludedStorage] nvarchar(max) NULL,
        [IsActive] bit NOT NULL,
        [IsDefault] bit NOT NULL,
        [SortOrder] int NOT NULL,
        CONSTRAINT [PK_DeploymentOptions] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_DeploymentOptions_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217120146_InitialCreate'
)
BEGIN
    CREATE TABLE [FeatureModules] (
        [Id] uniqueidentifier NOT NULL,
        [ProductId] uniqueidentifier NOT NULL,
        [NameEn] nvarchar(max) NOT NULL,
        [NameAr] nvarchar(max) NULL,
        [Description] nvarchar(max) NULL,
        [Kind] nvarchar(max) NOT NULL,
        [PricingType] nvarchar(max) NOT NULL,
        [PricingUnit] nvarchar(max) NOT NULL,
        [OneTimePrice] decimal(18,2) NULL,
        [MonthlyPrice] decimal(18,2) NULL,
        [YearlyPrice] decimal(18,2) NULL,
        [MinPrice] decimal(18,2) NULL,
        [IsActive] bit NOT NULL,
        [DefaultSelected] bit NOT NULL,
        [SortOrder] int NOT NULL,
        CONSTRAINT [PK_FeatureModules] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_FeatureModules_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217120146_InitialCreate'
)
BEGIN
    CREATE TABLE [QuoteItems] (
        [Id] uniqueidentifier NOT NULL,
        [QuoteId] uniqueidentifier NOT NULL,
        [ProductId] uniqueidentifier NULL,
        [SkuSnapshot] nvarchar(max) NOT NULL,
        [NameSnapshot] nvarchar(max) NOT NULL,
        [Quantity] int NOT NULL,
        [UnitPriceIncl] decimal(18,2) NOT NULL,
        [DiscountPct] decimal(18,2) NOT NULL,
        [TaxRatePct] decimal(18,2) NOT NULL,
        [LineTotalIncl] decimal(18,2) NOT NULL,
        [ConfigurationJson] nvarchar(max) NULL,
        CONSTRAINT [PK_QuoteItems] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_QuoteItems_PriceQuotes_QuoteId] FOREIGN KEY ([QuoteId]) REFERENCES [PriceQuotes] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_QuoteItems_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE SET NULL
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217120146_InitialCreate'
)
BEGIN
    CREATE TABLE [SalesLogs] (
        [Id] uniqueidentifier NOT NULL,
        [ProductId] uniqueidentifier NULL,
        [SkuSnapshot] nvarchar(max) NOT NULL,
        [NameSnapshot] nvarchar(max) NOT NULL,
        [Location] nvarchar(max) NOT NULL,
        [Quantity] int NOT NULL,
        [UnitPriceIncl] decimal(18,2) NOT NULL,
        [DiscountPct] decimal(18,2) NOT NULL,
        [TaxRatePct] decimal(18,2) NOT NULL,
        [TotalIncl] decimal(18,2) NOT NULL,
        [TotalExTax] decimal(18,2) NOT NULL,
        [ConfigurationJson] nvarchar(max) NULL,
        [CreatedBy] nvarchar(max) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_SalesLogs] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SalesLogs_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE SET NULL
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217120146_InitialCreate'
)
BEGIN
    CREATE TABLE [StockLevels] (
        [Id] uniqueidentifier NOT NULL,
        [ProductId] uniqueidentifier NOT NULL,
        [Location] nvarchar(450) NOT NULL,
        [Quantity] int NOT NULL,
        CONSTRAINT [PK_StockLevels] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_StockLevels_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217120146_InitialCreate'
)
BEGIN
    CREATE TABLE [SyncChanges] (
        [Id] uniqueidentifier NOT NULL,
        [SyncRunId] uniqueidentifier NOT NULL,
        [Sku] nvarchar(max) NULL,
        [StoreProductId] nvarchar(max) NULL,
        [ChangeType] nvarchar(max) NOT NULL,
        [Details] nvarchar(max) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_SyncChanges] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SyncChanges_SyncRuns_SyncRunId] FOREIGN KEY ([SyncRunId]) REFERENCES [SyncRuns] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217120146_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_DeploymentOptions_ProductId] ON [DeploymentOptions] ([ProductId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217120146_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_FeatureModules_ProductId] ON [FeatureModules] ([ProductId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217120146_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_PriceQuotes_QuoteNumber] ON [PriceQuotes] ([QuoteNumber]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217120146_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Products_Sku] ON [Products] ([Sku]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217120146_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Products_StoreProductId] ON [Products] ([StoreProductId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217120146_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_QuoteItems_ProductId] ON [QuoteItems] ([ProductId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217120146_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_QuoteItems_QuoteId] ON [QuoteItems] ([QuoteId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217120146_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_SalesLogs_ProductId] ON [SalesLogs] ([ProductId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217120146_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_StockLevels_ProductId_Location] ON [StockLevels] ([ProductId], [Location]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217120146_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_SyncChanges_SyncRunId] ON [SyncChanges] ([SyncRunId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217120146_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Users_Email] ON [Users] ([Email]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217120146_InitialCreate'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261217120146_InitialCreate', N'8.0.8');
END;
GO

COMMIT;
GO

