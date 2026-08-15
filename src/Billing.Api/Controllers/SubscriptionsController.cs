using Billing.Application.DTOs;
using Billing.Application.Services;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;

namespace Billing.Api.Controllers;

[ApiController]
[Route("api/subscriptions")]
[Produces("application/json")]
public class SubscriptionsController : ControllerBase
{
    private readonly SubscriptionService _service;
    private readonly IValidator<CreateSubscriptionRequest> _validator;

    public SubscriptionsController(SubscriptionService service, IValidator<CreateSubscriptionRequest> validator)
    {
        _service = service;
        _validator = validator;
    }

    [HttpPost]
    [ProducesResponseType(typeof(SubscriptionResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Create([FromBody] CreateSubscriptionRequest request, CancellationToken ct)
    {
        var validation = await _validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            foreach (var error in validation.Errors)
            {
                ModelState.AddModelError(error.PropertyName, error.ErrorMessage);
            }
            return ValidationProblem(ModelState);
        }

        try
        {
            var subscription = await _service.CreateAsync(request, ct);
            return CreatedAtAction(nameof(GetById), new { id = subscription.Id }, subscription);
        }
        catch (NotFoundException ex)
        {
            return Problem(title: "Not Found", detail: ex.Message, statusCode: StatusCodes.Status404NotFound);
        }
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(SubscriptionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        try
        {
            return Ok(await _service.GetAsync(id, ct));
        }
        catch (NotFoundException ex)
        {
            return Problem(title: "Not Found", detail: ex.Message, statusCode: StatusCodes.Status404NotFound);
        }
    }

    [HttpPost("{id:guid}/cancel")]
    [ProducesResponseType(typeof(SubscriptionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken ct)
    {
        try
        {
            return Ok(await _service.CancelAsync(id, ct));
        }
        catch (NotFoundException ex)
        {
            return Problem(title: "Not Found", detail: ex.Message, statusCode: StatusCodes.Status404NotFound);
        }
        catch (ConflictException ex)
        {
            return Problem(title: "Conflict", detail: ex.Message, statusCode: StatusCodes.Status409Conflict);
        }
    }

    [HttpPost("{id:guid}/invoices")]
    [ProducesResponseType(typeof(InvoiceResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> GenerateInvoice(Guid id, CancellationToken ct)
    {
        try
        {
            var invoice = await _service.GenerateInvoiceAsync(id, ct);
            return CreatedAtAction(nameof(ListInvoices), new { id }, invoice);
        }
        catch (NotFoundException ex)
        {
            return Problem(title: "Not Found", detail: ex.Message, statusCode: StatusCodes.Status404NotFound);
        }
        catch (ConflictException ex)
        {
            return Problem(title: "Conflict", detail: ex.Message, statusCode: StatusCodes.Status409Conflict);
        }
    }

    [HttpGet("{id:guid}/invoices")]
    [ProducesResponseType(typeof(IReadOnlyList<InvoiceResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ListInvoices(Guid id, CancellationToken ct)
    {
        try
        {
            return Ok(await _service.ListInvoicesAsync(id, ct));
        }
        catch (NotFoundException ex)
        {
            return Problem(title: "Not Found", detail: ex.Message, statusCode: StatusCodes.Status404NotFound);
        }
    }
}
