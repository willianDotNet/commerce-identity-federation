# ADR 001: Federated Authentication Decoupled from Server-Side Authorization

## Status
Accepted

## Context
In multi-tenant commerce platforms, the same user can act as `CatalogAdmin` in organization A and only as `Buyer` in organization B. Furthermore, enterprise customers may require integration with different providers (local/on-premise Keycloak, Microsoft Entra ID, or AWS Cognito).

If the API's authorization rules depend directly on a single IdP's proprietary claim format — or if they rely on flags/hidden routes in the frontend — any provider switch or HTTP request tampering compromises security.

## Decision
1. **Normalization at the API boundary (`IClaimsNormalizer`)**: All JWT tokens validated by the `JwtBearer` middleware are converted into a single `NormalizedIdentity` model containing `Provider` and a list of `(OrganizationId, PlatformRole)` pairs.
2. **Mandatory server-side authorization (`OrganizationAuthorizationHandler`)**: Every route under `/api/orgs/{orgId}/...` requires an `OrgPolicies.*` policy that validates the user's membership in the target `orgId` and the role required by the operation.
3. **Immutable audit (`AccessAuditLog`)**: Every `Allowed` or `Denied` decision is persisted with user, provider, organization, action, and reason.
4. **Client-side claims for UX only**: The React frontend decodes the JWT solely to adapt menus and buttons, with zero security value.

## Consequences
- **Positive**: Switching or federating Keycloak, Entra ID, and Cognito requires no changes to controllers or business rules; privilege escalation and *cross-org* access attempts are blocked and audited uniformly.
- **Negative**: Small normalization and audit-write *overhead* per authorized request (mitigable with *batching*/async queue at scale).
