#!/bin/bash
# Compatível com o Bash 3.2 incluído no macOS. Não contém credenciais.
set -euo pipefail
export PATH="/opt/homebrew/bin:/usr/local/share/dotnet:/usr/local/bin:$HOME/.dotnet:$HOME/.docker/bin:/Applications/Docker.app/Contents/Resources/bin:$PATH"
ROOT="$(cd "$(dirname "$0")" && pwd)"
LOGS="$HOME/Library/Logs/Aportiva"
mkdir -p "$LOGS"
umask 077

fail() { printf '\nNão foi possível iniciar: %s\nLogs: %s\n' "$1" "$LOGS" >&2; exit 1; }
[[ "$(uname -s)" == Darwin ]] || fail 'Este iniciador é para macOS.'
for tool in docker dotnet npm curl lsof; do
  command -v "$tool" >/dev/null || fail "Comando não encontrado: $tool"
done
[[ -f "$ROOT/Investimentos.Api/Investimentos.Api.csproj" ]] || fail 'Projeto da API não encontrado junto ao iniciador.'
[[ -d "$ROOT/frontend/investimentos-web/node_modules" ]] || fail 'Instale as dependências do frontend com npm ci antes de iniciar.'

# Impede dois cliques simultâneos. Recupera uma trava deixada por processo morto.
LOCK="$LOGS/inicializacao.lock"
if [[ -d "$LOCK" && -f "$LOCK/pid" ]]; then
  read -r previous < "$LOCK/pid" || true
  if [[ "${previous:-}" =~ ^[0-9]+$ ]] && ! kill -0 "$previous" 2>/dev/null; then
    rm -f "$LOCK/pid"
    rmdir "$LOCK" 2>/dev/null || true
  fi
fi
if ! mkdir "$LOCK" 2>/dev/null; then
  printf 'A Aportiva já está sendo iniciada. Aguarde a outra janela.\n'
  exit 0
fi
printf '%s\n' "$$" > "$LOCK/pid"
trap 'rm -f "$LOCK/pid"; rmdir "$LOCK" 2>/dev/null || true' EXIT

printf '1/4 — Iniciando Docker Desktop…\n'
if ! docker info >/dev/null 2>&1; then
  open -a Docker || fail 'Abra o Docker Desktop manualmente.'
fi
for ((attempt=0; attempt<120; attempt++)); do
  if docker info >/dev/null 2>&1; then break; fi
  sleep 2
done
docker info >/dev/null 2>&1 || fail 'O Docker não ficou disponível em 4 minutos.'

printf '2/4 — Preparando o banco…\n'
docker inspect aportiva-sql >/dev/null 2>&1 || fail 'Container aportiva-sql não encontrado. Configure/restaure o banco primeiro.'
if [[ "$(docker inspect -f '{{.State.Running}}' aportiva-sql)" != true ]]; then
  docker start aportiva-sql >/dev/null || fail 'Falha ao iniciar o container aportiva-sql.'
fi
sql_ready() {
  docker exec aportiva-sql /bin/sh -c 'SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" exec /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -C -b -l 3 -d InvestimentosDb -Q "SET NOCOUNT ON; SELECT 1;"' > "$LOGS/banco.log" 2>&1
}
for ((attempt=0; attempt<60; attempt++)); do
  if sql_ready; then break; fi
  sleep 2
done
sql_ready || fail 'O SQL Server ou InvestimentosDb não ficou disponível. Consulte banco.log.'

api_ready() {
  local code
  code="$(curl -k -s -o /dev/null -w '%{http_code}' --connect-timeout 2 --max-time 3 https://localhost:7237/ 2>/dev/null)" || return 1
  [[ "$code" != 000 && "$code" -lt 500 ]]
}
frontend_ready() {
  curl -fsS --connect-timeout 2 --max-time 3 http://localhost:5173/@vite/client 2>/dev/null | /usr/bin/grep 'vite' >/dev/null
}
wait_service() {
  local check="$1" pid="$2" name="$3" file="$4" attempt
  for ((attempt=0; attempt<120; attempt++)); do
    if "$check"; then return 0; fi
    kill -0 "$pid" 2>/dev/null || fail "$name encerrou durante a inicialização. Consulte $file."
    sleep 2
  done
  fail "$name não ficou disponível em 4 minutos. Consulte $file."
}

printf '3/4 — Iniciando backend…\n'
if ! api_ready; then
  if lsof -nP -iTCP:7237 -sTCP:LISTEN >/dev/null 2>&1; then
    fail 'A porta 7237 está ocupada, mas a API não responde. Consulte a instância já aberta.'
  fi
  cd "$ROOT/Investimentos.Api"
  nohup dotnet run --project "$ROOT/Investimentos.Api/Investimentos.Api.csproj" --launch-profile localhost-integrado </dev/null > "$LOGS/backend.log" 2>&1 &
  api_pid=$!
  wait_service api_ready "$api_pid" Backend backend.log
else
  printf 'Backend já está respondendo na porta 7237.\n'
fi

printf '4/4 — Iniciando interface…\n'
if ! frontend_ready; then
  if lsof -nP -iTCP:5173 -sTCP:LISTEN >/dev/null 2>&1; then
    fail 'A porta 5173 está ocupada por outro serviço. Feche-o e tente novamente.'
  fi
  cd "$ROOT/frontend/investimentos-web"
  nohup npm run dev -- --host localhost --port 5173 --strictPort </dev/null > "$LOGS/frontend.log" 2>&1 &
  frontend_pid=$!
  wait_service frontend_ready "$frontend_pid" Interface frontend.log
fi
open 'http://localhost:5173/' || fail 'Não foi possível abrir o navegador.'
printf '\nAportiva disponível em http://localhost:5173/\nVocê pode fechar esta janela; os serviços continuam rodando.\nLogs: %s\n' "$LOGS"
