import { useEffect, useMemo, useState } from 'react';
import { api, decodeJwtPayload } from './api';
import {
  AccessAuditLog,
  IdentityProviderType,
  NormalizedIdentity,
  Order,
  OrderStatus,
  Organization,
  Persona,
  Product
} from './types';

type Tab = 'catalog' | 'orders' | 'audit' | 'claims';

export default function App() {
  const [personas, setPersonas] = useState<Persona[]>([]);
  const [orgs, setOrgs] = useState<Organization[]>([]);
  const [selectedSubject, setSelectedSubject] = useState('ana.silva');
  const [selectedProvider, setSelectedProvider] = useState<IdentityProviderType>('Keycloak');
  const [activeOrgId, setActiveOrgId] = useState('org-alpha');

  const [token, setToken] = useState<string | null>(null);
  const [serverIdentity, setServerIdentity] = useState<NormalizedIdentity | null>(null);
  const [bypassUiGuards, setBypassUiGuards] = useState(false);

  const [tab, setTab] = useState<Tab>('catalog');
  const [products, setProducts] = useState<Product[]>([]);
  const [orders, setOrders] = useState<Order[]>([]);
  const [auditLogs, setAuditLogs] = useState<AccessAuditLog[]>([]);

  const [feedback, setFeedback] = useState<{ type: 'error' | 'success'; text: string } | null>(null);

  // Create product form
  const [sku, setSku] = useState('TV-NEW-100');
  const [name, setName] = useState('Webcam 4K Corporativa');
  const [price, setPrice] = useState('499.90');

  useEffect(() => {
    void (async () => {
      try {
        const [p, o] = await Promise.all([api.getPersonas(), api.getAllOrganizations()]);
        setPersonas(p);
        setOrgs(o);
      } catch (err) {
        setFeedback({ type: 'error', text: (err as Error).message });
      }
    })();
  }, []);

  const decodedClaims = useMemo(() => (token ? decodeJwtPayload(token) : null), [token]);

  const rolesInActiveOrg = useMemo(() => {
    if (!serverIdentity) return [];
    return serverIdentity.memberships
      .filter((m) => m.organizationId === activeOrgId)
      .map((m) => m.role);
  }, [serverIdentity, activeOrgId]);

  const canCreateProduct = bypassUiGuards || rolesInActiveOrg.includes('CatalogAdmin');
  const canCreateOrder = bypassUiGuards || rolesInActiveOrg.includes('Buyer');
  const canOperateOrder = bypassUiGuards || rolesInActiveOrg.includes('StoreOperator');

  async function handleLogin(expiresInSeconds = 3600) {
    setFeedback(null);
    try {
      const res = await api.issueDevToken(selectedSubject, selectedProvider, expiresInSeconds);
      setToken(res.accessToken);
      if (expiresInSeconds > 0) {
        const me = await api.getMe(res.accessToken);
        setServerIdentity(me);
        setFeedback({
          type: 'success',
          text: `Sessão iniciada como ${me.displayName} via ${res.provider} (${res.issuer}).`
        });
      } else {
        setServerIdentity(null);
        setFeedback({
          type: 'error',
          text: 'Token expirado (-60s) emitido para teste. Qualquer chamada à API retornará 401 Unauthorized.'
        });
      }
    } catch (err) {
      setFeedback({ type: 'error', text: (err as Error).message });
    }
  }

  async function refreshActiveData(currentToken = token, orgId = activeOrgId) {
    if (!currentToken) return;
    setFeedback(null);
    try {
      if (tab === 'catalog') {
        setProducts(await api.listProducts(orgId, currentToken));
      } else if (tab === 'orders') {
        const [p, o] = await Promise.all([
          api.listProducts(orgId, currentToken),
          api.listOrders(orgId, currentToken)
        ]);
        setProducts(p);
        setOrders(o);
      } else if (tab === 'audit') {
        setAuditLogs(await api.listAuditLogs(orgId, currentToken));
      }
    } catch (err) {
      setFeedback({ type: 'error', text: (err as Error).message });
    }
  }

  useEffect(() => {
    if (token) {
      void refreshActiveData(token, activeOrgId);
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [token, activeOrgId, tab]);

  async function handleCreateProduct() {
    if (!token) return;
    setFeedback(null);
    try {
      const created = await api.createProduct(activeOrgId, token, {
        sku,
        name,
        description: 'Criado via painel FederaCom',
        price: Number(price) || 100,
        stockQuantity: 15,
        category: 'Geral'
      });
      setFeedback({ type: 'success', text: `Produto '${created.name}' criado em ${activeOrgId}.` });
      await refreshActiveData();
    } catch (err) {
      setFeedback({ type: 'error', text: `Bloqueado pelo servidor: ${(err as Error).message}` });
    }
  }

  async function handlePlaceOrder(productId: string) {
    if (!token) return;
    setFeedback(null);
    try {
      const order = await api.createOrder(activeOrgId, token, productId, 1);
      setFeedback({ type: 'success', text: `Pedido ${order.id.slice(0, 8)} criado em ${activeOrgId}.` });
      await refreshActiveData();
    } catch (err) {
      setFeedback({ type: 'error', text: `Bloqueado pelo servidor: ${(err as Error).message}` });
    }
  }

  async function handleAdvanceOrder(orderId: string, status: OrderStatus) {
    if (!token) return;
    setFeedback(null);
    try {
      await api.updateOrderStatus(activeOrgId, token, orderId, status);
      setFeedback({ type: 'success', text: `Pedido atualizado para ${status}.` });
      await refreshActiveData();
    } catch (err) {
      setFeedback({ type: 'error', text: `Bloqueado pelo servidor: ${(err as Error).message}` });
    }
  }

  return (
    <div className="layout">
      <header className="header">
        <div>
          <h1>Plataforma FederaCom</h1>
          <p className="subtitle">
            Federação OIDC (Keycloak / Entra ID / AWS Cognito) & Autorização Multi-Empresa no Servidor
          </p>
        </div>
        <div className="controls">
          <span className="badge">OIDC / PKCE Ready</span>
          {serverIdentity && (
            <span className="badge allowed">
              {serverIdentity.subject} · {serverIdentity.provider}
            </span>
          )}
        </div>
      </header>

      <section className="grid-2">
        <div className="card">
          <h2>1. Autenticação Federada (Demo Local / OIDC)</h2>
          <div className="controls" style={{ marginBottom: 12 }}>
            <select value={selectedSubject} onChange={(e) => setSelectedSubject(e.target.value)}>
              {personas.map((p) => (
                <option key={p.subject} value={p.subject}>
                  {p.displayName} ({p.subject})
                </option>
              ))}
            </select>

            <select
              value={selectedProvider}
              onChange={(e) => setSelectedProvider(e.target.value as IdentityProviderType)}
            >
              <option value="Keycloak">Keycloak (realm_access)</option>
              <option value="EntraId">Microsoft Entra ID (oid/roles)</option>
              <option value="Cognito">AWS Cognito (custom/groups)</option>
            </select>
          </div>

          <div className="controls">
            <button onClick={() => void handleLogin(3600)}>Emitir Token Válido</button>
            <button className="danger" onClick={() => void handleLogin(-60)}>
              Simular Token Expirado
            </button>
          </div>
        </div>

        <div className="card">
          <h2>2. Organização Alvo & Simulador de Segurança</h2>
          <div className="controls" style={{ marginBottom: 12 }}>
            <select value={activeOrgId} onChange={(e) => setActiveOrgId(e.target.value)}>
              {orgs.map((o) => (
                <option key={o.id} value={o.id}>
                  {o.name} ({o.id})
                </option>
              ))}
            </select>
            <span>
              Perfis nesta org:{' '}
              <strong>{rolesInActiveOrg.length > 0 ? rolesInActiveOrg.join(', ') : 'Nenhum (Cross-Org)'}</strong>
            </span>
          </div>

          <label style={{ display: 'flex', alignItems: 'center', gap: 8, fontSize: '0.88rem', cursor: 'pointer' }}>
            <input
              type="checkbox"
              checked={bypassUiGuards}
              onChange={(e) => setBypassUiGuards(e.target.checked)}
            />
            Simular manipulação de UI (desbloquear botões mesmo sem perfil — o backend deve bloquear!)
          </label>
        </div>
      </section>

      {feedback && <div className={`alert ${feedback.type}`}>{feedback.text}</div>}

      <div className="tabs">
        <button className={tab === 'catalog' ? 'active' : 'secondary'} onClick={() => setTab('catalog')}>
          Catálogo
        </button>
        <button className={tab === 'orders' ? 'active' : 'secondary'} onClick={() => setTab('orders')}>
          Pedidos
        </button>
        <button className={tab === 'audit' ? 'active' : 'secondary'} onClick={() => setTab('audit')}>
          Auditoria de Acesso
        </button>
        <button className={tab === 'claims' ? 'active' : 'secondary'} onClick={() => setTab('claims')}>
          Claims JWT vs Servidor
        </button>
      </div>

      {!token ? (
        <div className="card">
          <p>Selecione uma persona e clique em <strong>Emitir Token Válido</strong> para iniciar.</p>
        </div>
      ) : (
        <>
          {tab === 'catalog' && (
            <div className="card">
              <h3>Catálogo de Produtos — {activeOrgId}</h3>
              {canCreateProduct && (
                <div className="controls" style={{ marginBottom: 16 }}>
                  <input value={sku} onChange={(e) => setSku(e.target.value)} placeholder="SKU" />
                  <input value={name} onChange={(e) => setName(e.target.value)} placeholder="Nome do produto" />
                  <input value={price} onChange={(e) => setPrice(e.target.value)} placeholder="Preço" />
                  <button onClick={() => void handleCreateProduct()}>Criar Produto (CatalogAdmin)</button>
                </div>
              )}
              <table>
                <thead>
                  <tr>
                    <th>SKU</th>
                    <th>Produto</th>
                    <th>Categoria</th>
                    <th>Preço</th>
                    <th>Estoque</th>
                    <th>Ação</th>
                  </tr>
                </thead>
                <tbody>
                  {products.map((p) => (
                    <tr key={p.id}>
                      <td>{p.sku}</td>
                      <td>{p.name}</td>
                      <td>{p.category}</td>
                      <td>R$ {p.price.toFixed(2)}</td>
                      <td>{p.stockQuantity}</td>
                      <td>
                        {canCreateOrder && (
                          <button className="secondary" onClick={() => void handlePlaceOrder(p.id)}>
                            Comprar 1un
                          </button>
                        )}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}

          {tab === 'orders' && (
            <div className="card">
              <h3>Pedidos — {activeOrgId}</h3>
              <table>
                <thead>
                  <tr>
                    <th>ID</th>
                    <th>Comprador</th>
                    <th>Total</th>
                    <th>Status</th>
                    <th>Operação (StoreOperator)</th>
                  </tr>
                </thead>
                <tbody>
                  {orders.map((o) => (
                    <tr key={o.id}>
                      <td>{o.id.slice(0, 8)}</td>
                      <td>{o.buyerSubject}</td>
                      <td>R$ {o.totalAmount.toFixed(2)}</td>
                      <td>
                        <span className="badge">{o.status}</span>
                      </td>
                      <td className="controls">
                        {canOperateOrder && o.status === 'Pending' && (
                          <button onClick={() => void handleAdvanceOrder(o.id, 'Confirmed')}>Confirmar</button>
                        )}
                        {canOperateOrder && o.status === 'Confirmed' && (
                          <button onClick={() => void handleAdvanceOrder(o.id, 'Shipped')}>Enviar</button>
                        )}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}

          {tab === 'audit' && (
            <div className="card">
              <h3>Auditoria de Acesso (Allow / Deny) — {activeOrgId}</h3>
              <table>
                <thead>
                  <tr>
                    <th>Hora</th>
                    <th>Usuário</th>
                    <th>Provedor</th>
                    <th>Ação</th>
                    <th>Decisão</th>
                    <th>Motivo</th>
                  </tr>
                </thead>
                <tbody>
                  {auditLogs.map((l) => (
                    <tr key={l.id}>
                      <td>{new Date(l.timestamp).toLocaleTimeString()}</td>
                      <td>{l.subject}</td>
                      <td>{l.provider}</td>
                      <td>{l.action}</td>
                      <td>
                        <span className={`badge ${l.outcome === 'Allowed' ? 'allowed' : 'denied'}`}>
                          {l.outcome} ({l.statusCode})
                        </span>
                      </td>
                      <td>{l.reason}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}

          {tab === 'claims' && (
            <div className="grid-2">
              <div className="card">
                <h3>Claims Decodificadas no Cliente (Apenas UI)</h3>
                <pre>{JSON.stringify(decodedClaims, null, 2)}</pre>
              </div>
              <div className="card">
                <h3>Identidade Normalizada no Servidor (/api/auth/me)</h3>
                <pre>{JSON.stringify(serverIdentity, null, 2)}</pre>
              </div>
            </div>
          )}
        </>
      )}
    </div>
  );
}
