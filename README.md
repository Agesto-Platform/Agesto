# Agesto

**ERP para prestadores de serviço autônomos** — orçamento, agenda, execução e cobrança em um fluxo só, feito para uso em campo.

> Nome de *agere* (agir/operar) + *gestio* (gestão). Antes chamado "Micro-ERP Auto".

![.NET](https://img.shields.io/badge/.NET-10.0-512BD4)
![EF Core](https://img.shields.io/badge/EF%20Core-10.0-512BD4)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-Npgsql-336791)
![Backend tests](https://img.shields.io/badge/backend%20tests-346%20passing-2EA043)
![Web tests](https://img.shields.io/badge/web%20tests-80%20passing-2EA043)
![Mobile tests](https://img.shields.io/badge/mobile%20tests-119%20passing-2EA043)
![License](https://img.shields.io/badge/license-PolyForm%20Noncommercial-orange)

---

## O problema

A maioria dos ERPs é feita para média/grande empresa — cara e complexa. O prestador de serviço autônomo (técnico de ar-condicionado, instalador, eletricista) acaba gerindo o negócio no papel ou em planilhas. O Agesto entrega o essencial, pensado para quem trabalha **em campo, muitas vezes sem internet**.

## Foco do produto

A espinha é o ciclo de vida do serviço:

```
Orçamento  →  Agendamento  →  Atendimento (execução)  →  Cobrança
```

Venda de produtos existe como recurso secundário ("plus"), habilitado conforme o modo de operação da empresa (Serviço, Venda ou Híbrido).

## Destaques técnicos

- **Multi-tenant** — isolamento por `EmpresaId` derivado do JWT (nunca do body); toda query filtra por empresa.
- **Offline-first** — o app de campo opera sem rede; sincronização por *Carga/Descarga*, com cliente novo criado no aparelho por UUID, envio por atendimento e pendências preservadas quando algo falha (DEC-33).
- **Camada de métricas determinística** — números (receita, margem, estoque) são agregados no banco; a **IA nativa** apenas interpreta esses números, nunca os calcula.
- **Margem por atendimento** — custo preenchível pelo prestador; `Margem = ValorTotal − CustoTotal`.
- **Conversão transacional** de orçamento em atendimento (baixa de estoque só na conversão).
- **Soft delete** em todo o domínio (`DeletedAt`), nunca DELETE físico.

## Arquitetura

```
Controller  →  Service (interface)  →  Repository (interface)  →  AppDbContext (EF Core)
```

- Camadas `sealed`, injeção por interface (`AddScoped`).
- Envelope de resposta padronizado `ApiResponse { Success, Message, Data, Errors }`.
- Enums persistidos como string (`HasConversion<string>()`).

| Camada | Tecnologia |
|--------|-----------|
| Backend | C# ASP.NET Core .NET 10 + Entity Framework Core 10 |
| Banco | PostgreSQL (Npgsql) |
| IA | Embutida no backend C# (SDK oficial da Anthropic, Claude Haiku 5.5), em teste desde 10/11/2026 (DEC-21) |
| Web (dono) | React 19 + TypeScript + Vite + Tailwind + TanStack Query |
| Mobile (agente de campo) | React Native + Expo + SQLite, offline-first |
| Auth | JWT multi-tenant (claims `empresaId`, `sub`, `perfil`), revalidado no banco a cada requisição |
| Testes | xUnit + Moq + EF Core InMemory/Sqlite · Vitest (web) · Jest (mobile) |
| Hospedagem | API no Render · PostgreSQL no Supabase (N. Virginia) · Web na Cloudflare Pages (DEC-32) |

## Status

> MVP em produção: API, banco e web reais, com os mocks desligados no web e no app. A `main` é a produção: Render e Cloudflare Pages publicam a `main` depois que o CI passa; a `develop` é integração e teste local (DEC-41). A `main` só recebe mudanças por promoções da `develop` (PRs `release: … (develop → main)`).

| Área | Estado |
|------|--------|
| Backend (domínio do prestador) | 🟢 Em produção no .NET 10 (DEC-40) — **346 testes passando** (CI da `develop`, 11/11/2026) |
| Infraestrutura | 🟢 Render + Supabase + Cloudflare Pages, deploy guiado pelo CI (DEC-32); processo em [`deploy/README.md`](deploy/README.md) |
| Segurança | 🟢 Auditoria aplicada e validada em produção: rate limit, cadastro fechado, revogação de token, RLS e LGPD de clientes (DEC-34); bloqueio da conta após senhas erradas (DEC-43) e exclusão de conta com anonimização (DEC-44) |
| Camada de métricas + rentabilidade | 🟢 Implementada |
| Orçamento / Agendamento / Margem | 🟢 Implementados |
| Usuários agentes e responsável do atendimento | 🟢 Gestão pelo Dono no web, convite por email para criar a senha (DEC-35, DEC-55) |
| Serviço cadastrado pelo app | 🟢 Agente cria offline, Dono revisa no web (DEC-36) |
| Rota e mapa | 🟢 Fase 1: rota do dia no Google Maps e mapa da agenda no web (DEC-37 e DEC-38) |
| IA nativa (insights e chat do Agente) | 🟡 Em produção para teste, fora do lançamento (DEC-21, DEC-46) |
| Área de superadmin (`/admin`) | 🟢 Equipe do Agesto gerencia empresas, usuários e equipe, com auditoria (DEC-52) |
| Frontend Web | 🟢 Em produção contra a API real — **80 testes** |
| Mobile | 🟢 Offline-first contra a API real, atendimento no nível do web (DEC-39) — **119 testes** |

**Próximos passos:** backup automático do banco; verificação de email antes de reabrir o cadastro; "Otimizar dia" (fase 2 da rota). Lista completa em [`docs/project/TASKS.md`](docs/project/TASKS.md).

## Documentação e contribuição

- [Visão e documentação de produto](docs/project/README.md)
- [Como contribuir](CONTRIBUTING.md)
- [Regras para agentes e automações](AGENTS.md)

O fluxo da equipe é `feature/* → develop → main`. Alterações entram por pull request e `main` recebe apenas marcos revisados com as verificações relevantes verdes.

## Rodando o backend

> Pré-requisitos: .NET 10 SDK e um PostgreSQL acessível.
>
> The full local guide (Postgres, API, web and mobile against a local database) is [`deploy/README.md` §8](deploy/README.md#8-ambiente-local-testar-a-develop). The web and the app have their own guides: [`web/README.md`](web/README.md) and [`mobile/README.md`](mobile/README.md).

```bash
git clone https://github.com/Agesto-Platform/Agesto.git
cd Agesto
docker compose up -d        # local Postgres on localhost:5433 (user, password and database "agesto")
cd MicroERP.Api

# configurar segredos locais (NÃO versionados)
cp appsettings.Development.json.example appsettings.Development.json
# editar: connection string do Postgres + uma chave JWT (mín. 32 bytes)
# to create the first company, also set "Auth": { "RegistrationKey": "<any local value>" }
# (without it, POST /api/auth/register answers 404); see deploy/README.md §8

dotnet tool install -g dotnet-ef   # uma vez; versão 10.x
dotnet ef database update   # cria o schema
dotnet run                  # Swagger em http://localhost:5xxx/swagger
```

Rodar os testes (from the repository root, where the `.sln` is):

```bash
cd ..
dotnet test MicroERP.sln
```

## Licença

**PolyForm Noncommercial 1.0.0** — o código pode ser lido, estudado e usado para fins **não comerciais** (estudo, pesquisa, avaliação). O uso comercial é reservado ao autor. Veja [`LICENSE`](LICENSE).

> Os identificadores internos ainda usam o namespace `MicroERP.*` (nome anterior do projeto); a renomeação para `Agesto.*` é um refactor mecânico adiado de propósito.

## Origem

O projeto começou como um trabalho acadêmico e evoluiu para um produto em desenvolvimento pela equipe fundadora: **Davi Gomes Rocha** (Founder e Product Owner), **Depowo** (Cofounder, foco inicial em infraestrutura) e **ghzpro034** (Cofounder, atuação generalista). A governança técnica usa a organização [`Agesto-Platform`](https://github.com/Agesto-Platform) e o time `Core`.
