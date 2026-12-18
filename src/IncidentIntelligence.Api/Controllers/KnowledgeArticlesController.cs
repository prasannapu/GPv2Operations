using IncidentIntelligence.Application.Abstractions;
using IncidentIntelligence.Application.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace IncidentIntelligence.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/knowledge/articles")]
public sealed class KnowledgeArticlesController(
    IKnowledgeArticleService articles,
    IOperationsIntelligenceService operations) : ControllerBase
{
    [HttpGet("{number}")]
    [ProducesResponseType<KnowledgeArticleDetailsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<KnowledgeArticleDetailsDto>> Get(
        string number,
        [FromQuery] string? version,
        CancellationToken cancellationToken)
    {
        var result = await articles.GetByReferenceAsync(number, version, cancellationToken);
        return result is null
            ? NotFound(ArticleNotFound(number, version))
            : Ok(result.Article);
    }

    [HttpPost("{number}/investigation")]
    [ProducesResponseType<OperationsTriageDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OperationsTriageDto>> StartInvestigation(
        string number,
        [FromQuery] string? version,
        CancellationToken cancellationToken)
    {
        var result = await articles.GetByReferenceAsync(number, version, cancellationToken);
        if (result is null)
            return NotFound(ArticleNotFound(number, version));

        if (result.PlaybookKey is null)
            return Conflict(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Guided investigation unavailable",
                Detail = result.Article.GuidedInvestigationUnavailableReason
            });

        return Ok(await operations.TriageWithPlaybookAsync(
            $"{result.Article.Number} {result.Article.Title}",
            result.PlaybookKey,
            cancellationToken));
    }

    private static ProblemDetails ArticleNotFound(string number, string? version)
        => new()
        {
            Status = StatusCodes.Status404NotFound,
            Title = "Knowledge article unavailable",
            Detail = string.IsNullOrWhiteSpace(version)
                ? $"No knowledge article '{number}' is available from the configured KB source."
                : $"Knowledge article '{number}' version '{version}' is not available from the configured KB source."
        };
}
