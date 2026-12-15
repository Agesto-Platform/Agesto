#!/usr/bin/env bash
# Troca a versão da API na VM da Oracle sem derrubar ninguém (DEC-64).
#
# Sobe a imagem nova ao lado da que está no ar, espera o /health responder 200
# (o que só acontece depois do aquecimento, KAN-116) e só então desliga a antiga.
# Se a nova não ficar saudável a tempo, ela é removida e a antiga segue no ar.
#
# Uso: ./deploy.sh ghcr.io/agesto-platform/agesto-api:<commit>
set -euo pipefail

IMAGEM="${1:?Uso: ./deploy.sh <imagem>}"
ESPERA="${ESPERA_HEALTH_SEGUNDOS:-240}"
cd "$(dirname "$0")"

if [ ! -f .env ]; then
  echo "Falta o arquivo .env nesta pasta (copie de .env.example e preencha)." >&2
  exit 1
fi

rodando() { docker ps --format '{{.Names}}' | grep -qx "$1"; }

docker network inspect agesto >/dev/null 2>&1 || docker network create agesto >/dev/null
docker compose up -d caddy
# Aplica um Caddyfile novo, se o deploy trouxe um. Sem mudança, não faz nada.
docker exec agesto-caddy caddy reload --config /etc/caddy/Caddyfile >/dev/null 2>&1 || true

if rodando agesto-api-azul; then ATUAL=azul; NOVA=verde; else ATUAL=verde; NOVA=azul; fi
CONTAINER="agesto-api-$NOVA"

echo "Baixando $IMAGEM..."
docker pull --quiet "$IMAGEM" >/dev/null

docker rm -f "$CONTAINER" >/dev/null 2>&1 || true
docker run -d --name "$CONTAINER" \
  --network agesto \
  --env-file .env \
  -e ASPNETCORE_ENVIRONMENT=Production \
  --restart unless-stopped \
  --log-opt max-size=10m --log-opt max-file=3 \
  "$IMAGEM" >/dev/null

falhar() {
  echo "$1" >&2
  docker logs --tail 50 "$CONTAINER" >&2 || true
  docker rm -f "$CONTAINER" >/dev/null 2>&1 || true
  exit 1
}

echo "Esperando o /health de $CONTAINER (até ${ESPERA} s)..."
fim=$((SECONDS + ESPERA))
until docker exec agesto-caddy wget -q -O /dev/null "http://$CONTAINER:8080/health" 2>/dev/null; do
  rodando "$CONTAINER" || falhar "A API nova parou ao subir. A versão anterior segue no ar."
  [ "$SECONDS" -lt "$fim" ] || falhar "A API nova não ficou saudável em ${ESPERA} s. A versão anterior segue no ar."
  sleep 3
done

# O Caddy confere o /health a cada 5 s: espera ele enxergar a cópia nova antes de
# tirar a antiga.
sleep 12
if docker ps -a --format '{{.Names}}' | grep -qx "agesto-api-$ATUAL"; then
  docker stop -t 30 "agesto-api-$ATUAL" >/dev/null
  docker rm "agesto-api-$ATUAL" >/dev/null
fi
docker image prune -f >/dev/null

echo "No ar: $CONTAINER ($IMAGEM)"
