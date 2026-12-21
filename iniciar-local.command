#!/bin/bash

cd "$(dirname "$0")" || exit 1

echo "========================================"
echo "        APORTIVA - AMBIENTE LOCAL"
echo "========================================"

ROOT="$PWD"

cleanup() {
    kill "$BACKEND_PID" "$FRONTEND_PID" 2>/dev/null
}

trap cleanup EXIT
trap 'exit 0' INT TERM

echo "Iniciando Backend..."
dotnet run --project "$ROOT/Investimentos.Api" --launch-profile https &
BACKEND_PID=$!

echo "Iniciando Frontend..."
cd "$ROOT/frontend/investimentos-web" || exit 1
npm run dev -- --host localhost --port 5173 --strictPort &
FRONTEND_PID=$!

echo "Aguardando os serviços..."

for ((i=0; i<120; i++)); do
    if curl -ks -o /dev/null https://localhost:7237 && \
       curl -fs -o /dev/null http://localhost:5173; then
        echo "Aportiva iniciado!"
        open http://localhost:5173
        wait
        exit 0
    fi

    if ! kill -0 "$BACKEND_PID" 2>/dev/null || \
       ! kill -0 "$FRONTEND_PID" 2>/dev/null; then
        echo "Erro ao iniciar os serviços."
        exit 1
    fi

    sleep 2
done

echo "Tempo limite de inicialização excedido."
