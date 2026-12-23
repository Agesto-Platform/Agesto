# Agesto — Tasks e Roadmap

> Espelho simplificado do Jira (projeto KAN). Para status detalhado, acessar o board em `agesto.atlassian.net`.
> Atualizar este arquivo sempre que uma task mudar de status ou uma nova decisão impactar o roadmap.
> **Jira keys (24/11/2026):** the current board started a new numbering on 18/11/2026, and the Git history up to 24/11/2026 was recorded there as KAN-61 to KAN-96. Keys in the launch tasks and in the open items below are the current ones. Keys in the historical tables (epics, Backend Core sprint, tables by area, `web-0x`, commit examples) come from the old board and do not match the current Jira.

## Transição para trabalho em equipe — 18/08/2026

| Item | Estado |
|---|---|
| Centralizar documentação em `docs/project/` | 🟢 Concluído |
| Definir integrantes, papéis e focos iniciais | 🟢 Concluído — revisto em 22/10/2026: Davi Gomes (mobile e geral), Davi Oliveira/`ghzpro034` (web e geral), Diego/`Depowo` (infra e redesign) |
| Criar organização GitHub e transferir para `Agesto-Platform/Agesto` | 🟢 Concluído |
| Configurar time `Core`, acessos mínimos e segundo Owner | 🟢 Concluído — Davi e Depowo são Owners |
| Proteger `develop` e `main` com PR, revisão e status checks | 🟢 Concluído — ruleset exige PR e os checks Backend, Web e Mobile; sem aprovação obrigatória (decisão de 10/10/2026) |
| Adicionar CI para backend, web e mobile | 🟢 Concluído — validado na promoção de governança |
| Auditar `REQUIREMENTS.md` reconstruído | 🟡 Em andamento — Davi Gomes, depois do lançamento |
| Publicar a linha local consolidada em `main` | 🟢 Concluído — merge `72b021b` |

---

## Lançamento do MVP (até 15/12/2026) — DEC-46

> Prioridade da equipe. Ensaio geral em 03/11, piloto de 04/11 a 28/11, revisão em 01/12 e lançamento em 15/12. Cada tarefa tem um responsável; quando outra pessoa participa, ela aparece entre parênteses. Ao terminar uma tarefa, troque o status aqui e no documento "Agesto: plano de lançamento do MVP" (aba "Tarefas por pessoa"). Origem: B = bloqueador do piloto, I = melhoria do piloto, L = lançamento, D = decisão do plano.

### Davi Gomes — mobile e geral

| Prazo | Tarefa | Origem | Status |
|-------|--------|--------|--------|
| 24/10 | Escolher o cliente piloto e confirmar que os agentes usam Android. Enquanto não há cliente, a validação segue com um usuário de teste (Diego, 28/10) | D1 | A fazer |
| 24/10 | CPF com dígito verificador no app e cliente ainda não enviado editável | B5 | Feito (PR #107, 28/10) |
| 27/10 | APK: `mobile/eas.json`, `android.package` = `br.com.agesto.app`, `expo-updates` e aviso de versão nova (DEC-47; ícone vem do Diego) | B1 | Feito (PR #108, 28/10); o primeiro `eas build` é do Diego |
| 31/10 | Sessão de 30 dias na API e no app, com revogação ao desativar (DEC-50) | B4, D7 | Feito (PR #109, 28/10) |
| 31/10 | Texto dos termos de uso e da política de privacidade, com revisão jurídica | B6, D8 | Em andamento: rascunho pronto, falta a revisão jurídica. As páginas públicas `/termos` e `/privacidade` já existem no web (PR #115) e recebem o texto em `web/src/pages/legal/textos.ts` |
| 31/10 | Tela de aceite dos termos no app | B6 | Feito (PR #110, 28/10); migration `AddUsuarioAceiteTermos` aplicada no Supabase em 28/10 |
| 31/10 | Acordo do piloto por escrito: período grátis ou com desconto, uso dos dados | D9 | Em andamento: rascunho pronto, falta fechar com o cliente piloto |
| 04/11 | Conta do Dono piloto, catálogo, clientes, agentes e treino presencial | Piloto | A fazer |
| 10/11 | Página de download do APK com passo a passo de instalação (`/baixar` no web) | L3 | Feito (PR #111, 28/10) |
| 14/11 | Busca no app, motivo da recusa e cancelar atendimento no app | I1 a I3 | Feito (PR #112, 28/10) |
| 28/11 | Sincronizar ao abrir o app e quando a internet volta | I5 | Feito (PR #113, 28/10) |
| 28/11 | Retomar ou descartar o lote de outubro (PRs #98 a #102: paginação, bloqueio da conta, exclusão de usuário com anonimização e duração do serviço) | DEC-42 a 45 | Feito: paginação (PR #98, DEC-42, 28/10); bloqueio da conta, exclusão de usuário e duração do serviço integrados por Davi Oliveira em 11/11 (PR #133, release #134, DEC-43 a 45), migration aplicada no Supabase |
| 01/12 | Revisão do piloto e preço da assinatura (todos participam) | D10 | A fazer |
| 12/12 | CNPJ e nota da assinatura; formalizar a propriedade das contribuições (DEC-29) e decidir se o repositório segue público (DEC-24) | Legal | A fazer |

### Davi Oliveira — web e geral

| Prazo | Tarefa | Origem | Status |
|-------|--------|--------|--------|
| 24/10 | CPF com dígito verificador no web | B5 | Feito (PR #117, 28/10) |
| 31/10 | Tela de aceite dos termos no web (a API já existe desde o PR #110) | B6 | Feito (PR #119, 28/10) |
| 03/11 | Testes integrados com web, app, API e PostgreSQL reais, como roteiro do ensaio geral (KAN-43) | Portão | A fazer |
| 14/11 | "Esqueci a senha" do Dono por email (API e web) | I4 | Feito no código (12/11, DEC-54): telas `/esqueci-senha` e `/redefinir-senha`, envio pelo Brevo. Em `main` desde 12/11 (release #163); Brevo configurado no Render e envio testado em produção. Desde a DEC-55 vale também para o Agente, no app e no web. Update 17/11/2026: since DEC-59 the email link is for the Dono only; the Dono sets the agent's new password in the panel |
| ~~17/11~~ | ~~Desenhar o fluxo do cadastro aberto: tela, email de verificação e período de teste (DEC-48)~~ | D11 | Cancelado (12/11): sem cadastro aberto, a venda é por contato (DEC-57) |
| ~~28/11~~ | ~~Cadastro aberto no ar com verificação de email e período de teste~~ | L1 | Cancelado (12/11, DEC-57). A conta nova é criada pela equipe no superadmin, com convite por email (DEC-55) |
| 01/12 | Canal de suporte: WhatsApp Business e email | D14 | Em parte: a aba Suporte no painel do Dono está em `main` desde 17/11 (PR #216, release #217; DEC-60). O Dono abre chamados com até 3 anexos, a equipe responde no superadmin e os dois recebem email. Migration `AddTicketsSuporte` e bucket privado `suporte-anexos` no Supabase em 17/11. Falta o WhatsApp Business |
| 08/12 | Cobrança mínima no web: atendimento pago ou em aberto, forma e data do pagamento | L5 | Feito (PR #188, release #189, 13/11): aba "A receber" com total, selo Pago/A receber na lista e registro de data e forma no detalhe (`PUT /api/atendimento/{id}/recebimento`, só Dono). Migration `AddRecebimentoEDesfazerPagamento` aplicada no Supabase em 13/11 |
| 08/12 | Manual do usuário curto para o Dono e o agente (KAN-44) | L4 | Done (PR #230, release #231, 23/11/2026; the PRs cite the old key KAN-42). Public page `/manual` on the web, text only, in Portuguese; opened from "Ajuda" and "Precisa de ajuda?" in the panel, from the Suporte tab, and from the app's "Mais" tab through `App__UrlManual` (set on Render on 23/11/2026; reaches phones only in the next APK). Prints as PDF for the pilot training |
| 12/12 | Controle de assinatura: quem pagou e quem está em atraso | L5 | Feito (PR #184, release #185, 13/11; DEC-58): pagamento registrado no superadmin, bloqueio manual e automático após 10 dias de carência, aviso ao Dono e trava de licenças. Desfazer o último pagamento registrado por engano: PR #188, release #189 (13/11). Migrations `AddAssinatura` e `AddRecebimentoEDesfazerPagamento` aplicadas no Supabase |
| 12/11 | Página de apresentação com preço, termos, download e contato | L4 | Feito (PR #172, release #173, 12/11; `/conheca` no PR #174, release #175, 13/11; testado pelo Davi): página de venda na raiz do web, com assinatura de R$ 49,90 (Dono e 1 funcionário) e R$ 19,90 por funcionário a mais; pagamento por cartão, boleto ou Pix, combinado no contato (DEC-57) |
| 10/11 | IA: relatório de insights e chat do painel Agente (DEC-21), fora do escopo do lançamento | Extra | Feito (PRs #126 a #130, 10/11); chave `Insights__AnthropicApiKey` no Render. Update 23/11/2026: phase 1 of the AI expansion (KAN-60; the PRs cite the old key KAN-77) in production since 24/11/2026 (PR #232, release #233) and tested by Davi with the real AI: read-only queries on demand and WhatsApp drafts (see DEC-21). Phases 2 (actions with confirmation) and 3 (proactive summaries and alerts) wait for Davi. Update 24/11/2026: phase 2 decided (DEC-63, KAN-97): the Agente proposes completing, cancelling, rescheduling or reassigning a pending job, and only the Dono's click on the card writes it; in review on branch `feature/KAN-97-ia-fase-2-acoes`. Phase 3 still waits for Davi |
| 10/11 | Área de superadmin em `/admin`: empresas, usuários, equipe e auditoria (DEC-52) | Extra | Feito (PR #131, release #132, 10/11); primeiro admin criado |
| — | Superadmin: bloqueio por conta no login de admin e verificação em duas etapas (DEC-52) | Extra | Feito (PR #182, release #183, 13/11): 5 senhas erradas bloqueiam 15 min; código de 6 dígitos por email no login. Migration `AddAdminLoginSeguro` aplicada no Supabase |
| — | Senha provisória derrubar as sessões já abertas do usuário (DEC-50, DEC-52, DEC-53) | Extra | Done (KAN-31): in production since 24/11/2026 (PR #236, release #237) and tested by Davi; redone from PR #155, which was closed. Also covers the password set by the Dono and by the team. Migration `AddUsuarioVersaoSessao` applied on Supabase on 24/11/2026 |
| — | Encurtar a validade do token de admin (`Admin__ExpiresMinutes`) enquanto o web usar `localStorage` (DEC-53) | Extra | Feito (PR #188, release #189, 13/11): padrão de 24 horas (1440 min), decidido pelo Davi Oliveira; `Admin__ExpiresMinutes=1440` também no Render (13/11) |
| — | Migrar o token do web para cookie httpOnly no primeiro gatilho da DEC-53 (domínio próprio, cliente pagante ou fim das contas de teste) (KAN-33) | Extra | Update 24/11/2026: API side in production and switched off (`Auth__CookieSessao`, PR #236, release #237); turning it on and moving the web to the cookie waits for the own domain (KAN-16) |
| 12/11 | Convites por email: acesso novo (pelo Dono ou pela equipe do Agesto) e convite de admin, com a pessoa criando a própria senha; fim da senha provisória (DEC-55) | Extra | Feito (PR #162, release #163, 12/11); migrations aplicadas no Supabase e envio testado em produção |
| — | IA: registrar o consumo por empresa (`TenantUsage`) e limite por plano (DEC-21) | Extra | Feito (PR #176, release #177, 13/11; testado pelo Davi): tabela `UsosIa` (migration aplicada no Supabase) e 20 perguntas por empresa por dia. Limite por plano: não se aplica enquanto houver um plano só (decisão do Davi, 13/11) |
| 12/11 | RLS nas tabelas do superadmin (`AdminsPlataforma`, `AuditoriasAdmin`), que ficaram de fora do `EnableRlsLockdown` (DEC-34, DEC-52) | Extra | Feito (PR #166, release #167, 12/11): migration `EnableRlsSuperadmin` aplicada no Supabase, com a policy do `agesto_api`. Não havia exposição (`anon` e `authenticated` sem privilégio, Data API desligada). Conferido em 13/11: as 18 tabelas com RLS |
| 12/11 | WhatsApp por link `wa.me`: enviar o orçamento pelo WhatsApp e abrir a conversa com o cliente no web e no app (DEC-56) | Extra | Links feitos (PR #168, release #169, 12/11). Orçamento em PDF no lugar da mensagem: feito (PR #170, release #171, 12/11). Conversa dentro do Agesto fica para depois, pela API oficial (DEC-56) |
| 14/11 | Agenda com histórico desde a criação da empresa e avisos do dia | Extra | Feito (PR #195, release #196, 14/11), sem migration. No web, a Agenda navega mês a mês desde a criação da empresa e mostra também os atendimentos sem data agendada; o seletor de período saiu da Agenda. O sino da barra de cima mostra os pendentes de hoje e os atrasados (`GET /api/atendimento/avisos`, só Dono). No app, aviso às 7h nos dias com atendimento pendente, que só chega aos celulares no próximo APK |
| 17/11 | App on Expo SDK 58, so it opens in Expo Go on the iPhone; also fixes the first open of the app ("no such table: agenda") | Extra | Done (PR #213, release #204, 17/11). Reaches phones only in the next APK |
| 17/11 | Field agent signs in with the password set by the Dono, no email verification; the Dono resets it with "Definir senha" (DEC-59) | Extra | Done (PR #214, release #204, 17/11), no migration. Open: a new password does not sign out sessions already open (SEG-01); an agent with a made-up email promoted to Dono has no "Esqueci a senha"; the superadmin still creates agents through the email invite. Update 24/11/2026: all three resolved and in production since 24/11/2026 (KAN-31, KAN-32; PR #236, release #237; tested by Davi; see DEC-59) |

### Diego — infra e redesign

| Prazo | Tarefa | Origem | Status |
|-------|--------|--------|--------|
| 24/10 | Render Starter para o piloto e o lançamento (DEC-49) | B2, D2 | A fazer. Não é mais para a API não dormir: desde 11/11 o Worker `agesto-keepalive` mantém a API e o banco acordados (DEC-32). O plano pago segue previsto na DEC-49 |
| 24/10 | Organização `agesto` no expo.dev, com os dois Davis | D3 | A fazer. Update 17/11/2026: falkz-cmd's branch `chore/eas-projeto` (no PR yet) changes the `owner` in `mobile/app.json` to `agesto-platform` and adds the EAS `projectId`; the Expo accounts that open the app need to belong to that organization |
| 24/10 | Monitor do `/health` com alerta e chave `Geocoding__OpenRouteServiceApiKey` no Render | B7, B9 | A fazer |
| 24/10 | Acesso de push e merge para os Davis, ou o app do Claude no GitHub da organização | Operação | A fazer |
| 27/10 | Ícone, ícone adaptativo e splash do Agesto para o APK | B1 | A fazer |
| 31/10 | Backup diário com `pg_dump` (GitHub Actions) e um teste de restauração (DEC-49) | B3 | A fazer |
| 31/10 | Primeiro `eas build` antes do ensaio | B1, B8 | A fazer. A promoção `develop → main` que fazia parte desta tarefa já acontece a cada release (a última foi a #189, em 13/11), e a migration `AddUsuarioAceiteTermos` está no Supabase desde 28/10. Update 17/11/2026: the app is now on Expo SDK 58 (PR #213, release #204); the build also depends on the EAS project link in `chore/eas-projeto` |
| 03/11 | Ensaio geral com os dois Davis | Portão | A fazer |
| 10/11 | Domínio próprio na web e na API, com CORS e CSP ajustados | L2, D12 | A fazer |
| 10/11 | Conta no provedor de email por API e chave no Render | I4, L1 | Feito (12/11): conta no Brevo (DEC-54) e variáveis `Email__*` no Render; o passo a passo está em `deploy/README.md`, seção 11 |
| 17/11 | Fechar o design system | D13 | Em revisão (KAN-41): papéis de cor, tipografia, forma e componentes em `DESIGN.md`, seção 12; app com tema claro e escuro seguindo o aparelho; teste de paridade das cores entre web e app |
| 05/12 | Cópia da chave de assinatura do APK guardada fora do repositório e do Expo | B1 | A fazer |
| 12/12 | Redesign do web (DEC-51): em `main` desde 25/10; falta o acabamento final | L6 | Em andamento. Update 17/11/2026: the Azul petróleo palette on the web (PR #201) and the app redesign with the Petróleo palette and the Geist font (PR #202) were merged straight into `main` and reached `develop` through PR #213 |
| 12/12 | Supabase Pro antes do lançamento (DEC-49) | L2 | A fazer. Conferido em 13/11: organização no plano Free, que não tem backup diário; banco com 12 MB |
| 12/12 | APK de produção no link de download e última promoção para a `main` | L3 | A fazer |

---

## Load test of 10/12/2026: recommendations

> Local load test with the limits of Render Free (API with 0.1 CPU and 512 MB) and Supabase Free, in two runs: 1 Agente per empresa and 5 Agentes per empresa (local report by Davi, outside the repository). The bottleneck was always the API CPU; the database stayed far from its limits and there were no errors, only slowness. Capacity with headroom after KAN-114: about 50 empresas using the system at the same time, that is ~200 solo empresas or ~150 with 5 Agentes, assuming 1 in 10 active at peak. Every item is a proposal; Davi decides if and when.

| # | Recommendation | Jira | Status |
|---|---|---|---|
| R1 | EF Core log at `Warning`: logging every SQL command took ~45% of the API CPU | KAN-114 | Done: in production since 10/12/2026 (PR #271, release #272) |
| R2 | Compress API responses with gzip at the fastest level, except `/api/auth` and `/api/admin/auth`: the app's Carga goes from 104 KB to 12.6 KB. Brotli left out because it cost 20% to 28% of throughput at 0.1 CPU | KAN-114 | Done: in production since 10/12/2026 (PR #271, release #272); not yet checked in production |
| R3 | Check in Cloudflare that the `agesto-keepalive` Worker is running | KAN-115 | Done: Davi confirmed on 10/12/2026 that the Worker is running |
| R4 | Cut the 3 to 5 minutes of slowness after each deploy: warm up the main routes and test ReadyToRun | KAN-116 | Done: in production since 11/12/2026 (PR #275, release #276; build fix PR #277, release #278). `AquecimentoWorker` runs the main routes on a nonexistent company before `/health` returns 200 (at most 120 s), and the Dockerfile publishes with ReadyToRun for linux-x64. Local test at 0.1 CPU: Dono's first login from ~8 s to ~2.3 to 4.9 s, first session from ~14 s to ~6 to 8 s, `/health` without warm-up from ~16 s to ~11 s with ReadyToRun. The first deploy (release #276) failed in the Docker build with NETSDK1094, because the restore did not know about ReadyToRun; PR #277 fixed it. Checked on Render on 11/12/2026: "API aquecida em 14109 ms (0 passo(s) com falha)" in the log, deploy live in 1 min 34 s |
| R5 | Deploy outside business hours and do not sign out every session at once (10 logins at the same time took ~27 s) | KAN-117 | To do |
| R6 | Every month, read outbound traffic and hours on Render, database size on Supabase and API CPU | KAN-118 | To do, during the pilot |
| R7 | Paid Render plan (Starter) for the launch: 5 times more CPU and no sleep; the gain was not measured | KAN-12 | To do; test numbers added to the card |
| R8 | Run the test again with the app's real behaviour, on Linux with 0.1 CPU, and measure database→API traffic | KAN-119 | To do, before the launch |
| R9 | Limit the date window or add an index to the dashboard's "last sale per product" query (grew from ~1.2 ms to 17–25 ms with 3 times more jobs) | KAN-120 | To do, when the database has ~1 year of data |

---

## Panel and API speed (22/12/2026)

> Fewer requests and fewer database round trips on Render Free (0.1 CPU). No migration. Jira: KAN-125. Status: done, in production since 22/12/2026 (PR #300, release #301). Automated tests use SQLite and mocks; Davi tested suggested materials and an orçamento conversion in production on 22/12/2026. The speed gain was not measured.

| ID | Change | Where |
|---|---|---|
| VEL-01 | Bug fix: "Adicionar sugeridos" saved only the first material but said all were added, because the double-click lock dropped the other requests. It now sends one request with the whole list | `AtendimentoDetail.tsx` |
| VEL-02 | `POST /api/atendimento/{id}/itens`: up to 100 items, all or none, in one transaction, with one stock update per product and one total. The web uses it for every added item, and the orçamento conversion uses the same service | `ItensAtendimentoService.cs` |
| VEL-03 | Browsers keep the CORS preflight for 2 hours. The panel's period now ends at the end of today, so the dashboard URL stays the same all day. The stock-out forecast counts days by duration (it counted one extra day after 21:00 in Brasília) and "produto parado" still counts 30 days from now | `Program.cs`, `period.ts`, `MetricasRepository.cs` |
| VEL-04 | Smaller responses: `GET /api/atendimento/proximo` for the Visão geral, `?blocos=` on the dashboard for Produtos and Serviços, and the agenda query reads only the fields it shows, with services and products in separate queries | `AtendimentoRepository.cs`, `MetricasService.cs`, `web/src/lib/queries.ts` |
| VEL-05 | The empresa's configuration stays in memory for up to 5 minutes and is cleared on save. The sync still reads it from the database | `ConfiguracaoRepository.cs` |
| VEL-06 | Left for later: caching the token check for 30 s, because a blocked user could stay active for that time | `TokenRevalidator.cs` |

---

## Correções da auditoria de 17/11/2026

> Auditoria completa da `develop` `0be630f`, com API local e PostgreSQL descartável (relatório local do Davi, fora do repositório). Os três achados abaixo foram corrigidos em 17/11 a pedido do Davi; os demais seguem só no relatório. Update 23/11/2026: the API and web fixes are in `main` since 18/11 (PR #224); the app fixes reach phones only in the next APK and were not tested on a device.

| ID | Problema | Onde | Status |
|----|----------|------|--------|
| MOB-01 | Entrar com outra conta no app apagava sem aviso os registros ainda não enviados da conta anterior (por exemplo, depois de a sessão cair por 401). Os botões "Sair" de aceitar termos e de trocar senha também apagavam sem avisar, e a contagem de pendências ignorava os serviços criados no app | `mobile/src/auth/localData.ts` (`ensureLocalOwner`) | Feito (PR #220, 17/11): o login mostra o email da conta anterior e pede "Apagar e entrar" antes de apagar; todo "Sair" avisa das pendências |
| MOB-03 | Uma correção feita enquanto a Descarga estava no ar, ou depois de um envio sem resposta, ficava marcada como enviada, mas o servidor a ignorava porque o uuid já estava gravado | `mobile/src/sync/sync.ts` | Feito (PR #220, 17/11): o registro fica travado para edição durante o envio e até uma sincronização com resposta (a trava fica gravada no aparelho), e salvar um registro enviado com a tela aberta é recusado. Sem internet, um registro com envio incerto só pode ser corrigido depois da próxima sincronização |
| J-02 | O gráfico "Receita por dia" do dashboard não somava o mesmo que o faturamento e podia mostrar a receita no dia errado por causa do fuso | `MetricasRepository.cs`, `web/src/pages/Dashboard.tsx` | Feito (PR #221, 17/11): a API manda `receitaPorDia` com a mesma base do faturamento (atendimentos concluídos), pelo dia de Brasília, e o web lê a data sem deslocar. Se o web for publicado antes da API, o gráfico fica vazio até a API nova subir |

---

## Achados altos da auditoria de 10/11/2026 — em aberto

> Auditoria em modo rápido da `develop` `4da57dc`, com API local e PostgreSQL descartável (relatório local do Davi, fora do repositório). Os quatro de estoque e conversão e o SEG-01 foram reproduzidos por um verificador independente, por HTTP contra Postgres real; PAG-01, PAG-02 e PERF-01 foram confirmados pela leitura do código. Conferidos de novo na `develop` `c58b44e` (11/11): continuam abertos. O COD-01 (exclusão física de usuário) foi resolvido pelo PR #133. O COD-03 (médio: vendas simultâneas do mesmo produto em atendimentos diferentes se sobrescreviam) foi resolvido junto com o E2E-01 pelo PR #143, release #144 (11/11): `Produto.QuantidadeEstoque` virou token de concorrência, e a gravação que perde a corrida recebe 409 no web ou fica pendente no app. Responsável e prioridade dependem do Davi.

| ID | Problema | Onde | Decisão do Davi | Status |
|----|----------|------|-----------------|--------|
| E2E-01 | Converter o mesmo orçamento em paralelo cria dois ou mais atendimentos e perde atualizações de estoque (5 chamadas simultâneas: 15 unidades lançadas, estoque caiu só 3) | `OrcamentoService.cs:159-171` (checagem de "já convertido" fora de trava), `ItemProdutoService.cs:63-73` (estoque gravado como valor absoluto) | — | Feito (PR #143, release #144, 11/11): reserva do orçamento com `UPDATE` condicional na transação; a segunda conversão recebe "Orçamento já foi convertido." |
| E2E-02 | Serviço de empreitada com quantidade 2: o orçamento cobra 2 × valor, o atendimento convertido cobra 1 × valor | `OrcamentoService.cs` (subtotal sempre quantidade × preço) × `ItemServicoService.cs:59-60` (empreitada ignora a quantidade, DEC-04) | Travar a quantidade em 1 (11/11) | Feito (PR #149, 11/11): o orçamento recusa empreitada com quantidade diferente de 1, e o formulário do web trava o campo em 1; para cobrar de novo, outra linha. Nenhum orçamento em produção tinha empreitada com quantidade maior que 1 |
| E2E-03 | Desligar e religar "Controla estoque" cria estoque fantasma: o item lançado com a chave desligada devolve unidades ao ser excluído | `ItemProdutoService.cs:66,161` e `AtendimentoService.cs:143` (a devolução consulta a chave atual, não a do lançamento) | — | Feito (PR #146, release #147, 11/11): cada item guarda se baixou o estoque (`ItemProduto.EstoqueBaixado`), e só esses devolvem ao serem excluídos; migration aplicada no Supabase marcou os itens antigos pela regra anterior |
| E2E-04 | Cancelar o atendimento não devolve o estoque, e as métricas tratam o cancelado como se não tivesse consumido: as unidades somem | `AtendimentoService.cs` (o PUT só troca o status) × `MetricasRepository.cs` (filtra `Status != Cancelado`) | Cancelar devolve o estoque: sim (11/11) | Feito (PR #146, release #147, 11/11): cancelar devolve o estoque, inclusive pela conclusão do app; sair de Cancelado baixa de novo e é recusado sem saldo. As métricas, que já excluem o cancelado, ficam coerentes |
| SEG-01 | Trocar ou redefinir a senha não derruba o token de 30 dias, e reativar o usuário faz o token antigo voltar a valer: não há como encerrar a sessão de uma conta comprometida | `TokenRevalidator.cs` (confere só ativo, removido, empresa, perfil) | Versão de sessão no usuário (migration) e comportamento ao reativar | Em espera (12/11): implementado e testado no PR #155 (branch `feature/fix-SEG-01`), aberto e **sem merge**; por decisão do Davi, não entra na `develop` agora. Conferido em 13/11: o PR agora tem conflito com a `develop` também no código (`Usuario.cs`, `UsuarioService.cs`, `AdminEmpresaService.cs`, testes de usuário e de admin) e em DECISIONS.md e TASKS.md; ao retomar, atualizar a branch e gerar de novo a migration `AddUsuarioVersaoSessao` depois das migrations de 13/11 (ainda não aplicada no Supabase). Update 17/11/2026: more relevant since DEC-59, because a password set by the Dono does not sign out the agent's open sessions. Update 24/11/2026 (KAN-31): done and in production since 24/11/2026 (PR #236, release #237; tested by Davi), with the migration generated again and applied on Supabase; PR #155 was closed |
| PAG-01 | Web e app não usam a paginação da DEC-42: com 10 mil clientes, a lista vem com 3 MB; com 30 mil atendimentos, 9,5 MB, e tudo é desenhado de uma vez | `web/src` e `mobile/src` (nenhuma chamada com `?pagina=`) | Paginação obrigatória com teto depois da migração das telas; "Carregar mais" de 50 em 50, com busca e filtros no servidor (11/11). Em três fases: (1) telas Clientes e Atendimentos; (2) campos de escolha de cliente e produto com busca, e Dashboard; (3) paginação obrigatória com teto de 100 | Fase 1 feita (PR #153, 11/11). Fases 2 e 3 feitas (12/11): campos de cliente, produto e serviço com busca no servidor; Dashboard só com os 6 últimos; Orçamentos, Produtos e Serviços de 50 em 50, com busca; nomes de cliente e itens nas respostas; `GET /api/orcamento/resumo`; as cinco listas sempre paginadas (sem parâmetros, página 1 com 20). Ver DEC-42 |
| PAG-02 | A agenda aceita qualquer período: a tela Atendimentos pede o ano inteiro (6,3 MB, p95 de 5,8 s com 10 usuários simultâneos, medido localmente) | `AtendimentoRepository.cs:36-44`, `web/src/lib/queries.ts:26` | Teto de 62 dias; tirar "Ano" da Agenda; a API manda o resumo na lista (11/11) | Feito (PR #150, 11/11): agenda acima de 62 dias volta 400; a Agenda do web tem só 7 dias e Mês; a lista de atendimentos traz o resumo, e Atendimentos e Clientes não pedem mais a agenda do ano |
| PERF-01 | O app sempre pede a Carga completa (3,8 MB com o volume do teste) e regrava cada tabela inteira no SQLite; a API já aceita `ultimaSincronizacao` | `mobile/src/sync/sync.ts:28-33`, `mobile/src/db/sqliteDb.ts:17-24` | Carga incremental com exclusões (tombstones) | Feito (PR #151, 11/11): com Carga de menos de 7 dias, o app pede só o que mudou e apaga os ids excluídos; a completa volta na primeira vez, a cada 7 dias e com API sem `removidos`. Local: 3,7 MB na completa, 473 B na incremental sem mudanças |

---

## Status dos Épicos

> Old board epics. Current Jira epics: KAN-4 (E1 back end and infra), KAN-5 (E2 agent app and APK), KAN-6 (E3 web panel), KAN-7 (E4 security and LGPD), KAN-8 (E5 pilot, sales and legal), KAN-9 (E6 design), KAN-10 (E7 docs and QA).

| Épico | Descrição | Status |
|-------|-----------|--------|
| KAN-11 | Infraestrutura & DevOps | 🟡 Em andamento |
| KAN-19 | Backend Core (C# / ASP.NET) | 🟢 Essencialmente completo |
| KAN-30 | Módulo IA/Insights (Python) | ⚫ Obsoleto — descartado (DEC-21 resolvida: IA roda em C# no backend) |
| KAN-37 | Documentação & QA | 🟡 Em andamento |
| KAN-44 | Frontend Web (React) — Módulo Dono | 🟢 Completo (web-01 a web-14, sidebar 100% funcional + testes base, ver DEC-25) — em produção contra a API real (DEC-32) |
| KAN-69 | Domínio Prestador de Serviço (Orçamento, Agenda, Item genérico, valor editável) | 🟢 Backend essencialmente completo — migrations aplicadas e rota fase 1 entregue (DEC-37/38); falta descarga de orçamento no sync e "Otimizar dia" (fase 2) |
| KAN-77 | Camada de Métricas & Dashboards | 🟡 Em andamento |
| — | Mobile (React Native) — App do Agente | 🟢 Completo (mob-01 a mob-07, offline-first, ver DEC-26) — em produção contra a API real (DEC-32), atendimento no nível do web (DEC-39) |

---

## Sprint Atual — Backend Core

### ✅ Concluídas

| KAN | Descrição | Responsável |
|-----|-----------|-------------|
| KAN-20 | Entidade Usuario + AuthService (JWT) | Luan |
| KAN-21 | Entidade Configuracao | Davi Gomes |
| KAN-22 | CRUD Cliente | Davi Gomes |
| KAN-23 | CRUD Produto + controle de estoque* | Davi Gomes |
| KAN-24 | CRUD Servico | Luan |
| KAN-25 | Atendimento + calcularTotal() | Davi Gomes |
| KAN-26 | ItemProduto + ItemServico | Luan |
| KAN-27 | Filtros de Atendimento Híbrido | Davi Gomes |
| KAN-28 | Testes unitários (xUnit + Moq) | Luan |
| KAN-29 | Migration InitialCreate + Supabase | Diego |
| KAN-56 | Entidade Empresa + refatoração multi-tenant | Davi Gomes |
| KAN-57 | Campo Perfil no Usuario + claims JWT | Davi Gomes |
| KAN-58 | Remover campos BYOK da Configuracao | Davi Gomes |
| KAN-59 | Controller/Service/Repository da Configuracao | Davi Gomes |
| KAN-62 | Cobrança por empreitada no Servico | Davi Gomes |
| KAN-63 | Corrigir extração de empresaId nos controllers (bug multi-tenant) | Davi Gomes |
| KAN-55 | DELETE /api/usuario (LGPD) | Luan |
| KAN-60 | Endpoints de sincronização Mobile (Carga e Descarga) | Davi Gomes |
| KAN-64 | Migration `ConvertEnumsToString` (DEC-08) | Diego |
| KAN-65 | Converter Uuid de string para Guid nativo (DEC-09) | Davi Gomes |
| KAN-66 | Alinhar versões EF Core entre Api e Tests em 8.0.11 (DEC-13) | Diego |
| KAN-67 | Padronizar exceções nos Services (NotFoundException + 404 tipado) | Davi Gomes |
| KAN-68 | UpdatedAt automático via SaveChangesAsync override (ChangeTracker) | Davi Gomes |
| KAN-61 | Validar CRUD Cliente para Mobile | Davi Gomes |

> *KAN-23: controle de estoque agora **integrado ao fluxo de vendas** via DEC-11 — fix commitado em 17/06/2026. Cascade soft delete de itens e devolução de estoque ao deletar atendimento também implementados (commit `1b8b433`), assim como o wrap da descarga de sincronização em transação DB (commit `35c0587`).

### 🔴 Pendentes — Backend Core

| KAN | Descrição | Prioridade | Responsável | Depende de |
|-----|-----------|------------|-------------|------------|
| — | ~~Paginação no GetAllAsync~~ ✅ PR #98 (paginação opcional, DEC-42), retomado e mesclado em 28/10/2026 | Baixa | Davi Gomes | — |

> Backend Core está essencialmente completo: em 11/11/2026, build verde e 346 testes xUnit aprovados no .NET 10 (DEC-40). `TryGetEmpresaId` e `TryGetUsuarioId` estão em `ApiControllerBase`; CPF, multi-tenant e sincronização possuem cobertura automatizada. A API roda contra o PostgreSQL do Supabase em produção (DEC-32); os testes automatizados ainda não rodam contra um PostgreSQL real (KAN-14/KAN-41).

---

## Domínio Prestador de Serviço (old board: KAN-69)

> Épico que reúne os refinamentos do pivô de produto (DEC-15 a DEC-19, DEC-22, DEC-23): Orçamento, Agenda/Rota e item de atendimento genérico. O batch está publicado nas linhas `develop` e `main` de `Agesto-Platform/Agesto`.

### ✅ Concluídas

| KAN | Descrição | Responsável | Commit |
|-----|-----------|-------------|--------|
| KAN-72 | Item de atendimento genérico: `ItemProduto.ProdutoId` nullable + `Descricao` + `Custo` (DEC-18/DEC-19); `ItemServico.ServicoId` continua obrigatório — serviço fora do catálogo é cadastro rápido, não linha efêmera (DEC-22); valor de item (`PrecoUnitario`) digitável/editável nos dois, com catálogo como sugestão/default (DEC-23); baixa de estoque só quando há `ProdutoId` | Davi Gomes | `61a9c29` |
| KAN-73 | Margem por atendimento: `ItemProduto.Custo` alimenta `Atendimento.CustoTotal`, exposto como `Margem = ValorTotal − CustoTotal` em `AtendimentoResponse` (DEC-19) | Davi Gomes | `61a9c29`, `2b0d253` |
| — | Orçamento como entidade separada do Atendimento (DEC-16): entidade `Orcamento` + `ItemOrcamento`, CRUD e conversão transacional `POST /api/orcamento/{id}/converter` (só converte se `Aprovado`; baixa de estoque só na conversão) | Davi Gomes | `fffaba0` |
| — | `Cliente.Endereco` (DEC-17, parte 1): campos `Logradouro`, `Numero`, `Bairro`, `Cidade`, `Cep` | Davi Gomes | `da828bc` |
| — | Agendamento (DEC-17, parte 2): `Atendimento.DataAgendada` + `GET /api/atendimento/agenda` com filtro por perfil (Agente só a própria; Dono todas/filtra) via novo helper `TryGetPerfil` em `ApiControllerBase` | Davi Gomes | `7007361` |

### 🟡 Batch "insights do protótipo" — concluído

> Lote de melhorias inspiradas no protótipo mobile aprovado, entregues após o batch principal do KAN-69, commit `5e82411`.

| Item | Descrição | Commit |
|------|-----------|--------|
| Agenda enriquecida | `GET /api/atendimento/agenda` passou a devolver `AgendaItemResponse` (nome/telefone/endereço do cliente + resumo do serviço), eliminando o N+1 no consumo mobile | `5e82411` |
| Rentabilidade agregada | Novo `GET /api/metrics/rentabilidade` + bloco `Rentabilidade` no `DashboardResponse` (faturamento, custo, margem, margem %, ticket médio, nº de atendimentos — só `Concluido` no período). Alimenta os KPIs do painel Web do dono | `5e82411` |
| Orçamentos na Carga do sync | `SyncCargaResponse.Orcamentos` — o agente vê propostas offline | `5e82411` |

### 🔴 Pendências residuais do prestador

| Item | Descrição | Prioridade | Responsável | Depende de |
|------|-----------|------------|-------------|------------|
| Margem/hora por serviço (KAN-29) | Parte restante do antigo KAN-79 — a duração do serviço e a receita por hora já existem (DEC-45, 11/11); falta atribuir custo ao serviço. Decisão do dono: no protótipo, "serviço mais rentável" vira "serviços que mais faturam" (receita por serviço, já existente) enquanto isso não é priorizado. Update 24/11/2026: the job's margin is split by service revenue (DEC-61). Done (KAN-29): in production since 24/11/2026 (PR #239, release #240) and tested by Davi | Baixa | Davi Gomes | Atribuição de custo ao serviço (DEC-19/KAN-72) |
| Descarga de Orçamento no sync | Criar orçamento a partir do mobile offline — decisão de fluxo em aberto (se o agente cria proposta offline). Hoje a API envia os orçamentos na Carga, mas o app não os carrega nem tem tela de orçamento (conferido em 21/10/2026) | Média | Davi Gomes | Decisão de produto |
| ~~Gestão de usuários (DEC-35)~~ | 🟢 Aba Usuários no web, convite por email para criar a senha (DEC-55; antes, senha provisória), desativar/reativar, responsável do atendimento. Em `develop` (PR #47); migration aplicada no Supabase | Alta | — | — |
| ~~Serviço no app (DEC-36)~~ | 🟢 Agente cria serviço offline no registrar; Descarga cria, reaproveita pela descrição e devolve `ServicosMapeados`; web mostra "a revisar" e o Dono revisa; chave em Parametrização. Em `develop` (PR #47); migration aplicada no Supabase | Alta | — | — |
| Roteirização/geolocalização | Fase 1 (DEC-37 e DEC-38) em `develop` (PR #47), migration aplicada no Supabase: "Iniciar rota" no app abre o Google Maps pelo endereço; clientes geocodificados em segundo plano pelo OpenRouteService; aba Mapa na Agenda do web (Leaflet + OpenStreetMap). Falta: chave `Geocoding__OpenRouteServiceApiKey` no Render e "Otimizar dia" (fase 2); `Servico.DuracaoMinutos` já existe (DEC-45, 11/11) | Média | Diego (chave, antes do ensaio); Davi Gomes (fase 2, depois do lançamento) | Chave do OpenRouteService no Render |
| ~~Aplicar migrations no banco novo~~ | ✅ `InitialCreate` única (DEC-31) aplicada no Supabase novo em 08/10/2026 | Alta | — | — |
| ~~**Agenda na Carga do sync**~~ | Feito no código (13/11), branch `feature/app-agenda-e-historico`: a Carga traz a agenda de hoje até 14 dias à frente (do Agente, só a dele) e o histórico dos últimos 30 dias. O `syncAgenda` só roda com API antiga | Média | Davi Gomes | — |
| ~~Mapear uuid→id do cliente na Descarga~~ | 🟢 Resolvido em `develop` (DEC-33, PR #43): atendimento referencia cliente offline por `ClienteUuid`; clientes processados antes na mesma leva; resposta devolve `ClientesMapeados` | — | — | — |

---

## Infraestrutura & DevOps

### ✅ Concluídas

| KAN | Descrição | Responsável |
|-----|-----------|-------------|
| KAN-12 | Repositório Git + Gitflow | Diego |
| KAN-13 | Projeto ASP.NET Core .NET 8 | Davi Gomes |
| KAN-35 | Testes de endpoints | Diego |
| KAN-16 | CI para backend, web e mobile | Equipe Agesto |
| KAN-15 | Provedores: API no Render, banco no Supabase, web na Cloudflare Pages (DEC-32) | Equipe Agesto |
| KAN-17 | Deploy da API em produção (`agesto-api.onrender.com`) | Equipe Agesto |
| KAN-18 | Processo de deploy documentado em `deploy/README.md` | Equipe Agesto |
| — | Banco e API reais no ar; mocks desligados no Web e no Mobile | Equipe Agesto |

### 🔴 Pendentes

| KAN | Descrição | Prioridade | Responsável |
|-----|-----------|------------|-------------|
| KAN-19 | PostgreSQL de desenvolvimento + migrations — parcial: Postgres local via `docker-compose.yml` (DEC-41); falta rodar os testes automatizados contra ele | Alta | Diego |
| — | Agents de QA automatizados (no item in the current Jira) | Baixa | Diego |
| — | ~~Instalar dotnet ef global na máquina~~ ✅ 21/10/2026 — `dotnet-ef` 10.0.13 | Média | — |
| — | ~~Aplicar migrations pendentes no novo PostgreSQL~~ ✅ 08/10/2026 (DEC-31) | Alta | — |
| — | Backup automático do banco (Supabase Free não faz) — DEC-34; `pg_dump` diário até 31/10 (DEC-49, ver Lançamento do MVP) | Alta | Diego |
| — | ~~Migrar para .NET 10 (o .NET 8 perde suporte em 10/11/2026)~~ ✅ DEC-40 | Alta | — |

---

## Segurança (DEC-34)

### ✅ Concluídas e validadas em produção — 10/10/2026

| Item | Detalhe |
|------|---------|
| Auditoria de API, front, banco e infra | Achados e correções registrados na DEC-34 |
| Rate limiting | Login, cadastro (por IP) e sync (por usuário) |
| Cadastro fechado | `Auth__RegistrationKey` + header `X-Registration-Key`; ver `deploy/README.md` |
| Perfis Dono/Agente no back | Policy `Dono` nas rotas de gestão, com teste de cobertura |
| Revogação de token | JWT revalidado no banco a cada requisição |
| JWT endurecido | HS256 fixo; issuer, audience e segredo ≥ 32 bytes obrigatórios |
| Headers de segurança | API (HSTS, nosniff, frame-ancestors) e Web (CSP via `_headers`) |
| LGPD de clientes | CPF mascarado para o Agente; anonimização na exclusão |
| Banco | RLS em todas as tabelas (bloqueia `anon`/`authenticated`; a policy do `agesto_api` é `USING (true)`, então o isolamento entre empresas continua na API por `EmpresaId`); role `agesto_api` só com DML; TLS `VerifyFull` |
| Mobile | Mock só em dev; dados locais apagados no logout e na troca de usuário; sem backup Android |
| Web | Painel só para o Dono; cache limpo no logout |

### 🔴 Pendentes

| Item | Descrição | Prioridade | Responsável |
|------|-----------|------------|-------------|
| Verificação de email | Feita pelo convite: o email fica confirmado quando a pessoa cria a senha pelo link (DEC-55). Cadastro aberto cancelado (DEC-57) | Alta | Davi Oliveira |
| ~~Lockout por conta~~ | 🟢 5 senhas erradas seguidas bloqueiam a conta por 15 minutos; criar a senha pelo link do email desbloqueia (DEC-55). Em `main` desde 11/11/2026 (PR #133, release #134, DEC-43) | — | — |
| ~~Exclusão de Usuario com LGPD~~ | 🟢 `DELETE /api/usuario` anonimiza o usuário com `DeletedAt` em vez de apagar a linha (corrige o erro 500 de quem tinha histórico). Em `main` desde 11/11/2026 (PR #133, release #134, DEC-44) | — | — |

---

## Módulo IA/Insights (Python) — ⚫ OBSOLETO

> **DESCARTADO em 20/07/2026 (DEC-21 resolvida).** Decisão do dono (dev solo, Davi): a camada de IA roda dentro do backend C#, usando o SDK oficial da Anthropic, e NÃO num serviço Python/FastAPI separado. Motivo: elimina um codebase extra para um dev solo. As linhas abaixo ficam só como histórico; nenhum item deste épico será executado nesse formato.

### ✅ Concluídas (histórico)

| KAN | Descrição | Responsável |
|-----|-----------|-------------|
| KAN-31 | Projeto FastAPI base | Davi Bueno |

### 🔴 Pendentes (histórico — não serão mais feitas em Python)

| KAN | Descrição | Prioridade | Responsável | Observação |
|-----|-----------|------------|-------------|------------|
| KAN-32 | Endpoint de análise de vendas | Média | Davi Bueno | Obsoleto — refazer em C#, se necessário |
| KAN-33 | Endpoint de sugestões de estoque | Média | Davi Bueno | Obsoleto — refazer em C#, se necessário |
| KAN-34 | Integração com modelo de IA | Alta | Davi Bueno | Obsoleto — integração passa a ser via SDK Anthropic direto no backend C# |
| KAN-36 | Deploy em Azure | Baixa | Davi Bueno | Obsoleto — sem serviço Python separado para deployar |
| — | Integrar JWT do backend C# no módulo Python | Alta | Davi Bueno | Obsoleto — não há mais módulo Python separado |
| — | Mover módulo Python para o repositório | Alta | Davi Bueno | Obsoleto — não há mais módulo Python separado |

---

## Métricas & Dashboards (old board: KAN-77)

> Fase 1 da camada de métricas determinística (DEC-20), que alimenta tanto os dashboards quanto a futura interpretação por IA. Implementada no backend C#, commit `87f54e6`, build verde e 51 testes xUnit passando. Complementada depois pelo bloco de rentabilidade (commit `5e82411`, ver KAN-69).

### ✅ Concluídas

| KAN | Descrição | Responsável |
|-----|-----------|-------------|
| KAN-78 | Métricas de Vendas (`GET /api/metrics/vendas`) — produto mais vendido (qtd/receita), ticket médio, receita por período | Davi Gomes |
| KAN-80 | Métricas de Estoque (`GET /api/metrics/estoque`) — giro, produtos parados >30 dias, ruptura iminente ≤7 dias | Davi Gomes |
| KAN-81 | Endpoint agregador de Dashboard (`GET /api/metrics/dashboard`) | Davi Gomes |
| — | Rentabilidade agregada (`GET /api/metrics/rentabilidade` + bloco `Rentabilidade` no `DashboardResponse`) — faturamento, custo, margem, margem %, ticket médio, nº de atendimentos concluídos no período | Davi Gomes (commit `5e82411`) |

### 🟡 Parcial

| KAN | Descrição | Responsável | Observação |
|-----|-----------|-------------|------------|
| KAN-79 | Métricas de Serviços (`GET /api/metrics/servicos`) | Davi Gomes | Receita por tipo de serviço, margem por atendimento (via rentabilidade) e, desde 11/11, horas e receita por hora por serviço (DEC-45) já entregues. Margem/hora e tempo médio por serviço seguem pendentes — dependem da atribuição de custo ao serviço. |

> Multi-tenant aplicado via `EmpresaId` + `DeletedAt == null` em todas as queries (join via `Atendimento`, já que `ItemProduto`/`ItemServico` não têm `EmpresaId` próprio). Receita conta só atendimentos `Concluido`; movimentação de estoque conta itens de atendimentos não-`Cancelado`. Bloco Vendas soma `ItemProduto.Subtotal`; bloco Serviços soma `ItemServico.Subtotal` — nunca o `ValorTotal` do atendimento, para não duplicar receita entre os blocos (concretiza a separação venda/serviço da DEC-15). Revisão do @revisor corrigiu, antes do commit, um bug em que os joins com `Produtos`/`Servicos` não filtravam `DeletedAt == null` (produtos/serviços soft-deletados entrariam nas somas) — coberto pelo teste `GetVendas_IgnoraProdutoSoftDeletado`.

---

## Documentação & QA

### ✅ Concluídas

| KAN | Descrição | Responsável |
|-----|-----------|-------------|
| KAN-38 | Diagrama de Classes | Richard |

### 🔴 Pendentes

| KAN | Descrição | Prioridade | Responsável |
|-----|-----------|------------|-------------|
| KAN-46 | ~~Documentação de API (Swagger/OpenAPI)~~ ✅ 22/12/2026: `/swagger` is served in production too, read-only and without the superadmin routes; every route has a description, response type and errors | Baixa | Davi Oliveira |
| — | ~~Documentação de deploy~~ ✅ `deploy/README.md` | Baixa | — |
| KAN-43 | Testes de integração ponta-a-ponta — roteiro do ensaio geral até 03/11 | Alta | Davi Oliveira |
| KAN-44 | ~~Manual do usuário — versão curta até 08/12~~ ✅ 23/11/2026 (PR #230) | Média | — |
| — | ~~Atualizar README~~ ✅ 21/10/2026 (PR #56) | Média | — |
| — | Diagrama de Arquitetura (componentes) | Baixa | Davi Gomes (depois do lançamento) |
| — | Diagrama de Sequência (Atendimento Híbrido) | Baixa | Davi Gomes (depois do lançamento) |

---

## Frontend Web (React) — Módulo Dono

**Stack:** Vite + React 19 + TypeScript · Tailwind v4 (tokens do protótipo) · React Router · TanStack Query · MSW (mock só para desenvolvimento local) · Recharts · Leaflet (mapa da agenda). Vive em `web/` no monorepo (`Agesto-Platform/Agesto`). Rodar: `cd web && npm install && npm run dev` (mock ligado via `.env`: `VITE_USE_MOCKS=true`). Login demo (mock): `dono@agesto.app` / `agesto123`. Decisões de stack e arquitetura registradas em DEC-25 (`DECISIONS.md`) e na seção 10 do `DESIGN.md`.

### ✅ Concluídas — fatia inicial navegável (integrada na `main`)

Tracking local (Jira offline); numeração `web-0x` mapeada aos KANs existentes.

| Task | KAN | Descrição | Commit |
|------|-----|-----------|--------|
| web-01 | KAN-45 | Scaffold (Vite+React+TS, Tailwind v4 + tokens do protótipo) | `ba21b1c` |
| web-02 | KAN-46 | App shell (sidebar, topbar, roteamento, design system base) | `65255bc` |
| web-03 | KAN-52 | Cliente de API tipado + React Query + camada de mock MSW | `3d1ae35` |
| web-04 | KAN-47 | Autenticação JWT (login, rota protegida, logout) | `68abfd1` |
| web-05 | KAN-48 | Dashboard "Visão geral" (KPIs, gráfico, rankings, alertas, tabela) | `46a3820` |
| web-06 | — | Fundação de CRUD (Drawer, DataTable, ConfirmDialog, fields, Toast, resource, MSW stateful) + **Clientes** | `00af71d` |
| web-07 | KAN-50 | CRUD de **Produtos** | `923a24f` |
| web-08 | KAN-51 | CRUD de **Serviços** (toggle TipoCobranca) | `a52ab55` |
| web-09 | — | **Agenda** — timeline agrupada por dia (endpoint enriquecido) | `bdf4c79` |
| web-10 | KAN-16* | **Orçamentos** — editor de itens, status, conversão em atendimento | `ae2f969` |
| web-11 | — | **Atendimentos** — itens/estoque/margem + dashboard honesto | `6c0e700` |
| web-12 | KAN-49 | **Parametrização** — modo de operação (TipoOperacao) | `d922b61` |
| web-13 | — | **Relatórios** — abas Rentabilidade/Serviços/Produtos/Estoque | `4576e25` |
| web-14 | KAN-53 | **Testes** — Vitest + Testing Library; suíte ampliada posteriormente; 80 testes em 11/11/2026 | `cee7fb9` + evoluções posteriores |

> \*Épico Operação: numeração KAN a atribuir no Jira quando reconectar.

**Sidebar 100% funcional — nenhuma rota é mais placeholder.** Fluxo git: `feature/*` → `develop` → `main` (marcos).

### 🔴 Pendentes

| KAN | Descrição | Prioridade | Responsável |
|-----|-----------|------------|-------------|
| — | Ampliar cobertura de testes (só a base foi coberta) | Baixa | Davi Oliveira |
| KAN-30 | Lazy-load do Recharts (bundle ~640kB). Update 24/11/2026: Recharts was no longer used (orphan chart since the template port) and was removed; the panel and superadmin pages now load on demand, so the first load went from 564 kB to 416 kB of JS (164 to 131 kB gzipped). The login's liquid background moved from three.js to plain WebGL2 (same shaders), from 544 kB to 20 kB (135 to 6.5 kB gzipped), so the build has no chunk over 500 kB anymore; `three` and `@types/three` were removed. Tests added for Relatórios, ServicoForm and ProdutoForm. Done: in production since 24/11/2026 (PR #239, release #240) and tested by Davi | Baixa | Davi Oliveira |
| — | ~~Trocar mocks pela API real (`VITE_USE_MOCKS=false`)~~ ✅ em produção contra a API real (DEC-32) | Alta | — |
| — | ~~Redesign do painel do Dono~~ ✅ PRs #80 a #95 (DEC-51) | Alta | Diego |

### ✅ Deltas de backend resolvidos / pendentes

- **Últimos atendimentos** (dashboard): resolvido — o Dashboard pede só os 6 últimos (`GET /api/atendimento?pagina=1&tamanho=6&ordem=registro`), já com o nome do cliente (PAG-01).
- **Nome do cliente** em Orçamento/Atendimento: resolvido no backend (PAG-01) — as respostas trazem `clienteNome`; o web não junta mais com a lista de clientes.

> O frontend improvisado da apresentação foi **descartado**. Este é o front novo, com design original aprovado (protótipo `web-dono.html`), consumindo a API real em produção (o MSW fica para desenvolvimento local). **Módulo Dono (web) essencialmente completo:** dashboard, auth, Cadastros (Clientes/Produtos/Serviços), Operação (Agenda/Orçamentos/Atendimentos) e Análise (Relatórios/Parametrização).

---

## Mobile (React Native) — App do Agente

**Status:** 🟢 Completo (mob-01 a mob-07, com evoluções das DEC-33, DEC-36, DEC-37 e DEC-39) — contra a API real, no monorepo `Agesto-Platform/Agesto`, em `mobile/`. Offline-first, action-first. Decisões de stack e arquitetura registradas em DEC-26 (`DECISIONS.md`) e na seção 11 do `DESIGN.md`.

**Stack:** React Native + TypeScript via Expo (prebuild) · Expo Router · tokens do protótipo (azul `#243FA6` + verde `#12B886`, tema claro) · tema + StyleSheet (não NativeWind) · `expo-sqlite` (device) / adapter em memória (Web/testes) atrás da interface `LocalDb` · cliente de API com camada de mock em código (`config.useMocks`) · JWT via `expo-secure-store`/`localStorage`. Login demo (mock): `agente@agesto.app` / `agesto123`.

### ✅ Concluídas — integradas na `main`

Tracking local (Jira offline); numeração `mob-0x`.

| Task | Descrição | Observação |
|------|-----------|------------|
| mob-01 | Scaffold Expo (prebuild) + RN + TypeScript + Expo Router; tokens do protótipo; tab bar (Início/Agenda/Atend./Clientes/Mais); estilo via theme + StyleSheet | — |
| mob-02 | Camada de dados offline: interface `LocalDb` (`src/db/types.ts`) com dois adapters — `expo-sqlite` (`index.native.ts`, device) e memória (`index.ts`, web/testes); guarda dados de referência + entidades offline com `SyncedAt` | — |
| mob-03 | Cliente de API (envelope + 401) com camada de mock em código (`config.useMocks`); login JWT com token via `expo-secure-store`/`localStorage`; guarda de rota; Carga popula o banco | — |
| mob-04 | Home action-first (CTA Registrar + agenda do dia Próximo/Ainda hoje) | Delta de backend: Carga não inclui a agenda — contornado com passo `syncAgenda` (`GET /api/atendimento/agenda` cacheado). Ver pendências abaixo |
| mob-05 | Registrar atendimento (núcleo): cliente + itens de catálogo por quantidade (contrato enxuto) + status → salva offline (pendente) | — |
| mob-06 | Clientes: lista referência + pendentes; cadastro rápido offline (`PendingCliente`) | Delta/limitação: atendimento offline não referencia cliente criado offline (sem id de servidor). Ver pendências abaixo |
| mob-07 | Descarga: empurra clientes/atendimentos pendentes → marca sincronizado; aba "Mais" com status de sync (pendentes, última sync, botão Sincronizar) + logout | — |
| — | Revisão própria (agente `revisor-frontend`, criado em `micro-erp-auto/.claude/agents/` para próximas sessões): corrigida invalidação de auth em 401 da API real (`src/lib/session.ts`) e guarda de desmontagem | — |

**Ciclo offline verificado no último marco:** login → Carga + syncAgenda → registrar atendimento offline → Descarga → sincronizado. A suíte cresceu para 119 testes Jest (11/11/2026); typecheck e lint verdes. A validação em dispositivo Android/iOS físico continua pendente.

### 🔴 Pendências de backend geradas pelo Mobile

| Item | Descrição | Prioridade | Responsável |
|------|-----------|------------|-------------|
| ~~Agenda na Carga do sync~~ | Feito no código (13/11), branch `feature/app-agenda-e-historico`. A tela Início passou a mostrar só o dia de hoje (antes mostrava a agenda inteira guardada) | Média | — |
| ~~Mapear uuid→id do cliente na Descarga~~ | 🟢 Resolvido em `develop` (DEC-33, PR #43) | — | — |

### 🔴 Pendências do próprio Mobile

| Item | Descrição | Prioridade | Responsável |
|------|-----------|------------|-------------|
| ~~APK e atualização OTA~~ | ✅ `eas.json`, pacote `br.com.agesto.app`, `expo-updates` e aviso de versão em `develop` (DEC-47, PR #108). Falta o primeiro `eas build` (Diego, ver Lançamento do MVP) | Alta | — |
| ~~Histórico de atendimentos próprios~~ | Feito (PR #180, 13/11): a aba Atend. junta o que está no aparelho com os atendimentos do servidor dos últimos 30 dias, sem repetir | Baixa | — |
| Roteirização/geolocalização | Fase 1 entregue (DEC-37): "Iniciar rota" abre o Google Maps pelo endereço. Falta "Otimizar dia" (fase 2, depois do lançamento) | Baixa | Davi Gomes |
| Teste de componente RN | A base funciona: `@testing-library/react-native` v14 já roda na `develop` (`esqueciSenha.test.tsx` renderiza a tela; `AuthProvider.test.tsx` usa `renderHook`). Falta ampliar para as outras telas; a branch `feature/tasks-davi-gomes` tem mais testes de componente, sem PR | Baixa | Davi Gomes |
| ~~Trocar mock pela API real~~ | ✅ em produção contra a API real (DEC-32); mock só em dev | Alta | — |
| ~~Sincronização automática~~ | ✅ em `develop` (I5, PR #113): sincroniza ao abrir o app, ao voltar para ele e quando a internet volta, nunca com uma tela de cadastro aberta | Média | — |
| Redesign do app | Mesmo visual do web, depois do lançamento (DEC-46) | Baixa | Diego |

---

## Planos futuros — ideias de 13/11/2026

> Ideias do Davi Oliveira, avaliadas contra o código em 13/11/2026. São **planos futuros, sem prazo e fora do escopo do lançamento**: nenhuma vira requisito antes de o Davi decidir quando e como. Esforço: P = pequeno, M = médio, G = grande.

| Ideia | O que envolve | Esforço | Depende de / atenção |
|---|---|---|---|
| Pix no fim do atendimento | QR Code Pix estático com a chave do Dono (chave, nome e cidade na Parametrização); código "copia e cola" gerado no navegador; QR no detalhe do atendimento e no PDF. Completa a cobrança do atendimento (PR #188) | P | O Pix estático não confirma o pagamento: o Dono continua marcando "Pago". No app, o QR precisa de módulo nativo (novo `eas build`) |
| Garantia do serviço | Prazo padrão no serviço; "na garantia até…" gravado ao concluir o atendimento e mostrado no histórico do cliente | P | Campo novo também na sincronização do app |
| Lembrete de manutenção recorrente | "Repetir a cada X meses" no serviço; lista "Manutenções a vencer" no painel do Dono, com a mensagem de WhatsApp pronta pelo `wa.me` (DEC-56) | P a M | Não precisa da API do WhatsApp: o Dono clica para enviar |
| Aceite do orçamento por link | Página pública, sem login, com código aleatório no link; "Aprovar" muda o orçamento para `Aprovado`, gera o atendimento (`ConverterAsync`) e avisa o Dono. Aproveita o PDF do orçamento (DEC-56) | M | Primeira rota pública que mexe em dados: código que expira, limite de tentativas e mínimo de dados do cliente na página. Sem domínio próprio, o link sai como `agesto.pages.dev` |
| Resumo diário para o Dono | Rotina de manhã com os números do dia (atendimentos, valor, orçamentos parados), montados por consulta, sem gastar IA | P por email (Brevo, DEC-54); M a G pelo WhatsApp | Pelo WhatsApp não dá com `wa.me`: precisa da API oficial da Meta (verificação da empresa, modelo de mensagem aprovado e custo por mensagem), já adiada na DEC-56 |
| Produtividade e comissão por técnico | Agrupar receita, margem e horas por técnico (`UsuarioId`) e uma tela de fechamento do mês. Hoje a receita por hora é por serviço, em `MetricasRepository` | M | As horas são estimadas pela duração do serviço, não cronometradas. A regra da comissão (% do valor, da margem ou da mão de obra) depende do Davi |
| Avaliação depois do serviço | Link curto com nota de 1 a 5, guardada no Agesto, e link para a avaliação no Google | P a M | A política do Google proíbe pedir avaliação só a quem deu nota alta: oferecer o link do Google a todos e usar a nota interna só para o Dono acompanhar |
| Comprovante do serviço | Fotos de antes e depois e assinatura do cliente no app, mesmo offline; fila de envio de fotos separada da sincronização atual; Supabase Storage com bucket privado e envio autorizado pela API; PDF no app enviado pelo WhatsApp | G | Depende do primeiro `eas build` (câmera, arquivos, assinatura e PDF são módulos nativos), do Supabase Pro (o Free tem pouco espaço e tráfego para fotos) e da política de privacidade revisada (fotos e assinatura são dados pessoais) |

Ordem sugerida, se o Davi aprovar: Pix e garantia; lembrete de manutenção; aceite do orçamento por link; resumo diário por email; produtividade por técnico; avaliação; comprovante com fotos e assinatura por último.

### Future plan: public showcase (Vitrine) and reviews — DEC-62 (27/11/2026)

> Decided by Diego as a future plan, with no date and out of the launch scope. It sets the direction for the "Avaliação depois do serviço" idea above.

1. **Several links per user** (prerequisite): one login with links to more than one company, a profile per link and a company choice at sign-in. Needs its own decision and migration before the items below. Effort: G.
2. **Account type** Empresa / Autônomo on the company. Effort: P.
3. **Reviews of completed jobs**: one review per completed atendimento, company rating as a weighted average (recent reviews count more), shown from about 5 reviews; internal rating per agent only for the Dono. Effort: M.
4. **Vitrine**: public page with the services the Dono chooses to show (optional "a partir de R$"), area served and rating; the Autônomo also shows name and photo; filter by account type. Effort: G.

---

## Ordem de execução recomendada (próximas sprints)

> O MVP possui backend, Web e Mobile publicados em `Agesto-Platform/Agesto` e rodando contra a API real (Render + Supabase, DEC-32), com mocks desligados. Organização, time `Core`, CI, linha principal e ruleset já estão configurados.

### Até 15/12/2026
1. Seção **Lançamento do MVP** acima, na ordem dos prazos: primeiro o portão do piloto (até 03/11), depois as melhorias do piloto e o que o lançamento exige.

### Depois do lançamento
2. Auditoria de `REQUIREMENTS.md` e remoção da documentação legada (Davi Gomes)
3. Débitos residuais: margem/hora (KAN-29), "Otimizar dia" (fase 2 da rota, DEC-37/38, KAN-27), descarga de Orçamento no sync (KAN-26) (Davi Gomes); lazy-load do Recharts e testes do web (KAN-30) (Davi Oliveira); redesign do app e testes contra PostgreSQL real no CI (Diego)
4. Planos futuros de 13/11/2026 (seção acima), quando o Davi decidir quais entram e em que ordem

---

## Convenções de commit

```
feat(escopo): descrição curta (KAN-XX)
fix(escopo): descrição curta (KAN-XX)
docs(escopo): descrição curta
chore(escopo): descrição curta
test(escopo): descrição curta
refactor(escopo): descrição curta
```

Exemplos reais do projeto:
```
feat(empresa): add Empresa entity + multi-tenant refactor (KAN-56)
feat(config): remove BYOK fields from Configuracao (KAN-58)
feat(servico): add empreitada billing type (KAN-62)
feat(db): aplica migration InitialCreate no Supabase (KAN-29)
fix(stock): integrate stock control into sales flow (DEC-11)
feat(config): add Configuracao controller, service and repository (KAN-59)
refactor(enums): convert TipoOperacao and StatusAtendimento to enum (DEC-08)
feat(sync): add mobile sync endpoints - carga e descarga (KAN-60)
fix(auth): fix empresaId extraction for multi-tenant isolation (KAN-63)
feat(metrics): add sales, stock, services and dashboard metrics endpoints (KAN-77)
feat(orcamento): add Orcamento entity, CRUD and conversion to Atendimento (KAN-69/DEC-16)
feat(item): generic catalog/avulso item with cost and editable price (KAN-72/DEC-18/19/22/23)
feat(agenda): add DataAgendada, agenda endpoint and TryGetPerfil (KAN-69/DEC-17)
feat(insights): enrich agenda, add rentabilidade metrics and orcamentos na carga (KAN-69)
```
