using CommerceIdentity.Api.Domain;
using CommerceIdentity.Api.Infrastructure;
using CommerceIdentity.Api.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CommerceIdentity.Api.Controllers;

[ApiController]
[Route("api/orgs/{orgId}/orders")]
public sealed class OrdersController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IClaimsNormalizer _normalizer;

    public OrdersController(AppDbContext db, IClaimsNormalizer normalizer)
    {
        _db = db;
        _normalizer = normalizer;
    }

    [HttpGet]
    [Authorize(Policy = OrgPolicies.OrdersRead)]
    public async Task<IActionResult> ListOrders(string orgId, CancellationToken ct)
    {
        var identity = _normalizer.Normalize(User);
        var roles = identity.GetRolesInOrg(orgId);

        var query = _db.Orders
            .Include(o => o.Items)
            .Where(o => o.OrganizationId == orgId);

        // Buyers only see their own orders unless they also hold an operational/seller role in this org
        var canViewAllOrgOrders = roles.Any(r =>
            r is PlatformRole.Seller or PlatformRole.StoreOperator or PlatformRole.CatalogAdmin);

        if (!canViewAllOrgOrders)
        {
            query = query.Where(o => o.BuyerSubject == identity.Subject);
        }

        var orders = await query
            .OrderByDescending(o => o.CreatedAt)
            .ToListAsync(ct);

        return Ok(orders);
    }

    public sealed record CreateOrderItemInput(Guid ProductId, int Quantity);
    public sealed record CreateOrderRequest(List<CreateOrderItemInput> Items);

    [HttpPost]
    [Authorize(Policy = OrgPolicies.OrdersCreate)]
    public async Task<IActionResult> CreateOrder(
        string orgId,
        [FromBody] CreateOrderRequest request,
        CancellationToken ct)
    {
        if (request.Items is null || request.Items.Count == 0)
        {
            return BadRequest(new { error = "Order must contain at least one item." });
        }

        var identity = _normalizer.Normalize(User);
        var productIds = request.Items.Select(i => i.ProductId).Distinct().ToList();

        var products = await _db.Products
            .Where(p => p.OrganizationId == orgId && productIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, ct);

        if (products.Count != productIds.Count)
        {
            return BadRequest(new { error = "One or more products do not belong to this organization." });
        }

        var orderId = Guid.NewGuid();
        var orderItems = new List<OrderItem>();
        decimal total = 0;

        foreach (var item in request.Items)
        {
            if (item.Quantity <= 0)
            {
                return BadRequest(new { error = "Item quantity must be greater than zero." });
            }

            var product = products[item.ProductId];
            if (product.StockQuantity < item.Quantity)
            {
                return Conflict(new { error = $"Insufficient stock for '{product.Name}'." });
            }

            product.StockQuantity -= item.Quantity;
            total += product.Price * item.Quantity;

            orderItems.Add(new OrderItem
            {
                OrderId = orderId,
                ProductId = product.Id,
                ProductName = product.Name,
                Quantity = item.Quantity,
                UnitPrice = product.Price
            });
        }

        var order = new Order
        {
            Id = orderId,
            OrganizationId = orgId,
            BuyerSubject = identity.Subject,
            BuyerEmail = identity.Email,
            TotalAmount = total,
            Status = OrderStatus.Pending,
            Items = orderItems
        };

        _db.Orders.Add(order);
        await _db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(ListOrders), new { orgId }, order);
    }

    public sealed record UpdateOrderStatusRequest(OrderStatus Status);

    [HttpPatch("{orderId:guid}/status")]
    [Authorize(Policy = OrgPolicies.OrdersOperate)]
    public async Task<IActionResult> UpdateOrderStatus(
        string orgId,
        Guid orderId,
        [FromBody] UpdateOrderStatusRequest request,
        CancellationToken ct)
    {
        var order = await _db.Orders
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == orderId && o.OrganizationId == orgId, ct);

        if (order is null)
        {
            return NotFound(new { error = "Order not found in this organization." });
        }

        order.Status = request.Status;
        order.UpdatedAt = DateTimeOffset.UtcNow;

        await _db.SaveChangesAsync(ct);
        return Ok(order);
    }
}
