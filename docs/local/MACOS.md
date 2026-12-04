# Aportiva no macOS

Pré-requisitos: .NET 10, Node.js 24/npm, Docker Desktop, dependências do frontend
instaladas e SQL Server previamente configurado no container `aportiva-sql` com
`InvestimentosDb` restaurado e ONLINE. A conexão SQL deve estar nos User Secrets
da API; o iniciador não grava nem altera senhas. Confie no certificado HTTPS
com `dotnet dev-certs https --trust` durante a configuração inicial.

Em Apple Silicon, o container SQL Server amd64 usa emulação. Este iniciador não
altera essa condição: a Microsoft não oferece suporte a SQL Server sob emulação.

## Instalar o aplicativo

Dentro da pasta do repositório atualizado, execute uma vez:

```bash
bash instalar-app-mac.command
```

O instalador cria `~/Applications/Aportiva.app` e o revela no Finder. Arraste-o
para o Dock. Ao abrir, autorize o controle do Terminal se o macOS solicitar.
O caminho do repositório fica registrado no aplicativo: se mover a pasta,
remova apenas Aportiva.app pelo Finder e execute o instalador novamente.
Um aplicativo existente não é sobrescrito pelo instalador.

## Usar

Abra Aportiva.app. Uma janela do Terminal mostra o progresso: Docker Desktop,
container existente, consulta de disponibilidade do banco, API no perfil
`localhost-integrado`, Vite e navegador em `http://localhost:5173/`.
Também é possível executar `bash iniciar-local.command` diretamente.

Backend e frontend ficam em segundo plano, mesmo ao fechar essa janela.
Instâncias já respondendo nas portas 7237 e 5173 são reaproveitadas. A verificação
da API confirma uma resposta HTTP local, sem autenticar nem testar o login.
Não execute outro serviço nessas portas. Duplos cliques durante a inicialização
são ignorados. O iniciador não mata processos existentes e não recria containers,
restaura backups, executa npm install, atualiza código ou muda dados diretamente.
A API mantém seu comportamento habitual de aplicar migrations ao iniciar.

Os logs ficam em `~/Library/Logs/Aportiva/`: `banco.log`, `backend.log` e
`frontend.log`. Os logs de processos iniciados pelo aplicativo são substituídos
na próxima inicialização desses processos. Uma falha informa qual log consultar;
serviços que já iniciaram ficam disponíveis para diagnóstico e nova tentativa.
Se a senha sa do container mudar, a variável MSSQL_SA_PASSWORD do container
precisa acompanhar essa configuração para a consulta de disponibilidade.

Fechar o navegador não encerra os serviços. Reiniciar o Mac encerra os processos;
abra Aportiva.app para iniciá-los novamente. Não remova o volume
`aportiva_sql_dados`: ele contém o banco. O iniciador não cria backups automáticos.

O perfil Local mantém as agendas de IA/e-mail configuradas. Evite manter a mesma
agenda funcionando simultaneamente no Windows e no Mac com cópias do banco.
O aplicativo não configura chaves de integrações nem altera recursos do Azure.
