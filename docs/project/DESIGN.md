# Agesto — Design e Arquitetura

## 1. Arquitetura Geral

O sistema segue uma arquitetura em camadas clássica no backend, com separação clara entre módulos:

```
┌─────────────────┐     ┌─────────────────┐
│   Web (React)   │     │ Mobile (RN+SQLite│
│   localhost:5173│     │   offline-first) │
└────────┬────────┘     └────────┬────────┘
         │                       │
         │     HTTPS + JWT        │ HTTPS + JWT
         ▼                       ▼
┌─────────────────────────────────────────┐
│         Backend ASP.NET Core .NET 10    │
│                                         │
│  Controllers → Services → Repositories  │
│              ↓                          │
│         AppDbContext (EF Core)          │
└─────────────────┬───────────────────────┘
                  │
                  ▼
        ┌──────────────────────┐
        │ PostgreSQL           │
        │ Supabase (DEC-32)    │
        └──────────────────────┘
```

> A IA nativa está implementada dentro do backend C# (DEC-21), via SDK oficial da Anthropic: `POST /api/insights` e o chat `POST /api/agente/perguntar`, em produção desde 10/11/2026. O design original em Python permanece apenas como histórico na seção 6. O Mobile offline-first foi implementado — ver seção 11.

---

## 2. Arquitetura em Camadas (Backend C#)

### Responsabilidades

| Camada | Responsabilidade | Regra |
|--------|-----------------|-------|
| `Controllers` | Receber HTTP, extrair JWT, devolver resposta | Não contém regra de negócio |
| `Services` | Regras de negócio, validações, mapeamento DTO↔Entidade | Não acessa banco diretamente |
| `Repositories` | Queries ao banco via EF Core | Não contém regra de negócio |
| `AppDbContext` | Configuração do modelo, relacionamentos, índices | — |

### Padrões obrigatórios
- Toda dependência injetada via interface (`IClienteService`, `IClienteRepository`, etc.)
- Registradas como `AddScoped` no `Program.cs`
- `usuarioId` e `empresaId` sempre extraídos do JWT no Controller, nunca do body
- Entidades nunca saem pelos Controllers — sempre DTOs
- Soft delete via `DeletedAt` — nunca `DELETE` físico nas entidades operacionais

### Extração do JWT nos Controllers
Todos os controllers autenticados usam o método `TryGetUsuarioId`:

```csharp
private bool TryGetUsuarioId(out long usuarioId)
{
    usuarioId = 0;
    var sub = User.FindFirstValue(JwtRegisteredClaimNames.Sub)
        ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
    return long.TryParse(sub, out usuarioId);
}
```

> **Débito resolvido:** os métodos `TryGetEmpresaId`, `TryGetUsuarioId` e `TryGetPerfil` vivem na classe base `ApiControllerBase`. A área de superadmin usa `AdminControllerBase`, com `TryGetAdminId` (DEC-52).

### Performance changes of 22/12/2026 (KAN-125)
- **Batch write of atendimento items:** `POST /api/atendimento/{id}/itens` (Dono) adds up to 100 items in one request, all or none. `ItensAtendimentoService` locks the atendimento row (`TravarParaAlteracaoAsync`), loads the products and the services with one query each, checks stock by the sum of the lines of each product (no stock is deducted for a cancelled atendimento or when the empresa does not control stock) and saves items, stock and the atendimento totals in a single `SaveChanges`. The web uses it for every item it adds, and the orçamento conversion (`OrcamentoService`) calls the same service. `POST /api/itemproduto` and `POST /api/itemservico` still exist, one item per request.
- **Next atendimento:** `GET /api/atendimento/proximo` (Dono) returns the next pending scheduled atendimento from now on (id, date and client name), or null.
- **Agenda queries:** the agenda, the bell and the history (`AtendimentoRepository.ParaAgenda`) read only the fields they show and load each atendimento's services and products in separate queries (`AsSplitQuery`), instead of one join that multiplied services × products.
- **In-memory cache of `Configuracao`:** `ConfiguracaoRepository` keeps the untracked read of the empresa's configuration in `IMemoryCache` for up to 5 minutes and removes it on `SaveChangesAsync`. Tracked reads always go to the database, and so does the sync (`SyncRepository`). While two API instances run at once (during a deploy), a saved change can take up to 5 minutes to reach the other one.
- **CORS preflight:** the CORS policy sets `SetPreflightMaxAge` to 2 hours, so the browser does not repeat the `OPTIONS` of a URL on every call.

### API documentation (KAN-46)
`/swagger` is served in production too (`Http/DocumentacaoDaApi.cs`). Outside the Development environment the page is read-only (no "Try it out"), and the superadmin routes (`api/admin`) are left out everywhere.

---

## 3. Modelo de Dados

### 3.1 Entidades e Relações

```
Empresa 1 ──── * Usuario
Empresa 1 ──── 1 Configuracao
Empresa 1 ──── * Cliente
Empresa 1 ──── * Produto
Empresa 1 ──── * Servico
Empresa 1 ──── * Atendimento

Usuario  1 ──── * Atendimento   (agente que registrou)
Cliente  1 ──── * Atendimento

Atendimento 1 ──── * ItemProduto
Atendimento 1 ──── * ItemServico
Produto     1 ──── * ItemProduto
Servico     1 ──── * ItemServico
```

### 3.2 Entidades

> Modelo resumido. A fonte é `MicroERP.Api/Models/` e `AppDbContext`, que já têm entidades e campos que não aparecem aqui: `Orcamento`/`ItemOrcamento` (DEC-16), `ServicoItemSugerido` (DEC-28), `AdminPlataforma`/`AuditoriaAdmin` e `Empresa.Ativa` (DEC-52), `Usuario.Ativo`, `DeletedAt`, `BloqueadoAte` e `TentativasLoginFalhas` (DEC-35, DEC-43, DEC-44) e `Servico.DuracaoMinutos` (DEC-45).

#### `Empresa`
```
Id, Nome, Documento?, CreatedAt, UpdatedAt
Navegações: Usuarios[]
```

#### `Usuario`
```
Id, Nome, Email (único), Senha (hash), EmpresaId (FK),
Perfil (enum: Dono|Agente), CreatedAt, UpdatedAt
```

#### `Configuracao`
```
Id, EmpresaId (FK único — 1:1 com Empresa),
TipoOperacao (enum string: Venda|Servico|Hibrido),
CreatedAt, UpdatedAt
```

#### `Cliente`
```
Id, Uuid, Nome, Telefone?, Cpf (único por EmpresaId),
EmpresaId (FK), CreatedAt, UpdatedAt, SyncedAt?, DeletedAt?
```

#### `Produto`
```
Id, Uuid, Nome, Preco (decimal 12,2), QuantidadeEstoque,
EmpresaId (FK), CreatedAt, UpdatedAt, SyncedAt?, DeletedAt?
```

#### `Servico`
```
Id, Uuid, Descricao,
TipoCobranca (enum string: PorHora|Empreitada),
ValorHora? (decimal 12,2), ValorEmpreitada? (decimal 12,2),
EmpresaId (FK), CreatedAt, UpdatedAt, SyncedAt?, DeletedAt?
Regra: TipoCobranca=PorHora exige ValorHora; Empreitada exige ValorEmpreitada
```

#### `Atendimento`
```
Id, Uuid, DataRegistro, Status (enum string: Pendente|Concluido|Cancelado),
ValorTotal (decimal 12,2 — calculado),
EmpresaId (FK), UsuarioId (FK — agente que registrou), ClienteId (FK),
CreatedAt, UpdatedAt, SyncedAt?, DeletedAt?
```

#### `ItemProduto`
```
Id, Uuid, Quantidade, PrecoUnitario (snapshot), Subtotal,
AtendimentoId (FK), ProdutoId (FK),
CreatedAt, UpdatedAt, SyncedAt?, DeletedAt?
Subtotal = Quantidade × PrecoUnitario
```

#### `ItemServico`
```
Id, Uuid, Quantidade, PrecoUnitario (snapshot), Subtotal,
AtendimentoId (FK), ServicoId (FK),
CreatedAt, UpdatedAt, SyncedAt?, DeletedAt?
Subtotal = ValorEmpreitada (se Empreitada) | Quantidade × ValorHora (se PorHora)
```

### 3.3 Índices relevantes

| Tabela | Índice | Tipo |
|--------|--------|------|
| Usuarios | Email | Único |
| Clientes | (EmpresaId, Cpf) | Único composto |
| Clientes | Uuid | Único |
| Configuracoes | EmpresaId | Único |
| Produtos | Uuid | Único |
| Servicos | Uuid | Único |
| Atendimentos | Uuid | Único |
| ItemProdutos | Uuid | Único |
| ItemServicos | Uuid | Único |

### 3.4 Campos offline-first
Entidades manipuladas pelo Mobile possuem:
- `Uuid` — gerado no dispositivo, identifica o registro antes da sincronização
- `SyncedAt?` — null = ainda não sincronizado
- `DeletedAt?` — soft delete, necessário para comunicar deleções na sincronização

---

## 4. Autenticação e Autorização

### JWT
```
Claims: sub (usuarioId), email, jti (único por token),
        empresaId, perfil
Algoritmo: HMAC-SHA256
Expiração: 30 dias (43200 minutos, DEC-50); desativar o usuário revoga antes
ClockSkew: 2 minutos
```

### Fluxo de registro (Opção A — MVP)
```
POST /api/auth/register
  → Cria Empresa (com NomeEmpresa do request)
  → Cria Usuario (Perfil=Dono, EmpresaId)
  → Cria Configuracao padrão (TipoOperacao=Servico, EmpresaId — DEC-15)
```

---

## 5. Padrões de Código

### Nomenclatura
- Entidades: singular PascalCase (`Cliente`, `ItemProduto`)
- DbSets: plural (`Clientes`, `ItemProdutos`)
- Interfaces: prefixo `I` (`IClienteService`, `IClienteRepository`)
- Enums: em pasta `Enums/`, salvos como string no banco via `HasConversion<string>()`
- DTOs: sufixo do propósito (`ClienteCreateRequest`, `ClienteResponse`)

### Enums existentes
```csharp
// Enums/PerfilUsuario.cs
public enum PerfilUsuario { Nenhum, Dono, Agente } // Nenhum = 0 evita cair em Dono por engano

// Enums/TipoCobranca.cs
public enum TipoCobranca { PorHora, Empreitada }
```

### Outros enums (já existentes, persistidos como string)
```csharp
// Enums/TipoOperacao.cs — Configuracao.TipoOperacao (DEC-08)
public enum TipoOperacao { Venda, Servico, Hibrido }

// Enums/StatusAtendimento.cs — Atendimento.Status (DEC-08)
public enum StatusAtendimento { Pendente, Concluido, Cancelado }

// Também em Enums/: ModoAgendaAgente (DEC-27) e StatusOrcamento (DEC-16)
```

### Resposta padrão da API
```csharp
public sealed class ApiResponse
{
    public bool Success { get; set; }
    public string Message { get; set; }
    public object? Data { get; set; }
    public IReadOnlyList<string> Errors { get; set; }
}
```

### Estrutura de pastas (Backend)
```
MicroERP.Api/
├── Controllers/
├── Data/
│   └── AppDbContext.cs
├── DTOs/
├── Enums/
├── Migrations/
├── Models/
├── Repositories/
│   └── Interfaces/
└── Services/
    ├── Exceptions/
    └── Interfaces/
```

---

## 6. Módulo de IA (Python + FastAPI) — design original, obsoleto (ver DEC-21)

> **Obsoleto:** esta seção descreve o design original planejado. A DEC-21 resolveu essa decisão em favor de a IA rodar **dentro do backend C#**, via SDK oficial da Anthropic — não como serviço Python/FastAPI separado. Mantida como histórico.

### Princípios
- IA nativa ao produto — não configurável pelo cliente
- Isolamento via `empresaId` em toda query — nunca mistura dados
- Somente leitura no MVP — nunca altera dados
- Dados sensíveis mascarados antes de enviar ao modelo (CPF, etc.)
- SQL livre gerado pelo modelo não é permitido — apenas funções controladas

### Integração com Backend C# (planejada, obsoleta)
- Valida o mesmo JWT gerado pelo backend C#
- `empresaId` sempre extraído do token, nunca do body
- Comunicação via HTTP direto com Anthropic Claude (sem SDK comunitário)

### Arquitetura interna (planejada, obsoleta)
```
FastAPI → AgentRunner → ILLMProvider (Anthropic)
                     → IToolRegistry (funções de leitura controladas)
                     → SystemPromptBuilder
                     → ITokenBudgetGuard
```

---

## 7. Sincronização Mobile

### Endpoints (KAN-60, implementados)
```
GET  /api/sync/carga?ultimaSincronizacao={datetime}
     → Retorna: clientes, produtos, serviços atualizados desde a data
       (o mobile chama sem o parâmetro — Carga completa, DEC-33),
       configuração da empresa, e orçamentos (SyncCargaResponse.Orcamentos,
       commit 5e82411)
     → Não inclui a agenda — ver delta abaixo

POST /api/sync/descarga
     → Recebe: atendimentos offline, novos clientes e serviços (com Uuid do
       device) e conclusões de atendimentos agendados (DEC-36, DEC-39);
       atendimento referencia cliente por ClienteId ou ClienteUuid
     → Retorna: ClientesSincronizados/AtendimentosSincronizados (uuids
       aceitos), ClientesMapeados (uuid → id) e Erros. Cada atendimento é
       tudo-ou-nada; rejeitados seguem pendentes no device (DEC-33)
```

### Consumo pelo app mobile (ver seção 11)
O app mobile implementou o ciclo Carga/Descarga contra esses endpoints, com dois deltas de backend identificados durante a construção (DEC-26, ver TASKS.md):
- A Carga não inclui a agenda — contornado no app com um passo `syncAgenda` separado (`GET /api/atendimento/agenda`).
- ~~Atendimento offline não referencia cliente criado offline~~ — resolvido pela DEC-33 (`ClienteUuid` + `ClientesMapeados`).

### Resolução de conflitos
- **Cliente:** última escrita por `UpdatedAt` prevalece
- **Atendimento:** Mobile é sempre fonte da verdade (criado offline)
- **Produto/Serviço:** servidor é sempre fonte da verdade (gerenciado pelo Web)

---

## 8. Banco de Dados

- **Provedor:** PostgreSQL no Supabase (plano Free, região East US / N. Virginia), ver DEC-32
- **ORM:** Entity Framework Core 10.0.14 (provider Npgsql 10.0.3), ver DEC-40
- **Migrations:** controladas via `dotnet ef migrations`
- **Estado:** `InitialCreate` única aplicada em 08/10/2026 (DEC-31); todas as migrations de `MicroERP.Api/Migrations` aplicadas no Supabase (última: `AddBloqueioLoginExclusaoLgpdDuracaoServico`, 11/11/2026)
- **Secrets:** connection string em `appsettings.Development.json` (gitignored)

### DeleteBehavior
- `Empresa → Usuario`: Cascade
- `Empresa → Configuracao`: Cascade
- `Atendimento → ItemProduto`: Restrict
- `Atendimento → ItemServico`: Restrict
- `Produto → ItemProduto`: Restrict
- `Servico → ItemServico`: Restrict

---

## 9. Camada de Métricas (DEC-20)

Camada determinística de agregações (C#/SQL, sem IA), implementada como parte do backend Controllers → Services → Repositories descrito na seção 2. É a mesma fonte de dados usada tanto pelos dashboards/gráficos quanto pela futura interpretação da IA (seção 6) — nunca dados brutos enviados ao modelo.

### Endpoints (Fase 1 — KAN-77, commit `87f54e6`)
```
GET /api/metrics/vendas
     → Produto mais vendido (qtd e receita), ticket médio, receita por período
     → KAN-78 — concluído

GET /api/metrics/servicos
     → Receita por tipo de serviço
     → Horas e receita por hora por serviço (`Servico.DuracaoMinutos`, DEC-45)
     → KAN-79 — parcial: margem/hora e tempo médio adiados (dependem de
       Custo/DEC-19/KAN-72)

GET /api/metrics/estoque
     → Giro de estoque, produtos parados (>30 dias), ruptura iminente (≤7 dias)
     → KAN-80 — concluído

GET /api/metrics/dashboard
     → Agregador dos três blocos acima num único payload
     → KAN-81 — concluído
     → ?blocos=estoque,vendas (KAN-125): only the requested blocks are computed
       (rentabilidade, vendas, servicos, estoque) and the others come as null;
       without the parameter, all of them; an unknown block returns 400
```

### Camadas envolvidas
`MetricasController` → `MetricasService`/`IMetricasService` → `MetricasRepository`/`IMetricasRepository`, com DTOs próprios (`MetricasVendasResponse`, `MetricasServicosResponse`, `MetricasEstoqueResponse`, `DashboardResponse`). Segue os mesmos padrões da seção 2 (DI via interface, `AddScoped`).

### Regras de negócio aplicadas
- Multi-tenant: toda query filtra por `EmpresaId` + `DeletedAt == null`, com join via `Atendimento` (pois `ItemProduto`/`ItemServico` não têm `EmpresaId` próprio).
- Receita conta apenas atendimentos com `Status = Concluido`; movimentação de estoque conta itens de atendimentos com `Status != Cancelado`.
- Bloco Vendas soma `ItemProduto.Subtotal`; bloco Serviços soma `ItemServico.Subtotal` — nunca o `ValorTotal` do `Atendimento`, para não duplicar receita entre os blocos (concretiza a separação venda/serviço da DEC-15).
- Joins com `Produtos`/`Servicos` também filtram `DeletedAt == null`, evitando que catálogo soft-deletado entre nas somas.
- Stock-out forecast (KAN-125): the days of the period are counted by its duration (`Ceiling((ate - de).TotalDays)`, at least 1), because the web sends `ate` as the end of the day. "Produto parado" still counts 30 days back from `ate` or from now, whichever comes first.

---

## 10. Frontend Web (Módulo Dono)

Front web do perfil Dono, em `web/` no monorepo `Agesto-Platform/Agesto`. Consome a API C# via HTTPS+JWT (seção 1). Design original aprovado a partir do protótipo `web-dono.html` — web é a plataforma **analítica** (gráficos, margem, rankings), em contraste com o mobile, que é **action-first** para o agente em campo (ver identidade de design: azul `#2B4ACB` para marca/ação, verde `#0E9E63` para sucesso/margem/lucro, tema claro, serif Georgia opcional só nos números de dinheiro).

### Stack
- **Vite + React 19 + TypeScript**
- **Tailwind CSS v4** — config CSS-first via `@theme` em `src/styles/tokens.css`, tokens portados do protótipo aprovado
- **React Router** (`react-router-dom` em `7.18.5` por segurança — advisory de modo RSC aceito, não usado no projeto)
- **TanStack Query** — todo dado de servidor (fetch, cache, invalidação)
- **MSW (Mock Service Worker)** — mock stateful da API para desenvolvimento local sem backend; liga/desliga via `VITE_USE_MOCKS` (`false` em produção)
- **Leaflet** — mapa da agenda, carregado sob demanda (DEC-38)
- **Recharts** — gráficos do dashboard
- **oxlint** — lint

### Arquitetura de pastas e camadas
```
web/src/
├── features/<nome>/     → cada recurso de negócio (Clientes, Produtos, Serviços,
│                           Agenda, Orçamentos, Atendimentos, Configuração)
├── components/ui/       → kit reutilizável: Drawer (slide-over), DataTable,
│                           ConfirmDialog, TextField/NumberField/SelectField,
│                           Toast, Card, Kpi, Money, Pill, RankBar, Alert
├── lib/api.ts            → desembrulha o envelope ApiResponse, injeta Bearer, trata 401
├── lib/resource.ts       → fábrica createResource (list/create/update/delete
│                           com invalidação automática do TanStack Query)
├── types/api.ts          → tipos espelhando os DTOs reais da API (camelCase)
└── mocks/lib/http.ts     → mock stateful (makeStore + crudHandlers)
```

### Decisões de UX/arquitetura
- **Formulários em drawer lateral (slide-over)**, não modal central nem página cheia — mantém a lista visível durante a edição.
- **Costura mock↔API real:** `VITE_USE_MOCKS=true|false` liga/desliga o MSW; desligar aponta para a API real via `VITE_API_BASE_URL`, sem mudar código de feature.
- **Delta do Atendimento resolvido no front:** `GET /api/atendimento` devolve o `AtendimentoResponse` real (só `clienteId`, sem nome); o nome do cliente é resolvido no front juntando com a lista de clientes já carregada. Encerrou o formato fictício "AtendimentoResumo" que existia na apresentação.
- **Fewer and smaller requests (KAN-125):** the period sent to the dashboard ends at the end of today (`lib/period.ts`), so the URL stays the same all day and the browser reuses the CORS preflight. The Visão geral reads `GET /api/atendimento/proximo` instead of the month's agenda. Produtos and Serviços ask the dashboard only for their blocks (`useDashboard(period, blocos)`) and reuse the full dashboard when it is already cached. Every item added to an atendimento goes through one `POST /api/atendimento/{id}/itens` (`useAddItens`).
- **Read alerts in the bell (KAN-126):** `layout/avisosLidos.ts` keeps in `localStorage`, per user, which alerts of the top-bar bell were marked as read (atendimento id and date only). The badge counts only the unread ones. Marking as read does not change the atendimento and does not follow the user to another device; an alert counts again when the atendimento is rescheduled or moves from today to overdue.

Ver DEC-25 em `DECISIONS.md` para o histórico completo da decisão, e TASKS.md (seção "Frontend Web") para a tabela de tasks/commits e pendências (testes de componente, lazy-load do Recharts).

---

## 11. Mobile (App do Agente)

App mobile do agente de campo, em `mobile/` no monorepo `Agesto-Platform/Agesto`. Consome a API C# via HTTPS+JWT (seção 1), com camada de persistência offline local. Design **action-first** — em contraste com o Web (seção 10), que é a plataforma analítica do dono — usando a mesma identidade visual base (azul `#243FA6`/`#2B4ACB`, verde `#12B886`/`#0E9E63`, tema claro). Ver DEC-26 em `DECISIONS.md` para o histórico completo da decisão.

### Stack
- **React Native + TypeScript**, via **Expo (prebuild)**
- **Expo Router** — navegação, incluindo tab bar (Início/Agenda/Atendimentos/Clientes/Mais)
- **theme + StyleSheet** — estilização tipada, tokens do protótipo (não NativeWind)
- **expo-sqlite** — persistência offline no device, atrás da interface `LocalDb`, com adapter em memória para Web/testes
- **expo-secure-store** (device) / `localStorage` (web) — armazenamento do token JWT, com split por plataforma
- **Camada de mock em código** (`config.useMocks`) — análoga ao `VITE_USE_MOCKS` do web (DEC-25)
- **Jest (jest-expo)** — 119 testes no CI da `develop` (11/11/2026), cobrindo dados, sincronização e regras do app

### Arquitetura de pastas e camadas
```
mobile/src/
├── db/
│   ├── types.ts          → interface LocalDb (contrato único de persistência)
│   ├── index.native.ts   → adapter expo-sqlite (device)
│   └── index.ts          → adapter em memória (Expo Web / Jest)
├── sync/                 → Carga e Descarga (POST/GET contra /api/sync/*),
│                           incluindo o passo syncAgenda (ver seção 7)
├── lib/                  → cliente de API (envelope + 401), utilidades
├── auth/                 → login, guarda de rota, sessão (src/lib/session.ts)
├── app/                  → rotas do Expo Router
├── features/             → telas de negócio (Home, Agenda, Registrar Atendimento,
│                           Clientes, Mais)
└── ui/                   → tema (cores, tipografia) + componentes StyleSheet
```

### Ciclo offline Carga/Descarga
1. **Login** — autenticação JWT contra `/api/auth/login`; token guardado via `expo-secure-store`/`localStorage`.
2. **Carga** — sempre completa (DEC-33); popula o banco local com clientes, produtos, serviços e configuração (`GET /api/sync/carga`), mais orçamentos (`SyncCargaResponse.Orcamentos`), que o app ainda não armazena nem exibe. Um passo adicional `syncAgenda` busca e cacheia `GET /api/atendimento/agenda` separadamente, pois a Carga não inclui a agenda (delta de backend, ver seção 7 e DEC-17).
3. **Uso offline** — Home action-first (CTA Registrar + agenda do dia Próximo/Ainda hoje); registrar atendimento (cliente + itens de catálogo por quantidade + status) grava localmente como pendente; cadastro rápido de cliente offline grava como `PendingCliente`.
4. **Descarga** — empurra clientes e atendimentos pendentes para `POST /api/sync/descarga`; marca como sincronizados só os uuids que o servidor confirmou (os rejeitados seguem pendentes) e religa atendimentos de clientes criados offline ao id do servidor (DEC-33). O botão Sincronizar faz Descarga seguida de Carga + agenda. O app também sincroniza sozinho ao abrir, ao voltar para ele e quando a internet volta (I5): com algo pendente envia logo, sem nada pendente só se a última foi há mais de 5 minutos, e nunca com a tela de registrar ou de cliente aberta, para não enviar uma correção pela metade. Uma sincronização por vez (`sincronizarUmaVez`), e as telas abertas recarregam ao terminar. Aba "Mais" mostra status de sync (pendentes, última sincronização, botão Sincronizar) e logout.

### Limitações conhecidas (ver DEC-26 e TASKS.md)
- Consulta de histórico de atendimentos próprios não foi implementada nesta fase (fora do escopo de mob-01 a mob-07).
- Rota do dia pelo endereço já existe (DEC-37); a otimização por proximidade ("Otimizar dia") ainda não.
- Teste de componente React Native (`@testing-library/react-native`) foi adiado por incompatibilidade de versão (lib v14 + jest-expo + React 19).

### Verificação
O ciclo foi validado no **Expo Web**, sem device Android/iOS físico nesta fase. O `LocalDb` atrás de interface permite usar adapter em memória no Web/testes. No CI da `develop` (11/11/2026): typecheck, lint e 119 testes Jest verdes. A validação em dispositivo físico permanece pendente.

## 12. Design system (KAN-41)

Um só sistema para o painel web e o app: paleta **Azul petróleo** (`#1D4E6B`) e fonte **Geist**, cada um com tema claro e escuro.

### Onde vivem os tokens

| Plataforma | Arquivo | Como troca de modo |
|---|---|---|
| Web | `web/src/styles/tokens.css` (papéis em CSS, expostos ao Tailwind v4 pelo `@theme inline`) | `data-palette` e `data-mode` no `<html>`; segue o sistema até a pessoa escolher em "Aparência" (`web/public/tema.js`, `web/src/theme/theme.ts`) |
| App | `mobile/src/ui/theme.ts` (`coresClaras`, `coresEscuras`, `font`, `radius`, `space`) | segue o sistema do aparelho (`userInterfaceStyle: automatic`) |

O web tem ainda as paletas opcionais Marinho + Vermelho e Oceano (DEC-51); o app usa só a Azul petróleo.

### Papéis de cor

| Papel | Web | App | Claro | Escuro |
|---|---|---|---|---|
| Fundo da tela | `--shell` | `bg` | `#F8F9FA` | `#0E171F` |
| Cartão, cabeçalho, abas | `--surface` | `surface` | `#FFFFFF` | `#121C24` |
| Campo, área recuada | `--hover` | `surface2` | `#F1F3F5` | `#1B2A35` |
| Texto | `--ink` / `--ink-2` / `--ink-3` | `ink` / `ink2` / `ink3` | `#141F29` / `#3A4753` / `#5D6974` | `#EEF2F5` / `#B3C0CB` / `#8A97A1` |
| Divisória | `--line` | `line` | `#E3E8EC` | `#1F2E3A` |
| Ação (botão, item ativo) | `--brand` | `brand` | `#1D4E6B` | `#8DB6D0` |
| Texto sobre a ação | `--brand-ink` | `onBrand` | `#FFFFFF` | `#071722` |
| Selecionado | `--selected` | `brandSoft` | `#ECF1F5` | `#1D3344` |
| Texto em petróleo | `--brand-hover` | `brandInk` | `#163E56` | `#A9C9DD` |
| Concluído / ok | `--ok-ink` + `--ok-bg` | `good` + `goodSoft` | `#2B6E50` + `#EAF3EE` | `#9FD8BC` + `#123327` |
| Pendente / atenção | `--warn-ink` + `--warn-bg` | `warn` + `warnSoft` | `#8A5A10` + `#F8F0E1` | `#F0C878` + `#3A2E16` |
| Cancelado / erro | `--neg-ink` + `--neg-bg` | `bad` + `badSoft` | `#A8352E` + `#FBECEA` | `#F7A9A6` + `#43181A` |

Só no app: `ink4` (ícone e placeholder), `line2` (divisória leve), `brandLine` (borda em petróleo) e `hero`, `onHero`, `onHeroSoft`, `heroControl` (área grande pintada com a marca, como o cartão "Registrar atendimento"; no escuro ela usa o petróleo escuro `#17324A`, porque a marca clara em área grande ofusca). Só no web: `--canvas`, `--line-strong`, `--accent*`, `--signal*`, `--info*`, `--chart*`, `--focus`, `--selection` e as cores do logo e do mascote.

**Paridade:** `mobile/src/ui/theme.test.ts` lê o `tokens.css` e falha se uma cor da tabela acima divergir entre web e app. Para mudar uma cor, mude nos dois arquivos.

### Regras

- Uma cor só para agir (`brand`); verde, âmbar e vermelho aparecem só em selos e avisos de estado.
- Texto `ink` a `ink3` passa AA (4,5:1) sobre o fundo e o cartão nos dois modos; `ink4` não é para texto.
- Sobre `brand`, sempre `onBrand`; nunca `#fff` fixo, porque no escuro a marca é clara.
- Nada de cor fixa nas telas: o web usa as classes do Tailwind (`bg-surface`, `text-ink-2`…) e o app usa `criarEstilos((cores) => …)` e `useCores()`.

### Tipografia, forma e movimento

- **Geist** nos dois: web pela fonte variável servida pelo próprio app; app por `@expo-google-fonts/geist`, uma família por peso (`font.regular`, `medium`, `semibold`, `bold`), porque no Android o `fontWeight` não escolhe o arquivo.
- **Raio:** web `--radius-card` 12, `--radius-ctl` 8, `--radius-pill` 999 (e 20/14 para a moldura do painel); app `radius.card` 16, `radius.sm` 12, `radius.pill` 999. O app usa cantos maiores por ser tocado com o dedo.
- **Espaço:** base 4 nos dois (escala do Tailwind no web, `space(n)` no app).
- **Movimento (web):** `--ease-out` `cubic-bezier(0.23, 1, 0.32, 1)` na entrada e `--ease-in-out` nas trocas.

### Componentes

- **Web** (`web/src/components/ui`): `Button`, `Card`, `Pill`, `Alert`, `Empty`, `Kpi`, `Money`, `PageHead`, `Search`, `Seg`, `Switch`, `Tabs`, `DataTable`, `CarregarMais`, `Drawer`, `ConfirmDialog`, `toast` e os campos em `fields/`; marca em `Logo.tsx` (símbolo Bloco).
- **App** (`mobile/src/ui`): `Screen` (fundo e área segura), `JobCard`, `CampoBusca`, `Stepper`, `ValorEditavel` e `confirmar`.
- **Ícones do APK:** gerados do símbolo Bloco por `mobile/scripts/gerar-icones.py` (KAN-21).
