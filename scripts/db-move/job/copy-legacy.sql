-- Copies the layered API's data (restored into schema "legacy") into main's schema "glazion".
-- Run after main's migrations have been applied to the same database. See docs/deploy/railway-db-move.md.
-- Single transaction: any constraint violation rolls the whole copy back.
--
-- Not copied, by design:
--   legacy."RefreshTokens"        main uses "Sessions"; everyone signs in again once
--   legacy."AuditEvents"          main has no audit table; stays readable in schema legacy
--   legacy."InstructionVersions", "TileVariants"   main rejects these on capture codes
--   CaptureCodes."Code"           plaintext code; main keeps only the hash and suffix

\set ON_ERROR_STOP on
BEGIN;

INSERT INTO glazion."Users"
    ("Id", "Username", "PasswordHash", "DisplayName", "Role", "Status", "Email", "CreatedAt", "UpdatedAt")
SELECT "Id", "Username", "PasswordHash", "DisplayName", "Role", "AccountStatus", "Email", "CreatedAt", "UpdatedAt"
FROM legacy."Users";

INSERT INTO glazion."Recipes"
    ("Id", "Name", "Description", "RecipeJson", "IsActive", "CreatedAt", "UpdatedAt")
SELECT "Id", "Name", "Description", "RecipeJson", "IsActive", "CreatedAt", "UpdatedAt"
FROM legacy."Recipes";

-- Same hash main computes: lowercase hex SHA-256 of the trimmed, upper-cased code
INSERT INTO glazion."CaptureCodes"
    ("Id", "CodeHash", "MaskedSuffix", "AssignedUserId", "LabelPrefix", "IsActive", "CreatedAt", "ExpiresAt", "RevokedAt", "RevokedBy")
SELECT "Id", encode(sha256(convert_to(upper(btrim("Code")), 'UTF8')), 'hex'), "MaskedSuffix", "AssignedUserId",
       "LabelPrefix", "IsActive", "CreatedAt", "ExpiresAt", "RevokedAt", "RevokedByUserId"
FROM legacy."CaptureCodes";

INSERT INTO glazion."CodeRecipes" ("CaptureCodeId", "RecipeId", "AssignedAt")
SELECT "CaptureCodeId", "RecipeId", "AssignedAt"
FROM legacy."CodeRecipes";

-- Legacy uploads carry no recipe; RecipeId stays NULL
INSERT INTO glazion."Uploads"
    ("Id", "OwnerUserId", "CaptureCodeId", "ObjectKey", "OriginalFileName", "ContentType", "DeclaredSizeBytes",
     "DeclaredSha256", "ActualSizeBytes", "ETag", "Status", "FailureReason", "ReviewNote", "ReviewedAt", "ReviewedBy",
     "CreatedAt", "UploadedAt", "CompletedAt", "ConcurrencyStamp")
SELECT "Id", "OwnerUserId", "CaptureCodeId", "ObjectKey", "OriginalFileName", "ContentType", "DeclaredSizeBytes",
       "DeclaredSha256", "ActualSizeBytes", "ETag", "Status", "FailureReason", left("ReviewNote", 2000), "ReviewedAt", "ReviewedByUserId",
       "CreatedAt", "UploadedAt", "CompletedAt", "ConcurrencyStamp"
FROM legacy."Uploads";

-- Row counts must match; a mismatch aborts before COMMIT
DO $$
DECLARE t text; legacy_count bigint; main_count bigint;
BEGIN
    FOREACH t IN ARRAY ARRAY['Users', 'Recipes', 'CaptureCodes', 'CodeRecipes', 'Uploads'] LOOP
        EXECUTE format('SELECT count(*) FROM legacy.%I', t) INTO legacy_count;
        EXECUTE format('SELECT count(*) FROM glazion.%I', t) INTO main_count;
        IF legacy_count <> main_count THEN
            RAISE EXCEPTION '% copied % of % rows', t, main_count, legacy_count;
        END IF;
        RAISE NOTICE '% rows copied: %', t, main_count;
    END LOOP;
END $$;

COMMIT;

SELECT 'Users' AS "table", (SELECT count(*) FROM legacy."Users") AS legacy, (SELECT count(*) FROM glazion."Users") AS main
UNION ALL SELECT 'Recipes', (SELECT count(*) FROM legacy."Recipes"), (SELECT count(*) FROM glazion."Recipes")
UNION ALL SELECT 'CaptureCodes', (SELECT count(*) FROM legacy."CaptureCodes"), (SELECT count(*) FROM glazion."CaptureCodes")
UNION ALL SELECT 'CodeRecipes', (SELECT count(*) FROM legacy."CodeRecipes"), (SELECT count(*) FROM glazion."CodeRecipes")
UNION ALL SELECT 'Uploads', (SELECT count(*) FROM legacy."Uploads"), (SELECT count(*) FROM glazion."Uploads");
