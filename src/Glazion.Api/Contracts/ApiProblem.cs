using Microsoft.AspNetCore.Mvc;

namespace Glazion.Api.Contracts;

/// <summary>A request the API refuses with a typed problem (RFC 7807) rather than a partial or fabricated result.</summary>
public sealed class ApiProblemException(int status, string code, string title, string detail, IDictionary<string, object?>? extensions = null) : Exception(detail)
{
    public int Status { get; } = status;
    public string Code { get; } = code;
    public string Title { get; } = title;
    public IDictionary<string, object?> Extensions { get; } = extensions ?? new Dictionary<string, object?>();
}

/// <summary>Phase-two (/api/v2) error shape: RFC 7807 problem details with a stable machine-readable "code" (PRD §10, §13).</summary>
public static class ApiProblems
{
    public static ObjectResult ToResult(HttpContext http, ApiProblemException ex)
    {
        var problem = new ProblemDetails
        {
            Type = $"https://api.glazion.app/problems/{ex.Code.Replace('_', '-')}",
            Title = ex.Title,
            Status = ex.Status,
            Detail = ex.Message,
            Instance = http.Request.Path
        };
        problem.Extensions["code"] = ex.Code;
        problem.Extensions["traceId"] = http.TraceIdentifier;
        foreach (var (key, value) in ex.Extensions) problem.Extensions[key] = value;
        return new ObjectResult(problem) { StatusCode = ex.Status, ContentTypes = { "application/problem+json" } };
    }
}
