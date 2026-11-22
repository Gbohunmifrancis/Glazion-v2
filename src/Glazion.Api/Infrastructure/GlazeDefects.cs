namespace Glazion.Api.Infrastructure;

/// <summary>
/// The glaze defect a tile shows, chosen when it is photographed (meeting 2026-11-22: "so the person knows this recipe
/// runs"). "none" is a tile without one; null is a photo taken before defects were recorded.
/// </summary>
public static class GlazeDefects
{
    public const string None = "none";

    /// <summary>In the order Capture lists them.</summary>
    public static readonly IReadOnlyList<string> All = [None, "running", "crazing", "crawling", "pinholing", "shivering", "blistering"];

    /// <summary>Lower case; "No defect" and "no_defect" mean none. Blank is not recorded (true, null). False for anything else.</summary>
    public static bool TryNormalize(string? value, out string? defect)
    {
        defect = null;
        if (string.IsNullOrWhiteSpace(value)) return true;
        var key = value.Trim().ToLowerInvariant().Replace('_', ' ');
        if (key is "no defect" or "no defects" or "none") { defect = None; return true; }
        if (!All.Contains(key)) return false;
        defect = key;
        return true;
    }

    public static string Choices => string.Join(", ", All);
}
