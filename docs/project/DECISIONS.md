# Agesto — Decisões Arquiteturais

> Antes chamado "Micro-ERP Auto" (renomeado em 04/08/2026, ver DEC-24).

> Este documento registra decisões importantes tomadas durante o desenvolvimento, o raciocínio por trás de cada uma, e o que foi descartado. O objetivo é evitar que decisões já tomadas sejam reabertas sem contexto.

---

## DEC-01 — Entidade `Empresa` como tenant do sistema

**Status:** Decidido — implementado (commit `c48dbca`)

**Decisão:** O isolamento multi-tenant usa `EmpresaId`, não `UsuarioId`.

**Contexto:** O modelo inicial usava `UsuarioId` como isolamento — cada usuário era um silo independente. Isso conflitava com o requisito de múltiplos agentes por microempreendedor: dois agentes da mesma empresa não conseguiam compartilhar clientes, estoque ou ver o dashboard consolidado.

**Alternativas descartadas:**
- Manter `UsuarioId` como tenant → inviabiliza o modelo de agentes em campo
- Usar `Tenant` como nome → termo técnico em inglês, menos claro para o time brasileiro

**Impacto:** Todas as entidades operacionais (`Cliente`, `Produto`, `Servico`, `Atendimento`, `Configuracao`) filtram por `EmpresaId`. `Atendimento` mantém `UsuarioId` adicionalmente para saber qual agente registrou.

---

## DEC-02 — Registro cria Empresa + Usuario + Configuracao automaticamente (Opção A)

**Status:** Decidido — implementado

**Decisão:** O endpoint `POST /api/auth/register` cria os três recursos automaticamente. O primeiro usuário é sempre `Perfil = Dono`.

**Contexto:** Existiam duas opções:
- **Opção A:** Registro cria tudo automaticamente (simples, sem tela extra)
- **Opção B:** Fluxo separado — primeiro cria Empresa, depois cria Usuários

**Alternativa descartada:**
- Opção B → mais robusto mas complexo demais para o MVP

**Consequência:** O nome da empresa é informado no momento do registro via campo `NomeEmpresa` no `AuthRegisterRequest`. O dono pode editar depois nas configurações.

---

## DEC-03 — Módulo de IA nativo ao produto (não BYOK)

**Status:** Decidido após reunião pós-CP III

**Decisão:** A IA é uma feature nativa do produto. O sistema mantém a chave da API de IA (Anthropic Claude). O cliente não configura nem paga separadamente pela IA.

**Contexto:** Houve conflito de visão entre dois membros do time:
- **BYOK (Bring Your Own Key):** cliente traz o próprio token — adotado inicialmente pelo Tech Lead
- **IA nativa:** sistema controla a chave, IA é parte do produto — proposto pelo Diego

**Alternativa descartada:**
- BYOK → descartado na reunião pós-CP III. Os campos `AiProvider`, `AiApiKey` e `AiEnabled` que foram commitados em `Configuracao` foram removidos no commit `3b5c540`.

**Implicações:**
- O time (como empresa) é o operador LGPD perante o provedor de IA
- Requer controle de custo por empresa (futuro: `TenantUsage`)
- Dados sensíveis devem ser mascarados antes de enviar ao modelo
- Isolamento via `empresaId` obrigatório em todas as queries da IA

---

## DEC-04 — Empreitada ignora Quantidade no cálculo do Subtotal

**Status:** Decidido — implementado (commit `KAN-62`)

**Decisão:** Serviços do tipo `Empreitada` têm `Subtotal = ValorEmpreitada` fixo. `Quantidade` é ignorada no cálculo.

**Contexto:** Discutido se quantidade faria sentido em empreitada (ex: 2 instalações de AC). Conclusão: se o cliente quer múltiplas unidades, o agente adiciona múltiplos `ItemServico` separados — um por serviço. Usar quantidade em empreitada seria gambiarra.

**Exemplo prático:**
```
Técnico instala 2 aparelhos de AC (R$600/máquina):
→ Adiciona ItemServico "Instalação AC" × 1 → Subtotal: R$600
→ Adiciona ItemServico "Instalação AC" × 1 → Subtotal: R$600
→ ValorTotal do Atendimento: R$1.200
```

> **Atualizado pela DEC-23:** o catálogo (`ValorEmpreitada`) passa a ser apenas o valor sugerido/pré-preenchido; o prestador pode ajustar no momento do atendimento. A regra de não multiplicar por `Quantidade` continua sendo o comportamento default.

---

## DEC-05 — PrecoUnitario capturado no momento da venda (snapshot)

**Status:** Decidido — implementado

**Decisão:** `ItemProduto.PrecoUnitario` e `ItemServico.PrecoUnitario` armazenam o preço no momento da venda, não uma referência ao preço atual.

**Motivo:** Protege o histórico financeiro contra reajustes futuros. Se um produto custava R$10 e foi reajustado para R$15, vendas passadas continuam corretas.

**Atenção:** O `UpdateAsync` dos ItemServices **não deve** sobrescrever `PrecoUnitario` com o valor atual do produto/serviço. Apenas `Quantidade` e `Subtotal` são recalculados.

> **Atualizado pela DEC-23:** o snapshot continua valendo — o valor fica congelado no histórico — mas agora ele é **digitado/editável no momento do atendimento**, não apenas herdado do catálogo. O catálogo vira sugestão/default.

---

## DEC-06 — Conflito de Cliente na sincronização: última escrita vence

**Status:** Decidido. **Update 10/12/2026 (DOC-02): not implemented, replaced by DEC-33.** The Descarga only imports new clients (an existing `Uuid` is just confirmed; a repeated CPF links to the existing client and the device's data is dropped), the app cannot edit a synced client, and a visit's completion follows the status (it only leaves `Pendente`), not `UpdatedAt`. If editing synced clients in the app is ever built, this decision has to be revisited.

**Decisão:** Quando o mesmo cliente é editado no Web e no Mobile offline simultaneamente, o registro com `UpdatedAt` mais recente prevalece.

**Motivo:** Solução mais simples e suficiente para o MVP. Evita lógica complexa de merge de conflitos.

**Limitação conhecida:** Em casos raros, uma edição válida pode ser sobrescrita. Aceitável para o público-alvo (microempreendedores com poucos agentes).

---

## DEC-07 — Configuracao é 1-para-1 com Empresa (não com Usuario)

**Status:** Decidido — implementado

**Decisão:** A `Configuracao` pertence à `Empresa`, não ao `Usuario`. Todos os agentes da mesma empresa operam sob a mesma configuração.

**Motivo:** `TipoOperacao` define como a empresa opera — não faz sentido cada agente ter uma configuração diferente.

**Futuro planejado:** Sistema de perfis por agente (ex: vendedor vs técnico), onde cada perfil pode ter permissões específicas. Não previsto para o MVP.

---

## DEC-08 — TipoOperacao e StatusAtendimento ainda são strings livres

**Status:** ✅ Resolvido — commit `2a7ad7f` (KAN-64)

**Situação:** Enums `TipoOperacao` e `StatusAtendimento` foram criados e aplicados nas entidades, DTOs e AppDbContext (commit `refactor(enums)` em 17/06/2026). A migration `ConvertEnumsToString` ficou pendente por falta do `dotnet ef` instalado na máquina.

**Resolução aplicada:** `dotnet ef` foi instalado e a migration `ConvertEnumsToString` foi gerada e aplicada (commit `2a7ad7f`), sincronizando o histórico do EF Core com o schema real.

**Enums criados:**
```csharp
// Enums/TipoOperacao.cs
public enum TipoOperacao { Venda, Servico, Hibrido }

// Enums/StatusAtendimento.cs
public enum StatusAtendimento { Pendente, Concluido, Cancelado }
```

---

## DEC-09 — Uuid como string (não Guid nativo)

**Status:** ✅ Resolvido — commit `3972f8d` (KAN-65)

**Decisão temporária (histórico):** Campos `Uuid` nas entidades offline-first eram `string` (36 chars).

**Motivo original:** Implementado antes da decisão ser revisada. PostgreSQL tem tipo `uuid` nativo mais eficiente.

**Resolução aplicada:** Campos `Uuid` convertidos de `string` para `Guid` nativo (`Guid.NewGuid()` como valor padrão), removido `HasMaxLength(36)` do AppDbContext, migration correspondente gerada e aplicada.

---

## DEC-10 — AuthService acessa DbContext diretamente (sem Repository)

**Status:** Débito técnico — baixa prioridade. `IUsuarioRepository` já existe (usado pelo `AtendimentoService`, DEC-35), mas o `AuthService` ainda acessa o `AppDbContext` direto (conferido em 21/10/2026)

**Decisão temporária:** `AuthService` é o único Service que acessa `AppDbContext` diretamente, sem passar por um Repository.

**Motivo:** Auth tem particularidades (criação encadeada de Empresa + Usuario + Configuracao) que tornam o Repository menos natural aqui.

**Ação planejada:** Criar `IUsuarioRepository` para padronizar com os demais Services. Baixa urgência.

**Update 10/12/2026 (COD-01, rule decided by Davi Oliveira):** the exception is no longer only `AuthService`. The rule is:
- **May use `AppDbContext` directly:** authentication and sessions (`AuthService`, `AdminAuthService`, `RedefinicaoSenhaService`, `ConviteService`), the platform area (`AdminEmpresaService`, `AssinaturaService`, `SuporteService`, `UsoIaService`) and background workers. They work across companies or on accounts, not on one company's operational data.
- **Must go through a repository:** any query on a company's operational data (clients, products, services, visits, quotes, items, settings). Every one of these queries filters `EmpresaId`.
- Moved in this change: the sync Carga and the Descarga checks now live in `SyncRepository` (the uuid lookups are the only queries that look at other companies, to refuse a uuid that already belongs to one, and they return only ids), and `OrcamentoService` checks the product and service through `IOrcamentoRepository`. Transactions go through the repository too.

---

## DEC-11 — Estoque integrado ao fluxo de vendas

**Status:** ✅ Resolvido — commit `fix(stock)` em 17/06/2026

**Situação anterior:** `ItemProdutoService.CreateAsync` não verificava nem decrementava `QuantidadeEstoque`. Soft delete não devolvia estoque.

**Correção aplicada:**
- `CreateAsync`: valida estoque suficiente (lança `EstoqueInsuficienteException`) e decrementa.
- `UpdateAsync`: calcula diferença entre quantidade nova e antiga, ajusta estoque.
- `DeleteAsync`: devolve quantidade ao estoque antes do soft delete.
- `ItemProdutoController`: captura `EstoqueInsuficienteException` e retorna HTTP 400.

**Complemento posterior:** cascade soft delete de itens e devolução de estoque ao deletar um `Atendimento` inteiro (commit `1b8b433`).

---

## DEC-12 — GitHub Education para branch protection

**Status:** ⚫ Obsoleto — superado pela DEC-29: o repositório é público na organização `Agesto-Platform` e o ruleset `Protected branches` está ativo em `develop` e `main` (conferido em 21/10/2026)

**Situação:** Branch protection rules requerem plano pago para repositórios privados. Atualmente commits diretos em `develop` são possíveis sem PR.

**Mitigação:** Acordo de processo — ninguém faz push direto em `develop` ou `main` sem aprovação de Davi Gomes ou Diego Mendes.

**Ação planejada:** Tech Lead solicitar GitHub Education Pack com email acadêmico da Uniube.

---

## DEC-13 — Versões do EF Core inconsistentes entre Api e Tests

**Status:** ✅ Resolvido — commit `29616ba` (KAN-66)

**Situação:** `MicroERP.Api` usava EF Core `8.0.4`, `MicroERP.Tests` usava `8.0.26`. Gerava warning MSB3277 no build.

**Risco:** Testes podiam esperar comportamento de `8.0.26` mas rodar com assembly `8.0.4`.

**Resolução aplicada:** Versões dos três pacotes (`EntityFrameworkCore`, `Relational`, `InMemory`) alinhadas em `8.0.11` em ambos os projetos. Build atual: 0 warnings, 0 erros.

---

## DEC-14 — Bug multi-tenant nos controllers legados (KAN-63)

**Status:** ✅ Resolvido — commits `abbcfa9` e `8305606` (KAN-63)

**Situação:** Após o refactor multi-tenant (KAN-56), Services e Repositories passaram a filtrar por `EmpresaId`, mas os controllers legados continuavam extraindo `usuarioId` (claim `sub`) e passando esse valor como se fosse `empresaId`.

**Impacto:** Quebra de isolamento multi-tenant. Antes da correção, "funcionava" apenas por coincidência quando `usuarioId == empresaId` (cenário de empresa única em dev). Em produção com múltiplos usuários por empresa, os dados de uma empresa poderiam vazar para outra.

**Controllers afetados:** `ClienteController`, `ProdutoController`, `ServicoController`, `AtendimentoController`, `ItemProdutoController`, `ItemServicoController`.

**Resolução aplicada:** Criado o helper `TryGetEmpresaId` (lendo a claim `empresaId`, emitida pelo `AuthService` no JWT) em `ApiControllerBase`, e todos os controllers afetados foram migrados para usá-lo no lugar de `TryGetUsuarioId`. O helper `TryGetUsuarioId` também foi extraído para `ApiControllerBase` (commit `0a9a74b`) e segue em uso onde o identificador do agente é necessário (ex: `Atendimento.UsuarioId`). `ConfiguracaoController` já nasceu correto e serviu de referência.

---

## DEC-15 — Novo foco: Prestador de Serviço em primeiro lugar

**Status:** Decidido — aprovado por Davi (pivô de produto)

**Decisão:** O produto muda de foco. Deixa de ser um ERP híbrido com peso igual entre venda e serviço, e passa a ser focado no Prestador de Serviço. A venda de produto vira secundária ("plus"), habilitada apenas conforme a `TipoOperacao` configurada pela empresa. O default de `TipoOperacao` passa de `Hibrido` para `Servico`. `Hibrido` e `Venda` continuam existindo para quem precisar deles.

**Contexto:** O produto nasceu com foco em nicho (instalador de AC), evoluindo depois para um modelo híbrido genérico. A decisão do pivô é tornar a espinha do produto o ciclo de vida do serviço — Orçamento → Agendamento → Execução (Atendimento) → Cobrança — em vez de tratar venda e serviço como iguais. O app precisa ser flexível para qualquer tipo de prestador, não só instalador de AC.

**Implicações:**
- O Kanban do protótipo mobile (Agendado → Hoje → Andamento → Concluído) deixa de ser apenas prototipagem visual e vira modelo de domínio real.
- Novas prioridades de MVP: Orçamento, Agenda e Rota (ver DEC-16 e DEC-17).
- `TipoOperacao = Venda` e `Hibrido` continuam suportados, mas não são mais o caminho principal do produto.

---

## DEC-16 — Orçamento como entidade separada do Atendimento

**Status:** ✅ Resolvido — implementado (commit `fffaba0`)

**Decisão:** `Orcamento` é um documento próprio, distinto de `Atendimento`. Não afeta estoque. Quando aprovado pelo cliente, converte-se em `Atendimento`.

**Contexto:** Discutida a alternativa de usar uma única entidade (`OrdemServico`) com um status que percorre Orçamento → ... → Concluído. Essa alternativa foi descartada para manter os relatórios financeiros limpos — um orçamento rejeitado não deve poluir dados de venda/estoque.

**Alternativas descartadas:**
- Entidade única `OrdemServico` com status progressivo → misturaria documentos que nunca viraram venda/serviço real com dados financeiros reais, complicando relatórios.

**Observação:** O aumento no número de entidades foi considerado aceitável pelo dono do produto (Davi), desde que bem organizado. Preferiu a separação clara entre "intenção" (orçamento) e "execução" (atendimento).

**Resolução aplicada:** Entidade `Orcamento` + `ItemOrcamento` criadas, com CRUD completo. Conversão transacional via `POST /api/orcamento/{id}/converter` — só converte se o orçamento estiver `Aprovado`, e a baixa de estoque acontece exclusivamente no momento da conversão (não na criação do orçamento). Commit `fffaba0`. `SyncCargaResponse.Orcamentos` também foi adicionado depois (commit `5e82411`), levando os orçamentos para o mobile na Carga do sync — a **descarga** (criar orçamento offline) segue em aberto, ver TASKS.md.

---

## DEC-17 — Agenda e Rota como prioridade; Cliente ganha Endereço

**Status:** 🟡 Parcialmente resolvido — endereço e agenda implementados (commits `da828bc`, `7007361`); lat/lng e rota do dia entregues depois pelas DEC-37 e DEC-38; falta "Otimizar dia" (fase 2)

**Decisão:** Agendamento de atendimentos e roteirização de campo passam a ser prioridades do MVP do prestador. A entidade `Cliente` precisa ganhar o campo `Endereco` (hoje só tem Nome, Telefone, CPF), com geolocalização (lat/lng) prevista para uma etapa futura.

**Contexto:** Um prestador de serviço de campo depende de saber onde e quando atender. Sem endereço estruturado no `Cliente`, não é possível montar agenda geolocalizada nem rota do dia.

**Implicações:**
- `Cliente.Endereco` precisa ser adicionado ao schema quando a feature for implementada.
- Lat/lng fica marcado como etapa futura, não obrigatória no primeiro corte.

**Resolução aplicada (parcial):**
- `Cliente` ganhou os campos `Logradouro`, `Numero`, `Bairro`, `Cidade`, `Cep` (commit `da828bc`).
- `Atendimento` ganhou `DataAgendada` e o endpoint `GET /api/atendimento/agenda`, com filtro por perfil (Agente vê só a própria agenda; Dono vê todas/filtra), viabilizado pelo novo helper `TryGetPerfil` em `ApiControllerBase` (commit `7007361`).
- Depois, o endpoint de agenda foi enriquecido para devolver `AgendaItemResponse` com nome/telefone/endereço do cliente e resumo do serviço, eliminando N+1 no consumo mobile (commit `5e82411`).
- **Pendente:** geolocalização e rota do dia foram entregues depois (DEC-37 e DEC-38); falta só a ordenação por proximidade ("Otimizar dia", fase 2).
- **Delta identificado no mobile (mob-04, ver DEC-26):** a Carga da sincronização não inclui a agenda; o app mobile precisou de um passo `syncAgenda` separado (`GET /api/atendimento/agenda` cacheado) como contorno. Idealmente a agenda entraria na Carga.

---

## DEC-18 — Item de atendimento generalizado: catálogo vs avulso

**Status:** ✅ Resolvido — implementado (commit `61a9c29`)

**Decisão:** O campo `ProdutoId` do item de atendimento passa a ser opcional (nullable). Se `ProdutoId` estiver preenchido, o item é de catálogo e **baixa estoque**. Se for nulo, o item é avulso — descrição livre (ex: "Cano PVC 50mm" comprado na hora na loja), **não baixa estoque**.

**Contexto:** Regra única e simples: o gatilho de baixa de estoque é a presença de `ProdutoId`, não o contexto de uso (venda ou serviço). Um produto de catálogo instalado num atendimento de serviço também baixa estoque, porque fisicamente saiu da prateleira — o mesmo vale tanto para venda quanto para serviço.

**Esclarecimento importante (para evitar confusão futura):** `Produto` está ligado a ESTOQUE, não a "venda". "Venda" é apenas um contexto de uso. São dois eixos independentes:
- (a) origem do item = `ProdutoId` preenchido (catálogo) vs avulso (descrição livre)
- (b) contexto de uso = `TipoOperacao` (Venda / Servico / Hibrido)

Um produto de catálogo pode viver nos dois contextos. A venda avulsa de produto no balcão é apenas uma capacidade habilitada pela `TipoOperacao`, não uma entidade diferente de produto.

**Implicações:**
- `ProdutoId` no item deixa de ser obrigatório no schema.
- A lógica de baixa/devolução de estoque (DEC-11) passa a checar `ProdutoId != null` como condição, e não mais assumir que todo item tem produto vinculado.

> **Nota (DEC-22):** o item avulso efêmero (sem entidade de catálogo) vale só para **produtos**. Para serviços não existe equivalente — serviço fora do catálogo vira cadastro rápido no catálogo, ver DEC-22.

**Resolução aplicada:** `ItemProduto.ProdutoId` tornado nullable, com novo campo `Descricao` para o item avulso; a regra de baixa/devolução de estoque passou a checar `ProdutoId != null`. Commit `61a9c29`.

---

## DEC-19 — Rastreio de custo por item e margem por atendimento

**Status:** ✅ Resolvido — implementado (commits `61a9c29`, `2b0d253`)

**Decisão:** Cada item do atendimento ganha um campo `Custo` (opcional, preenchido livremente pelo prestador). `Subtotal` (o que entra no `ValorTotal`, o que o cliente paga) e `Custo` (o que o prestador pagou) são campos independentes — o prestador escolhe qual preencher: se cobra o material do cliente, preenche `Subtotal`; se absorve o custo, preenche só `Custo`.

**Contexto:** Filosofia deliberada: sem regra, sem markup automático, sem validação cruzada entre `Subtotal` e `Custo`. O prestador registra como quiser. Se não preencher `Custo`, nada quebra — o comportamento atual (DEC-05, snapshot de preço) continua válido.

**Implicações:**
- Habilita **margem por atendimento**: `Margem = ValorTotal − Σ Custos`.
- Feature de valor direto para o prestador entender o lucro real de cada serviço, não só o faturamento.
- Não há dependência entre DEC-19 e DEC-18 no schema — `Custo` se aplica tanto a itens de catálogo quanto avulsos.

> **Nota:** o campo `Custo` mora no `ItemProduto` (tanto de catálogo quanto avulso). Custo de material usado num serviço é registrado como uma **linha avulsa de produto** (ex: suporte de TV comprado na loja), não como campo no `ItemServico`.

**Resolução aplicada:** Campo `ItemProduto.Custo` adicionado (commit `61a9c29`); `Atendimento.CustoTotal` passou a ser recalculado e `AtendimentoResponse` passou a expor `Margem = ValorTotal - CustoTotal` (commit `2b0d253`). Depois, a margem também foi agregada em nível de negócio no novo `GET /api/metrics/rentabilidade` e no bloco `Rentabilidade` do `DashboardResponse` (faturamento, custo, margem, margem %, ticket médio, nº de atendimentos concluídos no período) — commit `5e82411`.

---

## DEC-20 — Camada de métricas separada da camada de IA

**Status:** ✅ Fase 1 implementada — commit `87f54e6` (KAN-77: KAN-78, KAN-80, KAN-81 concluídas; KAN-79 parcial). A parte de margem/tempo continua adiada, dependente da DEC-19/KAN-72.

**Decisão:** O sistema terá duas camadas distintas:
1. **Camada de métricas (analytics)** — agregações determinísticas calculadas no backend (C#/SQL): `GROUP BY`, `SUM`, `AVG`, giro de estoque, margem, etc. Correta, barata, sem IA. Essa camada alimenta tanto os dashboards/gráficos quanto a IA.
2. **Camada de IA** — recebe as métricas já calculadas e as interpreta em linguagem natural (resumos, destaques, alertas, recomendações).

**Contexto:** "Produto X vende mais", "serviço Y deu mais lucro" são agregações, não trabalho de IA. Enviar linhas cruas ao modelo e pedir que ele calcule resulta em erros aritméticos (LLMs alucinam em matemática). A IA nunca faz a conta — ela recebe números prontos e os interpreta. Ex: recebe "Serviço A: R$4.200 receita, 12h, margem R$2.800" e responde "Serviço A é seu mais rentável por hora, priorize agenda para ele".

**Sinergia importante:** a camada de métricas é a mesma coisa que o backend de relatórios/dashboards (antes adiado). Não é trabalho separado. E a margem por atendimento definida na DEC-19 é o que habilita as análises de lucro por serviço.

**A IA não lê imagens de gráfico** — lê os mesmos dados que geram o gráfico. Mesma fonte de dados, dois consumidores (render do gráfico + insight da IA).

**Alternativas descartadas:**
- Enviar dados brutos (linhas de `Atendimento`/`ItemServico`) direto ao modelo e pedir para ele agregar → descartado por risco de erro aritmético e custo de tokens maior.

**Implicações:**
- Ordem de implementação: a camada de métricas (que já entrega os gráficos/dashboards) é implementada **primeiro**; a IA por cima vem depois.
- Métricas base planejadas: produto mais vendido (qtd e receita), ticket médio, receita por período; receita por tipo de serviço, tempo médio, margem/hora; giro de estoque, produtos parados, ruptura iminente; margem por atendimento (DEC-19).
- A IA interpreta essas métricas em quatro blocos: (1) resumo do período, (2) destaques (ex: serviço mais rentável/hora), (3) alertas (produto parado, estoque acabando), (4) recomendações (repor/promover). Um endpoint estruturado pode devolver os quatro.

**Resolução aplicada (Fase 1):** implementados `MetricasController`, `MetricasService`/`IMetricasService`, `MetricasRepository`/`IMetricasRepository` e os endpoints `GET /api/metrics/vendas`, `/api/metrics/servicos`, `/api/metrics/estoque` e `/api/metrics/dashboard`, com DTOs próprios (`MetricasVendasResponse`, `MetricasServicosResponse`, `MetricasEstoqueResponse`, `DashboardResponse`) e testes `MetricasServiceTests` (DbContext InMemory). Todas as queries filtram por `EmpresaId` + `DeletedAt == null`, com join via `Atendimento` (já que `ItemProduto`/`ItemServico` não têm `EmpresaId` próprio). De KAN-79 (Métricas de Serviços), só a receita por tipo de serviço foi entregue nesta fase — margem/hora e tempo médio seguem pendentes, à espera do campo `Custo` (DEC-19/KAN-72) e de um campo de duração ainda não modelado.

**Complemento posterior (commit `5e82411`):** com `Custo`/`Margem` já implementados (DEC-19), foi adicionado o `GET /api/metrics/rentabilidade` e o bloco `Rentabilidade` no `DashboardResponse` — faturamento, custo, margem, margem %, ticket médio e nº de atendimentos, considerando só `Concluido` no período. Margem/hora por serviço (parte restante da KAN-79) continua adiada — a duração do serviço e a receita por hora já existem (DEC-45, 11/11/2026), mas falta atribuir custo ao serviço; decisão do dono é substituir "serviço mais rentável/hora" por "serviços que mais faturam" no painel, métrica que já existe.

---

## DEC-21 — IA nativa paga por uso; interpreta métricas; controles de custo

**Status:** Decidido. (Reafirma e detalha a DEC-03.) 🟢 Implementado e em produção desde 10/11/2026 (PRs #126 a #130), pedido por Davi Oliveira para teste com as contas de teste. A IA segue fora do escopo do lançamento (DEC-46) até nova decisão.

**Decisão:** A IA é nativa e paga por uso pelo operador do SaaS (Davi), não BYOK. Uma única chave da API (Anthropic Claude) fica no servidor; todos os tenants usam essa chave; o custo por token é embutido na mensalidade do plano. Todo cliente que assina tem acesso à IA.

**Alternativas descartadas:**
- **BYOK** (cliente traz o próprio token) — descartado na DEC-03; quebra a proposta de "todo cliente tem IA".
- **IA gratuita / modelo aberto self-hosted (Llama/Mistral via Ollama)** — descartado para o MVP: "grátis" desloca o custo para infra (servidor com GPU 24/7) e ops, inviável para dev solo, com qualidade menor. Pagar por uso é mais barato no volume de um micro-ERP (uma análise custa centavos com modelo econômico) e tem zero infra fixa.

**Controles de custo (a IA gasta o dinheiro do operador):**
- Modelo econômico (ex: Claude Haiku) para o comum; modelo mais capaz só onde precisa de raciocínio profundo.
- Cache de prompt para contexto repetido.
- Limite de uso por empresa por plano (free tier menor, plano pago maior).
- Rastreio de uso por `EmpresaId` (o `TenantUsage` já previsto na DEC-03) para saber quem consome e cobrar de acordo.

**Segurança (mantida da DEC-03):** chave só no servidor (nunca no front/mobile, nunca no `Configuracao` do tenant); mascarar CPF e dados sensíveis antes de enviar ao modelo; isolamento multi-tenant por `EmpresaId` em toda query que alimenta o prompt; read-only no MVP (a IA lê e sugere, nunca escreve).

**Ponto em aberto:** ✅ RESOLVIDO em 20/07/2026. Decisão do dono (dev solo, Davi): a camada de IA roda **dentro do backend C#**, usando o SDK oficial da Anthropic — não um serviço Python/FastAPI separado (design original, KAN-30). Motivo: elimina um codebase extra para um dev solo, reduzindo superfície operacional (ver `project_solo_dev`). Consequência: o épico "Módulo IA/Insights (Python)" (KAN-30) fica **obsoleto** — ver TASKS.md.

**Implementação (10/11/2026):**
- `POST /api/insights`: relatório do período em quatro blocos (resumo, destaques, alertas e recomendações), com saída estruturada. `POST /api/agente/perguntar`: chat do painel Agente no web. Os dois só para o Dono.
- Modelo padrão `claude-haiku-5-5` (o modelo econômico desta decisão), trocável por `Insights__Modelo` sem mudar código. Chave em `Insights__AnthropicApiKey` no Render; sem ela, os endpoints respondem 503.
- O modelo recebe só as métricas já calculadas do período (DEC-20). No chat, recebe também a agenda dos próximos 7 dias sem nome, telefone nem endereço do cliente.
- Só leitura: a IA não cria, altera nem apaga nada.
- Controles de custo entregues: limite por empresa (10 relatórios e 30 perguntas por hora) e consumo de tokens no log por `EmpresaId`. Pendentes: a tabela de consumo (`TenantUsage`) e o limite por plano.
- **Limite diário e consumo (13/11/2026, pedido do Davi):** cada empresa tem até **20 perguntas por dia** ao Agente (dia de Brasília; `Insights__PerguntasPorDia` muda o número sem mexer no código). A tabela `UsosIa` é o `TenantUsage`: uma linha por empresa e dia, com perguntas, relatórios e tokens de entrada e saída. A pergunta é reservada antes de chamar o modelo, num único `INSERT ... ON CONFLICT` com a condição do limite, então perguntas simultâneas não passam de 20. Se o modelo falhar, a pergunta é devolvida. Acima do limite, a API responde 429 e o painel do Agente trava a caixa até o dia seguinte. `GET /api/agente/uso` mostra quantas restam, e o painel exibe o contador. Os relatórios de insights são registrados, mas não entram no limite de 20 (seguem com o limite por hora). Limite por plano: por decisão do Davi (13/11/2026), fica como está enquanto houver um plano só (DEC-57); todas as empresas têm 20. Em produção desde a release #177 (13/11/2026).
- Testes manuais de segurança em produção (vazamento de dados, isolamento entre empresas, injeção por nome de produto, pedidos de escrita) passaram em 10/11/2026.
- **Phase 1: on-demand queries (KAN-77, 23/11/2026, requested by Davi Oliveira).** The Agente chat can now call read-only tools (Claude tool use) instead of seeing only the fixed snapshot: amounts receivable, appointments by period, status and assignee, quotes by status and days without change, metrics for any period, the team and its performance, client search and history, and product search. Each tool reuses the panel's services, and the tool set is created per question already bound to the `EmpresaId` from the JWT, so the model picks the query but never the company. Up to 4 query rounds per question; the daily limit still counts one question. Davi's decision on data (23/11/2026): the model receives client and team names, amounts, dates and status, but never CPF, phone, email or address. The tool `preparar_whatsapp` only drafts a message: the API takes the phone from the client record and the panel shows a "Revisar e enviar" button that opens the owner's WhatsApp (DEC-56). The AI still never creates, changes or deletes data; actions with confirmation (phase 2) need a new decision. Update 24/11/2026: phase 2 decided in DEC-63 (the Agente proposes changes to pending jobs; only the Dono confirms).

---

## DEC-22 — Serviço fora do catálogo = cadastro rápido (não linha efêmera)

**Status:** ✅ Resolvido — implementado por design (commit `61a9c29`)

**Decisão:** Quando um serviço aparece e não está no catálogo, o prestador faz um **cadastro rápido** que cria uma entidade `Servico` (catálogo) reutilizável, e então adiciona o item normalmente. NÃO existe "serviço avulso efêmero" (linha com `ServicoId` nulo). Portanto `ItemServico.ServicoId` continua **obrigatório**. Não há mudança de schema — reaproveita o `POST /api/servico` existente.

**Contexto:** Contraste proposital com o **produto avulso** (DEC-18): produto/material comprado na loja na hora (ex: suporte de TV) é genuinamente pontual e continua como linha efêmera (`ProdutoId` nulo + descrição livre), para não poluir o catálogo de produtos. Já serviços tendem a se repetir e precisam aparecer nas métricas (receita por tipo de serviço, margem/hora — camada DEC-20/KAN-77). Um serviço efêmero não entraria nesses rankings. Por isso serviço vira catálogo; produto avulso não.

**Alternativa descartada:** `ItemServico` com `ServicoId` nulo + descrição livre (linha de serviço efêmera) — descartada porque perderia o serviço nas métricas e impediria reuso/histórico de rentabilidade.

**Implicações:** assimetria intencional produto-avulso-efêmero vs serviço-sempre-catálogo. UX de "cadastro rápido de serviço" no fluxo do atendimento (frontend/mobile), mas sem backend novo.

**Resolução aplicada:** nenhuma mudança de schema foi necessária — `ItemServico.ServicoId` permanece obrigatório, conforme decidido. Commit `61a9c29` (mesmo lote que entregou DEC-18/19/23) apenas confirma que o comportamento do backend já está alinhado com esta decisão; o cadastro rápido em si é responsabilidade de UX no frontend/mobile, ainda não construído.

---

## DEC-23 — Valor do item é editável no atendimento; catálogo é só sugestão

**Status:** ✅ Resolvido — implementado (commit `61a9c29`)

**Decisão:** O valor de qualquer item de atendimento (produto ou serviço) passa a ser **digitável/editável no momento do atendimento**. O valor do catálogo (`Produto.Preco`, `Servico.ValorHora`, `Servico.ValorEmpreitada`) vira apenas **sugestão/pré-preenchimento**; o prestador pode sobrescrever conforme dificuldade/situação (ex: o mesmo serviço custa mais num caso difícil).

**Contexto:** Um mesmo serviço pode ter preços diferentes conforme a situação; forçar o valor do catálogo engessava isso.

**Relação com decisões anteriores:**
- **DEC-05** (snapshot de PrecoUnitario) continua válida: o valor fica congelado no histórico do atendimento. A mudança é que agora ele é **entrado/editável**, não apenas herdado do catálogo.
- **DEC-04** (Empreitada = ValorEmpreitada fixo, ignora quantidade): passa a ser "o catálogo pré-preenche esse valor, mas o prestador pode ajustar". A regra de não multiplicar por quantidade permanece como comportamento default.

**Implicações:** `ItemProdutoService`/`ItemServicoService` deixam de derivar o `Subtotal` estritamente do catálogo — passam a aceitar o valor informado (com o catálogo como default). Aplica-se a itens de produto e de serviço.

**Resolução aplicada:** `PrecoUnitario` passou a ser opcional nos requests de `ItemProduto` e `ItemServico`; quando informado, sobrescreve o default vindo do catálogo. Commit `61a9c29`.

---

## DEC-24 — Renomeação do produto para "Agesto" e repositório próprio público

**Status:** ✅ Resolvido — 04/08/2026 (decisão do dono, dev solo)

**Decisão:** O produto passa a se chamar **Agesto** (antes "Micro-ERP Auto"). O código passa a viver em um **repositório novo, próprio e público**, separado do repositório acadêmico original (`Auto-academic-erp/micro-erp-auto`), que foi criado por outro integrante do grupo e é abandonado como legado.

**Atualização de governança — 19/08/2026:** o repositório foi transferido para a organização e renomeado para [`Agesto-Platform/Agesto`](https://github.com/Agesto-Platform/Agesto), preservando histórico, branches, pull requests e CI.

**Origem do nome:** marca coined a partir de raízes latinas — *agere* (agir, operar) + *gestio* (gerir, gestão) → **Agesto**. Escolhido por soar sério/internacional (evitando nomes em português, percebidos como informais) e por ser "ownable" (sem significado prévio, facilitando registro de marca). "Auto" foi descartado por ser genérico e provavelmente não registrável.

**Estratégia comercial + portfólio (mesmo repo):**
- **Repositório público** — serve de portfólio; o README é a peça-chave (problema, arquitetura, decisões, prints, testes verdes).
- **Licença restritiva, não permissiva** — proprietária ("All Rights Reserved") ou source-available (BSL/PolyForm Noncommercial), para que o código possa ser lido mas não usado comercialmente por terceiros. **Nunca MIT/Apache** neste produto.
- **Higiene de segredos (inegociável):** `.gitignore` de `appsettings.*.json`/`.env`; commitar apenas exemplos (`appsettings.Example.json`); nunca connection string do Postgres, chave do Supabase ou a `SymmetricSecurityKey` do JWT. Varredura do histórico antes de publicar.
- Quando o produto amadurecer comercialmente (cliente pagante/sócio/investidor), o repositório pode virar **privado** com um clique, sem retrabalho.

**Pendências de validação:** checar disponibilidade de domínio (`.com`/`.com.br`) e registro de marca no INPI antes de investir na identidade visual final.

**Nota de escopo:** os identificadores de código (`MicroERP.Api`, `MicroERP.Tests`, namespaces `MicroERP.*`) **não** são renomeados neste momento — é refactor mecânico de baixo valor/alto risco de ruído no histórico; fica para uma limpeza futura, se e quando fizer sentido. A renomeação aqui é de **produto/marca e repositório**, não de namespace.

---

## DEC-25 — Stack e arquitetura do Frontend Web (Módulo Dono)

**Status:** ✅ Resolvido — implementado (web-01 a web-12, integrado na `main` em 04/08/2026)

**Decisão:** O frontend web do Dono (`web/` no monorepo `Agesto-Platform/Agesto`) usa **Vite + React 19 + TypeScript**, **Tailwind CSS v4** (config CSS-first via `@theme`, tokens portados do protótipo aprovado `web-dono.html`), **React Router**, **TanStack Query** para dados de servidor, **MSW** (Mock Service Worker) como camada de mock stateful enquanto não há banco/API real no ar, e **Recharts** para gráficos. Lint via oxlint.

**Contexto:** O front precisava ser construído antes do banco Supabase novo estar pronto (ver `project_banco_supabase`). Para não travar no schema real, o time optou por consumir o contrato real da API (DTOs espelhados em `types/api.ts`) contra um mock stateful (MSW), permitindo alternar para a API real trocando só uma env var.

**Decisões de arquitetura de pastas:** cada recurso de negócio vive em `features/<nome>/` (Clientes, Produtos, Serviços, Agenda, Orçamentos, Atendimentos, Configuração); kit de UI reutilizável em `components/ui/` (Drawer slide-over, DataTable, ConfirmDialog, TextField/NumberField/SelectField, Toast, Card, Kpi, Money, Pill, RankBar, Alert); `lib/api.ts` desembrulha o envelope `ApiResponse` e injeta o Bearer token, tratando 401; `lib/resource.ts` fornece a fábrica `createResource` (list/create/update/delete com invalidação automática do TanStack Query); mock stateful em `mocks/lib/http.ts` (`makeStore` + `crudHandlers`).

**Formulários em drawer lateral (slide-over)**, não em modal central nem em página cheia — decisão de UX para manter contexto da lista visível durante a edição.

**Costura de troca de dados:** a env var `VITE_USE_MOCKS=true|false` liga/desliga o MSW. Desligar aponta direto para a API real via `VITE_API_BASE_URL`, sem qualquer mudança de código nas features.

**Delta de backend resolvido no front (não no backend):** `GET /api/atendimento` (o `AtendimentoResponse` real) substituiu o antigo formato fictício "AtendimentoResumo" que existia só na apresentação. Como a API devolve apenas `clienteId` (não o nome do cliente), o nome é resolvido no front, juntando com a lista de clientes já carregada. Se isso virar gargalo de performance, a alternativa é expor `clienteNome` diretamente no backend (não decidido ainda).

**Alternativas descartadas:**
- Esperar o banco/API real estar pronto para começar o front → descartado, atrasaria o cronograma sem necessidade; o contrato de API já estava estável o suficiente para mockar.
- Modal central para formulários → descartado em favor do drawer lateral, que preserva o contexto da lista.

**Segurança de dependência:** `react-router-dom` fixado em `7.18.2` — há um advisory conhecido de modo RSC, aceito como risco porque o projeto não usa RSC.

**Login demo (mock):** `dono@agesto.app` / `agesto123`.

**Resolução aplicada:** 12 tasks incrementais (web-01 a web-12), todas com build+lint verdes, entregando scaffold, app shell, cliente de API + mock, autenticação JWT, dashboard "Visão geral", fundação de CRUD + Clientes, Produtos, Serviços, Agenda, Orçamentos, Atendimentos e Parametrização.

**Atualização posterior:** Relatórios deixou de ser placeholder na web-13 e a suíte foi ampliada na web-14 e evoluções seguintes. O Módulo Dono possui MVP funcional e roda em produção contra a API real desde a DEC-32; o MSW fica para desenvolvimento local.

---

## DEC-26 — Stack e arquitetura do Mobile (App do Agente)

**Status:** ✅ Resolvido — implementado (mob-01 a mob-07, integrado na `main` em 11/08/2026). Os dois deltas de backend abaixo: o mapeamento uuid→id foi resolvido pela DEC-33; a agenda na Carga segue pendente

**Decisão:** O app mobile do agente de campo (`mobile/` no monorepo `Agesto-Platform/Agesto`) usa **React Native + TypeScript via Expo (prebuild)**, com **Expo Router** para navegação, tokens de design portados do protótipo aprovado (azul `#243FA6` + verde `#12B886`, tema claro), e uma tab bar (Início/Agenda/Atendimentos/Clientes/Mais). Estilização via **theme + StyleSheet** — não NativeWind. Persistência offline via **`expo-sqlite`** no device, atrás de uma interface própria (`LocalDb`), com adapter em memória para Web/testes. Cliente de API com envelope padrão + tratamento de 401, e uma **camada de mock em código** (`config.useMocks`), análoga ao `VITE_USE_MOCKS` do web (DEC-25). Login JWT com token guardado via `expo-secure-store` (device) ou `localStorage` (web), split por plataforma.

**Contexto:** Assim como o front web (DEC-25), o mobile precisou ser construído antes do banco Supabase novo estar pronto e antes de o backend do domínio Prestador de Serviço (KAN-69) estar mergeado/aplicado. A camada de mock em código replica a mesma filosofia do MSW do web — consumir o contrato real da API, mockado, com troca por uma flag.

**React Native em vez de Flutter:** decisão de stack — coesão em TypeScript com o web (reúso de tipos e lógica), e menor superfície de manutenção para dev solo (ver `project_solo_dev`).

**Expo (prebuild) em vez de bare React Native puro:** tooling mais rápido para dev solo, mantendo acesso a módulos nativos (`expo-sqlite`, `expo-secure-store`) via prebuild quando necessário.

**`expo-sqlite` atrás de interface (`LocalDb`), com dois adapters — decisão de arquitetura:**
- `index.native.ts` — `expo-sqlite`, usado no device (Android/iOS)
- `index.ts` — adapter em memória, usado no Expo Web e em testes (Jest não roda `expo-sqlite` nativo)

Motivo: permite verificar o app ponta a ponta no Expo Web e rodar testes Jest sem um device físico/emulador Android, mantendo o mesmo contrato de dados nos dois ambientes.

**`theme + StyleSheet` em vez de NativeWind:** decisão de robustez sobre conveniência — evita uma camada de build adicional (Tailwind-in-RN) e mantém estilos tipados e previsíveis, alinhados aos tokens do protótipo.

**Ciclo offline-first (Carga/Descarga), reaproveitando os endpoints do backend (KAN-60):**
- **Carga:** login → popula o banco local com clientes/produtos/serviços/configuração. A agenda **não** vem na Carga — um passo adicional `syncAgenda` busca e cacheia `GET /api/atendimento/agenda` separadamente (ver DEC-17, delta de backend).
- **Registro offline:** cliente + itens de catálogo por quantidade (contrato enxuto) + status → salvo localmente como pendente (`SyncedAt = null`).
- **Descarga:** empurra clientes pendentes e atendimentos pendentes para o servidor, marca como sincronizado ao confirmar.

**Deltas de backend identificados durante a construção (não resolvidos nesta decisão, registrados como pendência — ver TASKS.md):**
1. A Carga (`GET /api/sync/carga`) deveria idealmente incluir a agenda, evitando o passo `syncAgenda` à parte no mobile.
2. Um atendimento criado offline não pode referenciar um cliente também criado offline (`PendingCliente`), porque o atendimento local não tem o id de servidor do cliente antes da sincronização. Resolver exigiria mapear uuid→id do cliente durante a Descarga.

**Verificação sem device Android:** todo o ciclo foi validado no **Expo Web** (login demo `agente@agesto.app` / `agesto123`) mais build/lint (`tsc`, `expo lint`) e 15 testes Jest (jest-expo) verdes. Teste de componente React Native (`@testing-library/react-native`) foi adiado — incompatibilidade de versão entre a lib v14, jest-expo e React 19 nesta janela de tempo.

**Alternativas descartadas:**
- Flutter → descartado por fragmentar a stack (Dart vs TypeScript), sem reúso de tipos/lógica com o web, pior para manutenção solo.
- NativeWind → descartado em favor de `theme + StyleSheet` (ver acima).
- Testar exclusivamente em device/emulador Android → descartado como único caminho de verificação; Expo Web serve como ambiente de verificação rápido e reprodutível neste momento do projeto.

**Resolução aplicada:** 7 tasks incrementais (mob-01 a mob-07) — scaffold, camada de dados offline, cliente de API + mock + auth, Home action-first, registrar atendimento, Clientes (lista + cadastro rápido offline), Descarga + aba "Mais" com status de sync. Build/lint/testes verdes. Revisão própria (agente `revisor-frontend`) corrigiu invalidação de auth em 401 da API real e uma guarda de desmontagem. Ver TASKS.md para a tabela de commits/detalhes e as pendências residuais.

---

## DEC-27 — Parametrização: modo de agenda do agente e controle de estoque

**Status:** ✅ Resolvido — implementado (Plano 1, tasks param-01 a param-08, na `main`).

**Contexto:** o produto atende tanto **prestadores solo** quanto **equipes**, e tanto quem **mantém estoque** de material (ex: instalador de AC) quanto quem **compra por serviço** (pass-through, sem inventário). Em vez de impor um comportamento único, dois eixos viram **parâmetros por Empresa**, editáveis pelo Dono em **Parametrização** (web).

**Decisão — dois campos novos em `Configuracao`:**
1. `ModoAgendaAgente` (enum `{ Flexivel, Fixa }`, default `Flexivel`):
   - **Flexível (solo):** o agente registra atendimento *agora* **ou** agenda para o futuro (data + hora), direto do app.
   - **Fixa (equipe):** o agente segue a agenda montada pelo Dono; **não cria agendamento futuro**. **Walk-in liberado** (registrar atendimento avulso *agora* continua permitido — decisão do dono).
2. `ControlaEstoque` (bool, default `true`):
   - **true:** itens de produto de catálogo baixam/devolvem estoque e validam saldo (comportamento atual, DEC-11/DEC-18).
   - **false:** o catálogo de produtos vira uma **lista de materiais com preço/custo**, sem baixa nem validação. Atende o prestador pass-through, mantendo os materiais como `Produto` de catálogo (id estável, reutilizável, com custo — pré-requisito do futuro "kit de materiais", ver DEC-28/Plano 2).

**Enforcement:**
- O **default é sempre seguro** (`ControlaEstoque = true`, `ModoAgendaAgente = Flexivel`) em todos os caminhos onde a config pode faltar; a migration seta `ControlaEstoque = true` para empresas existentes.
- `ControlaEstoque` é gateado no backend nos **5 pontos de mutação de estoque** (criar/editar/remover item de produto, cancelar atendimento, importar na Descarga).
- `Fixa` tem **enforcement de servidor** (param-08): a Descarga **ignora `DataAgendada`** vinda do agente quando a empresa é `Fixa` — defesa contra payload forjado, além do gating no app. O caminho **online** de atendimento (`AtendimentoController`) permanece livre por ser a ferramenta do **Dono** (montar a agenda é papel dele).

**Fluxo até o mobile:** a `Configuracao` passou a viajar na **Carga** (`SyncCargaResponse.Configuracao`) — antes ela não ia. O mobile persiste em `meta` (`appConfig`) com default seguro e usa para: mostrar/ocultar o modo "Agendar" no registrar e o CTA "+ Agendar" na aba Agenda; ocultar o hint de estoque. O contrato offline (`AtendimentoSyncRequest`) ganhou `DataAgendada` (antes era descartada entre device e servidor).

**Escopo:** parâmetro por **Empresa** (não por Usuário/agente — granularidade por agente fica como evolução futura). Custo/insumo no mobile continua **web-only** por ora (opção 2a): o Dono ajusta margem/custo no web; o agente só lança catálogo.

**Revisão:** `@revisor` (backend) e `@revisor-frontend` — ambos **aprovados**, sem achados críticos/importantes; sugestões aplicadas (mock de estoque explícito em teste, `appConfig.test.ts`, fim do flicker do toggle). Backend 83 testes, mobile 25, web 17 — verdes.

**Pendência residual:** granularidade do parâmetro por agente (hoje por empresa); custo/insumo no mobile (opção 2b, se um dia fizer sentido).

---

## DEC-28 — Kit de materiais sugeridos por serviço

**Status:** ✅ Resolvido — implementado (Plano 2, tasks kit-01 a kit-06, na `main`).

**Contexto:** certos serviços sempre consomem os mesmos materiais (ex: instalar lava-roupas usa Ts, cotovelos, veda-rosca). Reintroduzi-los à mão em cada orçamento/atendimento é repetitivo e propenso a esquecimento (que sangra estoque e margem).

**Decisão — "kit" de materiais por Serviço:**
- Nova entidade `ServicoItemSugerido` (`EmpresaId`, `ServicoId`, `ProdutoId`, `QuantidadePadrao`), com índice único `(ServicoId, ProdutoId)`. Sem soft delete: o `PUT` **substitui o conjunto** inteiro (delete-all + insert), escopado por `EmpresaId + ServicoId`.
- Os materiais são sempre **Produto de catálogo** (id estável, reutilizável, com preço/custo). Se baixam estoque ou não depende de `ControlaEstoque` (DEC-27) — resolvendo o caso pass-through vs quem estoca.
- Endpoints `GET`/`PUT /api/servico/{id}/sugeridos`. Service valida tenant (serviço e cada produto pertencem à empresa) e faz dedupe por `ProdutoId` (última quantidade vence).

**Como se popula (decisão de UX):** **curado** pelo Dono na tela de Serviço (funciona desde o dia 1) **+ atalho "salvar materiais como sugeridos"** a partir de um atendimento real (constrói o kit pelo uso concreto — o "usados anteriormente" que o dono pediu — sem motor de frequência). Histórico automático foi **descartado** por ora.

**Onde aparece:**
- **Web (Dono):** editor "Materiais que costuma usar" no Serviço; bloco "Materiais sugeridos (n)" com 1 clique ao lançar o serviço num **Orçamento** e **Atendimento**; atalho "salvar como sugeridos".
- **Mobile (Agente):** os sugeridos viajam na **Carga** (`SyncCargaResponse.Sugeridos`, achatados) e ficam offline (`meta`); no registrar, um chip **"+ Materiais sugeridos (n)"** soma os materiais dos serviços selecionados ao produtoQty em 1 toque (`Math.max` na quantidade).

**Revisão:** auto-revisão (revisores bloqueados por limite de sessão nesta janela; "revisão própria" como na DEC-26). Achado e corrigido 1 bug: o editor de kit no web reescrevia edições não salvas num refetch de foco — corrigido com guarda de dirty + `refetchOnWindowFocus: false`. Backend 90 testes, mobile 29, web 17 — verdes.

**Pendência residual:** no Atendimento web, o "Adicionar" dispara as mutations em paralelo (falha parcial não tratada — baixo risco); custo/insumo no mobile segue web-only (DEC-27, opção 2a).

---

## DEC-29 — Retomada do desenvolvimento em equipe e propriedade organizacional

**Status:** 🟡 Em implementação — organização, transferência e equipe concluídas em 19/08/2026; ruleset `Protected branches` ativo (revisto em 10/10/2026); formalização jurídica ainda pendente

**Decisão:** O Agesto deixa de operar como projeto mantido por uma única pessoa e volta ao desenvolvimento em equipe. Davi continua responsável pelas decisões de produto. O repositório foi transferido para a organização `Agesto-Platform`, preservando histórico, branches e contribuições.

**Motivo:** embora o MVP tenha avançado sob desenvolvimento individual, a continuidade comercial exige revisão humana, divisão de responsabilidades, continuidade de acesso e capacidade de evolução paralela.

**Regras iniciais:**
- monorepo mantido enquanto backend, web e mobile evoluírem de forma acoplada;
- fluxo `feature/* → develop → main` por pull request;
- `develop` e `main` protegidas por PR obrigatório e pelos checks Backend, Web e Mobile, sem aprovação obrigatória (revisto em 10/10/2026);
- permissões concedidas por função e com privilégio mínimo;
- documentação oficial versionada em `docs/project/`;
- equipe fundadora registrada como Davi Gomes Rocha (Founder e Product Owner), Depowo (Cofounder, foco inicial em infraestrutura) e ghzpro034 (Cofounder, atuação generalista);
- Davi e Depowo como Owners da organização; ghzpro034 como Member com acesso Write pelo time visível `Core`;
- propriedade intelectual e responsabilidades definitivas por módulo ainda precisam ser formalizadas.

**Impacto em decisões anteriores:** menções a “dev solo” permanecem como contexto histórico da decisão original e não representam a composição atual. A escolha de React Native, C# e monorepo não muda automaticamente com a retomada da equipe; qualquer revisão será uma nova decisão explícita.

---

## DEC-30 — Hospedagem do MVP em tiers gratuitos: Cloudflare Pages + Oracle Cloud + Supabase

**Status:** ⚠️ Parcialmente substituída pela DEC-32 em 08/10/2026 — a web segue na Cloudflare Pages; a API saiu da Oracle para o Render e o banco foi recriado no Supabase em N. Virginia

**Decisão:** O MVP será hospedado apenas em tiers gratuitos:
- **Web (Módulo Dono):** Cloudflare Pages, servindo o build estático do Vite.
- **API (.NET 8):** VM Ampere A1 (ARM) do Oracle Cloud Always Free, com a API em container Docker atrás de um proxy reverso com HTTPS.
- **Banco:** Supabase (PostgreSQL), plano Free, usado apenas como Postgres gerenciado; a autenticação continua sendo o JWT próprio da API.
- **Região:** São Paulo para a API (`sa-saopaulo-1`, como home region da conta Oracle) e para o banco (Supabase South America), mantendo a API ao lado do banco.

**Motivo:** custo zero na fase de MVP. A VM Oracle fica ligada 24h, sem cold start, e permite colocar a API no Brasil junto do banco. A Cloudflare Pages permite uso comercial no plano gratuito.

**Alternativas descartadas:**
- **Vercel Hobby** para a web → proíbe uso comercial.
- **Render** para a API → sem região no Brasil e cold start de cerca de 1 minuto no plano gratuito.
- **Google Cloud Run** para a API → exige cartão e cobrança fora da cota; preterido pela equipe.
- **Azure App Service F1** → limite de 60 min de CPU por dia, sem suporte para produção.
- **Neon** para o banco → equipe optou por manter Supabase, já usado no setup inicial (KAN-14).

**Riscos e mitigações:**
- **Pausa do Supabase Free** após 7 dias sem atividade → endpoint `/health` da API consulta o banco e é chamado periodicamente por um monitor externo.
- **Sem backup automático no Supabase Free** → `pg_dump` periódico agendado, guardado fora do Supabase.
- **Data API do Supabase expõe o schema `public`** pela API REST com a chave `anon` (pública) → Data API desativada no projeto; o banco é acessado só pela API .NET.
- **Oracle recupera VMs ociosas de contas Always Free** (7 dias com CPU, rede e memória abaixo de 20%), e a API do MVP fica ociosa a maior parte do tempo → **conta convertida para Pay As You Go** com alerta de orçamento; a VM sai da regra de recuperação e segue sem custo dentro dos limites Always Free. A Oracle também alterou os limites sem aviso em 2026 (A1 reduzido para 2 OCPUs / 12 GB) → dimensionar dentro do limite atual e manter o deploy reproduzível (Dockerfile + compose em `deploy/oracle/`) para recriar a VM.
- **Home region da Oracle é definitiva** e a capacidade A1 não é garantida → confirmar São Paulo na criação da conta.
- **Domínio provisório:** enquanto não houver domínio próprio, a API usa `api.<IP>.sslip.io` para o HTTPS automático → IP público reservado na Oracle para o endereço não mudar; ao adotar domínio próprio, trocar a URL na web e no mobile.
- **Operação da VM** (SO, Docker, HTTPS, firewall, atualizações) fica com a equipe de infraestrutura (Depowo).
- **Segredos** (connection string, chave JWT) apenas em variáveis de ambiente na VM, nunca no Git.

**Impacto em documentos anteriores:** substitui a menção a Azure em `docs/PROJETO_CONTEXTO.md` (contexto histórico) e define a hospedagem que `DESIGN.md` seção 8 deixava em aberto. O `SETUP_LOG.md`, registro histórico do Supabase de desenvolvimento original, foi removido em 21/10/2026 por conter dados pessoais de ex-integrantes; continua acessível no histórico do Git.

**Revisão:** os tiers gratuitos não são recomendados pelos provedores para produção. Ao surgir receita, reavaliar Supabase Pro (sem pausa, com backup) e a hospedagem da API.

---

## DEC-31 — Migrations consolidadas numa `InitialCreate` única para o banco novo

**Status:** ✅ Aplicada em 08/10/2026 no Supabase de São Paulo pelo SQL Editor; `__EFMigrationsHistory` contém só `20261008213822_InitialCreate` e as 12 tabelas foram conferidas. Com a DEC-32, o banco é recriado em N. Virginia com o mesmo script

**Contexto:** ao gerar o script idempotente para o banco novo (DEC-30), constatou-se que a migration `20260618193156_ConvertEnumsToString` tem o `Up()` vazio: o schema correspondente tinha sido aplicado manualmente no Supabase antigo e a migration foi esvaziada só para alinhar o histórico. Num banco novo, o script rodaria sem erro, mas criaria o schema **sem a tabela `Empresas` e sem as colunas `EmpresaId`**. O snapshot do EF estava correto, por isso `has-pending-model-changes` não acusava nada.

**Decisão:** substituir as 10 migrations anteriores por uma `InitialCreate` única (`20261008213822_InitialCreate`), gerada a partir do modelo atual. Possível porque nenhum banco em uso depende do histórico antigo: o Supabase antigo será substituído.

**Verificação:** o `AppDbContextModelSnapshot.cs` gerado difere do anterior só pela correção de `ModoAgendaAgente` abaixo; o script tem as 12 tabelas, incluindo `Empresas`, e nenhuma operação destrutiva; build e 90 testes verdes.

**Alternativa descartada:** reescrever à mão o `Up()` da `ConvertEnumsToString` espelhando o `Down()` (28 operações) → preservaria o histórico, mas com risco de erro manual sem como provar a equivalência com o modelo.

**Divergências do modelo encontradas na revisão:**
- `Configuracao.ModoAgendaAgente` era persistido como `integer`, sem `HasConversion<string>()`, contrariando o invariante de enums como string → **corrigido** na mesma migration (`varchar(10)`), aproveitando o banco ainda vazio.
- `Orcamentos` e `ServicoItemSugeridos` têm `EmpresaId` indexado, mas sem chave estrangeira para `Empresas` → não alterado; aguarda decisão.

**Regra a partir daqui:** nenhuma migration pode ter o `Up()` esvaziado para "sincronizar histórico". Mudança aplicada manualmente em algum banco deve ser revertida ou reproduzida pela migration.

---

## DEC-32 — API no Render e banco no Supabase em N. Virginia

**Status:** 🟢 Provisionado — API no Render (`agesto-api.onrender.com`) e banco no Supabase de N. Virginia em produção; ping do `/health` pelo Worker `agesto-keepalive` da Cloudflare a cada 5 min desde 11/11/2026 (antes, cron-job.org)

**Decisão:** substitui a parte de API e banco da DEC-30:
- **API (.NET 8; .NET 10 desde a DEC-40):** Render, plano Free, Web Service com o `Dockerfile` existente, configurado pelo `render.yaml` na raiz. Região **Virginia**. Publica a `main` (desde a DEC-41) só depois que o CI passa (`autoDeployTrigger: checksPass`).
- **Banco:** projeto Supabase novo em **East US (N. Virginia)**, ao lado da API, com a mesma `InitialCreate` da DEC-31. O projeto de São Paulo deixa de ser usado.
- **Web:** sem mudança, segue na Cloudflare Pages.

**Motivo:** a VM da Oracle exige operação (SO, Docker, HTTPS, firewall) e, sem Pay As You Go, pode ser parada por ociosidade; com Pay As You Go, exige cartão. O Render não pede cartão nem servidor para manter.

**Por que mudar o banco de região:** o Render não tem região no Brasil. Com a API em Virginia e o banco em São Paulo, cada consulta atravessaria EUA↔Brasil (~120 ms cada, várias por requisição). Com os dois em Virginia, o usuário no Brasil paga essa distância uma vez por requisição. A troca foi feita enquanto o banco ainda estava vazio.

**Alternativas descartadas:**
- **Manter Oracle** → operação da VM e risco de recuperação por ociosidade (ver DEC-30).
- **Google Cloud Run** em São Paulo → exige cartão.
- **Trocar a arquitetura da API** (TypeScript no Cloudflare Workers ou Supabase direto com RLS) → reescrever ~5.500 linhas e 51 endpoints já testados para resolver só a hospedagem; contraria o princípio de mudanças pequenas no MVP.

**Riscos e mitigações:**
- **API dorme após 15 min sem tráfego** e leva ~1 min para acordar → monitor externo chama `/health` (consome ~744 das 750 h mensais; não cabe um segundo serviço Free ligado 24h). Era o cron-job.org a cada 10 min; desde 11/11/2026 é o Worker `agesto-keepalive` da Cloudflare a cada 5 min, versionado em `deploy/keepalive/` (`deploy/README.md`, seção 6).
- **Pausa do Supabase Free** após 7 dias sem atividade → o mesmo ping, porque o `/health` executa `SELECT 1`.
- **512 MB de RAM e 0,1 CPU** → suficiente para o MVP; reavaliar no primeiro sinal de lentidão.
- **Sem disco persistente** → a API não grava arquivos hoje; uploads futuros precisam de storage externo.
- **SMTP bloqueado** no plano Free → envio de e-mail futuro por API HTTP.
- **Latência Brasil↔EUA** (~120 ms por requisição) → aceita no MVP; o mobile é offline-first.

**Impacto no código:** nenhum na lógica. `deploy/oracle/` foi removido (fica no histórico do Git); o passo a passo está em `deploy/README.md`.

**Revisão:** ao surgir receita, reavaliar Render Starter (sem dormir) e Supabase Pro (sem pausa, com backup). Update 15/12/2026: moving the API and the database to Brazil was evaluated and dropped for now (DEC-64).

---

## DEC-33 — Sincronização confiável: Carga completa, Descarga por atendimento e cliente offline por UUID

**Status:** 🟢 Implementado em `develop` e `main` (PR #43, 10/10/2026)

**Contexto:** revisão do ciclo Carga/Descarga encontrou perda de dados no mobile:
- a Carga era incremental (`ultimaSincronizacao`), mas o app substitui a tabela local inteira a cada Carga — a partir da segunda sincronização, clientes/produtos/serviços sem alteração sumiam do device; exclusões (soft delete) nunca chegavam ao device;
- o app marcava **todos** os pendentes como sincronizados, mesmo os que o servidor rejeitou (só reportados em `Erros`), perdendo-os;
- a Descarga gravava o atendimento sem os itens inválidos (produto inexistente, estoque insuficiente), com `ValorTotal` menor; não validava `ClienteId` contra a empresa; quantidade negativa aumentava o estoque.

**Decisão:**
1. **Carga sempre completa** no mobile (sem `ultimaSincronizacao`). O parâmetro continua aceito pelo backend, mas o app não o usa. Volume de catálogo do público-alvo torna o custo irrelevante; ganha-se propagação de exclusões sem tombstones.
2. **Descarga tudo-ou-nada por atendimento:** cliente, itens, quantidades (> 0) e estoque (somado por produto) são validados antes de gravar; qualquer falha rejeita o atendimento inteiro, que segue pendente no device. Falha de um atendimento não bloqueia os demais da leva.
3. **Confirmação explícita:** `SyncDescargaResponse` devolve `ClientesSincronizados` e `AtendimentosSincronizados` (importados agora ou já existentes). O device só marca como sincronizado o que estiver nessas listas.
4. **UUID do cliente nasce no device:** `ClienteCreateRequest.Uuid` (opcional; ausente = gerado no servidor). Reenvio do mesmo cliente é idempotente.
5. **Atendimento referencia cliente criado offline** por `AtendimentoSyncRequest.ClienteUuid` (`ClienteId` passa a ser opcional). Clientes são processados antes dos atendimentos na mesma leva; a resposta traz `ClientesMapeados` (uuid → id) e o device religa os atendimentos locais ao id do servidor. Cliente offline com CPF já existente é mapeado para o cliente existente (coerente com a DEC-06).
6. O botão Sincronizar do mobile passa a fazer Descarga seguida de Carga + agenda, e informa quantos itens não foram enviados.

**Impacto:** contrato da Descarga mudou — API e mobile precisam ser publicados juntos. Resolve as pendências "Mapear uuid→id do cliente na Descarga" (DEC-26) e a perda de dados acima. Testes: backend 127, mobile 32 — verdes.


---

## DEC-34 — Endurecimento de segurança pós-auditoria

**Status:** 🟢 Implementado e validado em produção em 10/10/2026 (PRs #44 e #45)

**Contexto:** auditoria de API, front, banco e infraestrutura com o sistema já em produção. Não havia vazamento ativo (Data API do Supabase desligada), mas havia brechas exploráveis: sem limite de tentativas, sem checagem de perfil, cadastro aberto, token irrevogável, dados pessoais completos no celular do agente.

**Decisão:**
1. **Cadastro fechado.** `POST /api/auth/register` só funciona com `Auth:RegistrationKey` configurada e enviada em `X-Registration-Key`; sem a chave, responde 404. Reabrir exige verificação de email (pendente).
2. **Perfis no back.** Policy `Dono` em toda rota de gestão; o Agente usa só sync e a própria agenda. Um teste falha se uma action nova não declarar a policy.
3. **Rate limiting** por IP no login e cadastro e por usuário no sync.
4. **Token revalidado a cada requisição:** usuário excluído, de outra empresa ou com perfil alterado perde o acesso na hora, sem esperar o JWT expirar.
5. **LGPD:** o Agente recebe CPF mascarado e orçamentos sem custo na Carga; cliente excluído é anonimizado (nome, CPF, telefone e endereço), mantendo a linha para o histórico.
6. **Banco:** RLS em todas as tabelas sem acesso para `anon`/`authenticated`; a API conecta com o role `agesto_api` (só DML, `deploy/api-role.sql`) e TLS `VerifyFull` com a CA do Supabase.

**Validação em produção (10/10/2026):**
- Supabase: Data API desligada e `pg_graphql` não instalado (sem acesso público às tabelas); RLS ativo em todas as tabelas.
- API: headers de segurança e HSTS presentes; cadastro responde 404; login e cadastro bloqueiam com 429 após o limite; payload acima do limite recusado com 413 (testado localmente).
- Web (Cloudflare): CSP, `X-Frame-Options` e HSTS presentes; a CSP libera só a API usada pelo bundle de produção.
- Banco: API conectando como `agesto_api` com `SSL Mode=VerifyFull`; CA do Supabase conferida com `openssl` nos poolers `aws-0` e `aws-1` de us-east-1. O `ssl = false` em `pg_stat_ssl` refere-se ao trecho interno pooler → Postgres.
- Login, configuração, clientes, produtos, serviços, orçamentos, atendimentos, agenda, sync e dashboard respondendo 200 com a conta de teste depois de todas as mudanças.

**Pendências:**
- **Verificação de email** antes de reabrir o cadastro. Depende de provedor de envio com API HTTP (o Render bloqueia SMTP; sugestão: Resend) e de domínio próprio verificado.
- **Backup automático** do banco (o plano Free do Supabase não faz).
- ~~**Migração para .NET 10** (o .NET 8 perde suporte em 10/11/2026).~~ Feita na DEC-40.


---

## DEC-35 — Gestão de usuários pelo Dono e responsável do atendimento

**Status:** 🟢 Implementado em `develop` e `main` (PR #47, 19/10/2026); migration aplicada no Supabase

**Contexto:** não havia como criar um usuário Agente (o cadastro só cria Dono) e todo atendimento ficava com quem o criou (`UsuarioId` = criador). O app do agente só funcionava com usuário inserido direto no banco.

**Decisão:**
1. **Aba Usuários no web (só Dono).** `GET/POST/PUT /api/usuario`, `POST /api/usuario/{id}/desativar`, `/reativar` e `/redefinir-senha`, todos com a policy `Dono`.
2. **Sem convite por email.** O servidor gera uma senha provisória (10 caracteres, alfabeto sem ambíguos), mostrada uma única vez ao Dono, que repassa ao agente. O usuário nasce com `DeveTrocarSenha = true` e web e app levam para a tela de troca no primeiro acesso (`POST /api/auth/trocar-senha`). Email continua pendente da DEC-34. *Substituído pela DEC-55 (12/11/2026): o acesso novo recebe convite por email e a pessoa cria a própria senha; a senha provisória saiu.*
3. **Desativar em vez de excluir.** `Usuario.Ativo` (default `true` para quem já existe). Inativo não loga (403) e o `TokenRevalidator` derruba o token na hora. Histórico de atendimentos fica preservado.
4. **Regras:** o Dono não desativa nem rebaixa a si mesmo; a empresa precisa de ao menos um Dono ativo.
5. **Responsável do atendimento.** `ResponsavelId` opcional no create/update do atendimento; ausente = o próprio Dono (create) ou mantém (update). Validado contra a empresa e só usuário ativo. A agenda do agente passa a mostrar o que o Dono atribuiu; no web, filtro "Toda a equipe" e "Com {nome}".
6. `UltimoAcessoEm` registrado no login, exibido na lista.

**Impacto:** migration `AddUsuarioAtivoESenhaProvisoria` (3 colunas em `Usuarios`). API, web e app precisam subir juntos por causa do `deveTrocarSenha` no login.


---

## DEC-36 — Agente cadastra serviço no app, com revisão do Dono

**Status:** 🟢 Implementado em `develop` e `main` (PR #47, 19/10/2026); migration aplicada no Supabase

**Contexto:** no web, serviço fora do catálogo já vira cadastro rápido (DEC-22), mas o app não conseguia: toda a API de serviço exige perfil Dono e a Descarga só aceitava itens com id do servidor. Em campo o agente ficava sem como registrar um serviço novo.

**Decisão:**
1. **Mesmo caminho dos clientes offline (DEC-33).** O app cria o serviço com UUID do device e já pode usá-lo no atendimento. A Descarga aceita `Servicos` (até 100 por leva), cria antes dos atendimentos e devolve `ServicosSincronizados` e `ServicosMapeados`; o item de serviço aceita `ServicoUuid` no lugar de `ServicoId`. O app religa os itens ao id real.
2. **Sem duplicar.** Reenvio com o mesmo UUID não cria de novo; descrição igual a um serviço ativo (sem diferenciar caixa e espaços) reaproveita o existente, e o atendimento usa o preço do catálogo.
3. **Revisão do Dono.** `Servico.Revisado` e `Servico.CriadoPorUsuarioId`. Criado pelo agente nasce `Revisado = false`; no web aparece "A revisar · criado no app por Fulano", com filtro e botão para marcar como revisado (`POST /api/servico/{id}/revisar`). Editar pelo web também conta como revisão. Serviços existentes ficam revisados.
4. **Chave em Parametrização.** `Configuracao.AgenteCadastraServico`, ligada por padrão. Desligada, a Descarga rejeita serviço novo do agente (o atendimento que o usa fica pendente no app com o motivo); o Dono continua podendo.

**Impacto:** migration `AddServicoCriadoPeloAgente` (2 colunas em `Servicos` com FK para `Usuarios` `SET NULL`, 1 em `Configuracoes`). O contrato da Descarga só ganhou campos opcionais: app antigo continua funcionando.


---

## DEC-37 — Rota do dia pelo endereço, sem geocodificação (fase 1)

**Status:** 🟢 Implementado em `develop` e `main` (PR #47, 19/10/2026)

**Contexto:** o plano da rota pronta tem três fases e todas dependem de latitude e longitude do cliente, que exigem um serviço de geocodificação (custo, cota e envio do endereço a terceiro, ponto de LGPD ainda não decidido). Abrir o Google Maps com as paradas não precisa disso: a URL aceita endereços em texto.

**Decisão:**
1. A agenda (`AgendaItemResponse`) passa a trazer `EnderecoCompleto` (rua, número, bairro, cidade e CEP); null quando o cliente não tem rua.
2. No app, a tela Início mostra "Iniciar rota · N paradas": abre o Google Maps com as visitas **pendentes de hoje**, na ordem dos horários, saindo da localização atual do celular. Limite de 10 paradas (destino + 9 da URL); o app avisa quem ficou de fora (sem endereço ou além do limite).
3. Cada visita com endereço ganha um botão que abre a navegação só até aquele cliente.
4. O endereço vai ao Google pelo próprio celular do agente, por ação dele, como já aconteceria copiando o endereço. Nada é enviado pelo servidor.

**Pendente (fases seguintes):** escolher o serviço de geocodificação (sugestão: OpenRouteService), registrar a decisão de LGPD, `Cliente.Latitude/Longitude`, `Servico.DuracaoMinutos`, mapa com pinos no web e "Otimizar dia". Atualização em 11/11/2026: só falta o "Otimizar dia"; o resto foi entregue (DEC-38 e DEC-45).

**Impacto:** sem migration. Campo novo e opcional na agenda; app antigo ignora.


---

## DEC-38 — Geocodificação com OpenRouteService e mapa da agenda com Leaflet

**Status:** 🟢 Implementado em `develop` e `main` (PR #47, 19/10/2026); migration aplicada no Supabase. Provedor aprovado por Diego em 17/10/2026.

**Contexto:** o mapa da agenda e a otimização da rota (fase 2) precisam de latitude e longitude dos clientes, e o sistema só guarda o endereço em texto.

**Decisão:**
1. **Geocodificação:** OpenRouteService (plano gratuito, mesma plataforma que fará a otimização da fase 2), atrás da interface `IGeocodificador` para trocar de provedor sem mexer no resto. Chave em `Geocoding__OpenRouteServiceApiKey`; sem ela, a geocodificação fica desligada.
2. **Em segundo plano:** um `BackgroundService` geocodifica clientes com rua e `GeocodificadoEm` nulo, em lotes de 25 com 1,5 s entre chamadas (dentro da cota de ~100 por minuto). Cadastro e sync não esperam pelo provedor. Endereço não encontrado fica marcado e não é repetido; falha de rede ou cota deixa pendente e o worker espera 10 minutos. Mudar o endereço apaga as coordenadas para geocodificar de novo. Os clientes que já existem são convertidos na primeira execução.
3. **LGPD:** só o endereço (rua, número, bairro, cidade, CEP e "Brasil") vai ao provedor, nunca nome, CPF ou telefone; a chave vai no cabeçalho, fora da URL. Cliente excluído tem as coordenadas apagadas junto com o endereço.
4. **Mapa no web:** aba "Mapa" na Agenda, um dia por vez, pinos numerados pela ordem dos horários e coloridos por responsável, com popup do atendimento e lista de quem está sem localização. Leaflet com blocos do OpenStreetMap, carregado só ao abrir a aba. O CSP do painel libera `https://tile.openstreetmap.org` em `img-src`.

**Impacto:** migration `AddClienteCoordenadas` (3 colunas em `Clientes` + índice). Nova variável no Render. Dependência nova no web: `leaflet` (+ `@types/leaflet`). A política de uso dos blocos do OpenStreetMap vale para volume baixo; se o uso crescer, trocar por um provedor de blocos (ex.: MapTiler) é só mudar a URL e o CSP.

---

## DEC-39 — Atendimento no app no mesmo nível do web

**Status:** 🟢 Implementado em `develop` e `main` (PR #48, 20/10/2026). Pedido por Diego em 20/10/2026, depois do levantamento web × app (documento fora do repositório).

**Contexto:** no app o agente só usava o preço do catálogo, não conseguia concluir uma visita agendada (só criar outro atendimento), não corrigia nada depois de salvar e via um "Estimado" diferente do que o servidor cobrava na empreitada com quantidade 2.

**Decisão:**
1. **Valor ajustado (DEC-23 no app):** a Descarga aceita `PrecoUnitario` opcional no item de produto de catálogo e no item de serviço; nulo cobra o catálogo. No app, o valor de cada item é editável e aparece marcado como "ajustado".
2. **Concluir atendimento existente:** nova lista `Conclusoes` na Descarga, com o uuid do atendimento do servidor, o novo status e itens acrescentados (os já gravados não mudam). O Agente só conclui atendimentos dos quais é responsável; o Dono conclui qualquer um. Cada item leva um `Uuid` do device, e o reenvio é reconhecido por ele, sem duplicar. Atendimento já finalizado rejeita itens novos. A agenda passa a trazer os itens já lançados (`Itens`) para o agente ver o que foi combinado.
3. **Corrigir antes de enviar:** atendimento e conclusão ainda não enviados podem ser reabertos, alterados ou excluídos no aparelho.
4. **Empreitada:** mantém a DEC-04. App e web lançam uma linha por unidade (quantidade 2 = duas linhas), e o estimado do app bate com o que o servidor cobra.

**Impacto:** sem migration. Contrato da Descarga e da agenda só ganha campos opcionais, então um app antigo continua funcionando.

---

## DEC-40 — Backend migrado para .NET 10

**Status:** 🟢 Implementado em `develop` e `main` (PR #53, 21/10/2026) e validado em produção por Davi (deploy Live no Render, login e sync testados). Pedido por Davi em 20/10/2026.

**Decisão:** API e testes passam de `net8.0` para `net10.0` (LTS), antes do fim do suporte do .NET 8 em 10/11/2026.
- Pacotes ASP.NET Core e EF Core em `10.0.13`, provider `Npgsql.EntityFrameworkCore.PostgreSQL` em `10.0.3`; Api e Tests seguem na mesma versão de EF Core (DEC-13).
- `Swashbuckle.AspNetCore` de 6.6.2 para 10.3.1: o `Microsoft.AspNetCore.OpenApi` 10 usa `Microsoft.OpenApi` 2.x, incompatível com o Swashbuckle 6. Major feito à mão, com validação (regra do `dependabot.yml`).
- Imagens Docker `sdk:10.0` e `aspnet:10.0`; CI com `dotnet-version: 10.0.x`.
- `ForwardedHeadersOptions.KnownNetworks` (obsoleto no .NET 10) trocado por `KnownIPNetworks`, sem mudar o comportamento.

**Impacto:** sem migration (`has-pending-model-changes` não acusa mudanças com o EF Core 10). Contratos da API iguais. A imagem Docker nova foi validada no deploy do Render.

---

## DEC-41 — `main` é a produção; `develop` é integração e teste local

**Status:** 🟢 Implementado em 21/10/2026, pedido por Diego e autorizado por Davi: PR #60 promoveu a `develop` para a `main` (merge commit) e Render e Cloudflare passaram a publicar a `main`; previews da Cloudflare desligados.

**Decisão:** o Render (API) e a Cloudflare Pages (web) publicam a `main`. A `develop` recebe as funcionalidades novas e é testada na máquina, com API local e Postgres local (`docker-compose.yml`, parte da KAN-14), sem ambiente de homologação na nuvem.
- Preview deployments da Cloudflare desligados, para nada fora da `main` falar com a API de produção.
- Promoção sempre por PR `develop → main` com merge commit, nunca squash, para as duas branches manterem o mesmo histórico.
- Migration nova é aplicada no Supabase antes do merge na `main` e precisa ser compatível com a versão anterior da API.

**Por quê:** o plano Free do Render dá para um serviço ligado 24 h, não dois, e o Supabase Free tem dois projetos; um ambiente de homologação na nuvem custaria dinheiro ou acordaria a API pela metade. Teste local cobre o tamanho atual da equipe.

**Impacto:** sem migration e sem mudança de código. Passo a passo em `deploy/README.md` (seções 8 e 9).

---

> **DEC-42 a DEC-45** estão reservadas para o lote de outubro do Davi Gomes (paginação opcional, bloqueio da conta, exclusão de usuário com anonimização e duração do serviço). Os PRs #98 a #102 foram fechados sem merge em 25/10/2026, a pedido dele, para retomar depois; as branches seguem no GitHub. A DEC-42 foi retomada em 28/10/2026; DEC-43 a DEC-45 foram retomadas em 11/11/2026 (PRs #133 e #134).

---

## DEC-42 — Paginação opcional nas listas

**Status:** 🟢 Implementado em `develop` e `main` (PR #98, reaberto e mesclado em 28/10/2026), pedido por Davi.

**Decisão:** `GET` de clientes, atendimentos, orçamentos, produtos e serviços aceitam `?pagina=&tamanho=` (padrão 20, máximo 100) e então devolvem `{ itens, pagina, tamanho, total }`. Sem os parâmetros, a resposta continua sendo a lista inteira.

**Por quê:** o web usa as listas completas em buscas e seletores, e o mobile não usa esses endpoints (só o sync); paginação opcional não quebra nenhum consumidor e fica pronta para quando uma tela precisar.

**Impacto:** sem migration. A paginação é feita no banco e a ordenação ganhou desempate por `Id`.

**Atualização (PAG-01, 12/11/2026):** a paginação ficou obrigatória. Sem `?pagina=&tamanho=`, as cinco listas devolvem a página 1 com 20; o teto continua 100. O web deixou de baixar listas inteiras: as telas carregam de 50 em 50, os campos de escolha de cliente, produto e serviço buscam no servidor, e os nomes de cliente e itens vêm nas respostas. Novos: busca em produtos, serviços e orçamentos, `ids` em produtos, `revisado` em serviços, `ordem=registro` em atendimentos e `GET /api/orcamento/resumo`. Usuários continua sem paginação.

---

## DEC-43 — Bloqueio da conta após senhas erradas

**Status:** 🟢 Em `main` (PR #133, release #134, 11/11/2026). Código do lote de outubro do Davi Gomes, integrado por Davi Oliveira; migration `AddBloqueioLoginExclusaoLgpdDuracaoServico` aplicada no Supabase em 11/11/2026.

**Decisão:** 5 senhas erradas seguidas na mesma conta bloqueiam o login por 15 minutos, mesmo com a senha certa; a API responde 423 com os minutos restantes. Login certo zera o contador. A senha provisória gerada pelo Dono ou pela equipe do Agesto (DEC-52) desbloqueia na hora. Vale para Dono e Agente; o login da área de superadmin não tem esse bloqueio.

**Por quê:** complementa o limite por IP, que não segura tentativas vindas de vários IPs.

**Impacto:** colunas `Usuarios.TentativasLoginFalhas` e `Usuarios.BloqueadoAte`. Quem sabe o email de alguém consegue bloquear essa conta por 15 minutos; o limite por IP reduz o abuso.

**Update 10/12/2026 (SEG-05):** the lock is now per email **and IP**, kept in memory (`TentativasDeLogin`), for the panel and for the superadmin login alike. Five wrong passwords from one IP lock that email on that IP for 15 minutes; the account owner still gets in from another device, so knowing someone's email no longer locks them out. An email without an account locks the same way, so the 423 no longer reveals which emails exist. A new password (email link, password set by the Dono or by the Agesto team) still unlocks right away, on every IP. The columns `TentativasLoginFalhas` and `BloqueadoAte` stay in the database but no longer lock anything. Limits: the count restarts if the API restarts (the per-IP rate limit still applies), and an email alert to the owner was left out.

---

## DEC-44 — Exclusão da própria conta com anonimização

**Status:** 🟢 Em `main` (PR #133, release #134, 11/11/2026). Código do lote de outubro do Davi Gomes, integrado por Davi Oliveira.

**Decisão:** a exclusão da própria conta (`DELETE /api/usuario`, LGPD) deixa de apagar a linha: o usuário é anonimizado ("Usuário removido", email `removido-{id}@anonimo.invalid`), ganha uma senha aleatória e `DeletedAt`. O histórico (atendimentos, orçamentos) continua apontando para a linha, a pessoa não entra mais e o email real fica livre. A empresa não pode ficar sem Dono ativo.

**Por quê:** o DELETE físico falhava com erro 500 para quem tinha atendimentos ou orçamentos (chaves estrangeiras *Restrict*) e contrariava o soft delete das entidades operacionais.

**Impacto:** coluna `Usuarios.DeletedAt`. Listas de usuários, inclusive as da área de superadmin, ignoram os removidos, e o token deles cai na hora.

---

## DEC-45 — Duração do serviço e receita por hora

**Status:** 🟢 Em `main` (PR #133, release #134, 11/11/2026). Código do lote de outubro do Davi Gomes (KAN-79), integrado por Davi Oliveira.

**Decisão:** `Servico.DuracaoMinutos` (opcional, de 1 a 1440) entra no cadastro de serviço do web. As métricas de serviços passam a devolver horas e receita por hora: serviço por hora usa as horas lançadas; serviço por empreitada usa execuções vezes a duração estimada, e fica sem R$/h quando não tem duração. Os Relatórios mostram o R$/h por serviço.

**Por quê:** parte restante do KAN-79. A margem por hora continua pendente, porque o custo ainda não é atribuído ao serviço.

**Impacto:** coluna `Servicos.DuracaoMinutos`. O Agente IA (DEC-21) recebe as horas e o R$/h junto com as métricas.

---

## DEC-46 — Plano de lançamento do MVP: escopo e cronograma

**Status:** 🟢 Decidido por Diego em 22/10/2026 no plano de lançamento, com aval do Davi Gomes no merge do PR #106 (27/10/2026). O plano completo, com tarefas, prazos e status por pessoa, está no documento "Agesto: plano de lançamento do MVP".

**Decisão:**
1. **Público do lançamento:** o prestador de serviço com equipe pequena (Dono no web, agentes no app Android). O modo Venda/Híbrido, o comerciante e a IA (DEC-21) ficam fora do lançamento.
2. **Cronograma:** ensaio geral em 03/11, piloto pago com desconto de 04/11 a 28/11 com um cliente real, revisão do piloto em 01/12 e lançamento oficial em 15/12/2026.
3. **Portão do piloto (bloqueadores):** APK instalável, API sem dormir, backup diário do banco, sessão de 30 dias (DEC-50), CPF validado pelo dígito no app e no web, termos de uso e política de privacidade aceitos no primeiro acesso, monitor do `/health` e chave do OpenRouteService no Render.
4. **Cobrança:** sem módulo de cobrança no piloto. Para o lançamento, o Dono marca no web se o atendimento foi pago ou está em aberto, com forma e data do pagamento (cobrança mínima). A assinatura do Agesto é mensal por empresa, com faixas pelo número de agentes, paga por link de pagamento recorrente.
5. **Outras decisões do plano:** o agente pode mudar o preço no app (DEC-39 mantida); organização `agesto` no expo.dev; pacote Android `br.com.agesto.app`; acordo do piloto por escrito; termos escritos por Davi Gomes com revisão jurídica; domínio próprio (ex.: `agesto.com.br`); suporte por WhatsApp Business e email; redesign no web antes do lançamento e no app depois (DEC-51).

**Responsáveis:** Davi Gomes (mobile e geral), Davi Oliveira (web e geral) e Diego (infra e redesign). A divisão das tarefas está em `TASKS.md`, seção "Lançamento do MVP".

**Impacto:** a seção "Lançamento do MVP" do `TASKS.md` passa a ser a prioridade; o resto do backlog só entra se não atrasar o portão do piloto.

---

## DEC-47 — Android só por APK, fora das lojas

**Status:** 🟡 Decidido por Diego em 22/10/2026, com aval do Davi Gomes (PR #106, 27/10/2026). Projeto do app pronto em `develop` (PR #108, 28/10/2026: `eas.json`, `br.com.agesto.app`, `expo-updates` e aviso de versão) e página de download em `/baixar` (PR #111). Falta o primeiro `eas build` até 31/10.

**Decisão:** o app do agente não vai para a Google Play nem para a App Store. No Android ele é sempre distribuído como APK, gerado pelo EAS Build e baixado de uma página do Agesto com o passo a passo de instalação. Correções de JavaScript chegam por `eas update` (OTA); mudança nativa exige APK novo.
- Todo APK é assinado com a mesma chave, para instalar por cima do anterior sem perder os dados offline. Uma cópia da chave fica guardada fora do repositório e do Expo.
- O app avisa quando existe versão nova que precisa de APK novo.
- iPhone fica fora por enquanto: o piloto e o lançamento são só Android.

**Por quê:** evita a taxa e a revisão das lojas e dá controle total do ritmo de versões para um produto vendido diretamente a poucas empresas.

**Impacto:** `mobile/eas.json`, `android.package` = `br.com.agesto.app` e `expo-updates` no app; ícone, ícone adaptativo e splash do Agesto.

---

## DEC-48 — Cadastro aberto com verificação de email e período de teste

**Status:** ⛔ Substituída pela DEC-57 (12/11/2026): não haverá cadastro aberto; a assinatura começa pelo contato. Decidida antes por Diego em 22/10/2026, com aval do Davi Gomes (PR #106, 27/10/2026).

**Decisão:** no lançamento, qualquer prestador cria a conta pelo web, confirma o email e ganha um período de teste antes de assinar. Isso substitui, a partir do lançamento, o cadastro fechado por `Auth__RegistrationKey` da DEC-34. O rate limit por IP continua.

**Por quê:** a venda direta não escala se cada conta nova depender de alguém da equipe. A DEC-34 já condicionava reabrir o cadastro à verificação de email.

**Impacto:** depende de domínio próprio e de provedor de email por API (ex.: Resend), que também atende o "esqueci a senha". A chave de cadastro fica só para contas criadas pela equipe durante o piloto.

---

## DEC-49 — Hospedagem paga para o piloto e o lançamento

**Status:** 🟡 Decidido por Diego em 22/10/2026, com aval do Davi Gomes (PR #106, 27/10/2026). A fazer: Render Starter antes do ensaio, Supabase Pro no lançamento.

**Decisão:**
1. **API:** Render Starter antes do piloto, para a API não dormir (no Free a primeira chamada leva cerca de 1 minuto e o app do agente sofre com isso no campo).
2. **Backup:** `pg_dump` diário por GitHub Actions, guardado fora do Supabase, com um teste de restauração antes do piloto.
3. **Banco:** Supabase Pro a partir do lançamento, para ter backup gerenciado e não pausar por inatividade. No piloto, o Free com o backup do item 2 basta.

**Por quê:** revê o "plano gratuito" das DEC-30 e DEC-32 para clientes pagantes, que não podem esperar a API acordar nem perder dados.

**Impacto:** custo mensal fixo de hospedagem, a entrar no preço da assinatura (DEC-46). Sem mudança de código; o backup ganha um workflow novo em `.github/workflows/`.

---

## DEC-50 — Sessão de 30 dias

**Status:** 🟢 Decidido por Diego em 22/10/2026, com aval do Davi Gomes (PR #106, 27/10/2026). Implementado em `develop` e `main` (PR #109, 28/10/2026): `Jwt:ExpiresMinutes` = 43200. Desativar o usuário já derruba a sessão; trocar a senha ainda não derruba as sessões abertas (o `TokenRevalidator` só confere usuário ativo, empresa e perfil), ponto em aberto. Update 24/11/2026 (SEG-01, KAN-31, branch `feature/KAN-31-32-33-seguranca`): resolved with a session version on the user (`Usuario.VersaoSessao`, claim `sv` in the token, migration `AddUsuarioVersaoSessao`). It goes up when the password changes (own change, reset link, password set by the Dono or by the Agesto team) and when the access is deactivated, so reactivating does not bring old tokens back. Whoever changes their own password gets a new token and stays signed in on that device. Tokens issued before the deploy have no claim and count as version 0, so nobody is signed out by the deploy.

**Decisão:** o login vale 30 dias na API e no app (hoje o JWT expira em 120 minutos, `Jwt:ExpiresMinutes`). A revogação da DEC-34 continua: desativar o usuário ou trocar a senha derruba a sessão na próxima requisição.

**Por quê:** o agente trabalha offline e não pode ser deslogado no meio do dia, sem internet, com atendimentos pendentes de envio.

**Impacto:** sem migration. Configuração no Render e ajuste no app para tratar sessão vencida sem perder dados locais.

---

## DEC-51 — Redesign do web

**Status:** 🟢 Em `develop` e `main` (PRs #80 a #95, de 22 a 25/10/2026): Diego fez o redesign e Davi Oliveira o ajuste do painel do Agente (#95).

**Decisão:** o painel do Dono passou a seguir os templates aprovados em `agesto/design/templates`, com os mesmos dados e fluxos de antes:
- paletas Marinho + Vermelho (padrão) e Oceano, cada uma com tema claro e escuro, escolhidas em "Aparência"; fonte Geist servida pelo próprio app, sem CDN;
- sidebar recolhível, trilha de navegação, busca (Ctrl K) e menu em gaveta no celular;
- login novo sem entrar com conta social, símbolo Bloco como marca e favicon;
- gavetas e diálogos por cima da tela inteira, revisão visual das telas e painel do Agente recolhido entre telas.

**Por quê:** a DEC-46 pede o redesign no web antes do lançamento; o app recebe o mesmo visual depois.

**Impacto:** só front-end, sem mudança na API. O painel do Agente aparece como "Prévia" e não faz parte do lançamento (a IA ficou fora do escopo na DEC-46); desde 10/11/2026 o chat dele funciona com a IA da DEC-21, ainda com o selo "Prévia". Falta fechar o design system até 17/11.

---

## DEC-52 — Área de superadmin da equipe do Agesto

**Status:** 🟢 Em `main` (PR #131, release #132, 10/11/2026), decidido por Davi Oliveira em 10/11/2026. Migration `AddSuperadmin` aplicada no Supabase em 10/11/2026; o primeiro admin foi criado no mesmo dia.

**Decisão:** a equipe do Agesto gerencia as empresas clientes em `/admin`, no web atual:
- contas de admin separadas dos usuários das empresas (tabela `AdminsPlataforma`); o token de admin tem audiência própria e a claim `escopo=plataforma`, então o token de um cliente não abre o `/admin` e o de admin não abre o painel do cliente;
- listar e ver empresas, criar empresa com Dono (senha provisória), bloquear e desbloquear empresa com motivo, e desativar, reativar ou gerar senha provisória para usuários de qualquer empresa (*desde a DEC-55, a senha provisória virou convite e "enviar link de senha" por email, e a equipe também cria acessos numa empresa*);
- equipe de admins (cadastrar, desativar e reativar; ninguém desativa a si mesmo; *desde a DEC-55, cadastrar é convidar por email*);
- auditoria de toda ação de admin, inclusive logins e tentativas recusadas (tabela `AuditoriasAdmin`).

**Por quê:** substituir o cadastro por `curl` com `X-Registration-Key` e dar à equipe um jeito de atender os clientes (acesso, senha, inadimplência) sem mexer no banco. Integrações ficam para depois.

**Impacto:** empresa bloqueada perde o login e os tokens já emitidos (`TokenRevalidator`, inclusive no sync do app). O primeiro admin é criado por `POST /api/admin/auth/setup` com `Admin__SetupKey`, uma vez só (`deploy/README.md`, seção 10). O login de admin vale 30 dias (`Admin__ExpiresMinutes`), por escolha do Davi Oliveira; desde 13/11/2026 vale 24 horas (DEC-53). Pendências: a senha provisória derrubar as sessões já abertas do usuário (também em aberto na DEC-50).

**Login de admin mais forte (13/11/2026, branch `feature/superadmin-2fa-e-expo-web`):**
- **Bloqueio por conta:** 5 senhas erradas seguidas bloqueiam o login do admin por 15 minutos, igual ao dos usuários (DEC-43). Fica na auditoria ("conta-bloqueada").
- **Verificação em duas etapas por email** (escolha do Davi, no lugar do app autenticador): depois da senha, o Agesto manda um código de 6 dígitos pelo Brevo, que vale 10 minutos e uma vez só, preso àquela tentativa de login por um desafio. Cinco códigos errados invalidam o desafio, e um login novo invalida o código anterior. O banco guarda só os hashes. A tela pede o código, mostra o email mascarado e permite reenviar. `Admin__DoisFatores=false` desliga a segunda etapa só em emergência (ex.: Brevo fora do ar).

---

## DEC-53 — Token do web em `localStorage`: risco aceito no MVP

**Status:** 🟡 Risco aceito por Davi Oliveira em 11/11/2026, com gatilhos de revisão. Sem mudança de código. Update 24/11/2026 (KAN-33, Davi's choice "prepare it switched off"): the API can now also read the token from an httpOnly cookie (`agesto_sessao`, `Secure`, `SameSite=Lax`, `Path=/api`), set at login and on password change, with the `X-Agesto-Csrf: 1` header required on requests that change data. It stays off (`Auth__CookieSessao=false`) until the own domain (KAN-16) puts web and API on the same site; the web keeps using `localStorage` for now, and turning the cookie on for the web is still a separate change. `POST /api/auth/sair` clears the cookie.

**Decisão:** o web continua guardando o JWT em `localStorage`: o token das empresas em `web/src/lib/token.ts` e o de admin (`agesto_admin_token`) em `web/src/admin/sessao.ts`. O cookie httpOnly recomendado em `docs/SECURITY_NOTES.md` (seção 1) fica para depois. O app segue com `expo-secure-store`.

**Por quê:**
- API (`agesto-api.onrender.com`) e web (Cloudflare Pages) estão em sites diferentes. Cookie de login entre eles exige `SameSite=None`, proteção contra CSRF e credenciais no CORS, e navegadores que bloqueiam cookie de terceiros podem quebrar o login. Fazer bem pede domínio próprio com API e web no mesmo site.
- O app usa token Bearer; a API teria de aceitar os dois modos.
- O risco hoje é contido: a CSP de `web/public/_headers` só roda script do próprio site (`script-src 'self'`) e só conecta no próprio site e na API; o React escapa o texto exibido; o único `dangerouslySetInnerHTML` (`Icon.tsx`) usa desenhos fixos do código; o `TokenRevalidator` derruba na hora o token de usuário desativado ou de empresa bloqueada; e só há contas de teste.

**Risco aceito:** um XSS que passe pela CSP leva um token válido por até 30 dias (DEC-50 e DEC-52), e trocar a senha ainda não derruba as sessões abertas. *Since 24/11/2026 (SEG-01), changing the password does sign out the other sessions.*

**Revisar quando acontecer o primeiro destes:** domínio próprio do Agesto, primeiro cliente pagante ou fim da fase de contas de teste. Nesse ponto, migrar o web para cookie httpOnly.

**Update 10/12/2026 (SEG-08, SEG-09 and UX-11, Davi's choice "mitigate without a domain"):** the httpOnly cookie still waits for the own domain (KAN-16). Meanwhile:
- the admin token moved to `sessionStorage` (it is gone when the tab closes and other tabs cannot read it) and is valid for 8 hours by default (`Admin__ExpiresMinutes`, was 24 hours). A deactivated admin loses the session on the next request.
- the panel's "Manter conectado" now works: checked keeps the token in `localStorage`, as before; unchecked keeps it in `sessionStorage`, so the session ends when the browser tab closes.

**Até lá:**
- não remover nem afrouxar a CSP de `web/public/_headers`;
- não usar `dangerouslySetInnerHTML` com dado de usuário ou da API;
- pendências que reduzem o risco sem migrar: encurtar a validade do token de admin (feito em 13/11/2026: 24 horas por padrão em `Admin__ExpiresMinutes`, decidido pelo Davi Oliveira) e fazer a troca de senha derrubar as sessões abertas (versão do token, também em aberto nas DEC-50 e DEC-52).

**Impacto:** nenhum agora. A migração futura mexe na emissão do token, na autenticação da API, no CORS e no cliente HTTP do web.

---

## DEC-54 — "Esqueci a senha" do Dono por email, com o Brevo

**Status:** 🟢 Em `main` (PR #161, release #163, 12/11/2026), escolhido por Davi Oliveira. Migration `AddTokenRedefinicaoSenha` aplicada no Supabase; Brevo configurado no Render e envio testado em produção em 12/11/2026.

**Decisão:** o Dono pede, na tela de login, um link para criar uma senha nova:
- `POST /api/auth/esqueci-senha` responde sempre a mesma mensagem, exista o email ou não. Só gera link para Dono ativo de empresa ativa; o agente continua recebendo senha provisória do Dono (DEC-35).
- O token tem 32 bytes aleatórios e vale 15 minutos, uma vez só. No banco fica só o hash SHA-256 (tabela `TokensRedefinicaoSenha`). Um pedido novo invalida o anterior, e cada conta recebe no máximo um email a cada 2 minutos.
- O link é `{Email:UrlWeb}/redefinir-senha#token=...`: depois do `#`, o token não vai ao servidor do web nem aparece em logs.
- `POST /api/auth/redefinir-senha` troca a senha, tira o bloqueio por senhas erradas (DEC-43) e invalida todos os links abertos da conta.
- O envio é pelo Brevo (API HTTP; o Render Free bloqueia SMTP), numa fila em memória fora da requisição: a resposta leva o mesmo tempo exista o email ou não, e uma lentidão do Brevo não segura a tela.
- Sem `Email__BrevoApiKey` e `Email__RemetenteEmail`, o envio fica desligado e a rota continua respondendo igual.

**Por quê:** o Dono sem acesso dependia da equipe do Agesto para uma senha provisória (DEC-52). O Brevo foi escolhido por Davi Oliveira; o plano gratuito envia até 300 emails por dia.

**Impacto:** migration `AddTokenRedefinicaoSenha` (tabela nova com RLS e a policy do `agesto_api`). Variáveis novas no Render (`deploy/README.md`, seção 3). Enquanto o SEG-01 não entrar (PR #155), redefinir a senha não derruba as sessões já abertas.

**Atualização (DEC-55, 12/11/2026):** o "Esqueci a senha" passou a valer também para o Agente (no app e no web), e a mesma tabela guarda os links de convite.

---

## DEC-55 — Acessos novos por convite no email; fim da senha provisória

**Status:** 🟢 Em `main` (PR #162, release #163, 12/11/2026), decidido por Davi Oliveira. Migration `AddConvitesPorEmail` aplicada no Supabase; envio testado em produção em 12/11/2026.

**Decisão:** ninguém mais recebe senha de outra pessoa. Todo acesso novo nasce com o **convite pendente** e a pessoa cria a própria senha pelo link do email:
- **Quem cria acesso:** o Dono, na tela Usuários (funcionário Agente ou outro Dono da empresa), e a equipe do Agesto, no superadmin (Dono da empresa nova e qualquer acesso de uma empresa). Novo administrador da equipe também é convidado assim; só o primeiro admin continua pelo setup com `Admin__SetupKey`.
- **Convite:** link `{Email:UrlWeb}/criar-senha#token=...` (admin: `/admin/criar-senha`), válido por **72 horas** e uma vez só; um convite novo invalida o anterior. Ao usar, a senha é criada e o email fica confirmado (`Usuario.EmailConfirmadoEm`, `AdminPlataforma.EmailConfirmadoEm`). O email do agente aponta para o app e para `/baixar`.
- **Senha provisória:** sai do Dono e do superadmin. O Dono só **reenvia o convite** de quem ainda não criou a senha. No superadmin, "senha provisória" virou **"Enviar link de senha"** (reenvia o convite, ou manda um link de 72 horas a quem já tem acesso; a senha atual vale até o link ser usado).
- **Esqueci a senha:** Dono e Agente (link de 15 minutos, DEC-54).
- **Acessos que já existiam:** não mudam. A migration marca o email deles como confirmado pela data de criação; ninguém perde a senha nem recebe email.

**Por quê:** pedido de Davi Oliveira em 12/11/2026. A senha provisória passava por terceiros (Dono, equipe, WhatsApp); com o convite, só a própria pessoa conhece a senha e o email fica confirmado.

**Impacto:** migration `AddConvitesPorEmail` (colunas `EmailConfirmadoEm`, e `AdminId` e `Tipo` na tabela de links). Rotas novas: `POST /api/usuario/{id}/reenviar-convite`, `POST /api/admin/empresas/{id}/usuarios`, `POST /api/admin/empresas/{id}/usuarios/{usuarioId}/enviar-link-senha`, `POST /api/admin/equipe/{id}/reenviar-convite` e `POST /api/admin/auth/criar-senha`. Saem `POST /api/usuario/{id}/redefinir-senha` e `.../senha-provisoria`. Telas novas no web: `/criar-senha` e `/admin/criar-senha`; o app ganha "Esqueci a senha". Revê o item 2 da DEC-35 e a senha provisória da DEC-52.

## DEC-56 — WhatsApp por link (wa.me), sem integração com a conta do Dono

**Status:** 🟢 Links em `main` (PR #168, release #169, 12/11/2026), escolhido por Davi Oliveira. PDF do orçamento na branch `feature/orcamento-pdf` (12/11/2026).

**Decisão:** o Agesto conversa com o WhatsApp só por **links `wa.me`**. O botão abre o WhatsApp de quem está usando o Agesto (web ou app), na conversa com o cliente e, quando faz sentido, com a mensagem já escrita. A pessoa revisa e envia pelo próprio WhatsApp. O Agesto não guarda sessão, credencial nem conversa:
- **Orçamento (web):** vai como **PDF** (pedido do Davi em 12/11/2026, no lugar da mensagem com os itens). O PDF é gerado no navegador e leva empresa, cliente, itens e total, **nunca custo nem margem**. Como o `wa.me` não aceita anexo: no celular, "Enviar PDF por WhatsApp" abre o compartilhar do sistema com o arquivo, e a pessoa escolhe o WhatsApp e o contato; no computador, o PDF é baixado e a conversa do cliente abre no WhatsApp, para anexar o arquivo. "Baixar PDF" serve para email ou impressão.
- **Clientes e Agenda (web), agenda do app:** botão ou link que abre a conversa com o cliente.
- **Telefone:** aceita DDD + número (10 ou 11 dígitos) ou já com o 55; sem telefone válido, o botão não aparece (no orçamento, fica desligado e explica o motivo).
- **Fora desta fase:** conversar com os clientes dentro do Agesto. Se for preciso, o caminho é a API oficial do WhatsApp (Cloud API, da Meta), em uma DEC própria com custo e escopo. **Baileys não**, nem outras bibliotecas que imitam o WhatsApp Web.

**Por quê:** pedido de Davi Oliveira em 12/11/2026, para o Dono falar com os clientes pelo WhatsApp a partir do Agesto. O Baileys foi avaliado e recusado: não é oficial e pode levar ao banimento do número do Dono; a sessão guardada daria acesso ao WhatsApp inteiro dele; exigiria um serviço Node.js sempre ligado, fora da arquitetura atual; quebra quando o WhatsApp muda; e aumentaria muito os dados pessoais sob responsabilidade do Agesto (LGPD). O link entrega o principal, cabe antes do lançamento e não tem nenhum desses riscos.

**Impacto:** `OrcamentoResponse` ganha `ClienteTelefone`, e `ConfiguracaoResponse` ganha `EmpresaNome` e `EmpresaDocumento` (sem migration; o nome também passa a aparecer na conta do web, no lugar de "Minha empresa"). Utilitários `web/src/lib/whatsapp.ts` e `mobile/src/lib/whatsapp.ts`; PDF em `web/src/features/orcamentos/pdf.ts`, com a dependência `jspdf` carregada só quando o orçamento abre. O app só recebe o botão num próximo build ou update.

## DEC-57 — Venda por contato, sem cadastro aberto; página de venda na raiz do web

**Status:** 🟢 Em `main` (página de venda: PR #172, release #173, 12/11/2026; `/conheca`: PR #174, release #175, 13/11/2026), decidido por Davi Oliveira e testado por ele em produção. Substitui a DEC-48.

**Decisão:** o Agesto **não terá cadastro aberto**. Quem quer assinar entra em contato, e a equipe cria a empresa no superadmin; o Dono recebe o convite por email e cria a senha (DEC-52, DEC-55).
- **Página de venda:** quem não está logado e abre a raiz do web (`/`) vê a apresentação do Agesto. Quem está logado continua indo direto para a Visão geral. A página fica sempre no modo claro (paleta Marinho), e o login ganha o link "Conheça e fale com a gente". O endereço **`/conheca`** mostra a página para qualquer pessoa, logada ou não; é o link para divulgar (redes, WhatsApp, propostas) e para mostrar o Agesto sem sair da conta. Para quem está logado, o botão "Entrar" vira "Ir para o painel".
- **Conteúdo:** a promessa "sua empresa inteira em um lugar só", os recursos, o fluxo do orçamento ao resultado, como começar, os preços, as dúvidas frequentes e o contato.
- **Preços** (definidos pelo Davi em 12/11/2026): **assinatura de R$ 49,90/mês** por empresa, com o acesso do Dono e todos os recursos, **mais 1 licença de funcionário inclusa**. Cada funcionário a mais custa **R$ 19,90/mês**. A página tem uma calculadora que leva a quantidade de funcionários para a mensagem do WhatsApp.
- **Pagamento:** cartão de crédito, boleto ou Pix. A forma, e outros acordos, são combinados no contato; a página não fala de fidelidade nem de cancelamento.
- **Contato:** WhatsApp comercial (34) 99632-6130, pelo link `wa.me` (DEC-56), e o email agesto.contact@gmail.com. Não há formulário, para não abrir endpoint público na API.
- **Hospedagem:** no mesmo projeto do web (Cloudflare Pages), com o código da página num pedaço separado, carregado só por quem a abre. Quando houver domínio próprio, ou se o marketing crescer, a página pode ir para um projeto próprio (ex.: `agesto.com.br` e o painel em `app.agesto.com.br`).

**Por quê:** pedido de Davi Oliveira em 12/11/2026. A venda é feita pela equipe, com assinatura e licenças combinadas no contato. A DEC-48 previa cadastro aberto com verificação de email e período de teste; isso deixa de ser necessário. No mesmo projeto não há infra nova nem dependência do domínio próprio, que ainda não existe.

**Impacto:** sem mudança na API nem migration. `ProtectedRoute` ganha `raizPublica`; a página fica em `web/src/pages/venda/`. As tarefas de cadastro aberto saem do TASKS, e a página de apresentação passa a ser feita agora. O controle de assinatura (quem pagou e quem está em atraso) continua em aberto.

## DEC-58 — Controle de assinatura e licenças no superadmin

**Status:** 🟡 Definido por Davi Oliveira em 13/11/2026; implementado na branch `feature/controle-assinatura` (13/11/2026). Falta aplicar a migration `AddAssinatura`.

**Decisão:** a assinatura de cada empresa é controlada no superadmin, sem gateway de pagamento no MVP (cartão, boleto ou Pix são combinados no contato, DEC-57):
- **Registro manual de pagamento:** a equipe registra cada pagamento (data, valor, forma e a que mês se refere), com histórico por empresa. Cada pagamento leva o "pago até" para o fim do período pago.
- **Situação:** em dia, vence em breve ou em atraso (com os dias de atraso), e a lista de empresas do superadmin pode filtrar por ela.
- **Atraso:** bloqueio **manual** (o botão que já existe, DEC-52) e **automático**: depois de **10 dias de carência** sem pagamento, a empresa é bloqueada sozinha até a equipe registrar o pagamento e desbloquear. O desbloqueio também pode ser manual.
- **Aviso ao Dono:** um aviso no topo do painel quando a assinatura estiver perto de vencer, vencida ou na carência (com quantos dias faltam para o bloqueio), e um bloco "Assinatura" na Parametrização com plano, licenças e vencimento.
- **Licenças:** a assinatura (R$ 49,90/mês) inclui o Dono e **1 funcionário**; cada funcionário a mais é uma licença de R$ 19,90/mês (DEC-57). O número de licenças fica na empresa e só a equipe muda. O Dono **não passa do contratado**: ao tentar convidar um funcionário além das licenças, o Agesto pede para falar com a equipe.

**Por quê:** a venda é por contato e o pagamento é combinado fora do sistema; o controle precisa mostrar quem pagou, quem atrasou e travar o uso sem pagamento, com uma carência para não cortar um cliente por um atraso de dias.

**Como ficou (13/11/2026):**
- **Empresa:** `PagoAte`, `LicencasFuncionarios` (padrão 1), `BloqueioAutomatico` e `BloqueioAutomaticoReferencia`. Tabela `PagamentosAssinatura` com o histórico, com RLS.
- **Empresas que já existiam:** ficam **sem cobrança** (`PagoAte` vazio), sem aviso e sem bloqueio automático, até a equipe registrar o primeiro pagamento ou ajustar o "pago até". A migration põe nas licenças os acessos ativos de hoje, para ninguém ficar travado.
- **Situação, pelo dia de Brasília:** em dia; vence em breve (até 5 dias); em carência (venceu há até 10 dias, com aviso ao Dono e a contagem até o bloqueio); atrasada (mais de 10 dias).
- **Pagamento:** o período começa no dia seguinte ao último pago (sem histórico, hoje) e cobre de 1 a 12 meses.
- **Bloqueio automático:** uma rotina na API roda de hora em hora e bloqueia as atrasadas, com registro na auditoria como "Sistema". O pagamento tira esse bloqueio sozinho; o bloqueio manual só sai pela equipe. Se a equipe desbloquear na mão uma empresa atrasada, a rotina não bloqueia de novo até o "pago até" mudar.
- **Licenças:** contam os acessos ativos, inclusive convites pendentes. O Dono e a equipe não criam nem reativam acesso além do contratado (409, com a mensagem pedindo para falar com a equipe); desativar sempre pode.
- **Telas:**
  - no superadmin, o bloco **Assinatura** (situação, valor, licenças, acessos em uso, histórico, "Registrar pagamento" e "Ajustar"), a coluna e o filtro de assinatura na lista de empresas;
  - para o Dono, o aviso no topo do painel (vence em breve ou carência, com o link do WhatsApp do Agesto) e o bloco **Assinatura** na Parametrização (`GET /api/assinatura`).
- **Desfazer pagamento (13/11/2026, branch `feature/pagamentos`):** a equipe desfaz um pagamento registrado por engano no histórico do superadmin. Só o último pagamento ativo, e só enquanto o "pago até" ainda é o que ele gerou; depois de um "Ajustar", corrige-se pelo "Ajustar". O "pago até" volta ao de antes do pagamento, o registro fica no histórico como desfeito (quem e quando), a rotina de bloqueio automático volta a valer e a ação entra na auditoria.

---

## DEC-59 — Field agents get their password from the Owner, no email verification

**Status:** 🟡 Decided by Davi Oliveira on 17/11/2026; implemented on branch `feature/agente-senha-pelo-dono`. No migration.

**Decision:** an Agente (field agent) no longer depends on email:
- **Login:** the agent's email is only the login for the app. It must look like an email (`name@something`), but it does not need to exist or be verified, for example `joao@minhaempresa`.
- **Password:** the Dono (Owner) sets the agent's password when creating the access, and the agent signs in right away, with no forced change on the first access.
- **Forgotten password:** the Dono sets a new one in the panel ("Definir senha"). The "Esqueci a senha" email link is now only for the Dono.
- **Dono:** nothing changes. A new Dono still gets the email invite and creates their own password (DEC-55).

**Why:** many field agents do not have, or do not check, an email address, and the invite link blocked them from starting to work.

**How it works:**
- `POST /api/usuario` with `perfil: "Agente"` requires `senha` (8 to 128 characters). The account is created ready (`EmailConfirmadoEm` set, as in sign-up with a password) and no invite is sent; the response has `conviteEnviado: false`. Sending `senha` for a Dono is rejected.
- `POST /api/usuario/{id}/senha` (Dono only, same company, Agente only) sets a new password. It also clears a lockout from wrong passwords and invalidates any open invite or reset link. Agents created before this change with a pending invite get their first password this way.
- `POST /api/auth/esqueci-senha` sends the link only to a Dono; for an agent the response stays the same, but no email goes out.
- Web: the new-user form asks for the password when the profile is Agente, and the agent detail has "Definir senha". The web login accepts `name@something`. The app's "Esqueci a senha" screen tells agents to ask the Dono.

**Pending:** a password set by the Dono does not sign out sessions already open on the agent's phone (same open point as SEG-01). Promoting an agent with a made-up email to Dono leaves that Dono without a working "Esqueci a senha"; the panel does not warn about it yet. The superadmin still creates agents through the invite flow.

**Update 24/11/2026 (KAN-31 and KAN-32, decided by Davi Oliveira):**
- A password set by the Dono now signs out the agent's open sessions (SEG-01, DEC-50).
- **Agent promoted to Dono:** `PUT /api/usuario/{id}` from Agente to Dono requires `email`, the person's real email (format with a dot in the domain; not used by another account). The login changes to that email, the access goes back to "convite pendente" and the invite goes out; until the person uses it, they keep signing in with the current password. After that, the new Dono has a working "Esqueci a senha". The panel asks for the real email when the profile changes.
- **Superadmin, same as the Dono:** a new Agente is created with a password set by the team and no invite (`conviteEnviado: false`); a Dono still gets the invite. For an existing agent, "Enviar link de senha" became "Definir senha" (`POST /api/admin/empresas/{id}/usuarios/{usuarioId}/senha`, audited as `definir-senha`); the email link is refused for agents.

---

## DEC-60 — Support tab: tickets from the Dono, answered in the superadmin

**Status:** 🟡 Decided by Davi Oliveira on 17/11/2026; implemented on branch `feature/suporte-tickets`. Migration `AddTicketsSuporte` (new tables, not applied to Supabase yet). Attachments need the private Storage bucket `suporte-anexos` and the `Storage__*` variables on Render.

**Decision:** the panel gets a **Suporte** tab, only for the Dono (the web panel is Dono-only already):
- **Open a ticket:** the Dono picks a subject (Dúvida, Problema/bug, Sugestão de melhoria, Assinatura e pagamento, Outro) and writes the message (10 to 4,000 characters).
- **Attachments:** up to 3 files per ticket, images (PNG, JPG, WEBP) or PDF, at most 5 MB each. A screenshot can be pasted into the message with Ctrl+V. Images are shrunk in the browser before upload (longest side 1,920 px, re-encoded as WEBP, or JPEG where WEBP is not available); a 16 MB phone-sized PNG became a 109 KB WEBP in the test. PDFs are stored as they are: they are usually compressed already, and recompressing them would need a tool such as Ghostscript on the server.
- **Emails:** the ticket goes to the Agesto team inbox (`Email__SuporteEmail`) with a copy to the Dono who opened it. Each team reply is also emailed to the Dono.
- **Follow-up:** the Dono sees each ticket's status (Aberto, Em andamento, Resolvido) and the team's replies in the tab.
- **Superadmin:** a **Suporte** page lists every company's tickets, filtered by status. The team replies and moves the status; a reply to an open ticket moves it to "Em andamento" unless another status is chosen. Replies and status changes go to the admin audit log.

**Why:** the launch plan needs a support channel (D14), and a ticket inside the panel keeps the history next to the company, instead of scattered across WhatsApp and email.

**How it works:**
- Tables `TicketsSuporte` and `RespostasTicketSuporte` (enums stored as text, RLS like the other tables). Company and author come from the token.
- Dono: `GET/POST /api/suporte` and `GET /api/suporte/{id}`, only the company's own tickets. At most 10 tickets per company in 24 hours (429), to protect the email quota.
- Team: `GET /api/admin/suporte?status=`, `GET /api/admin/suporte/{id}`, `POST /api/admin/suporte/{id}/respostas` and `PUT /api/admin/suporte/{id}/status`.
- Everything the Dono writes is HTML-escaped in the emails.
- Attachment storage: Supabase Storage, private bucket `suporte-anexos`, outside the database (the database keeps only name, type, size and path, in `AnexosTicketSuporte`). The API checks the real type by the file's first bytes, not by its name, and opens each file through a signed link valid for 10 minutes. The files are not attached to the emails; the emails say how many there are. Without `Storage__SupabaseUrl` and `Storage__ChaveSecreta`, tickets still work, but attachments are refused.

**Pending:** the Dono cannot reply inside the ticket yet (a new ticket is needed); the team cannot attach files to a reply; the agent app has no support tab.

---

## DEC-61 — Margin per hour per service: the job's margin is split by service revenue

**Status:** 🟢 Decided by Davi Oliveira on 24/11/2026 (KAN-29); in production since 24/11/2026 (PR #239, release #240) and tested by Davi. No migration.

**Decision:** cost lives only on product lines (DEC-19), so each completed job's margin (`ValorTotal − CustoTotal`) is split among the job's services in proportion to each service's revenue; when the services in a job have no revenue, it is split equally. Margin per hour is that margin divided by the service hours from DEC-45, and stays empty when a fixed-price service has no duration.

**Why:** it works with the data that already exists, needs no new field in the web or the app, and the service margins add up to the margin shown in Rentabilidade. A cost field on the service would need a migration and offline sync changes, and would only cover new jobs.

**Impact:** `ServicoReceitaItem` gains `Margem` and `MargemPorHora` (also sent to the AI agent with the other metrics). The Relatórios page shows "margem R$ X/h" per service, and the CSV export gains the Margem and Margem por hora columns. Product revenue in a job counts towards its services' margin. A service deleted from the catalogue still takes its share of the split, so its margin does not go to the other services, but it is not listed (as with revenue).

---

## DEC-62 — Public showcase (Vitrine) and customer reviews: shows the business and its services, rated only by served customers

**Status:** 🔵 Decided by Diego on 27/11/2026 as a **future plan, to implement later**. Not scheduled, out of the MVP launch scope (DEC-46). No code or migration yet.

**Decision:** when Agesto gets a public showcase where customers find service providers (the "Vitrine"), it shows the **business and its services, not the people**, and its ratings come only from completed jobs:

- **Who can review:** only a customer who was served. A review is tied to one completed atendimento (job); there is no open review form. One review per completed job.
- **Company rating:** one rating per company, the average of its reviews, with more weight for recent ones. It is shown in the Vitrine only after about 5 reviews, so one or two early reviews do not define the business. Optional questions about the company (punctuality, cleanliness, etc.) can be added later to the same review form.
- **Empresa (company) in the Vitrine:** shows its services, the area it serves and its single rating. It does not list its field agents: who goes to the customer is decided inside the company by the agenda and availability, and can change per service.
- **Autônomo (self-employed) in the Vitrine:** shows its services and also the person's name and photo, because there the business is the person.
- **Rating per agent:** exists only inside the panel, for the Dono (Owner) to follow the team. It is never public.
- **Filter Empresa / Autônomo:** comes from the account type, set on the company, not from the people in it.
- **Catalogue:** the Vitrine reuses the services already registered (`Servico`). The Dono picks which ones are shown and can add an optional "a partir de R$" (starting at) price. Nothing is shown by default.
- **One person, several links:** a person has one login and can have several links, for example Agente of Empresa X and Dono of their own self-employed account. When signing in, they choose which one to work in. Reviews stay attached to the link where the job happened: a review of a job done for Empresa X counts for Empresa X (and, internally, for that agent's rating there), never for the person's self-employed profile. The profiles are not linked publicly.

**Why:** the customer hires the business, not a specific employee, and in a company the person who shows up changes with the schedule. Rating only completed jobs keeps reviews honest (only real customers) and uses data Agesto already has. Weighting recent reviews lets a business recover from an old bad phase. Keeping each review on the link where it happened avoids mixing an employee's work for a company with their own self-employed business.

**Prerequisite, to decide before the Vitrine:** today a user belongs to exactly one company (`Usuario.EmpresaId`, one email per account), so the same person cannot be Agente of one company and Dono of another with the same login. Supporting several links needs a user-to-company link table (with the profile per link), a company choice at sign-in, and the token carrying the chosen company. This is a data model change with its own decision and migration, and must come before the Vitrine. The account type (Empresa / Autônomo) is also a new field on `Empresa`.

**Relation to other plans:** this replaces the "Avaliação depois do serviço" idea in TASKS.md ("Planos futuros", 13/11/2026; KAN-54) as the direction for reviews. The Google review link from that idea can still be offered to every customer, as Google's policy requires; the internal review described here is what feeds the Vitrine.

**Open points:** where and how the customer leaves the review (link after the job, like the quote approval link idea); the exact weighting of recent reviews and the minimum number of reviews; moderation and the Dono's reply to a review; how the customer searches the Vitrine (service, area, distance); LGPD for the Autônomo's name and photo and for review texts.

---

## DEC-63 — AI phase 2: the Agente proposes changes to pending jobs; only the Dono confirms

**Status:** 🟡 Decided by Davi Oliveira on 24/11/2026; implemented on branch `feature/KAN-97-ia-fase-2-acoes` (KAN-97), not in production yet. No migration.

**Decision:** the Agente chat can propose four changes to a **pending** job (atendimento): complete it, cancel it, reschedule it (new day and/or time, in Brasília time) or change who attends it. Davi chose these four; marking as paid and quote status stay out of this phase.
- The AI only proposes. The tool `propor_mudanca_atendimento` checks the request and returns a card; nothing is written by the API during the chat.
- The panel shows the card with the exact change ("Data: 26 nov., 14:00 → 27 nov., 09:00", "Responsável: João → Lia") and the buttons **Confirmar** and **Descartar**.
- **Confirmar** first reads the job again and writes only if it is still as in the proposal (pending, same date, same person); otherwise it says the job changed and asks for a new suggestion. It then calls the same `PUT /api/atendimento/{id}` the Atendimentos page uses, with the Dono's login, so the usual rules apply (the person must be active in the company; cancelling returns stock).
- The tool refuses: jobs that are not pending, a date and time in the past, an inactive person or one outside the company, cancelling together with other changes, rescheduling together with completing, and "changes" that change nothing. At most 3 proposals per answer, shared with the WhatsApp drafts.

**Why:** the owner can act on what the Agente found without leaving the chat, while the AI still never writes on its own (DEC-21). A card in the panel needs no new table or endpoint; a stored "pending action" on the API was the alternative, with a history of what the AI proposed, at the cost of a migration and more code.

**Impact:** `AcaoAgenteResponse` gains the proposal fields (`AtendimentoId`, current and new date, status and person). `listar_atendimentos` now also returns the time and the person's id. The prompt now says the AI never writes and must say a change is proposed, never done. Still open: phase 3 (proactive summaries and alerts).

## DEC-64 — The API stays on Render (Virginia); moving it to Brazil was evaluated and dropped for now

**Status:** ✅ Decided by Davi on 15/12/2026 (KAN-17). Nothing changes in production: DEC-32 stays (API on Render in Virginia, database on Supabase in N. Virginia).

**Decision:** the API and the database stay in the USA. Moving both to São Paulo was studied on 15/12/2026 to cut the delay of each call (about 120–150 ms to Virginia, against 10–30 ms in São Paulo), and every option had a cost Davi did not take now:
- **Oracle Cloud Always Free (São Paulo):** the only free option in Brazil. The sign-up from Brazil now offers only the Corporate customer type and requires a CNPJ, which the Agesto does not have yet. The repository work (Caddy, blue/green `deploy.sh`, ARM image, guide) was done in PR #285, closed without merging; the branch can be restored from it.
- **Fly.io (region `gru`):** about US$ 3.50–5 a month for one 512 MB machine, with no code change and the same little upkeep as Render. The exact São Paulo price was not confirmed.
- **VPS (Magalu Cloud about R$ 35 a month; Hostinger about R$ 28–30 on a 24-month plan, about R$ 60 on renewal):** a VM to look after, as with Oracle.
- **Google Cloud Run (São Paulo):** accepts a CPF and bills in reais. Scaling to zero would lose e-mails waiting in the in-memory queue (`EnvioDeEmailWorker`, DEC-54) and stop the hourly blocking for late payment (`AssinaturaWorker`, DEC-58) and the geocoding (`GeocodificacaoWorker`), so it needs code changes (Cloud Tasks, Cloud Scheduler); an always-on instance costs about US$ 40 a month or more (estimate). No hard spending cap, only budget alerts.
- **Changing the API's language:** does not help. Free edge platforms either limit CPU per call below what the login needs (Cloudflare Workers Free, 10 ms), forbid commercial use (Vercel Hobby) or are meant for small functions (Supabase Edge Functions). A rewrite would cover 19 controllers, 104 routes, about 15 thousand lines and 664 tests.

**Why:** none of the options was free and simple at the same time, and Render is already working with the warm-up (KAN-116) and the keepalive.

**Revisit when:** the Agesto has a CNPJ (Oracle Always Free becomes possible again), or the delay from Brazil becomes a real complaint (Fly.io in São Paulo is the shortest path). In both cases the API and the database move together to São Paulo (DEC-32).

## DEC-65 — Payments from the Dono's customers: the Agesto only makes paying easier; the money goes to the Dono's own account

**Status:** 🟡 Decided by Davi on 15/12/2026; not implemented. Phase 1 in KAN-123, phase 2 in KAN-124.

**Decision:** the Dono and the Agente can charge the customer through the Agesto, and the money goes straight to the Dono's own account. The Agesto never receives, holds or splits the money and takes no share of it; the marketplace model (sub-accounts and split, with a share for the Agesto) was dropped. Today the payment is only recorded by hand (`pagoEm` and the form of payment, PR #188); that stays as it is.
- **Phase 1 (KAN-123): Pix with the Dono's key.** The Dono enters the Pix key, the recipient's name and the city in Parametrização. The Pix code with the job's amount (Banco Central's BR Code), as a QR Code and as "copia e cola", is built on the device: in the job's detail on the web and in the Agente's app, where it works without internet (needs a new `eas build`). The payment is still confirmed by hand ("Pago").
- **Phase 2 (KAN-124): payment link with the Dono's Asaas account.** The Dono connects their own Asaas account (API key) in Parametrização. "Gerar link de pagamento" in the job creates the charge (Pix, boleto or card) in the Dono's account. The customer gets an Agesto link (`/pagar/{code}`) with a summary of the service and a button that opens Asaas's payment page; the Dono or the Agente sends it by WhatsApp (`wa.me`, DEC-56). Asaas's payment notice (webhook) marks the job as paid. Other providers (Mercado Pago, Stripe, Stone) come later, one at a time.

**Why:** charging at the end of the job is when the service provider most needs the system, and the Agesto already records the payment. Keeping the money out of the Agesto avoids the CNPJ, the contract with a provider and the rules for holding other people's money that the marketplace model needs. Pix with the Dono's key costs nothing and works in the field without signal; Asaas is Brazilian, covers Pix, boleto and card and notifies payments.

**Rules for phase 2:**
- The Dono's Asaas key is stored encrypted, is never returned by the API and is never written to the log. The encryption secret is an environment variable, out of Git.
- The webhook is accepted only with the company's own token, and it only marks as paid the charge the Agesto created for that company.
- The public page is the first public route that reads job data: random code that cannot be guessed, expiry, rate limit and the minimum about the customer (first name, service and amount; no CPF, phone or address).

**Still open:** Asaas asks for the payer's CPF or CNPJ to create a charge (the customer record has a CPF; decide whether it is sent or asked on the page); terms of use and privacy policy to update (the customer's data goes to Asaas in phase 2); whether phase 2 also reaches the Agente's app (it needs internet to create the charge).
