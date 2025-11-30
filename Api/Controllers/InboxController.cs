using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;
// Consider adding [ApiVersion("1.0")]
// Consider changing to [Route("api/v{version:apiVersion}/[controller]")]
[Route("api/[controller]")]
[ApiController]
public class InboxController : ControllerBase
{
    [HttpPost("[action]")]
    public IActionResult Receive(object payload) // make this async
    {
        return Ok("This is a placeholder to represent how we would receive incoming messages such as product price and stock updates");
    }
}
