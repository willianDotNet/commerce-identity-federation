using System.Text.Json.Serialization;

namespace CommerceIdentity.Api.Domain;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum PlatformRole
{
    Buyer,
    Seller,
    CatalogAdmin,
    StoreOperator
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum IdentityProviderType
{
    Keycloak,
    EntraId,
    Cognito,
    LocalDev
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum OrderStatus
{
    Pending,
    Confirmed,
    Shipped,
    Delivered,
    Cancelled
}

public sealed class Organization
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string Segment { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class UserMembership
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Subject { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string OrganizationId { get; set; } = string.Empty;
    public PlatformRole Role { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class Product
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string OrganizationId { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public int StockQuantity { get; set; }
    public string Category { get; set; } = string.Empty;
    public string UpdatedBy { get; set; } = string.Empty;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class Order
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string OrganizationId { get; set; } = string.Empty;
    public string BuyerSubject { get; set; } = string.Empty;
    public string BuyerEmail { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public OrderStatus Status { get; set; } = OrderStatus.Pending;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public List<OrderItem> Items { get; set; } = new();
}

public sealed class OrderItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrderId { get; set; }
    public Guid ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}

public sealed class AccessAuditLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTimeOffset Timestamp { get; set; } = DateTimeOffset.UtcNow;
    public string Subject { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string OrganizationId { get; set; } = string.Empty;
    public string RequiredRoles { get; set; } = string.Empty;
    public string UserRolesInOrg { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string ResourcePath { get; set; } = string.Empty;
    public string Outcome { get; set; } = string.Empty;
    public int StatusCode { get; set; }
    public string Reason { get; set; } = string.Empty;
}
