using IncidentIntelligence.Application.Abstractions;
using IncidentIntelligence.Application.Models;
using Microsoft.AspNetCore.Mvc;

namespace IncidentIntelligence.Api.Controllers;

/// <summary>Dataset provenance plus upload/import of a new ServiceNow export.</summary>
[ApiController]
[Route("api/data")]
public class DataController : ControllerBase
{
    private readonly IDatasetService _dataset;

    public DataController(IDatasetService dataset) => _dataset = dataset;

    [HttpGet("status")]
    public async Task<ActionResult<DatasetStatusDto>> GetStatus(CancellationToken ct)
        => Ok(await _dataset.GetStatusAsync(ct));

    [HttpPost("import")]
    [RequestSizeLimit(128 * 1024 * 1024)]
    public async Task<ActionResult<DatasetStatusDto>> Import(IFormFile? file, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            return BadRequest(new { error = "Upload a non-empty CSV or XLSX file." });

        try
        {
            await using var stream = file.OpenReadStream();
            var status = await _dataset.ImportAsync(stream, file.FileName, ct);
            return Ok(status);
        }
        catch (NotSupportedException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (InvalidDataException ex)
        {
            return BadRequest(new { error = $"Could not read the file: {ex.Message}" });
        }
    }
}
