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
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE TABLE [AuditEvents] (
        [Id] bigint NOT NULL IDENTITY,
        [OccurredAtUtc] datetime2 NOT NULL,
        [UserId] uniqueidentifier NULL,
        [Action] nvarchar(max) NOT NULL,
        [EntityType] nvarchar(100) NOT NULL,
        [EntityId] nvarchar(100) NOT NULL,
        [DetailsJson] nvarchar(max) NULL,
        [IpAddress] nvarchar(max) NULL,
        [CorrelationId] nvarchar(max) NULL,
        CONSTRAINT [PK_AuditEvents] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE TABLE [CrisisEvents] (
        [Id] uniqueidentifier NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        [Type] int NOT NULL,
        [Status] int NOT NULL,
        [ClosedAtUtc] datetime2 NULL,
        [CreatedByUserId] uniqueidentifier NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_CrisisEvents] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE TABLE [Organisations] (
        [Id] uniqueidentifier NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        [Type] int NOT NULL,
        [CountryCode] nvarchar(max) NOT NULL,
        [IsActive] bit NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_Organisations] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE TABLE [OutboxMessages] (
        [Id] uniqueidentifier NOT NULL,
        [Type] nvarchar(max) NOT NULL,
        [PayloadJson] nvarchar(max) NOT NULL,
        [ProcessedAtUtc] datetime2 NULL,
        [Attempts] int NOT NULL,
        [LastError] nvarchar(max) NULL,
        [NextAttemptAtUtc] datetime2 NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_OutboxMessages] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE TABLE [Permissions] (
        [Id] uniqueidentifier NOT NULL,
        [Name] nvarchar(100) NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_Permissions] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE TABLE [ResourceTypes] (
        [Id] uniqueidentifier NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        [Category] int NOT NULL,
        [Unit] nvarchar(max) NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_ResourceTypes] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE TABLE [Roles] (
        [Id] uniqueidentifier NOT NULL,
        [Name] nvarchar(100) NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_Roles] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE TABLE [OperationalAreas] (
        [Id] uniqueidentifier NOT NULL,
        [CrisisEventId] uniqueidentifier NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        [CentreLatitude] float NOT NULL,
        [CentreLongitude] float NOT NULL,
        [RadiusKm] float NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_OperationalAreas] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_OperationalAreas_CrisisEvents_CrisisEventId] FOREIGN KEY ([CrisisEventId]) REFERENCES [CrisisEvents] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE TABLE [Shelters] (
        [Id] uniqueidentifier NOT NULL,
        [OrganisationId] uniqueidentifier NOT NULL,
        [CrisisEventId] uniqueidentifier NULL,
        [Name] nvarchar(max) NOT NULL,
        [Latitude] float NOT NULL,
        [Longitude] float NOT NULL,
        [Capacity] int NOT NULL,
        [Occupancy] int NOT NULL,
        [Facilities] int NOT NULL,
        [IsActive] bit NOT NULL,
        [RowVersion] rowversion NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_Shelters] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Shelters_CrisisEvents_CrisisEventId] FOREIGN KEY ([CrisisEventId]) REFERENCES [CrisisEvents] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Shelters_Organisations_OrganisationId] FOREIGN KEY ([OrganisationId]) REFERENCES [Organisations] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE TABLE [Users] (
        [Id] uniqueidentifier NOT NULL,
        [OrganisationId] uniqueidentifier NULL,
        [Email] nvarchar(256) NOT NULL,
        [PasswordHash] nvarchar(max) NOT NULL,
        [FullName] nvarchar(max) NOT NULL,
        [Phone] nvarchar(max) NULL,
        [PreferredLanguage] nvarchar(max) NOT NULL,
        [IsActive] bit NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_Users] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Users_Organisations_OrganisationId] FOREIGN KEY ([OrganisationId]) REFERENCES [Organisations] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE TABLE [ResourceInventories] (
        [Id] uniqueidentifier NOT NULL,
        [OrganisationId] uniqueidentifier NOT NULL,
        [ResourceTypeId] uniqueidentifier NOT NULL,
        [LocationName] nvarchar(max) NOT NULL,
        [Latitude] float NOT NULL,
        [Longitude] float NOT NULL,
        [QuantityOnHand] int NOT NULL,
        [QuantityReserved] int NOT NULL,
        [ReorderLevel] int NOT NULL,
        [RowVersion] rowversion NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_ResourceInventories] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ResourceInventories_Organisations_OrganisationId] FOREIGN KEY ([OrganisationId]) REFERENCES [Organisations] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ResourceInventories_ResourceTypes_ResourceTypeId] FOREIGN KEY ([ResourceTypeId]) REFERENCES [ResourceTypes] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE TABLE [RolePermission] (
        [RoleId] uniqueidentifier NOT NULL,
        [PermissionId] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_RolePermission] PRIMARY KEY ([RoleId], [PermissionId]),
        CONSTRAINT [FK_RolePermission_Permissions_PermissionId] FOREIGN KEY ([PermissionId]) REFERENCES [Permissions] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_RolePermission_Roles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [Roles] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE TABLE [AssistanceRequests] (
        [Id] uniqueidentifier NOT NULL,
        [CrisisEventId] uniqueidentifier NOT NULL,
        [OperationalAreaId] uniqueidentifier NULL,
        [RequesterUserId] uniqueidentifier NOT NULL,
        [Category] int NOT NULL,
        [DeclaredUrgency] int NOT NULL,
        [FinalUrgency] int NULL,
        [Description] nvarchar(4000) NOT NULL,
        [Latitude] float NULL,
        [Longitude] float NULL,
        [AddressText] nvarchar(max) NULL,
        [Status] int NOT NULL,
        [AssignedToUserId] uniqueidentifier NULL,
        [DuplicateOfRequestId] uniqueidentifier NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_AssistanceRequests] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AssistanceRequests_AssistanceRequests_DuplicateOfRequestId] FOREIGN KEY ([DuplicateOfRequestId]) REFERENCES [AssistanceRequests] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AssistanceRequests_CrisisEvents_CrisisEventId] FOREIGN KEY ([CrisisEventId]) REFERENCES [CrisisEvents] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AssistanceRequests_OperationalAreas_OperationalAreaId] FOREIGN KEY ([OperationalAreaId]) REFERENCES [OperationalAreas] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AssistanceRequests_Users_AssignedToUserId] FOREIGN KEY ([AssignedToUserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AssistanceRequests_Users_RequesterUserId] FOREIGN KEY ([RequesterUserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE TABLE [Notifications] (
        [Id] uniqueidentifier NOT NULL,
        [UserId] uniqueidentifier NULL,
        [Recipient] nvarchar(max) NOT NULL,
        [Channel] int NOT NULL,
        [TemplateKey] nvarchar(max) NOT NULL,
        [Language] nvarchar(max) NOT NULL,
        [Subject] nvarchar(max) NOT NULL,
        [Body] nvarchar(max) NOT NULL,
        [DedupKey] nvarchar(200) NOT NULL,
        [Status] int NOT NULL,
        [Attempts] int NOT NULL,
        [LastError] nvarchar(max) NULL,
        [SentAtUtc] datetime2 NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_Notifications] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Notifications_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE TABLE [UserRole] (
        [UserId] uniqueidentifier NOT NULL,
        [RoleId] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_UserRole] PRIMARY KEY ([UserId], [RoleId]),
        CONSTRAINT [FK_UserRole_Roles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [Roles] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_UserRole_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE TABLE [AiRecommendations] (
        [Id] uniqueidentifier NOT NULL,
        [RequestId] uniqueidentifier NOT NULL,
        [Kind] int NOT NULL,
        [Provider] nvarchar(max) NOT NULL,
        [ModelVersion] nvarchar(max) NOT NULL,
        [PayloadJson] nvarchar(max) NOT NULL,
        [Rationale] nvarchar(max) NOT NULL,
        [Confidence] decimal(4,3) NOT NULL,
        [IsFallback] bit NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_AiRecommendations] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AiRecommendations_AssistanceRequests_RequestId] FOREIGN KEY ([RequestId]) REFERENCES [AssistanceRequests] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE TABLE [RequestHistories] (
        [Id] uniqueidentifier NOT NULL,
        [RequestId] uniqueidentifier NOT NULL,
        [FromStatus] int NOT NULL,
        [ToStatus] int NOT NULL,
        [ChangedByUserId] uniqueidentifier NOT NULL,
        [Note] nvarchar(max) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_RequestHistories] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_RequestHistories_AssistanceRequests_RequestId] FOREIGN KEY ([RequestId]) REFERENCES [AssistanceRequests] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE TABLE [ResourceAllocations] (
        [Id] uniqueidentifier NOT NULL,
        [RequestId] uniqueidentifier NOT NULL,
        [InventoryId] uniqueidentifier NOT NULL,
        [Quantity] int NOT NULL,
        [Status] int NOT NULL,
        [AllocatedByUserId] uniqueidentifier NOT NULL,
        [DispatchedAtUtc] datetime2 NULL,
        [DeliveredAtUtc] datetime2 NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_ResourceAllocations] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ResourceAllocations_AssistanceRequests_RequestId] FOREIGN KEY ([RequestId]) REFERENCES [AssistanceRequests] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ResourceAllocations_ResourceInventories_InventoryId] FOREIGN KEY ([InventoryId]) REFERENCES [ResourceInventories] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE TABLE [ShelterAllocations] (
        [Id] uniqueidentifier NOT NULL,
        [ShelterId] uniqueidentifier NOT NULL,
        [RequestId] uniqueidentifier NOT NULL,
        [HouseholdSize] int NOT NULL,
        [AllocatedByUserId] uniqueidentifier NOT NULL,
        [ReleasedAtUtc] datetime2 NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_ShelterAllocations] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ShelterAllocations_AssistanceRequests_RequestId] FOREIGN KEY ([RequestId]) REFERENCES [AssistanceRequests] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ShelterAllocations_Shelters_ShelterId] FOREIGN KEY ([ShelterId]) REFERENCES [Shelters] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE TABLE [HumanDecisions] (
        [Id] uniqueidentifier NOT NULL,
        [RecommendationId] uniqueidentifier NOT NULL,
        [Action] int NOT NULL,
        [DecidedByUserId] uniqueidentifier NOT NULL,
        [FinalPayloadJson] nvarchar(max) NULL,
        [Reason] nvarchar(max) NULL,
        [DecidedAtUtc] datetime2 NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_HumanDecisions] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_HumanDecisions_AiRecommendations_RecommendationId] FOREIGN KEY ([RecommendationId]) REFERENCES [AiRecommendations] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_HumanDecisions_Users_DecidedByUserId] FOREIGN KEY ([DecidedByUserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AiRecommendations_RequestId] ON [AiRecommendations] ([RequestId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AssistanceRequests_AssignedToUserId] ON [AssistanceRequests] ([AssignedToUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AssistanceRequests_CrisisEventId_Status] ON [AssistanceRequests] ([CrisisEventId], [Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AssistanceRequests_DuplicateOfRequestId] ON [AssistanceRequests] ([DuplicateOfRequestId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AssistanceRequests_OperationalAreaId] ON [AssistanceRequests] ([OperationalAreaId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AssistanceRequests_RequesterUserId] ON [AssistanceRequests] ([RequesterUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AuditEvents_EntityType_EntityId] ON [AuditEvents] ([EntityType], [EntityId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AuditEvents_OccurredAtUtc] ON [AuditEvents] ([OccurredAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_HumanDecisions_DecidedByUserId] ON [HumanDecisions] ([DecidedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_HumanDecisions_RecommendationId] ON [HumanDecisions] ([RecommendationId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Notifications_DedupKey] ON [Notifications] ([DedupKey]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Notifications_UserId] ON [Notifications] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_OperationalAreas_CrisisEventId] ON [OperationalAreas] ([CrisisEventId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_OutboxMessages_ProcessedAtUtc_NextAttemptAtUtc] ON [OutboxMessages] ([ProcessedAtUtc], [NextAttemptAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Permissions_Name] ON [Permissions] ([Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_RequestHistories_RequestId] ON [RequestHistories] ([RequestId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ResourceAllocations_InventoryId] ON [ResourceAllocations] ([InventoryId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ResourceAllocations_RequestId] ON [ResourceAllocations] ([RequestId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ResourceInventories_OrganisationId] ON [ResourceInventories] ([OrganisationId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ResourceInventories_ResourceTypeId] ON [ResourceInventories] ([ResourceTypeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_RolePermission_PermissionId] ON [RolePermission] ([PermissionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Roles_Name] ON [Roles] ([Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ShelterAllocations_RequestId] ON [ShelterAllocations] ([RequestId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ShelterAllocations_ShelterId] ON [ShelterAllocations] ([ShelterId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Shelters_CrisisEventId] ON [Shelters] ([CrisisEventId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Shelters_OrganisationId] ON [Shelters] ([OrganisationId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_UserRole_RoleId] ON [UserRole] ([RoleId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Users_Email] ON [Users] ([Email]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Users_OrganisationId] ON [Users] ([OrganisationId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115152438_InitialCreate'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261115152438_InitialCreate', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121110505_AddPeopleAffected'
)
BEGIN
    ALTER TABLE [AssistanceRequests] ADD [PeopleAffected] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121110505_AddPeopleAffected'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261121110505_AddPeopleAffected', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127194544_AddVolunteersAndDonations'
)
BEGIN
    CREATE TABLE [Campaigns] (
        [Id] uniqueidentifier NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [Description] nvarchar(2000) NULL,
        [GoalAmount] decimal(18,2) NOT NULL,
        [EndsOnUtc] datetime2 NULL,
        [IsActive] bit NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_Campaigns] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127194544_AddVolunteersAndDonations'
)
BEGIN
    CREATE TABLE [Donors] (
        [Id] uniqueidentifier NOT NULL,
        [Name] nvarchar(120) NOT NULL,
        [Email] nvarchar(256) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_Donors] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127194544_AddVolunteersAndDonations'
)
BEGIN
    CREATE TABLE [Volunteers] (
        [Id] uniqueidentifier NOT NULL,
        [OrganisationId] uniqueidentifier NOT NULL,
        [FullName] nvarchar(120) NOT NULL,
        [Email] nvarchar(256) NULL,
        [Phone] nvarchar(40) NULL,
        [Skills] int NOT NULL,
        [AvailableDays] int NOT NULL,
        [Latitude] float NULL,
        [Longitude] float NULL,
        [IsActive] bit NOT NULL,
        [IsVerified] bit NOT NULL,
        [VerifiedAtUtc] datetime2 NULL,
        [VerifiedByUserId] uniqueidentifier NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_Volunteers] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Volunteers_Organisations_OrganisationId] FOREIGN KEY ([OrganisationId]) REFERENCES [Organisations] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127194544_AddVolunteersAndDonations'
)
BEGIN
    CREATE TABLE [Expenditures] (
        [Id] uniqueidentifier NOT NULL,
        [CampaignId] uniqueidentifier NOT NULL,
        [Category] int NOT NULL,
        [Amount] decimal(18,2) NOT NULL,
        [Description] nvarchar(300) NOT NULL,
        [RecordedByUserId] uniqueidentifier NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_Expenditures] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Expenditures_Campaigns_CampaignId] FOREIGN KEY ([CampaignId]) REFERENCES [Campaigns] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127194544_AddVolunteersAndDonations'
)
BEGIN
    CREATE TABLE [Donations] (
        [Id] uniqueidentifier NOT NULL,
        [DonorId] uniqueidentifier NOT NULL,
        [CampaignId] uniqueidentifier NULL,
        [Type] int NOT NULL,
        [Category] int NOT NULL,
        [Amount] decimal(18,2) NOT NULL,
        [MaterialDescription] nvarchar(300) NULL,
        [Quantity] int NULL,
        [Status] int NOT NULL,
        [FlagReason] nvarchar(500) NULL,
        [ReviewNote] nvarchar(500) NULL,
        [ReviewedByUserId] uniqueidentifier NULL,
        [ReviewedAtUtc] datetime2 NULL,
        [RecordedByUserId] uniqueidentifier NOT NULL,
        [ReceivedAtUtc] datetime2 NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_Donations] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Donations_Campaigns_CampaignId] FOREIGN KEY ([CampaignId]) REFERENCES [Campaigns] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Donations_Donors_DonorId] FOREIGN KEY ([DonorId]) REFERENCES [Donors] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127194544_AddVolunteersAndDonations'
)
BEGIN
    CREATE TABLE [VolunteerTasks] (
        [Id] uniqueidentifier NOT NULL,
        [Title] nvarchar(150) NOT NULL,
        [Description] nvarchar(2000) NOT NULL,
        [RequiredSkills] int NOT NULL,
        [Latitude] float NULL,
        [Longitude] float NULL,
        [DueAtUtc] datetime2 NULL,
        [CreatedByUserId] uniqueidentifier NOT NULL,
        [Status] int NOT NULL,
        [AssignedVolunteerId] uniqueidentifier NULL,
        [AssignedAtUtc] datetime2 NULL,
        [AcceptedAtUtc] datetime2 NULL,
        [ResponseNote] nvarchar(500) NULL,
        [CompletedAtUtc] datetime2 NULL,
        [HoursWorked] decimal(6,2) NULL,
        [CompletionNotes] nvarchar(1000) NULL,
        [RowVersion] rowversion NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_VolunteerTasks] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_VolunteerTasks_Volunteers_AssignedVolunteerId] FOREIGN KEY ([AssignedVolunteerId]) REFERENCES [Volunteers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127194544_AddVolunteersAndDonations'
)
BEGIN
    CREATE INDEX [IX_Donations_CampaignId] ON [Donations] ([CampaignId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127194544_AddVolunteersAndDonations'
)
BEGIN
    CREATE INDEX [IX_Donations_DonorId_ReceivedAtUtc] ON [Donations] ([DonorId], [ReceivedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127194544_AddVolunteersAndDonations'
)
BEGIN
    CREATE INDEX [IX_Donations_Status] ON [Donations] ([Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127194544_AddVolunteersAndDonations'
)
BEGIN
    CREATE INDEX [IX_Donors_Email] ON [Donors] ([Email]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127194544_AddVolunteersAndDonations'
)
BEGIN
    CREATE INDEX [IX_Expenditures_CampaignId] ON [Expenditures] ([CampaignId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127194544_AddVolunteersAndDonations'
)
BEGIN
    CREATE INDEX [IX_Volunteers_OrganisationId] ON [Volunteers] ([OrganisationId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127194544_AddVolunteersAndDonations'
)
BEGIN
    CREATE INDEX [IX_VolunteerTasks_AssignedVolunteerId] ON [VolunteerTasks] ([AssignedVolunteerId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127194544_AddVolunteersAndDonations'
)
BEGIN
    CREATE INDEX [IX_VolunteerTasks_Status] ON [VolunteerTasks] ([Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127194544_AddVolunteersAndDonations'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261127194544_AddVolunteersAndDonations', N'10.0.15');
END;

COMMIT;
GO

