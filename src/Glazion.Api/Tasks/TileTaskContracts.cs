using Glazion.Api.Domain;
using Glazion.Api.Retrieval;

namespace Glazion.Api.Tasks;

// Shapes match @glazion/types (TileTask, TileTaskEvent, AssignTileTasks*, ReassignTileTasks*). docs/tile-tasks.md.

/// <summary>
/// stage: Assigned (to make), Done (made, not yet submitted; also after a submission was returned: returnNote says why),
/// Submitted (sent for approval with its set), AwaitingCapture (approved: photograph it once fired; also after a photo was
/// rejected: retakeReason says why), InReview (photo sent, waiting for an admin), Approved (photo in the library),
/// Cancelled. overdue: dueOn has passed and the tile is still to make or not yet submitted. photo*: the latest photo sent
/// for the current assignment. version: send it back to reject stale changes. recipe: on the participant's own tasks only,
/// the recipe as they mix it.
/// </summary>
public sealed record TileTaskDto(
    Guid Id, Guid RecipeId, string? RecipeCode, string RecipeName, string? BaseCode, string ClayBody,
    Guid AssignedUserId, string AssignedUsername, string? AssignedDisplayName, string? ParticipantCode,
    TileTaskStage Stage, bool Overdue, DateOnly? DueOn, string? Note,
    DateTimeOffset AssignedAt, DateTimeOffset? DoneAt, DateTimeOffset? CancelledAt, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt,
    Guid? PhotoUploadId, UploadStatus? PhotoStatus, string? RetakeReason, Guid Version,
    IReadOnlyList<TileTaskEventDto>? History = null,
    DateTimeOffset? SubmittedAt = null, Guid? SubmissionId = null, DateTimeOffset? SubmissionApprovedAt = null, string? ReturnNote = null,
    TaskRecipeDto? Recipe = null);

/// <summary>
/// A task's recipe as the participant mixes it: the base's rows, what this variation adds (the colorants, usually), and
/// the whole. Each row has its kind (colorant for a metallic oxide, stain, clay, …) so colorants can stand out.
/// </summary>
public sealed record TaskRecipeDto(string? Description, string? BaseCode, string? BaseName, IReadOnlyList<MatchCheckMaterial> Base,
    IReadOnlyList<MatchCheckMaterial> Additions, IReadOnlyList<MatchCheckMaterial> Materials);

public sealed record TileTaskEventDto(TileTaskEventKind Kind, DateTimeOffset At, Guid ActorUserId, string? ActorUsername,
    Guid? FromUserId, string? FromUsername, Guid? ToUserId, string? ToUsername, string? Note);

/// <summary>Counts for the admin's stage tabs. overdue overlaps assigned and done.</summary>
public sealed record TileTaskSummaryDto(int Assigned, int Done, int InReview, int Approved, int Cancelled, int Overdue, int Submitted = 0, int AwaitingCapture = 0);

/// <summary>taskIds: the made tiles to send (each must be Done); left out, every made tile not yet submitted.</summary>
public sealed record SubmitTileTasksRequest(IReadOnlyCollection<Guid>? TaskIds);

/// <summary>submissionId: the set the tiles were sent in. skipped: tasks not sent, with why (not_found, not_done, submitted, awaiting_capture, in_review, approved).</summary>
public sealed record SubmitTileTasksResponse(Guid SubmissionId, IReadOnlyList<TileTaskDto> Submitted, IReadOnlyList<SkippedTaskDto> Skipped);

public sealed record ApproveTileTasksRequest(IReadOnlyCollection<Guid>? TaskIds);

/// <summary>reason is required: the participant sees it beside each returned tile.</summary>
public sealed record ReturnTileTasksRequest(IReadOnlyCollection<Guid>? TaskIds, string? Reason);

/// <summary>updated: the tasks changed. skipped: those that were not, with why (a stage: not_done, done, submitted, awaiting_capture, in_review, approved, cancelled; or not_found).</summary>
public sealed record TileTaskBatchResponse(IReadOnlyList<TileTaskDto> Updated, IReadOnlyList<SkippedTaskDto> Skipped);

/// <summary>One task per recipe and clay body. clayBodies: porcelain, stoneware, red_body (all three when omitted).</summary>
public sealed record AssignTileTasksRequest(IReadOnlyCollection<Guid>? RecipeIds, IReadOnlyCollection<string>? ClayBodies, Guid AssignedUserId, DateOnly? DueOn, string? Note);

/// <summary>
/// skipped: tiles that already have a live task (with whoever has it). participantCanUpload is false when the participant
/// has no active capture code yet, so they cannot send photos until an admin issues one.
/// </summary>
public sealed record AssignTileTasksResponse(IReadOnlyList<TileTaskDto> Created, IReadOnlyList<SkippedTileDto> Skipped, bool ParticipantCanUpload);

public sealed record SkippedTileDto(Guid RecipeId, string? RecipeCode, string RecipeName, string ClayBody, Guid ExistingTaskId, Guid AssignedUserId, string AssignedUsername);

/// <summary>dueOn replaces the due date when sent. reason goes into the task's history ("did not come in").</summary>
public sealed record ReassignTileTaskRequest(Guid AssignedUserId, DateOnly? DueOn, string? Reason, Guid? Version);

public sealed record ReassignTileTasksRequest(IReadOnlyCollection<Guid>? TaskIds, Guid AssignedUserId, DateOnly? DueOn, string? Reason);

/// <summary>skipped: tasks that were not moved, with why (not_found, cancelled, in_review, approved, same_participant).</summary>
public sealed record ReassignTileTasksResponse(IReadOnlyList<TileTaskDto> Reassigned, IReadOnlyList<SkippedTaskDto> Skipped, bool ParticipantCanUpload);

public sealed record SkippedTaskDto(Guid TaskId, string Reason);

/// <summary>clearDueOn removes the due date; a blank note removes the note.</summary>
public sealed record UpdateTileTaskRequest(DateOnly? DueOn, bool? ClearDueOn, string? Note, Guid? Version);

public sealed record CancelTileTaskRequest(string? Reason, Guid? Version);
