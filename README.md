# Quixadá Rentals Hub

Agregador e buscador de anúncios informais de aluguel de imóveis em **Quixadá-CE**, projetado para transformar mensagens dispersas de grupos de WhatsApp e feeds XML em um catálogo estruturado, pesquisável e com ciclo de vida automatizado.

---

## Visão Geral e Problema Resolvido

Em cidades universitárias como Quixadá-CE, grande parte da oferta de aluguéis (kitnets, casas, apartamentos e quartos) circula de forma desestruturada em grupos de WhatsApp, misturada a conversas casuais e mensagens de pessoas procurando imóvel. Isso dificulta a busca por bairro ou faixa de preço e faz com que anúncios antigos permaneçam sem controle.

O **Quixadá Rentals Hub** resolve esse problema separando claramente duas experiências:

- **Portal Público (`/`)**: buscador enxuto e responsivo focado exclusivamente em quem procura imóvel para alugar, com pesquisa abrangente por palavras-chave, filtros rápidos por bairro e preço máximo, listagem apenas de anúncios ativos e contato direto via WhatsApp (`wa.me/55...`).
- **Painel Administrativo (`/admin`)**: área restrita protegida por chave administrativa (`X-Admin-Key`), dedicada à ingestão de conversas exportadas do WhatsApp (`.txt`), textos livres e XML, visualização de logs por lote, acesso ao feed XML e execução/acompanhamento da rotina de expiração de anúncios.

---

## Principais Funcionalidades

- **Busca abrangente sem dependência de acentos (`GET /api/listings?q=...`)**: aceita múltiplos termos combinados com `AND` (pesquisando em `title`, `description`, `neighborhood`, `property_type` e `raw_payload`) usando `translate()` nativo do PostgreSQL — sem exigir extensão `unaccent` no Neon — e combinável com filtros de bairro, preço máximo e status.
- **Parser flexível com filtro de intenção (`ListingMessageParser`)**:
  - Extrai preço mensal, bairro canônico de Quixadá-CE, tipo de imóvel, quantidade de quartos e telefone normalizado (com fallback para o telefone do remetente quando ausente no corpo);
  - Classifica a intenção da mensagem para ignorar pedidos de imóvel (*"procuro kitnet"*, *"alguém sabe de casa"*, *"preciso de vaga"*), anúncios de venda e conversas casuais;
  - Trata o preço mensal como opcional em ofertas reais (*"valor no privado"*), persistindo `price_monthly = NULL` e exibindo **"A combinar"** na interface pública.
- **Deduplicação e controle de ruído**: gera `content_hash` (SHA-256 normalizado) e valida `(source_type, external_id)` para evitar anúncios duplicados; mensagens ignoradas são contabilizadas em `ignoredItems` e registradas em um único log de resumo por lote, evitando poluição do banco.
- **Múltiplos canais de ingestão**:
  - **Exportação do WhatsApp (`.txt`)**: upload de arquivo até 5 MB ou colagem direta (formatos Android e iOS), reagrupamento de mensagens multilinha, descarte de linhas de sistema/mídia e filtro de idade máxima configurável (`MaxMessageAgeDays`, padrão 30 dias);
  - **Texto livre e XML**: ingestão em lote com validação estrutural segura (DTD desabilitada) e geração de **Feed XML** público com anúncios ativos;
  - **Webhook para automação**: endpoint compatível com coletores como **Evolution API** (`messages.upsert`) e payload JSON simplificado, integrado ao mesmo pipeline de deduplicação e logs.
- **Ciclo de vida e expiração (`expire_listings`)**: todo anúncio é salvo com validade de 30 dias (`expires_at`). Um `BackgroundService` configurável (desabilitado por padrão em desenvolvimento para evitar ativações desnecessárias no Neon) e um endpoint manual atualizam anúncios vencidos para `expired`, registrando métricas e status em `job_runs`.
- **Segurança administrativa (`X-Admin-Key`)**: validação em tempo constante (`CryptographicOperations.FixedTimeEquals`), comportamento *fail-closed* (`503` se a chave não estiver configurada no servidor; `401` se ausente ou inválida) e armazenamento temporário apenas em `sessionStorage` no navegador.

---

## Stack Tecnológica e Arquitetura

| Camada | Tecnologias |
| --- | --- |
| **Backend** | .NET 10, ASP.NET Core Minimal APIs, Dapper, Npgsql (SSL obrigatório) |
| **Banco de Dados** | PostgreSQL gerenciado na nuvem (**Neon**), schema SQL idempotente (4 tabelas) |
| **Frontend** | Next.js 16 (App Router), React 19, TypeScript, Tailwind CSS 4 |
| **Testes** | xUnit, `WebApplicationFactory` (`Microsoft.AspNetCore.Mvc.Testing`) — 125 testes sem dependência de banco |

### Visão Arquitetural

```text
[Portal Público (/)] ──► GET /api/listings (?q, neighborhood, maxPrice, status)
                     ──► GET /api/listings/feed.xml

[Painel Admin (/admin)] ──(X-Admin-Key)──► POST /api/ingest/{whatsapp-export|text|xml}
                                       ──► GET  /api/logs
                                       ──► POST /api/jobs/expire-listings | GET /api/jobs/runs

[Evolution API / Bot]   ──(X-Admin-Key)──► POST /api/webhooks/whatsapp
                                                    │
                                                    ▼
                                     [ASP.NET Core Web API (.NET 10)]
                                      ├─ Parsers (WhatsApp, Export .txt, Webhook, XML)
                                      ├─ IngestionService & ListingExpirationService
                                      └─ Dapper + NpgsqlDataSource (SSL) ──► PostgreSQL (Neon)
```

---

## Estrutura do Repositório

```text
quixada-rentals-hub/
├── README.md
├── .gitignore
├── sql/
│   └── 01_schema.sql                        # Schema PostgreSQL (ingestion_batches, listings, ingestion_logs, job_runs)
├── backend/
│   ├── QuixadaRentals.sln
│   ├── src/QuixadaRentals.Api/
│   │   ├── Program.cs                       # DI, CORS, rotas públicas e grupo protegido por X-Admin-Key
│   │   ├── appsettings.json                 # Configurações base (ExpirationJob, Ingestion, Cors)
│   │   ├── appsettings.Example.json         # Modelo para appsettings.Development.json
│   │   ├── Database/                        # Parser de connection string (URI Neon / chave-valor) e NpgsqlDataSource
│   │   ├── Endpoints/                       # Health, Listings, Ingestion, Logs, Jobs e Webhooks
│   │   ├── Jobs/                            # ListingExpirationService e BackgroundService configurável
│   │   ├── Models/                          # Entidades Dapper e contratos HTTP
│   │   ├── Parsing/                         # ListingMessageParser, WhatsAppExportParser, WhatsAppWebhookParser e hash
│   │   ├── Repositories/                    # Repositórios Dapper e ListingSearchSqlBuilder
│   │   ├── Security/                        # AdminKeyValidator e AdminKeyEndpointFilter
│   │   ├── Services/                        # Pipeline unificado de ingestão
│   │   └── Xml/                             # XmlListingParser e XmlFeedGenerator
│   └── tests/QuixadaRentals.Tests/          # 125 testes unitários e de integração em memória (xUnit)
└── frontend/
    ├── .env.example                         # Modelo de NEXT_PUBLIC_API_BASE_URL
    └── src/
        ├── app/
        │   ├── page.tsx                     # Portal Público (/)
        │   └── admin/page.tsx               # Painel Administrativo (/admin)
        ├── components/                      # ListingsSection, IngestionSection, LogsAndJobsSection, StatusBanner
        └── lib/                             # api.ts, types.ts, formatters.ts, adminSession.ts
```

---

## Endpoints da API

### Rotas Públicas

| Método | Rota | Descrição |
| --- | --- | --- |
| `GET` | `/api/health` | Verifica a disponibilidade da API e testa a conexão real com o PostgreSQL (Neon), retornando latência em ms e horário UTC. |
| `GET` | `/api/listings` | Lista anúncios com filtros opcionais: `q` (busca por palavras-chave, máx. 200 caracteres), `neighborhood`, `maxPrice` e `status` (`active`, `inactive`, `expired`, `archived`). |
| `GET` | `/api/listings/feed.xml` | Gera o feed XML (`application/xml; charset=utf-8`) contendo apenas anúncios ativos. |

### Rotas Protegidas (`X-Admin-Key`)

Todas as rotas abaixo exigem o cabeçalho `X-Admin-Key` correspondente ao valor de `AdminAuth:ApiKey`. Retornam `401 Unauthorized` quando ausente ou inválida e `503 Service Unavailable` caso a chave não esteja configurada no servidor.

| Método | Rota | Descrição |
| --- | --- | --- |
| `POST` | `/api/ingest/whatsapp-export` | Importa exportação do WhatsApp via `multipart/form-data` (campo `file`, limite 5 MB), JSON (`{ text, sourceName }`) ou `text/plain`. |
| `POST` | `/api/ingest/text` | Importa uma ou mais mensagens de texto livre (`messages`, `text` separado por `---` ou `text/plain`). |
| `POST` | `/api/ingest/xml` | Importa anúncios estruturados em XML (`application/xml`, `text/xml` ou JSON `{ xml, sourceName }`). |
| `POST` | `/api/webhooks/whatsapp` | Recebe payloads JSON de coletores de WhatsApp (ex.: Evolution API `messages.upsert` ou formato simplificado). |
| `GET` | `/api/logs` | Lista logs recentes de ingestão com filtros opcionais: `level` (`debug`, `info`, `warning`, `error`), `batchId` e `limit` (padrão 50, máx. 200). |
| `POST` | `/api/jobs/expire-listings` | Executa manualmente a rotina `expire_listings`, marcando anúncios vencidos como `expired` e registrando a execução em `job_runs`. |
| `GET` | `/api/jobs/runs` | Lista o histórico recente de execuções de jobs com filtros opcionais: `jobName` e `limit`. |

---

## Como Rodar Localmente

### Pré-requisitos

- **.NET 10 SDK**
- **Node.js 20+** e **npm**
- Uma instância PostgreSQL no **[Neon](https://neon.tech/)** (o projeto não utiliza Docker nem PostgreSQL local)

### 1. Preparar o banco de dados (Neon)

Execute o script idempotente [sql/01_schema.sql](sql/01_schema.sql) no SQL Editor do seu projeto no Neon (ou via `psql`). Ele cria as tabelas `ingestion_batches`, `listings`, `ingestion_logs` e `job_runs` com seus respectivos índices e restrições.

### 2. Configurar o Backend (`.NET 10`)

Crie o arquivo `backend/src/QuixadaRentals.Api/appsettings.Development.json` (já listado no `.gitignore`) a partir de [backend/src/QuixadaRentals.Api/appsettings.Example.json](backend/src/QuixadaRentals.Api/appsettings.Example.json):

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "ConnectionStrings": {
    "DefaultConnection": "postgresql://USUARIO:SENHA@SEU-HOST.neon.tech/quixada_rentals?sslmode=require"
  },
  "AdminAuth": {
    "ApiKey": "defina-uma-chave-administrativa-segura"
  }
}
```

> A connection string aceita tanto o formato **URI do Neon** (`postgresql://...`) quanto o formato **chave-valor do Npgsql** (`Host=...;Database=...;Username=...;Password=...`), aplicando `SslMode=Require` por padrão. Alternativamente, as configurações podem ser definidas via variáveis de ambiente (`ConnectionStrings__DefaultConnection` ou `DATABASE_URL`, e `AdminAuth__ApiKey`).

Suba a API:

```bash
cd backend/src/QuixadaRentals.Api
dotnet run
```

Por padrão, a API estará disponível em `http://localhost:5052` (verifique a conexão em `GET http://localhost:5052/api/health`).

### 3. Configurar e Subir o Frontend (`Next.js`)

Copie [frontend/.env.example](frontend/.env.example) para `frontend/.env.local` (ignorado pelo `.gitignore`):

```env
NEXT_PUBLIC_API_BASE_URL=http://localhost:5052
```

Instale as dependências e inicie o servidor de desenvolvimento:

```bash
cd frontend
npm install
npm run dev
```

Acesse:
- **Portal Público**: `http://localhost:3000`
- **Painel Administrativo**: `http://localhost:3000/admin` (utilize a chave configurada em `AdminAuth:ApiKey`)

### 4. Executar Testes e Build de Validação

**Backend (build + 125 testes xUnit em memória, sem dependência de banco):**

```bash
dotnet build backend/QuixadaRentals.sln
dotnet test backend/QuixadaRentals.sln
```

**Frontend (lint + checagem TypeScript + build de produção):**

```bash
cd frontend
npm run lint
npm run build
```

---

## Capturas de Tela

> Espaço reservado para capturas de tela da aplicação em execução.

<!--
### Portal Público (`/`)
![Portal Público - Busca de Aluguéis em Quixadá](docs/screenshots/portal-publico.png)

### Painel Administrativo (`/admin`) — Ingestão de Exportação do WhatsApp
![Painel Administrativo - Ingestão](docs/screenshots/admin-ingestao.png)

### Painel Administrativo (`/admin`) — Logs e Expiração de Anúncios
![Painel Administrativo - Logs e Jobs](docs/screenshots/admin-logs-jobs.png)
-->
