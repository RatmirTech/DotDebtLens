using Microsoft.AspNetCore.Mvc;

namespace DeadCode.Controllers;

[ApiController]
[Route("api/dto")]
public sealed class DtoController : ControllerBase
{
    [HttpGet]
    public string Get() => LiveEntry.Describe();

    // SampleDto is never `new`'d anywhere - only bound by the framework's model binder at runtime,
    // invisible to static analysis. Without the serialization keep-heuristic it would look dead.
    [HttpPost]
    public IActionResult Post(SampleDto dto) => Ok(dto.Description);
}

// Keep case: only ever appears as an HTTP endpoint parameter type -> keptBy:serialization, not high confidence.
public sealed class SampleDto
{
    public string Description { get; set; } = string.Empty;
}
