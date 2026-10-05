using FluentAssertions;
using Glazion.Domain.Entities;
using Glazion.Domain.Enums;
using Xunit;

namespace Glazion.Application.Tests.Domain;

public sealed class UploadTests
{
    private static Upload CreateUpload() => Upload.Create(
        Guid.NewGuid(), Guid.NewGuid(),
        "prod/originals/test/source.jpg",
        "source.jpg", "image/jpeg",
        1024, null, $"{Guid.NewGuid():N}:{Guid.NewGuid():N}");

    [Fact]
    public void Create_StatusIsAwaitingUpload()
    {
        var upload = CreateUpload();
        upload.Status.Should().Be(UploadStatus.AwaitingUpload);
    }

    [Fact]
    public void Create_KeepsRecipeId()
    {
        var recipeId = Guid.NewGuid();
        var upload = Upload.Create(
            Guid.NewGuid(), Guid.NewGuid(),
            "prod/originals/test/source.jpg",
            "source.jpg", "image/jpeg",
            1024, null, $"{Guid.NewGuid():N}:{Guid.NewGuid():N}", recipeId);
        upload.RecipeId.Should().Be(recipeId);
        CreateUpload().RecipeId.Should().BeNull();
    }

    [Fact]
    public void MarkUploaded_SetsStatusAndSize()
    {
        var upload = CreateUpload();
        upload.MarkUploaded(1024, "\"etag123\"");
        upload.Status.Should().Be(UploadStatus.Uploaded);
        upload.ActualSizeBytes.Should().Be(1024);
        upload.ETag.Should().Be("\"etag123\"");
        upload.UploadedAt.Should().NotBeNull();
    }

    [Fact]
    public void Approve_SetsStatusAndReviewerInfo()
    {
        var upload = CreateUpload();
        upload.MarkUploaded(1024, null);
        var reviewerId = Guid.NewGuid();
        upload.Approve(reviewerId, "Looks good");
        upload.Status.Should().Be(UploadStatus.Approved);
        upload.ReviewedByUserId.Should().Be(reviewerId);
        upload.ReviewNote.Should().Be("Looks good");
    }

    [Fact]
    public void Cancel_SetsStatusCancelled()
    {
        var upload = CreateUpload();
        upload.Cancel();
        upload.Status.Should().Be(UploadStatus.Cancelled);
    }
}
