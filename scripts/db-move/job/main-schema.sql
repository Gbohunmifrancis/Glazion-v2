CREATE TABLE IF NOT EXISTS "__EFMigrationsHistory_Glazion" (
    "MigrationId" character varying(150) NOT NULL,
    "ProductVersion" character varying(32) NOT NULL,
    CONSTRAINT "PK___EFMigrationsHistory_Glazion" PRIMARY KEY ("MigrationId")
);

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20260929113216_InitialCreate') THEN
        IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'glazion') THEN
            CREATE SCHEMA glazion;
        END IF;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20260929113216_InitialCreate') THEN
    CREATE TABLE glazion."Recipes" (
        "Id" uuid NOT NULL,
        "Name" character varying(180) NOT NULL,
        "Description" text NOT NULL,
        "RecipeJson" jsonb NOT NULL,
        "IsActive" boolean NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_Recipes" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20260929113216_InitialCreate') THEN
    CREATE TABLE glazion."Users" (
        "Id" uuid NOT NULL,
        "Username" character varying(80) NOT NULL,
        "PasswordHash" character varying(512) NOT NULL,
        "DisplayName" text NOT NULL,
        "Role" character varying(16) NOT NULL,
        "IsActive" boolean NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_Users" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20260929113216_InitialCreate') THEN
    CREATE TABLE glazion."CaptureCodes" (
        "Id" uuid NOT NULL,
        "Code" character varying(64) NOT NULL,
        "AssignedUserId" uuid NOT NULL,
        "IsActive" boolean NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "ExpiresAt" timestamp with time zone,
        CONSTRAINT "PK_CaptureCodes" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_CaptureCodes_Users_AssignedUserId" FOREIGN KEY ("AssignedUserId") REFERENCES glazion."Users" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20260929113216_InitialCreate') THEN
    CREATE TABLE glazion."Sessions" (
        "Id" uuid NOT NULL,
        "UserId" uuid NOT NULL,
        "TokenHash" text NOT NULL,
        "ExpiresAt" timestamp with time zone NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "RevokedAt" timestamp with time zone,
        CONSTRAINT "PK_Sessions" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_Sessions_Users_UserId" FOREIGN KEY ("UserId") REFERENCES glazion."Users" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20260929113216_InitialCreate') THEN
    CREATE TABLE glazion."CodeRecipes" (
        "CaptureCodeId" uuid NOT NULL,
        "RecipeId" uuid NOT NULL,
        "AssignedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_CodeRecipes" PRIMARY KEY ("CaptureCodeId", "RecipeId"),
        CONSTRAINT "FK_CodeRecipes_CaptureCodes_CaptureCodeId" FOREIGN KEY ("CaptureCodeId") REFERENCES glazion."CaptureCodes" ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_CodeRecipes_Recipes_RecipeId" FOREIGN KEY ("RecipeId") REFERENCES glazion."Recipes" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20260929113216_InitialCreate') THEN
    CREATE TABLE glazion."Uploads" (
        "Id" uuid NOT NULL,
        "OwnerUserId" uuid NOT NULL,
        "CaptureCodeId" uuid NOT NULL,
        "ObjectKey" character varying(512) NOT NULL,
        "OriginalFileName" text NOT NULL,
        "ContentType" character varying(128) NOT NULL,
        "DeclaredSizeBytes" bigint NOT NULL,
        "DeclaredSha256" text,
        "ActualSizeBytes" bigint,
        "ETag" text,
        "Status" character varying(24) NOT NULL,
        "FailureReason" text,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UploadedAt" timestamp with time zone,
        "CompletedAt" timestamp with time zone,
        "ConcurrencyStamp" uuid NOT NULL,
        CONSTRAINT "PK_Uploads" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_Uploads_CaptureCodes_CaptureCodeId" FOREIGN KEY ("CaptureCodeId") REFERENCES glazion."CaptureCodes" ("Id") ON DELETE RESTRICT,
        CONSTRAINT "FK_Uploads_Users_OwnerUserId" FOREIGN KEY ("OwnerUserId") REFERENCES glazion."Users" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20260929113216_InitialCreate') THEN
    CREATE INDEX "IX_CaptureCodes_AssignedUserId" ON glazion."CaptureCodes" ("AssignedUserId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20260929113216_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_CaptureCodes_Code" ON glazion."CaptureCodes" ("Code");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20260929113216_InitialCreate') THEN
    CREATE INDEX "IX_CodeRecipes_RecipeId" ON glazion."CodeRecipes" ("RecipeId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20260929113216_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_Sessions_TokenHash" ON glazion."Sessions" ("TokenHash");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20260929113216_InitialCreate') THEN
    CREATE INDEX "IX_Sessions_UserId_ExpiresAt" ON glazion."Sessions" ("UserId", "ExpiresAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20260929113216_InitialCreate') THEN
    CREATE INDEX "IX_Uploads_CaptureCodeId_Status_CreatedAt" ON glazion."Uploads" ("CaptureCodeId", "Status", "CreatedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20260929113216_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_Uploads_ObjectKey" ON glazion."Uploads" ("ObjectKey");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20260929113216_InitialCreate') THEN
    CREATE INDEX "IX_Uploads_OwnerUserId_CreatedAt" ON glazion."Uploads" ("OwnerUserId", "CreatedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20260929113216_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_Users_Username" ON glazion."Users" ("Username");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20260929113216_InitialCreate') THEN
    INSERT INTO "__EFMigrationsHistory_Glazion" ("MigrationId", "ProductVersion")
    VALUES ('20260929113216_InitialCreate', '10.0.4');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003093600_AddImageIngestionPipeline') THEN
    ALTER TABLE glazion."Recipes" ADD "SourceReference" character varying(256);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003093600_AddImageIngestionPipeline') THEN
    ALTER TABLE glazion."Recipes" ADD "SourceType" character varying(16) NOT NULL DEFAULT 'Manual';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003093600_AddImageIngestionPipeline') THEN
    CREATE TABLE glazion."ImportBatches" (
        "Id" uuid NOT NULL,
        "Name" character varying(180) NOT NULL,
        "SourceLabel" character varying(64) NOT NULL,
        "DefaultTileVariantKey" character varying(64) NOT NULL,
        "AutoApprove" boolean NOT NULL,
        "Status" character varying(16) NOT NULL,
        "CreatedBy" uuid NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "ClosedAt" timestamp with time zone,
        CONSTRAINT "PK_ImportBatches" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003093600_AddImageIngestionPipeline') THEN
    CREATE TABLE glazion."ProcessingJobs" (
        "Id" uuid NOT NULL,
        "JobType" character varying(64) NOT NULL,
        "EntityType" character varying(32) NOT NULL,
        "EntityId" uuid NOT NULL,
        "Status" character varying(16) NOT NULL,
        "Attempts" integer NOT NULL,
        "MaxAttempts" integer NOT NULL,
        "DedupeKey" character varying(255) NOT NULL,
        "PayloadJson" jsonb NOT NULL,
        "ErrorCode" character varying(64),
        "ErrorDetail" text,
        "AvailableAt" timestamp with time zone NOT NULL,
        "StartedAt" timestamp with time zone,
        "LeaseExpiresAt" timestamp with time zone,
        "CompletedAt" timestamp with time zone,
        "CreatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_ProcessingJobs" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003093600_AddImageIngestionPipeline') THEN
    CREATE TABLE glazion."RecipeCalculationResults" (
        "Id" uuid NOT NULL,
        "RecipeId" uuid NOT NULL,
        "CalculationProfile" character varying(64) NOT NULL,
        "CalculationVersion" character varying(64) NOT NULL,
        "MaterialAnalysisVersion" character varying(64) NOT NULL,
        "ChemistrySchemaVersion" character varying(64) NOT NULL,
        "InputHash" character varying(64) NOT NULL,
        "OxideWeightPercentJson" jsonb NOT NULL,
        "RawMolesJson" jsonb NOT NULL,
        "FluxTotal" numeric(18,10) NOT NULL,
        "UmfJson" jsonb NOT NULL,
        "OxideGroupsJson" jsonb NOT NULL,
        "RatiosJson" jsonb NOT NULL,
        "WarningsJson" jsonb NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_RecipeCalculationResults" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_RecipeCalculationResults_Recipes_RecipeId" FOREIGN KEY ("RecipeId") REFERENCES glazion."Recipes" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003093600_AddImageIngestionPipeline') THEN
    CREATE TABLE glazion."ImportRecords" (
        "Id" uuid NOT NULL,
        "BatchId" uuid NOT NULL,
        "ExternalRecordId" character varying(128) NOT NULL,
        "ObjectKey" character varying(512) NOT NULL,
        "FileName" character varying(255) NOT NULL,
        "DeclaredContentType" character varying(128) NOT NULL,
        "DeclaredSizeBytes" bigint NOT NULL,
        "DeclaredSha256" character varying(64),
        "TileVariantKey" character varying(64) NOT NULL,
        "ConeMin" numeric(6,2),
        "ConeMax" numeric(6,2),
        "Atmosphere" character varying(32),
        "LabelsJson" jsonb NOT NULL,
        "RecipeId" uuid,
        "UmfJson" jsonb,
        "ChemistryWarningsJson" jsonb NOT NULL,
        "Status" character varying(16) NOT NULL,
        "FailureCode" character varying(64),
        "FailureDetail" text,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UploadedAt" timestamp with time zone,
        CONSTRAINT "PK_ImportRecords" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_ImportRecords_ImportBatches_BatchId" FOREIGN KEY ("BatchId") REFERENCES glazion."ImportBatches" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003093600_AddImageIngestionPipeline') THEN
    CREATE TABLE glazion."ImageAssets" (
        "Id" uuid NOT NULL,
        "SourceType" character varying(16) NOT NULL,
        "UploadId" uuid,
        "ImportRecordId" uuid,
        "OwnerUserId" uuid,
        "TileVariantKey" character varying(64) NOT NULL,
        "OriginalKey" character varying(512) NOT NULL,
        "DisplayKey" character varying(512),
        "ThumbnailKey" character varying(512),
        "DeclaredContentType" character varying(128) NOT NULL,
        "DeclaredSizeBytes" bigint NOT NULL,
        "DeclaredSha256" character varying(64),
        "Format" character varying(16),
        "Width" integer,
        "Height" integer,
        "SizeBytes" bigint,
        "Sha256" character varying(64),
        "ETag" character varying(128),
        "QualityStatus" character varying(16) NOT NULL,
        "QualityReasonsJson" jsonb NOT NULL,
        "QualityPolicyVersion" character varying(64),
        "ApprovalStatus" character varying(16) NOT NULL,
        "ApprovedAt" timestamp with time zone,
        "ApprovedBy" uuid,
        "ChemistryStatus" character varying(16) NOT NULL,
        "CalculationResultId" uuid,
        "DuplicateOfImageId" uuid,
        "ConeMin" numeric(6,2),
        "ConeMax" numeric(6,2),
        "Atmosphere" character varying(32),
        "LabelsJson" jsonb NOT NULL,
        "SourceVersion" bigint NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone NOT NULL,
        "ValidatedAt" timestamp with time zone,
        "ConcurrencyStamp" uuid NOT NULL,
        CONSTRAINT "PK_ImageAssets" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_ImageAssets_OneProvenance" CHECK (("UploadId" IS NOT NULL AND "ImportRecordId" IS NULL) OR ("UploadId" IS NULL AND "ImportRecordId" IS NOT NULL)),
        CONSTRAINT "FK_ImageAssets_ImportRecords_ImportRecordId" FOREIGN KEY ("ImportRecordId") REFERENCES glazion."ImportRecords" ("Id") ON DELETE RESTRICT,
        CONSTRAINT "FK_ImageAssets_RecipeCalculationResults_CalculationResultId" FOREIGN KEY ("CalculationResultId") REFERENCES glazion."RecipeCalculationResults" ("Id") ON DELETE RESTRICT,
        CONSTRAINT "FK_ImageAssets_Uploads_UploadId" FOREIGN KEY ("UploadId") REFERENCES glazion."Uploads" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003093600_AddImageIngestionPipeline') THEN
    CREATE TABLE glazion."RecipeImages" (
        "RecipeId" uuid NOT NULL,
        "ImageId" uuid NOT NULL,
        "RelationshipType" character varying(16) NOT NULL,
        "Verified" boolean NOT NULL,
        "CreatedBy" uuid,
        "CreatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_RecipeImages" PRIMARY KEY ("RecipeId", "ImageId"),
        CONSTRAINT "FK_RecipeImages_ImageAssets_ImageId" FOREIGN KEY ("ImageId") REFERENCES glazion."ImageAssets" ("Id") ON DELETE RESTRICT,
        CONSTRAINT "FK_RecipeImages_Recipes_RecipeId" FOREIGN KEY ("RecipeId") REFERENCES glazion."Recipes" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003093600_AddImageIngestionPipeline') THEN
    CREATE INDEX "IX_Recipes_SourceReference" ON glazion."Recipes" ("SourceReference");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003093600_AddImageIngestionPipeline') THEN
    CREATE INDEX "IX_ImageAssets_ApprovalStatus_QualityStatus_CreatedAt" ON glazion."ImageAssets" ("ApprovalStatus", "QualityStatus", "CreatedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003093600_AddImageIngestionPipeline') THEN
    CREATE INDEX "IX_ImageAssets_CalculationResultId" ON glazion."ImageAssets" ("CalculationResultId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003093600_AddImageIngestionPipeline') THEN
    CREATE UNIQUE INDEX "IX_ImageAssets_ImportRecordId" ON glazion."ImageAssets" ("ImportRecordId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003093600_AddImageIngestionPipeline') THEN
    CREATE UNIQUE INDEX "IX_ImageAssets_OriginalKey" ON glazion."ImageAssets" ("OriginalKey");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003093600_AddImageIngestionPipeline') THEN
    CREATE INDEX "IX_ImageAssets_OwnerUserId_CreatedAt" ON glazion."ImageAssets" ("OwnerUserId", "CreatedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003093600_AddImageIngestionPipeline') THEN
    CREATE INDEX "IX_ImageAssets_Sha256" ON glazion."ImageAssets" ("Sha256");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003093600_AddImageIngestionPipeline') THEN
    CREATE UNIQUE INDEX "IX_ImageAssets_UploadId" ON glazion."ImageAssets" ("UploadId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003093600_AddImageIngestionPipeline') THEN
    CREATE INDEX "IX_ImportBatches_CreatedAt" ON glazion."ImportBatches" ("CreatedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003093600_AddImageIngestionPipeline') THEN
    CREATE UNIQUE INDEX "IX_ImportRecords_BatchId_ExternalRecordId" ON glazion."ImportRecords" ("BatchId", "ExternalRecordId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003093600_AddImageIngestionPipeline') THEN
    CREATE INDEX "IX_ImportRecords_BatchId_Status" ON glazion."ImportRecords" ("BatchId", "Status");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003093600_AddImageIngestionPipeline') THEN
    CREATE UNIQUE INDEX "IX_ImportRecords_ObjectKey" ON glazion."ImportRecords" ("ObjectKey");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003093600_AddImageIngestionPipeline') THEN
    CREATE UNIQUE INDEX "IX_ProcessingJobs_DedupeKey" ON glazion."ProcessingJobs" ("DedupeKey");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003093600_AddImageIngestionPipeline') THEN
    CREATE INDEX "IX_ProcessingJobs_EntityType_EntityId" ON glazion."ProcessingJobs" ("EntityType", "EntityId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003093600_AddImageIngestionPipeline') THEN
    CREATE INDEX "IX_ProcessingJobs_Status_AvailableAt" ON glazion."ProcessingJobs" ("Status", "AvailableAt") WHERE "Status" = 'Queued';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003093600_AddImageIngestionPipeline') THEN
    CREATE INDEX "IX_RecipeCalculationResults_InputHash" ON glazion."RecipeCalculationResults" ("InputHash");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003093600_AddImageIngestionPipeline') THEN
    CREATE UNIQUE INDEX "IX_RecipeCalculationResults_RecipeId_CalculationProfile_InputH~" ON glazion."RecipeCalculationResults" ("RecipeId", "CalculationProfile", "InputHash");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003093600_AddImageIngestionPipeline') THEN
    CREATE INDEX "IX_RecipeImages_ImageId" ON glazion."RecipeImages" ("ImageId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003093600_AddImageIngestionPipeline') THEN
    INSERT INTO "__EFMigrationsHistory_Glazion" ("MigrationId", "ProductVersion")
    VALUES ('20261003093600_AddImageIngestionPipeline', '10.0.4');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003100707_AddIndexRecords') THEN
    CREATE TABLE glazion."IndexRecords" (
        "Id" uuid NOT NULL,
        "EntityType" character varying(32) NOT NULL,
        "EntityId" uuid NOT NULL,
        "SourceVersion" bigint NOT NULL,
        "Indexable" boolean NOT NULL,
        "ApprovalStatus" character varying(16) NOT NULL,
        "Modality" character varying(16) NOT NULL,
        "ChemistrySchemaVersion" character varying(64),
        "ChemistryVectorHash" character varying(64),
        "CanonicalTextHash" character varying(64),
        "ImageSha256" character varying(64),
        "EmbeddingModel" character varying(128) NOT NULL,
        "EmbeddingVersion" character varying(64) NOT NULL,
        "VectorNamespace" character varying(128) NOT NULL,
        "VectorId" character varying(255) NOT NULL,
        "MetadataJson" jsonb NOT NULL,
        "IndexedAt" timestamp with time zone,
        "SupersededAt" timestamp with time zone,
        "LastErrorCode" character varying(64),
        "LastErrorDetail" text,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_IndexRecords" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003100707_AddIndexRecords') THEN
    CREATE UNIQUE INDEX "IX_IndexRecords_EntityType_EntityId_EmbeddingVersion_VectorNam~" ON glazion."IndexRecords" ("EntityType", "EntityId", "EmbeddingVersion", "VectorNamespace");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003100707_AddIndexRecords') THEN
    CREATE INDEX "IX_IndexRecords_EntityType_Indexable_ApprovalStatus" ON glazion."IndexRecords" ("EntityType", "Indexable", "ApprovalStatus") WHERE "Indexable" = TRUE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003100707_AddIndexRecords') THEN
    CREATE UNIQUE INDEX "IX_IndexRecords_VectorNamespace_VectorId" ON glazion."IndexRecords" ("VectorNamespace", "VectorId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003100707_AddIndexRecords') THEN
    INSERT INTO "__EFMigrationsHistory_Glazion" ("MigrationId", "ProductVersion")
    VALUES ('20261003100707_AddIndexRecords', '10.0.4');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003172507_AddLabCodes') THEN
    ALTER TABLE glazion."Users" ADD "ParticipantCode" character varying(8);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003172507_AddLabCodes') THEN
    ALTER TABLE glazion."Uploads" ADD "RecipeId" uuid;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003172507_AddLabCodes') THEN
    ALTER TABLE glazion."Recipes" ADD "AdditionsJson" jsonb NOT NULL DEFAULT '[]';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003172507_AddLabCodes') THEN
    ALTER TABLE glazion."Recipes" ADD "BaseGlazeId" uuid;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003172507_AddLabCodes') THEN
    ALTER TABLE glazion."Recipes" ADD "Code" character varying(32);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003172507_AddLabCodes') THEN
    ALTER TABLE glazion."Recipes" ADD "OutcomeNote" character varying(500);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003172507_AddLabCodes') THEN
    ALTER TABLE glazion."Recipes" ADD "OwnerUserId" uuid;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003172507_AddLabCodes') THEN
    ALTER TABLE glazion."Recipes" ADD "RecipeNumber" integer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003172507_AddLabCodes') THEN
    CREATE TABLE glazion."BaseGlazes" (
        "Id" uuid NOT NULL,
        "OwnerUserId" uuid NOT NULL,
        "ParticipantCode" character varying(8) NOT NULL,
        "BaseNumber" integer NOT NULL,
        "Code" character varying(32) NOT NULL,
        "Name" character varying(180) NOT NULL,
        "Description" text NOT NULL,
        "FormulationJson" jsonb NOT NULL,
        "DerivedFromBaseId" uuid,
        "ChangeNote" character varying(500),
        "CreatedBy" uuid NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_BaseGlazes" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_BaseGlazes_BaseGlazes_DerivedFromBaseId" FOREIGN KEY ("DerivedFromBaseId") REFERENCES glazion."BaseGlazes" ("Id") ON DELETE RESTRICT,
        CONSTRAINT "FK_BaseGlazes_Users_OwnerUserId" FOREIGN KEY ("OwnerUserId") REFERENCES glazion."Users" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003172507_AddLabCodes') THEN
    CREATE UNIQUE INDEX "IX_Users_ParticipantCode" ON glazion."Users" ("ParticipantCode");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003172507_AddLabCodes') THEN
    CREATE INDEX "IX_Uploads_RecipeId" ON glazion."Uploads" ("RecipeId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003172507_AddLabCodes') THEN
    CREATE UNIQUE INDEX "IX_Recipes_BaseGlazeId_RecipeNumber" ON glazion."Recipes" ("BaseGlazeId", "RecipeNumber");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003172507_AddLabCodes') THEN
    CREATE UNIQUE INDEX "IX_Recipes_Code" ON glazion."Recipes" ("Code");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003172507_AddLabCodes') THEN
    CREATE INDEX "IX_Recipes_OwnerUserId" ON glazion."Recipes" ("OwnerUserId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003172507_AddLabCodes') THEN
    ALTER TABLE glazion."Recipes" ADD CONSTRAINT "CK_Recipes_CodedTriple" CHECK (("BaseGlazeId" IS NULL AND "RecipeNumber" IS NULL AND "Code" IS NULL) OR ("BaseGlazeId" IS NOT NULL AND "RecipeNumber" BETWEEN 1 AND 999 AND "Code" IS NOT NULL));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003172507_AddLabCodes') THEN
    CREATE UNIQUE INDEX "IX_BaseGlazes_Code" ON glazion."BaseGlazes" ("Code");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003172507_AddLabCodes') THEN
    CREATE INDEX "IX_BaseGlazes_DerivedFromBaseId" ON glazion."BaseGlazes" ("DerivedFromBaseId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003172507_AddLabCodes') THEN
    CREATE UNIQUE INDEX "IX_BaseGlazes_OwnerUserId_BaseNumber" ON glazion."BaseGlazes" ("OwnerUserId", "BaseNumber");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003172507_AddLabCodes') THEN
    ALTER TABLE glazion."Recipes" ADD CONSTRAINT "FK_Recipes_BaseGlazes_BaseGlazeId" FOREIGN KEY ("BaseGlazeId") REFERENCES glazion."BaseGlazes" ("Id") ON DELETE RESTRICT;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003172507_AddLabCodes') THEN
    ALTER TABLE glazion."Uploads" ADD CONSTRAINT "FK_Uploads_Recipes_RecipeId" FOREIGN KEY ("RecipeId") REFERENCES glazion."Recipes" ("Id") ON DELETE RESTRICT;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003172507_AddLabCodes') THEN
    INSERT INTO "__EFMigrationsHistory_Glazion" ("MigrationId", "ProductVersion")
    VALUES ('20261003172507_AddLabCodes', '10.0.4');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003175040_AddSearchRunsAndFeedback') THEN
    CREATE TABLE glazion."SearchRuns" (
        "Id" uuid NOT NULL,
        "RequesterUserId" uuid NOT NULL,
        "QueryType" character varying(32) NOT NULL,
        "InputHash" character varying(64) NOT NULL,
        "IdempotencyKey" character varying(128),
        "QuerySnapshotJson" jsonb NOT NULL,
        "FiltersJson" jsonb NOT NULL,
        "CandidateCount" integer NOT NULL,
        "ResultCount" integer NOT NULL,
        "RankerVersion" character varying(64) NOT NULL,
        "LatencyMs" integer,
        "ResultsJson" jsonb NOT NULL,
        "WarningsJson" jsonb NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_SearchRuns" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_SearchRuns_QueryType" CHECK ("QueryType" IN ('umf', 'recipe')),
        CONSTRAINT "FK_SearchRuns_Users_RequesterUserId" FOREIGN KEY ("RequesterUserId") REFERENCES glazion."Users" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003175040_AddSearchRunsAndFeedback') THEN
    CREATE TABLE glazion."SearchFeedback" (
        "Id" uuid NOT NULL,
        "SearchRunId" uuid NOT NULL,
        "ImageId" uuid NOT NULL,
        "RequesterUserId" uuid NOT NULL,
        "Feedback" character varying(32) NOT NULL,
        "Note" character varying(1000),
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_SearchFeedback" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_SearchFeedback_Value" CHECK ("Feedback" IN ('relevant', 'not_relevant')),
        CONSTRAINT "FK_SearchFeedback_ImageAssets_ImageId" FOREIGN KEY ("ImageId") REFERENCES glazion."ImageAssets" ("Id") ON DELETE RESTRICT,
        CONSTRAINT "FK_SearchFeedback_SearchRuns_SearchRunId" FOREIGN KEY ("SearchRunId") REFERENCES glazion."SearchRuns" ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_SearchFeedback_Users_RequesterUserId" FOREIGN KEY ("RequesterUserId") REFERENCES glazion."Users" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003175040_AddSearchRunsAndFeedback') THEN
    CREATE INDEX "IX_SearchFeedback_ImageId_Feedback" ON glazion."SearchFeedback" ("ImageId", "Feedback");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003175040_AddSearchRunsAndFeedback') THEN
    CREATE INDEX "IX_SearchFeedback_RequesterUserId" ON glazion."SearchFeedback" ("RequesterUserId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003175040_AddSearchRunsAndFeedback') THEN
    CREATE UNIQUE INDEX "IX_SearchFeedback_SearchRunId_ImageId_RequesterUserId" ON glazion."SearchFeedback" ("SearchRunId", "ImageId", "RequesterUserId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003175040_AddSearchRunsAndFeedback') THEN
    CREATE INDEX "IX_SearchRuns_InputHash" ON glazion."SearchRuns" ("InputHash");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003175040_AddSearchRunsAndFeedback') THEN
    CREATE INDEX "IX_SearchRuns_RequesterUserId_CreatedAt" ON glazion."SearchRuns" ("RequesterUserId", "CreatedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003175040_AddSearchRunsAndFeedback') THEN
    CREATE UNIQUE INDEX "IX_SearchRuns_RequesterUserId_IdempotencyKey" ON glazion."SearchRuns" ("RequesterUserId", "IdempotencyKey") WHERE "IdempotencyKey" IS NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261003175040_AddSearchRunsAndFeedback') THEN
    INSERT INTO "__EFMigrationsHistory_Glazion" ("MigrationId", "ProductVersion")
    VALUES ('20261003175040_AddSearchRunsAndFeedback', '10.0.4');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261004092221_AddCalculationInputsAndRawRecipeSearch') THEN
    ALTER TABLE glazion."SearchRuns" DROP CONSTRAINT "CK_SearchRuns_QueryType";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261004092221_AddCalculationInputsAndRawRecipeSearch') THEN
    ALTER TABLE glazion."RecipeCalculationResults" ADD "InputJson" jsonb NOT NULL DEFAULT '{}';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261004092221_AddCalculationInputsAndRawRecipeSearch') THEN
    ALTER TABLE glazion."SearchRuns" ADD CONSTRAINT "CK_SearchRuns_QueryType" CHECK ("QueryType" IN ('umf', 'recipe', 'raw_recipe'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261004092221_AddCalculationInputsAndRawRecipeSearch') THEN
    INSERT INTO "__EFMigrationsHistory_Glazion" ("MigrationId", "ProductVersion")
    VALUES ('20261004092221_AddCalculationInputsAndRawRecipeSearch', '10.0.4');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261004100204_CoreV2Contract') THEN
    DROP INDEX glazion."IX_CaptureCodes_AssignedUserId";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261004100204_CoreV2Contract') THEN
    ALTER TABLE glazion."CaptureCodes" RENAME COLUMN "Code" TO "CodeHash";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261004100204_CoreV2Contract') THEN
    ALTER INDEX glazion."IX_CaptureCodes_Code" RENAME TO "IX_CaptureCodes_CodeHash";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261004100204_CoreV2Contract') THEN
    ALTER TABLE glazion."Users" ADD "Email" character varying(320);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261004100204_CoreV2Contract') THEN
    ALTER TABLE glazion."Users" ADD "Status" character varying(16) NOT NULL DEFAULT 'Active';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261004100204_CoreV2Contract') THEN
    UPDATE glazion."Users" SET "Status" = CASE WHEN "IsActive" THEN 'Active' ELSE 'Disabled' END;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261004100204_CoreV2Contract') THEN
    ALTER TABLE glazion."Users" DROP COLUMN "IsActive";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261004100204_CoreV2Contract') THEN
    ALTER TABLE glazion."Uploads" ADD "ReviewNote" character varying(2000);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261004100204_CoreV2Contract') THEN
    ALTER TABLE glazion."Uploads" ADD "ReviewedAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261004100204_CoreV2Contract') THEN
    ALTER TABLE glazion."Uploads" ADD "ReviewedBy" uuid;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261004100204_CoreV2Contract') THEN
    UPDATE glazion."Uploads" SET "ReviewNote" = "FailureReason", "FailureReason" = NULL WHERE "Status" = 'Rejected';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261004100204_CoreV2Contract') THEN
    UPDATE glazion."Uploads" u SET "Status" = 'Indexed'
    WHERE u."Status" = 'Approved' AND EXISTS (
        SELECT 1 FROM glazion."ImageAssets" a JOIN glazion."IndexRecords" r ON r."EntityType" = 'image' AND r."EntityId" = a."Id"
        WHERE a."UploadId" = u."Id" AND r."IndexedAt" IS NOT NULL AND r."SupersededAt" IS NULL);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261004100204_CoreV2Contract') THEN
    ALTER TABLE glazion."Sessions" ALTER COLUMN "TokenHash" TYPE character varying(64);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261004100204_CoreV2Contract') THEN
    ALTER TABLE glazion."Sessions" ADD "RefreshExpiresAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261004100204_CoreV2Contract') THEN
    ALTER TABLE glazion."Sessions" ADD "RefreshTokenHash" character varying(64);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261004100204_CoreV2Contract') THEN
    ALTER TABLE glazion."Sessions" ADD "ReplacedBySessionId" uuid;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261004100204_CoreV2Contract') THEN
    ALTER TABLE glazion."CaptureCodes" ADD "CreatedBy" uuid;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261004100204_CoreV2Contract') THEN
    ALTER TABLE glazion."CaptureCodes" ADD "LabelPrefix" character varying(32);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261004100204_CoreV2Contract') THEN
    ALTER TABLE glazion."CaptureCodes" ADD "RevokedAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261004100204_CoreV2Contract') THEN
    ALTER TABLE glazion."CaptureCodes" ADD "MaskedSuffix" character varying(8) NOT NULL DEFAULT '';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261004100204_CoreV2Contract') THEN
    UPDATE glazion."CaptureCodes"
    SET "MaskedSuffix" = right(upper(trim("CodeHash")), 4),
        "CodeHash" = encode(sha256(convert_to(upper(trim("CodeHash")), 'UTF8')), 'hex'),
        "RevokedAt" = CASE WHEN "IsActive" THEN NULL ELSE now() END;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261004100204_CoreV2Contract') THEN
    ALTER TABLE glazion."CaptureCodes" ADD "RevokedBy" uuid;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261004100204_CoreV2Contract') THEN
    CREATE UNIQUE INDEX "IX_Users_Email" ON glazion."Users" ("Email") WHERE "Email" IS NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261004100204_CoreV2Contract') THEN
    CREATE INDEX "IX_Users_Status_CreatedAt" ON glazion."Users" ("Status", "CreatedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261004100204_CoreV2Contract') THEN
    CREATE INDEX "IX_Uploads_Status_CreatedAt" ON glazion."Uploads" ("Status", "CreatedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261004100204_CoreV2Contract') THEN
    CREATE UNIQUE INDEX "IX_Sessions_RefreshTokenHash" ON glazion."Sessions" ("RefreshTokenHash") WHERE "RefreshTokenHash" IS NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261004100204_CoreV2Contract') THEN
    CREATE INDEX "IX_CaptureCodes_AssignedUserId_IsActive_CreatedAt" ON glazion."CaptureCodes" ("AssignedUserId", "IsActive", "CreatedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261004100204_CoreV2Contract') THEN
    INSERT INTO "__EFMigrationsHistory_Glazion" ("MigrationId", "ProductVersion")
    VALUES ('20261004100204_CoreV2Contract', '10.0.4');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261004141134_AddImageDerivativesAndQualityMetrics') THEN
    ALTER TABLE glazion."ImageAssets" ADD "DerivativesCreatedAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261004141134_AddImageDerivativesAndQualityMetrics') THEN
    ALTER TABLE glazion."ImageAssets" ADD "QualityMetricsJson" jsonb;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory_Glazion" WHERE "MigrationId" = '20261004141134_AddImageDerivativesAndQualityMetrics') THEN
    INSERT INTO "__EFMigrationsHistory_Glazion" ("MigrationId", "ProductVersion")
    VALUES ('20261004141134_AddImageDerivativesAndQualityMetrics', '10.0.4');
    END IF;
END $EF$;
COMMIT;

