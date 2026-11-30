using System.Collections.Specialized;
using System.IdentityModel.Tokens.Jwt;
using KodaStore.Application.Common;
using KodaStore.Application.DTOs;
using KodaStore.Application.Services;
using Microsoft.AspNetCore.Mvc;

namespace KodaStore.Api.Controllers;

[ApiController]
[Route("api/v1/[controller]")]
public class OrderController(IOrderService service, ILogger<OrderController> logger) : ControllerBase
{
    private readonly IOrderService _service = service;
    private readonly ILogger<OrderController> _logger = logger;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<OrderSummaryResponse>>> GetPage([FromQuery] int page = 1, [FromQuery] int pageSize = 10, CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Test OrderController {Page} - {PageSize}", page, pageSize);
        try
        {
            return Ok(await _service.GetPageAsync(page, pageSize, cancellationToken));
        }
        catch (ArgumentException e)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Invalid Pagination",
                Detail = e.Message,
                Status = 400
            });
        }
    }

    [HttpGet("{id:long}")]
    public async Task<ActionResult<OrderDetailResponse>> GetById([FromRoute] long id, CancellationToken cancellationToken)
    {
        var order = await _service.GetByIdAsync(id, cancellationToken);

        return order is null ? NotFound() : Ok(order);
    }

    [HttpPost]
    public async Task<ActionResult<OrderDetailResponse>> Create([FromBody] CreateOrderRequest request, [FromHeader(Name = "idempotency-Key")] string? rawKey, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(rawKey, out var idempotecyKey) || idempotecyKey == Guid.Empty)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Invalid Idempotency-Key",
                Detail = "Idempotency-Key wajib berupa GUID.",
                Status = StatusCodes.Status400BadRequest
            });
        }

        var subject = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;

        if (!Guid.TryParse(subject, out var userId)) return Unauthorized();

        try
        {
            var created = await _service.CreateAsync(request, userId, idempotecyKey, cancellationToken);

            return CreatedAtAction(nameof(GetById), new { id = created.OrderId }, created);
        }
        catch (OrderConflictException ex)
        {
            return Conflict(new ProblemDetails
            {
                Title = "Order Conflict",
                Detail = ex.Message,
                Status = StatusCodes.Status409Conflict
            });
        }
        catch (ArgumentException e)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Invalid order",
                Detail = e.Message,
                Status = 400
            });
        }
    }

    [HttpPatch("{id:long}/confirm")]
    public async Task<ActionResult<OrderDetailResponse>> Confirm([FromRoute] long id, CancellationToken cancellationToken)
    {
        try
        {
            var result = await _service.ConfirmAsync(id, cancellationToken);

            return result switch
            {
                { IsSuccess: true } => Ok(result),
                { Error.Type: ResultErrorType.NotFound } => NotFound(),
                { Error.Type: ResultErrorType.Conflict } => Conflict(new ProblemDetails
                {
                    Title = "Invalid order state",
                    Detail = result.Error.Message,
                    Status = StatusCodes.Status409Conflict
                }),
                _ => throw new InvalidOperationException("Jenis result error belum terdaftar")
            };
        }
        catch (System.Exception)
        {

            throw;
        }
    }
}
