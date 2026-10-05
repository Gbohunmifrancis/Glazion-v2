namespace Glazion.Domain.Errors;

public sealed record DomainError(string Code, string Message);

public static class DomainErrors
{
    public static class User
    {
        public static readonly DomainError NotFound = new("user.not_found", "User not found.");
        public static readonly DomainError UsernameConflict = new("user.username_conflict", "Username is already taken.");
        public static readonly DomainError InvalidCredentials = new("user.invalid_credentials", "Invalid username or password.");
        public static readonly DomainError NotActive = new("user.not_active", "User account is not active.");
    }

    public static class CaptureCode
    {
        public static readonly DomainError NotFound = new("capture_code.not_found", "Capture code not found.");
        public static readonly DomainError AlreadyRevoked = new("capture_code.already_revoked", "Capture code is already revoked.");
        public static readonly DomainError NoActiveCode = new("capture_code.no_active", "No active capture code is assigned to this user.");
        public static readonly DomainError RecipeNotAssigned = new("capture_code.recipe_not_found", "Recipe is not assigned to this capture code.");
    }

    public static class Upload
    {
        public static readonly DomainError NotFound = new("upload.not_found", "Upload not found.");
        public static readonly DomainError InvalidStateTransition = new("upload.invalid_state", "Upload cannot transition to the requested state from its current state.");
        public static readonly DomainError ObjectNotFound = new("upload.r2_object_missing", "The uploaded object was not found in storage.");
        public static readonly DomainError SizeMismatch = new("upload.size_mismatch", "Uploaded object size does not match the declared size.");
        public static readonly DomainError ContentTypeMismatch = new("upload.content_type_mismatch", "Uploaded object content type does not match the declared content type.");
        public static readonly DomainError ChecksumMismatch = new("upload.checksum_mismatch", "Checksum does not match the declared checksum.");
    }

    public static class Recipe
    {
        public static readonly DomainError NotFound = new("recipe.not_found", "Recipe not found.");
        public static readonly DomainError Inactive = new("recipe.inactive", "One or more recipes are not active.");
        public static readonly DomainError NotOnCaptureCode = new("recipe.not_on_capture_code", "Recipe is not active or not assigned to this capture code.");
    }
}
