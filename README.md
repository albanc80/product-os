# Product OS

Product OS is a standalone project and program tracker for product managers. Use a workspace for each project or program and switch to **All workspaces** for a portfolio view. Track objectives and key results, opportunities, roadmap items, decisions, ownership, and open gaps in linked registers.

## Install locally

Install Docker with the Compose plugin and start the Docker engine. From this folder, copy the local settings and build the stack.

```powershell
Copy-Item .env.example .env
docker compose up --build --detach --wait
```

On macOS or Linux, use `cp .env.example .env` for the first command. Open **[Product OS](http://127.0.0.1:8088)** and select **My First Project** in the workspace switcher. Create or rename workspaces from **Workspaces**.

The copy explicitly enables the local identity simulator. Only the web entry point is published, and it binds to the loopback interface. Product OS assumes a trusted user on the local computer. The role switcher simulates permissions for development and demonstrations. Change `WEB_PORT` in `.env` if the default port is occupied. Keep `.env` private.

Use `docker compose down` to stop the app. PostgreSQL records and optional assistant settings persist in Docker volumes.

## Start with sample data

For a fresh install, set `PRODUCT_OS_SEED_DEMO=true` before starting Docker Compose. Product OS loads the [synthetic example workbook](src/ProductOs.Api/seed/Example%20Project.xlsx) into **Example Project**. Leave seeding disabled to start with an empty workspace.

To import a workbook later, select the destination workspace and open **Import**. The example workbook shows the supported sheet and column names. Re-importing updates records by their natural keys.

### Populated demo for walkthroughs

Start a separate Compose project on port 8089 to keep the fictional **Aurora Launch Program** and its roster separate from your working database. From the repository root, run the following in PowerShell with Node.js 24 available.

```powershell
$previousPort = $env:WEB_PORT
$env:WEB_PORT = '8089'
try {
    docker compose -p productos-demo --env-file .env.example up --build --detach --wait
    if ($LASTEXITCODE -ne 0) { throw 'The demo stack could not start.' }
    node scripts/seed-local-demo.mjs
} finally {
    $env:WEB_PORT = $previousPort
}
```

On macOS or Linux, prefix the Compose command with `WEB_PORT=8089` and run the same Node script afterward. Open the [demo dashboard](http://127.0.0.1:8089/dashboard) and select **Demo · Aurora Launch Program**. The demo includes records for all 17 registers, a fictional roster, measurable key results, related records, and two intentional gaps. Rerunning the script adds missing examples while preserving existing examples.

## Optional AI assistant

Open the [user guide](http://127.0.0.1:8088/help) from the question-mark icon next to Settings. It covers first-project setup, registers, workbook import, project reviews, and model connections.

The consistency checker works offline and model answers are disabled by default. In **Settings → Assistant connection**, choose Ollama, LM Studio, OpenAI, OpenRouter, DeepSeek, Anthropic, Azure OpenAI / AI Foundry, or a custom public OpenAI-compatible endpoint. Enter the key if required, select **List models**, and choose a model from the catalog. You can enter the model or deployment ID manually if discovery is unavailable. Test the connection and save. Changes apply to the next request.

The connection test sends a sample prompt without register data. Insights sends your question and selected register excerpts to the active provider. Use a provider approved for that data. API keys are stored in plaintext in the private local settings volume. The browser cannot read them back. The [model setup section](http://127.0.0.1:8088/help#ai-connections) covers Docker networking and provider setup.

For a host-run API, an operator can set `Assistant__Provider`, `Assistant__Endpoint`, `Assistant__Deployment`, and `Assistant__ApiKey` in the server environment. Named cloud presets use their official API base URLs. Server-managed connections are read-only in the Settings UI.

## Development and verification

The app uses Angular 21 and PrimeNG, an ASP.NET Core 10 API, and PostgreSQL 16 with EF Core. nginx serves the browser app and proxies API calls on the same origin. The API applies migrations during local startup and reports database readiness at `/health`.

Run backend and frontend checks with the .NET 10 SDK and Node.js 24.

```text
dotnet test tests/ProductOs.UnitTests
dotnet test tests/ProductOs.IntegrationTests
cd web
npm ci
npm run build
npm run test:ci
```

The integration tests use SQLite. Use Docker Compose to exercise actual PostgreSQL migrations. See [release scope](PENDING-REVIEW.md) for the boundary between the local app and a shared deployment.

## License

Copyright 2026 Alberto Ancona.

[Apache License 2.0](LICENSE).
