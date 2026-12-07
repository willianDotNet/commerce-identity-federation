using CommerceIdentity.Api.Domain;
using CommerceIdentity.Api.Infrastructure;
using CommerceIdentity.Api.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CommerceIdentity.Api.Controllers;

[ApiController]
[Route("api/orgs/{orgId}/products")]
public sealed class CatalogController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IClaimsNormalizer _normalizer;

    public CatalogController(AppDbContext db, IClaimsNormalizer normalizer)
    {
        _db = db;
        _normalizer = normalizer;
    }

    [HttpGet]
    [Authorize(Policy = OrgPolicies.CatalogRead)]
    public async Task<IActionResult> ListProducts(string orgId, CancellationToken ct)
    {
        var products = await _db.Products
            .Where(p => p.OrganizationId == orgId)
            .OrderBy(p => p.Sku)
            .ToListAsync(ct);

        return Ok(products);
    }

    public sealed record CreateProductRequest(
        string Sku,
        string Name,
        string Description,
        decimal Price,
        int StockQuantity,
        string Category);

    [HttpPost]
    [Authorize(Policy = OrgPolicies.CatalogWrite)]
    public async Task<IActionResult> CreateProduct(
        string orgId,
        [FromBody] CreateProductRequest request,
        CancellationToken ct)
    {
        var orgExists = await _db.Organizations.AnyAsync(o => o.Id == orgId, ct);
        if (!orgExists)
        {
            return NotFound(new { error = $"Organization '{orgId}' not found." });
        }

        var duplicateSku = await _db.Products.AnyAsync(
            p => p.OrganizationId == orgId && p.Sku == request.Sku, ct);
        if (duplicateSku)
        {
            return Conflict(new { error = $"SKU '{request.Sku}' already exists in '{orgId}'." });
        }

        var identity = _normalizer.Normalize(User);
        var product = new Product
        {
            OrganizationId = orgId,
            Sku = request.Sku.Trim(),
            Name = request.Name.Trim(),
            Description = request.Description.Trim(),
            Price = request.Price,
            StockQuantity = request.StockQuantity,
            Category = request.Category.Trim(),
            UpdatedBy = identity.Subject,
            UpdatedAt = DateTimeOffset.UtcNow
        };

        _db.Products.Add(product);
        await _db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(ListProducts), new { orgId }, product);
    }

    public sealed record UpdateInventoryRequest(decimal Price, int StockQuantity);

    [HttpPatch("{productId:guid}/inventory")]
    [Authorize(Policy = OrgPolicies.CatalogPriceStock)]
    public async Task<IActionResult> UpdateInventory(
        string orgId,
        Guid productId,
        [FromBody] UpdateInventoryRequest request,
        CancellationToken ct)
    {
        var product = await _db.Products.FirstOrDefaultAsync(
            p => p.Id == productId && p.OrganizationId == orgId, ct);

        if (product is null)
        {
            return NotFound(new { error = "Product not found in this organization." });
        }

        var identity = _normalizer.Normalize(User);
        product.Price = request.Price;
        product.StockQuantity = request.StockQuantity;
        product.UpdatedBy = identity.Subject;
        product.UpdatedAt = DateTimeOffset.UtcNow;

        await _db.SaveChangesAsync(ct);
        return Ok(product);
    }

    [HttpDelete("{productId:guid}")]
    [Authorize(Policy = OrgPolicies.CatalogWrite)]
    public async Task<IActionResult> DeleteProduct(string orgId, Guid productId, CancellationToken ct)
    {
        var product = await _db.Products.FirstOrDefaultAsync(
            p => p.Id == productId && p.OrganizationId == orgId, ct);

        if (product is null)
        {
            return NotFound(new { error = "Product not found in this organization." });
        }

        _db.Products.Remove(product);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }
}
