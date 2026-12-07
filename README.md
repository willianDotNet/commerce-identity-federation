# FederaCom Platform (`commerce-identity-federation`)

A fictional multi-tenant B2B/B2C commerce platform demonstrating in practice the difference between **authenticating a user** via OAuth2/OpenID Connect and **authorizing operations on the server** by role (`Buyer`, `Seller`, `CatalogAdmin`, `StoreOperator`) and organization (`org-alpha`, `org-beta`).

The same user can belong to distinct organizations with different roles (for example, `ana.silva` is `CatalogAdmin` in **TechVarejo Brasil** and only `Buyer` in **ModaSul Atacado**), and can only view and operate on products and orders authorized within that organization.

---

## Why This Project and These Technologies?

- **Keycloak (Quarkus) + OAuth2 / OpenID Connect + JWT**: Enables 100% local execution with a real OIDC/PKCE flow and acts as an *Identity Broker* for external providers.
- **Microsoft Entra ID and AWS Cognito (Optional Providers)**: Demonstrate real *claim* format variations (`oid`/`roles`/`extension_org_id` in Entra ID; `cognito:groups`/`custom:*` in Cognito; `realm_access` in Keycloak) without changing any business rules in the API.
- **C# / .NET 10 (`MultiProviderClaimsNormalizer` + `OrganizationAuthorizationHandler`)**: Normalizes *claims* at the API boundary and enforces authorization policies on the server with audit logging (`AccessAuditLogs`).
- **React + TypeScript**: Demonstrates that *claims* decoded on the client are only for building and adapting the UI — they never replace server-side checks (including a UI tampering simulation mode).
- **PostgreSQL + Docker**: Relational persistence isolated by `organization_id` (with automatic *fallback* to EF Core InMemory for fast development/testing).

---

## Sample Roles and Organizations

| User | `org-alpha` (TechVarejo Brasil) | `org-beta` (ModaSul Atacado) |
| :--- | :--- | :--- |
| `ana.silva` | `CatalogAdmin` | `Buyer` |
| `bruno.costa` | `Buyer` | `Seller` |
| `carla.mendes` | `StoreOperator` | *No access* |
| `diego.rocha` | `Seller` | `CatalogAdmin` |

---

## How to Run Locally

### Option 1: Full Stack with Docker Compose (PostgreSQL + Keycloak + API + Web)

1. Copy the environment variables file:
   ```bash
   cp .env.example .env
   ```
2. Start all services:
   ```bash
   docker compose up --build
   ```
3. Access:
   - **React Frontend:** http://localhost:5173
   - **API Swagger:** http://localhost:5110/swagger
   - **Keycloak Admin Console:** http://localhost:8080 (`admin` / `admin`, realm `federacom` imported automatically)

### Option 2: Quick Run Without Docker (InMemory + Demo OIDC)

1. **Start the API (.NET 10):**
   ```bash
   dotnet run --project src/CommerceIdentity.Api/CommerceIdentity.Api.csproj --urls http://localhost:5110
   ```
2. **Start the Frontend (React + Vite):**
   ```bash
   cd src/web
   npm install
   npm run dev
   ```
3. Open http://localhost:5173, pick a persona (`ana.silva`, `bruno.costa`, `carla.mendes`, `diego.rocha`), select the provider format (`Keycloak`, `EntraId`, or `Cognito`), and test:
   - Switching to an organization where the user has no membership (`403 Forbidden` + entry in the **Access Audit** tab).
   - Enabling **"Simulate UI Tampering"** as `Buyer` and trying to create a product (`403 Forbidden`).
   - Clicking **"Simulate Expired Token"** (`401 Unauthorized`).

### Run Automated Tests (xUnit)

```bash
dotnet test commerce-identity-federation.sln
```

The tests cover:
- *Claim* normalization for Keycloak, Microsoft Entra ID, and AWS Cognito.
- *Cross-organization* isolation (`403 Forbidden`).
- Privilege escalation attempts (`Buyer` attempting `CatalogAdmin` and `StoreOperator` actions).
- Rejection of expired and tampered tokens (`401 Unauthorized`).
- Recording of `Allowed` and `Denied` decisions in the audit log.

---

## Additional Documentation

- [Architecture and Mermaid Diagrams](docs/architecture.md)
- [ADR 001 — Federated Authentication vs. Server-Side Authorization](docs/adr/001-federated-authn-vs-server-authz.md)
- [Architectural Trade-offs](docs/trade-offs.md)
- [Evolution Plan](docs/evolution.md)
- [Users and Organizations Seed](samples/federation-users-seed.json)
