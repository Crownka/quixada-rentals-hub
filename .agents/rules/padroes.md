# Regras do Projeto
- Stack obrigatória: .NET 10 (ASP.NET Core Web API), PostgreSQL na nuvem (Neon) via Npgsql com SSL, Next.js (App Router) e xUnit.
- NÃO usar Docker e NÃO tentar instalar ou iniciar PostgreSQL local.
- Aceitar a connection string tanto no formato chave-valor do Npgsql quanto no formato URI (`postgresql://...`) do Neon, sempre lida de `appsettings.Development.json` (listado no `.gitignore`) ou variável de ambiente.
- Sempre apresente um plano de implementação antes de criar ou editar arquivos.
- Trabalhe em incrementos pequenos e valide com `dotnet build` e `dotnet test` antes de encerrar cada etapa.
- Escreva código limpo e mensagens de erro claras em português.