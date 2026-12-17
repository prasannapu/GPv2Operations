using System.Text.Json;
using IncidentIntelligence.Api.Services;
using IncidentIntelligence.Application.Abstractions;
using IncidentIntelligence.Application.Models;
using Microsoft.AspNetCore.Mvc;

namespace IncidentIntelligence.Api.Controllers;

[ApiController]
[Route("api/copilot")]
public sealed class CopilotController(
    ICopilotChatService copilot,
    ILogger<CopilotController> logger) : ControllerBase
{
    private static readonly JsonSerializerOptions StreamJsonOptions = new(JsonSerializerDefaults.Web);

    [HttpPost("ask")]
    [ProducesResponseType(typeof(CopilotChatResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<CopilotChatResponse>> Ask(
        [FromBody] CopilotChatRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await copilot.AskAsync(request, cancellationToken));
        }
        catch (CopilotProviderUnavailableException exception)
        {
            logger.LogWarning(exception, "Copilot could not reach its configured model provider.");
            return Problem(
                statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "Copilot model unavailable",
                detail: "The configured Copilot model provider is unavailable. Check its configuration, availability, and credentials.");
        }
    }

    [HttpPost("stream")]
    [Produces("application/x-ndjson")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Stream(
        [FromBody] CopilotChatRequest request,
        CancellationToken cancellationToken)
    {
        Response.ContentType = "application/x-ndjson";
        Response.Headers.CacheControl = "no-cache";

        try
        {
            await foreach (var item in copilot.StreamAsync(request, cancellationToken))
                await WriteStreamEventAsync(item, cancellationToken);

            return new EmptyResult();
        }
        catch (CopilotProviderUnavailableException exception)
        {
            logger.LogWarning(exception, "Copilot could not reach its configured model provider.");
            if (!Response.HasStarted)
            {
                return Problem(
                    statusCode: StatusCodes.Status503ServiceUnavailable,
                    title: "Copilot model unavailable",
                    detail: "The configured Copilot model provider is unavailable. Check its configuration, availability, and credentials.");
            }

            await WriteStreamEventAsync(
                new CopilotChatStreamEvent("error", Error: "The configured Copilot model provider stopped responding. Please try again."),
                cancellationToken);
            return new EmptyResult();
        }
        catch (Exception exception) when (
            exception is JsonException or IOException or HttpRequestException
            || exception is TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(exception, "Copilot's configured model provider stream ended unexpectedly.");
            if (!Response.HasStarted)
            {
                return Problem(
                    statusCode: StatusCodes.Status502BadGateway,
                    title: "Copilot response interrupted",
                    detail: "The configured Copilot model provider returned an invalid or incomplete response. Please try again.");
            }

            await WriteStreamEventAsync(
                new CopilotChatStreamEvent("error", Error: "The response was interrupted. Please try again."),
                cancellationToken);
            return new EmptyResult();
        }
    }

    private async Task WriteStreamEventAsync(CopilotChatStreamEvent item, CancellationToken cancellationToken)
    {
        await Response.WriteAsync(
            JsonSerializer.Serialize(item, StreamJsonOptions) + Environment.NewLine,
            cancellationToken);
        await Response.Body.FlushAsync(cancellationToken);
    }
}
