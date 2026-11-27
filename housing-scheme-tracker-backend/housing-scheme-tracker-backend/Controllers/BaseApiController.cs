using Microsoft.AspNetCore.Mvc;

namespace housing_scheme_tracker_backend.Controllers;

/// <summary>
/// Base class for every API controller. Routes start with <c>/api/v1</c> (FSD §10.1).
/// </summary>
[ApiController]
[Produces("application/json")]
public abstract class BaseApiController : ControllerBase
{
    public const String RoutePrefix = "api/v1";
}
