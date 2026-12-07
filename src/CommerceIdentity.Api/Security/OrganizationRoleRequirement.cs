using CommerceIdentity.Api.Domain;
using Microsoft.AspNetCore.Authorization;

namespace CommerceIdentity.Api.Security;

public sealed class OrganizationRoleRequirement : IAuthorizationRequirement
{
    public string ActionName { get; }
    public PlatformRole[] AllowedRoles { get; }

    public OrganizationRoleRequirement(string actionName, params PlatformRole[] allowedRoles)
    {
        ActionName = actionName;
        AllowedRoles = allowedRoles;
    }
}

public static class OrgPolicies
{
    public const string CatalogRead = "Org.Catalog.Read";
    public const string CatalogWrite = "Org.Catalog.Write";
    public const string CatalogPriceStock = "Org.Catalog.PriceStock";
    public const string OrdersRead = "Org.Orders.Read";
    public const string OrdersCreate = "Org.Orders.Create";
    public const string OrdersOperate = "Org.Orders.Operate";
    public const string AuditRead = "Org.Audit.Read";
}
