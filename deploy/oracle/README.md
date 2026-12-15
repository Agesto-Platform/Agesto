# API na Oracle Cloud em São Paulo (DEC-64)

Passo a passo para tirar a API do Render (Virginia) e subir numa VM **Always Free** da Oracle em São Paulo, com o banco num Supabase também em São Paulo. A web continua na Cloudflare Pages.

```
Web / App ──HTTPS──> Caddy (VM Oracle, São Paulo) ──> API .NET (azul ou verde) ──> Supabase (São Paulo)
```

- **Imagem:** o workflow [`API na Oracle`](../../.github/workflows/api-oracle.yml) gera a imagem da API para x64 e ARM e publica no GitHub Container Registry a cada push na `main`.
- **Deploy:** o mesmo workflow entra na VM por SSH e roda o [`deploy.sh`](deploy.sh). Ele sobe a versão nova ao lado da atual e só troca quando o `/health` da nova responder 200, depois do aquecimento (KAN-116).
- **HTTPS:** o Caddy emite e renova o certificado sozinho.

Os passos 1 a 6 são feitos uma vez, por quem tem acesso às contas. Criar contas, aplicar migrations e trocar endereços dependem de autorização do Davi (AGENTS.md).

## 1. Conta da Oracle

1. Crie a conta em [oracle.com/cloud/free](https://www.oracle.com/cloud/free/) escolhendo **Brazil East (São Paulo)** como *home region*. **Não dá para trocar depois**, e os recursos Always Free só existem na *home region*.
2. A conta fica **só no plano gratuito, sem Pay As You Go** (decisão da DEC-64). Consequência: a Oracle pode recuperar a VM se ela passar 7 dias com uso baixo de CPU, rede e memória. Se acontecer, refaça os passos 2 e 3 e rode o workflow de novo (seção 7). O banco fica no Supabase, então nenhum dado se perde.

## 2. VM

1. Em *Compute → Instances → Create instance*:
   - **Imagem:** Ubuntu 24.04.
   - **Shape, primeira opção:** `VM.Standard.A1.Flex` (Ampere, ARM), com o máximo que a franquia Always Free permitir na conta (2 OCPUs e 12 GB, ou 4 e 24 se ainda valer).
   - **Se aparecer "Out of host capacity":** tente outro *availability domain* ou outro horário. Se não sair, use `VM.Standard.E2.1.Micro` (x64, 1/8 de OCPU e 1 GB), parecida com o Render de hoje. A imagem da API funciona nas duas.
   - **Chave SSH:** guarde a chave privada; é o seu acesso de administração.
2. Na *Security List* da VCN, libere entrada TCP **80** e **443** (e UDP 443, opcional) de `0.0.0.0/0`.
3. Entre por SSH (`ssh ubuntu@<IP>`) e libere as mesmas portas no `iptables` da VM, porque as imagens Ubuntu da Oracle bloqueiam tudo além do SSH:

   ```bash
   sudo iptables -I INPUT 6 -m state --state NEW -p tcp --dport 80 -j ACCEPT
   sudo iptables -I INPUT 6 -m state --state NEW -p tcp --dport 443 -j ACCEPT
   sudo iptables -I INPUT 6 -m state --state NEW -p udp --dport 443 -j ACCEPT
   sudo netfilter-persistent save
   ```

4. Instale o Docker e atualizações automáticas de segurança:

   ```bash
   curl -fsSL https://get.docker.com | sudo sh
   sudo usermod -aG docker ubuntu     # saia e entre de novo no SSH
   sudo apt-get install -y unattended-upgrades
   ```

5. **Só na máquina x64 de 1 GB:** crie 2 GB de swap, porque durante o deploy rodam duas cópias da API por alguns segundos.

   ```bash
   sudo fallocate -l 2G /swapfile && sudo chmod 600 /swapfile
   sudo mkswap /swapfile && sudo swapon /swapfile
   echo '/swapfile none swap sw 0 0' | sudo tee -a /etc/fstab
   ```

## 3. Endereço da API (DuckDNS)

O endereço é um subdomínio grátis do [DuckDNS](https://www.duckdns.org) (decisão da DEC-64), por exemplo `agesto.duckdns.org`.

1. Entre no DuckDNS, crie o subdomínio e aponte para o IP público da VM.
2. Na VM, deixe o IP sempre atualizado, para o endereço continuar valendo se a VM for recriada. Troque `NOME` e `TOKEN` pelos do DuckDNS; o token fica só no `crontab` da VM:

   ```bash
   (crontab -l 2>/dev/null; echo '*/5 * * * * curl -fsS "https://www.duckdns.org/update?domains=NOME&token=TOKEN&ip=" >/dev/null 2>&1') | crontab -
   ```

3. Confira: `nslookup NOME.duckdns.org` deve devolver o IP da VM.

O endereço fica gravado no APK. Trocar de endereço depois (por exemplo, para um domínio próprio, KAN-16) exige um APK novo.

## 4. Banco no Supabase de São Paulo

O banco começa do zero (DEC-64): nada é copiado do projeto de Virginia.

1. Crie um projeto novo na região **South America (São Paulo)** e siga o [`deploy/README.md`](../README.md):
   - **seção 1:** desligar a Data API e pegar a connection string do Session pooler;
   - **seção 2:** gerar e aplicar o `migrate.sql`;
   - **seção 7:** criar o usuário `agesto_api` com o `deploy/api-role.sql` e usar TLS verificado.
2. A connection string final vai no `.env` da VM (próximo passo), não no Render.

## 5. Configuração na VM

```bash
mkdir -p ~/agesto && cd ~/agesto
nano .env          # cole o conteúdo de deploy/oracle/.env.example e preencha
chmod 600 .env
```

O `.env` guarda os segredos (connection string, `Jwt__Secret`, chaves) e **nunca** vai para o Git. Os demais arquivos (`docker-compose.yml`, `caddy/Caddyfile`, `deploy.sh`) o workflow copia a cada deploy.

## 6. Deploy pelo GitHub Actions

1. Crie uma chave SSH só para o deploy, na sua máquina:

   ```bash
   ssh-keygen -t ed25519 -f agesto-deploy -C "github-actions agesto" -N ""
   ```

   Na VM, acrescente o conteúdo de `agesto-deploy.pub` ao `~/.ssh/authorized_keys`.
2. No GitHub, em *Settings → Secrets and variables → Actions*, crie:

   | Segredo | Valor |
   |---|---|
   | `ORACLE_HOST` | IP público da VM |
   | `ORACLE_USER` | `ubuntu` |
   | `ORACLE_SSH_KEY` | conteúdo do arquivo `agesto-deploy` (chave privada) |
   | `ORACLE_KNOWN_HOSTS` | saída de `ssh-keyscan -t ed25519 <IP da VM>` |

   Apague o arquivo `agesto-deploy` da sua máquina depois de colar.
3. Em *Actions → API na Oracle → Run workflow*, rode na `main`. Sem os segredos, o workflow só publica a imagem e pula o deploy.
4. Confira: `curl https://NOME.duckdns.org/health` deve responder `Healthy`.
5. Crie o primeiro superadmin e as empresas como hoje ([`deploy/README.md`](../README.md), seções 3 e 10), trocando a URL do Render pelo endereço novo.

Daí em diante, cada push na `main` que mexe na API publica a imagem e faz o deploy sozinho.

## 7. Virada (Render → Oracle)

Com a API nova respondendo no endereço novo:

1. **Web:**
   - na Cloudflare Pages, troque `VITE_API_BASE_URL` para `https://NOME.duckdns.org`;
   - num PR, troque o host do `connect-src` em `web/public/_headers`.
2. **App:**
   - num PR, troque `EXPO_PUBLIC_API_BASE_URL` em `mobile/eas.json`;
   - troque também as variáveis de mesmo nome no expo.dev;
   - gere o APK novo. APKs antigos continuam apontando para o Render.
3. **Keepalive:** troque `HEALTH_URL` em `deploy/keepalive/wrangler.toml` e publique o Worker. Ele ainda é útil, porque o Supabase Free pausa depois de 7 dias sem atividade.
4. **Render:** suspenda o serviço (não apague) e mantenha o Supabase de Virginia pausado por algumas semanas, para poder voltar atrás.

## 8. Operação

- **Ver o que está no ar:** `docker ps` mostra `agesto-caddy` e `agesto-api-azul` ou `agesto-api-verde`.
- **Logs da API:** `docker logs -f agesto-api-azul` (ou `-verde`). O aquecimento aparece como `API aquecida em … ms`.
- **Logs do Caddy (HTTPS):** `docker logs -f agesto-caddy`.
- **Voltar uma versão:** em *Actions*, abra a execução do commit anterior e use *Re-run all jobs*.
- **Mudou o `.env`:** rode o workflow de novo. O `.env` só é lido quando uma cópia nova da API sobe.
- **A Oracle recuperou a VM:** refaça os passos 2, 3 (o DuckDNS segue o IP novo pelo cron) e 5, atualize `ORACLE_HOST` e `ORACLE_KNOWN_HOSTS` e rode o workflow.
