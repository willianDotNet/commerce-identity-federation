# Architecture — FederaCom Platform (`commerce-identity-federation`)

The architecture separates **Federated Authentication (AuthN)** from **Multi-Tenant Server-Side Authorization (AuthZ)**, ensuring that identity provider variations (Keycloak, Microsoft Entra ID, or AWS Cognito) do not alter any business rules.

## Authentication, Claims Normalization, and Authorization Flow

```mermaid
sequenceDiagram
    autonumber
    actor User as Multi-Org User
    participant Web as React SPA (UI)
    participant IdP as Keycloak / Entra ID / Cognito
    participant API as .NET 10 API (JwtBearer)
    participant Norm as MultiProviderClaimsNormalizer
    participant Authz as OrganizationAuthorizationHandler
    participant DB as PostgreSQL / AuditLog

    User->>Web: Select organization and action
    Web->>IdP: OAuth2 / OIDC (PKCE)
    IdP-->>Web: Access Token (JWT)
    Note over Web: Decode claims only to adapt UI
    Web->>API: HTTP Request + Bearer JWT (/api/orgs/{orgId}/...)
    API->>API: Validate signature, audience, and expiration (exp)
    API->>Norm: Normalize IdP-specific claims
    Norm-->>Authz: NormalizedIdentity (Subject, Provider, Memberships)
    Authz->>DB: Record AccessAuditLog (Allowed / Denied)
    alt No membership in orgId or missing required role
        Authz-->>Web: 403 Forbidden
    else Authorized in orgId
        Authz-->>API: Context.Succeed()
        API->>DB: Query/mutation isolated by orgId
        API-->>Web: 200 OK / 201 Created
    end
```

## Multi-Organization Isolation

```mermaid
flowchart LR
    subgraph Identity["Single Identity (ana.silva)"]
        Token["JWT Claims (org_roles)"]
    end

    Token --> Norm["IClaimsNormalizer"]
    Norm --> Alpha["org-alpha: CatalogAdmin"]
    Norm --> Beta["org-beta: Buyer"]

    Alpha -->|"POST /api/orgs/org-alpha/products"| Allowed["201 Created + Audit Allowed"]
    Beta -->|"POST /api/orgs/org-beta/products"| Denied["403 Forbidden + Audit Denied"]
    Beta -->|"GET /api/orgs/org-beta/products"| AllowedRead["200 OK + Audit Allowed"]
```

## Solution Layers

- **Keycloak (Quarkus)**: Default local OIDC provider (`realm-export.json`), also acting as an *Identity Broker* for optional Microsoft Entra ID and AWS Cognito templates.
- **CommerceIdentity.Api (.NET 10)**:
  - `MultiProviderClaimsNormalizer`: Translates `realm_access` (Keycloak), `roles` + `extension_org_id` + `oid`/`tid` (Entra ID), and `cognito:groups` + `custom:*` (AWS Cognito) into `NormalizedIdentity`.
  - `OrganizationAuthorizationHandler`: Validates route `orgId` against normalized *memberships* and records every decision in `AccessAuditLogs`.
  - `AppDbContext`: Persistence via PostgreSQL (or EF Core InMemory for tests/quick runs).
- **React + TypeScript Frontend**: Demonstrates that the UI uses claims only for visual convenience, even offering a UI tampering simulation *toggle* to prove that the server blocks privilege escalation and *cross-org* access.
